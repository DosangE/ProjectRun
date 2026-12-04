"""하네스 비용 측정 — 이 PC 의 Claude Code 세션 기록(jsonl)에서 지표를 뽑는다. 읽기만 한다.

사용:
    python -I tools/harness-cost.py                       # 전체 기간 (메인 작업 트리)
    python -I tools/harness-cost.py --since 2026-11-13    # 그 날짜 이후 시작한 세션만
    python -I tools/harness-cost.py --all-worktrees       # 등록된 모든 워크트리 + 삭제된 -wt-* 합산
    python -I tools/harness-cost.py --root <폴더1> --root <폴더2> --json <출력.json>
    python -I tools/harness-cost.py --since 2026-11-13 --breakdown   # 최신 대화형 세션의 첫 요청 구성도

기록 폴더는 실행할 때 구한다 (CLAUDE.md §4-3): ~/.claude/projects/<리포 절대 경로의 : \\ / 를 - 로 바꾼 이름>.
다른 PC 의 세션은 그 PC 에서만 잴 수 있다.

나오는 것 (docs/DECISIONS.md 2026-11-13 "하네스 비용 기준선" 의 표와 같은 항목):
  · 토큰: 메인·서브에이전트의 입력(캐시 읽기·쓰기 포함)·출력. 같은 API 응답이 여러 줄로 남으므로 message.id 로 한 번만 센다.
  · 요청당 컨텍스트 크기: 중앙값, 크기 구간별 요청 수와 입력 몫, 세션 첫 요청(고정 비용).
  · 조회: 인덱스(symbols.tsv) 조회 대 코드 검색(Grep 도구 + 셸 grep/rg) 대 .cs Read. 셸 명령 분류는 문자열 근사다.
  · 파견: 메인이 부른 Agent 의 subagent_type 별 횟수.
  · 권한 결정(훅 차단은 reject/hook), 사용자 거절 문구, 도구 오류.
  · 세션 경계(CLAUDE.md §8): 보고 줄 `새 세션 권장:` 횟수(줄 시작 정규식 근사)와 권고 뒤 남은 요청 수 분포·종료 시각 이후 새 세션 존재 여부(종료 뒤 어느 시점이든 다른 활성 세션이 시작됐는지만 보며, 바로 다음 작업인지까지는 판별하지 않는다).
  · 작업 종류별(art / code / docs / dev-only): 메인 요청 시점 gitBranch 최빈값(dev·main 제외)으로 분류한 요청·컨텍스트 중앙값.
  · 대화형/비대화형 분리 (2026-11-30): 기록의 entrypoint 가 `cli` 면 대화형, `sdk-cli`(claude -p — agent-relay 등)면 비대화형.
    비대화형은 첫 요청이 약 8k 라 섞으면 고정 비용 중앙값이 내려간다. 대화형의 첫·3번째·5번째 요청 컨텍스트를 따로 낸다.
  · 세션 초반 문서 Read (대화형, 처음 5요청): 파일별 횟수와, 오프셋 없이 통째로 읽은 턴의 다음 요청 컨텍스트 증가 중앙값.
    증가에는 같은 턴의 다른 도구 결과도 섞일 수 있다(근사).
  · --breakdown: 최신 대화형 세션 첫 요청의 구성(system·도구 스키마·CLAUDE.md·MEMORY.md·Environment·MCP 지침·Skill 목록 등)을
    기록의 api-request-shape / api-request-blob 에서 글자 수로 나누고, 실측 토큰을 글자 비율로 나눠 붙인다(항목별 토큰은 근사).
안 나오는 것: 달러 비용(토큰 종류별 단가를 반영하지 않는다), Codex 사용량(리뷰는 사용량을 남기지 않는다).
"""
import argparse, collections, glob, hashlib, json, os, re, statistics, subprocess, sys
from datetime import datetime, timezone

sys.stdout.reconfigure(encoding='utf-8')
sys.stderr.reconfigure(encoding='utf-8')

BANDS = [(1e5, '<100k'), (2e5, '100-200k'), (4e5, '200-400k'), (7e5, '400-700k'), (float('inf'), '>=700k')]
# 셸 명령을 && ; || 줄바꿈 | 로 나눈 조각 가운데, 파이프 뒤가 아닌(앞 명령 출력을 거르지 않는) 검색만 센다.
SEGMENT = re.compile(r'(&&|\|\||;|\n|\|)')
SEARCH_HEAD = re.compile(r'^\s*(?:cd\s+\S+\s*)?(grep|rg|git\s+grep|select-string)\b', re.I)
INDEX_SHELL = re.compile(r'(grep|rg|select-string|head|tail|cat|sed|awk|get-content)[^|;&\n]*symbols\.tsv', re.I)
# CLAUDE.md §8 세션 경계 보고 줄 ("새 세션 권장: <이유>"). 규칙 설명·부정 문장("새 세션 권장은 아닙니다")을 피하려고 줄 시작 + 콜론만 센다.
BOUNDARY_LINE = re.compile(r'^\s*(?:[-*>\s]*)(?:\*\*|`)?새 세션 권장(?:\*\*|`)?\s*:', re.M)
ART_BRANCH = re.compile(
    r'(?:^|/)(?:art-|k\d+-|.*(?:decor|roadside|track-light|skyline|cabin|townhouse|citytower|viaduct-flats|runner-old-assets))',
    re.I,
)
KIND_ORDER = ('code', 'art', 'docs', 'dev-only', 'other')


def classify_branch(branch):
    if not branch:
        return 'other'
    if branch in ('dev', 'main'):
        return 'dev-only'
    if ART_BRANCH.search(branch):
        return 'art'
    if branch.startswith('docs/'):
        return 'docs'
    if branch.startswith(('feature/', 'fix/', 'spike/')):
        return 'code'
    return 'other'


def session_kind(branch_counts):
    """세션의 작업 종류. dev/main 외 브랜치 중 가장 많은 메인 요청을 차지한 브랜치로 분류한다."""
    non_base = [(cnt, br) for br, cnt in branch_counts.items() if br and br not in ('dev', 'main')]
    if non_base:
        non_base.sort(key=lambda x: (-x[0], x[1]))
        return classify_branch(non_base[0][1]), non_base[0][1]
    if branch_counts:
        top = branch_counts.most_common(1)[0][0]
        return classify_branch(top), top
    return 'other', ''


def file_searches(cmd):
    """파일을 직접 찾는 grep/rg 조각 수 (`git log | grep x` 같은 출력 거르기는 빼고)."""
    parts = SEGMENT.split(cmd)
    n, prev = 0, None
    for p in parts:
        if SEGMENT.fullmatch(p):
            prev = p
            continue
        if prev != '|' and SEARCH_HEAD.match(p):
            n += 1
        prev = None
    return n


def _project_dir_for_repo(repo_path):
    return os.path.join(
        os.path.expanduser('~'),
        '.claude',
        'projects',
        re.sub(r'[:\\/]', '-', os.path.abspath(repo_path)),
    )


def _main_worktree_path(repo):
    """linked worktree 에서 실행할 때 메인 작업 트리 경로를 구한다. 실패하면 repo 그대로."""
    try:
        r = subprocess.run(
            ['git', '-C', repo, 'worktree', 'list', '--porcelain', '-z'],
            capture_output=True, check=False, timeout=5,
        )
        if r.returncode == 0 and r.stdout:
            for entry in r.stdout.split(b'\x00'):
                if entry.startswith(b'worktree '):
                    path = entry[len(b'worktree '):].decode('utf-8', errors='replace')
                    if path:
                        return os.path.abspath(path)
    except (OSError, subprocess.SubprocessError):
        pass
    return os.path.abspath(repo)


def _worktree_paths(repo):
    """git worktree list 의 모든 등록 트리 경로를 순서대로 반환한다. 실패하면 시끄럽게 종료한다."""
    try:
        r = subprocess.run(
            ['git', '-C', repo, 'worktree', 'list', '--porcelain', '-z'],
            capture_output=True, check=False, timeout=5,
        )
    except (OSError, subprocess.SubprocessError) as exc:
        raise SystemExit(f'harness-cost: git worktree list 실행 실패: {exc}')
    if r.returncode != 0:
        detail = (r.stderr or b'').decode('utf-8', errors='replace').strip()
        raise SystemExit(f'harness-cost: git worktree list 실패 (exit {r.returncode}): {detail}')
    paths = []
    if r.stdout:
        for entry in r.stdout.split(b'\x00'):
            if entry.startswith(b'worktree '):
                path = entry[len(b'worktree '):].decode('utf-8', errors='replace')
                if path:
                    paths.append(os.path.abspath(path))
    if not paths:
        raise SystemExit('harness-cost: git worktree list 결과가 비어 있다.')
    return paths


def _dedup_root_entries(entries):
    """(dir_path, base_label) 목록에서 normcase(abspath) 및 samefile 로 중복을 제거한다."""
    unique = []
    seen_norms = set()
    existing_paths = []
    for d, label in entries:
        abs_d = os.path.abspath(d)
        norm = os.path.normcase(abs_d)
        if norm in seen_norms:
            continue
        is_dup = False
        if os.path.exists(abs_d):
            for prev in existing_paths:
                try:
                    if os.path.samefile(abs_d, prev):
                        is_dup = True
                        break
                except OSError as exc:
                    print(f'harness-cost: 경고: 같은 폴더인지 확인하지 못했다: {abs_d} {prev}: {exc}', file=sys.stderr)
        if is_dup:
            continue
        seen_norms.add(norm)
        if os.path.exists(abs_d):
            existing_paths.append(abs_d)
        unique.append((abs_d, label, norm))
    return unique


def _finalize_roots(entries):
    """중복 제거 및 같은 basename 라벨 충돌 시 짧은 해시 접미사로 고유 라벨을 부여한다."""
    unique = _dedup_root_entries(entries)
    counts = collections.Counter(label for _, label, _ in unique)
    result = []
    for abs_d, label, norm in unique:
        if counts[label] > 1:
            short_hash = hashlib.sha1(norm.encode('utf-8')).hexdigest()[:6]
            final_label = f'{label}#{short_hash}'
        else:
            final_label = label
        result.append({'path': abs_d, 'label': final_label, 'key': norm})
    return result


def discover_all_worktree_roots(repo=None):
    """등록된 모든 워크트리와 삭제된 형제 -wt-* 폴더의 프로젝트 기록 루트를 탐색한다."""
    if repo is None:
        repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    wt_paths = _worktree_paths(repo)
    candidates = []
    for i, p in enumerate(wt_paths):
        if i == 0:
            label = 'main'
        else:
            base = os.path.basename(p.rstrip('\\/')) or p
            label = f'wt:{base}'
        candidates.append((_project_dir_for_repo(p), label))

    main_encoded = re.sub(r'[:\\/]', '-', wt_paths[0])
    projects_dir = os.path.join(os.path.expanduser('~'), '.claude', 'projects')
    prefix = main_encoded + '-wt-'
    prefix_norm = os.path.normcase(prefix)
    if os.path.isdir(projects_dir):
        try:
            names = sorted(os.listdir(projects_dir))
        except OSError as exc:
            raise SystemExit(f'harness-cost: 기록 폴더 목록을 읽지 못했다: {projects_dir}: {exc}')
        for name in names:
            if os.path.normcase(name).startswith(prefix_norm):
                full = os.path.join(projects_dir, name)
                if os.path.isdir(full):
                    suffix = name[len(prefix):]
                    candidates.append((full, f'wt-archived:{suffix or name}'))

    deduped = _dedup_root_entries(candidates)
    existing = []
    missing_count = 0
    for abs_d, label, _ in deduped:
        if os.path.isdir(abs_d):
            existing.append((abs_d, label))
        else:
            missing_count += 1
    return existing, missing_count


def default_root():
    repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    main_repo = _main_worktree_path(repo)
    return _project_dir_for_repo(main_repo)


def band(c):
    return next(name for limit, name in BANDS if c < limit)


def text_of(content):
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        out = []
        for b in content:
            if isinstance(b, dict) and b.get('type') == 'text':
                out.append(b.get('text', ''))
            elif isinstance(b, dict) and b.get('type') == 'tool_result':
                out.append(text_of(b.get('content')))
        return '\n'.join(out)
    return ''


def read_kind(path):
    p = (path or '').replace('\\', '/').lower()
    if p.endswith('index/symbols.tsv'): return 'index'
    if p.endswith('.cs'): return 'code:.cs'
    if '/docs/' in p or p.endswith('claude.md'): return 'docs'
    if p.endswith(('.unity', '.prefab', '.asset', '.mat', '.inputactions')): return 'yaml-asset'
    if p.endswith(('.png', '.jpg', '.jpeg')): return 'image'
    return 'other'


class Stats:
    def __init__(self):
        self.tok = collections.Counter()
        self.requests = 0
        self.ctx = []
        self.tools = collections.Counter()
        self.lookup = collections.Counter()
        self.reads = collections.Counter()
        self.agents = collections.Counter()
        self.perm = collections.Counter()
        self.tool_err = collections.Counter()
        self.rejected = 0
        self.bad_lines = 0


def parse_utc(raw):
    """ISO 타임스탬프를 UTC datetime 으로 바꾼다. naive 는 UTC 로 간주하고, 잘못된 값은 None."""
    if not isinstance(raw, str) or not raw:
        return None
    try:
        dt = datetime.fromisoformat(raw.replace('Z', '+00:00'))
        return dt.replace(tzinfo=timezone.utc) if dt.tzinfo is None else dt.astimezone(timezone.utc)
    except (ValueError, OverflowError):
        return None


def first_timestamp(path):
    """세션의 첫 timestamp(UTC). 없으면 None (빈 세션)."""
    with open(path, encoding='utf-8') as f:
        for line in f:
            try:
                d = json.loads(line)
            except json.JSONDecodeError:
                continue
            if not isinstance(d, dict):
                continue
            ts = parse_utc(d.get('timestamp'))
            if ts is not None:
                return ts
    return None


def early_read_key(path):
    """세션 초반 Read 를 묶는 이름: docs/RULES/<f>, docs/<f>, memory/<f>, 그 밖은 파일 이름."""
    p = (path or '').replace('\\', '/')
    base = p.rsplit('/', 1)[-1]
    low = p.lower()
    if '/docs/rules/' in low: return 'docs/RULES/' + base
    if '/docs/' in low: return 'docs/' + base
    if '/memory/' in low: return 'memory/' + base
    return base


def _has_user_text(content):
    if isinstance(content, str):
        return bool(content.strip())
    if isinstance(content, list):
        for b in content:
            if isinstance(b, str) and b.strip():
                return True
            if isinstance(b, dict) and b.get('type') == 'text':
                txt = b.get('text')
                if isinstance(txt, str) and txt.strip():
                    return True
    return False


def scan(path, st, seen, track_session=False):
    """한 jsonl 을 읽어 st 에 더한다. track_session=True 이면 메인 세션별 브랜치·세션 경계 정보도 모은다."""
    id2tool = {}
    mid_to_idx = {}
    notice_mids = set()
    notice_indices = []
    branch_counts = collections.Counter()
    req_count = 0
    last_ts = None
    entrypoint = ''
    req_ctx = []          # 요청 순서대로 컨텍스트 (요청 번호 = mid_to_idx)
    early_reads = []      # (요청 번호, 묶은 이름, 통째로 읽었나)
    seen_early_tids = set()
    turn_tools = collections.defaultdict(set)
    turn_reads = collections.defaultdict(list)
    ok_tids_by_turn = collections.defaultdict(set)
    failed_tids = set()
    turn_user_text = set()
    with open(path, encoding='utf-8') as f:
        for line in f:
            try:
                d = json.loads(line)
            except json.JSONDecodeError:
                st.bad_lines += 1
                continue
            if not isinstance(d, dict):
                st.bad_lines += 1
                continue
            if track_session:
                if not entrypoint and isinstance(d.get('entrypoint'), str):
                    entrypoint = d['entrypoint']
                ts_val = parse_utc(d.get('timestamp'))
                if ts_val is not None and (last_ts is None or ts_val > last_ts):
                    last_ts = ts_val
            t = d.get('type')
            m = d.get('message')
            if not isinstance(m, dict):
                m = {}
            if t == 'assistant':
                mid = m.get('id') or d.get('requestId')
                if mid and mid not in seen and m.get('model') != '<synthetic>':
                    seen.add(mid)
                    st.requests += 1
                    mid_to_idx[mid] = req_count
                    req_count += 1
                    if track_session:
                        br = d.get('gitBranch') or ''
                        if br:
                            branch_counts[br] += 1
                    u = m.get('usage') if isinstance(m.get('usage'), dict) else {}
                    for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens', 'output_tokens'):
                        st.tok[k] += u.get(k) or 0
                    ctx = sum(u.get(k) or 0 for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens'))
                    if ctx:
                        st.ctx.append(ctx)
                    req_ctx.append(ctx)
                content = m.get('content')
                for b in content if isinstance(content, list) else []:
                    if not isinstance(b, dict):
                        continue
                    bt = b.get('type')
                    if bt == 'text':
                        if track_session and mid and mid in mid_to_idx and mid not in notice_mids:
                            txt = b.get('text')
                            if isinstance(txt, str) and BOUNDARY_LINE.search(txt):
                                notice_mids.add(mid)
                                notice_indices.append(mid_to_idx[mid])
                        continue
                    if bt != 'tool_use':
                        continue
                    name = b.get('name') or '?'
                    inp = b.get('input') if isinstance(b.get('input'), dict) else {}
                    short = 'mcp:' + name.split('__')[-1] if name.startswith('mcp__') else name
                    st.tools[short] += 1
                    tid = b.get('id')
                    if tid is not None:
                        id2tool[tid] = short
                    if track_session and mid in mid_to_idx and mid_to_idx[mid] < 5:
                        idx = mid_to_idx[mid]
                        key_tid = tid if tid is not None else object()
                        turn_tools[idx].add(key_tid)
                    if name == 'Read':
                        k = read_kind(inp.get('file_path'))
                        st.reads[k] += 1
                        if k == 'index': st.lookup['index'] += 1
                        if track_session and mid in mid_to_idx and mid_to_idx[mid] < 5:
                            if tid is None or tid not in seen_early_tids:
                                if tid is not None:
                                    seen_early_tids.add(tid)
                                whole = not inp.get('offset') and not inp.get('limit')
                                rk = early_read_key(inp.get('file_path'))
                                early_reads.append((mid_to_idx[mid], rk, whole))
                                turn_reads[mid_to_idx[mid]].append((tid, rk, whole))
                    elif name == 'Grep':
                        where = f"{inp.get('path', '')} {inp.get('glob', '')}"
                        st.lookup['index' if 'symbols.tsv' in where else 'code:Grep'] += 1
                    elif name in ('Bash', 'PowerShell'):
                        cmd = str(inp.get('command', ''))
                        if INDEX_SHELL.search(cmd): st.lookup['index'] += 1
                        elif file_searches(cmd): st.lookup['code:shell grep'] += 1  # 명령 단위 (Grep 도구 1회와 같은 단위)
                    elif name in ('Agent', 'Task'):
                        st.agents[inp.get('subagent_type') or 'general-purpose'] += 1
            elif t == 'user':
                pdx = d.get('permissionDecision')
                if isinstance(pdx, dict):
                    st.perm[f"{pdx.get('decision')}/{pdx.get('source')}"] += 1
                c = m.get('content')
                if track_session and 0 < req_count <= 5 and _has_user_text(c):
                    turn_user_text.add(req_count - 1)
                if isinstance(c, list):
                    for b in c:
                        if isinstance(b, dict) and b.get('type') == 'tool_result':
                            txt = text_of(b.get('content'))
                            tuid = b.get('tool_use_id')
                            if "doesn't want to proceed" in txt:
                                st.rejected += 1
                                if tuid is not None:
                                    failed_tids.add(tuid)
                            elif b.get('is_error'):
                                st.tool_err[id2tool.get(tuid, '?')] += 1
                                if tuid is not None:
                                    failed_tids.add(tuid)
                            elif track_session and 0 < req_count <= 5 and tuid is not None:
                                ok_tids_by_turn[req_count - 1].add(tuid)
    if track_session:
        def ctx_at(i):
            return req_ctx[i] if i < len(req_ctx) else 0
        read_deltas = []  # (묶은 이름, 다음 요청 컨텍스트 - 이 요청 컨텍스트), 단독 성공 통째 Read 턴만
        for idx in sorted(turn_reads):
            if (
                idx + 1 < len(req_ctx)
                and req_ctx[idx] > 0
                and req_ctx[idx + 1] > 0
                and len(turn_tools[idx]) == 1
                and len(turn_reads[idx]) == 1
                and idx not in turn_user_text
            ):
                tid, key, whole = turn_reads[idx][0]
                if whole and tid is not None and tid in ok_tids_by_turn[idx] and tid not in failed_tids:
                    read_deltas.append((key, req_ctx[idx + 1] - req_ctx[idx]))
        return dict(req_count=req_count, branch_counts=branch_counts, notice_indices=notice_indices, last_ts=last_ts,
                    entrypoint=entrypoint, first_ctx=ctx_at(0), ctx_at_3=ctx_at(2), ctx_at_5=ctx_at(4),
                    early_reads=[key for _, key, _ in early_reads], read_deltas=read_deltas)
    return None


# --breakdown: 첫 요청의 메시지 블록 안에서 이 머리말이 나오면 그 자리부터 다음 머리말까지를 그 항목으로 센다.
SECTION_HEADS = [
    (re.compile(r'(?m)^Contents of (?:[^\n]*[/\\])?CLAUDE\.md(?:\s*\([^)]*\))?:\s*$'), 'CLAUDE.md'),
    (re.compile(r'(?m)^Contents of (?:[^\n]*[/\\])?MEMORY\.md(?:\s*\([^)]*\))?:\s*$'), 'memory/MEMORY.md'),
    (re.compile(r'(?m)^# gitStatus\s*$'), 'gitStatus'),
    (re.compile(r'(?m)^SessionStart:[^\n:]*hook success(?::|\s*$)'), 'SessionStart 훅'),
    (re.compile(r'(?m)^# Environment\s*\nYou have been invoked in the following environment:'), 'Environment·지연 도구·에이전트 목록'),
    (re.compile(r'(?m)^# MCP Server Instructions\s*$'), 'MCP 서버 지침'),
    (re.compile(r'(?m)^The following skills are available for use with the Skill tool:\s*$'), 'Skill 목록'),
]


def _extract_block_texts(content):
    if isinstance(content, str):
        return [content]
    if isinstance(content, list):
        out = []
        for b in content:
            if isinstance(b, str):
                out.append(b)
            elif isinstance(b, dict) and isinstance(b.get('text'), str):
                out.append(b['text'])
        return out
    return []


def first_request_breakdown(path):
    """대화형 세션 첫 API 요청의 구성. 기록에 api-request-shape/blob 이 없거나 불완전하면 None."""
    shapes, blobs, reqs_by_id, reqs_ordered = {}, {}, {}, []
    seen_first, first_mid, req_ref, first_ctx = False, None, None, 0
    with open(path, encoding='utf-8') as f:
        for line in f:
            try:
                d = json.loads(line)
            except json.JSONDecodeError:
                continue
            if not isinstance(d, dict):
                continue
            t = d.get('type')
            if t == 'api-request-shape':
                sh = d.get('shapeHash')
                shape = d.get('shape')
                if isinstance(sh, str) and isinstance(shape, dict):
                    shapes[sh] = shape
            elif t == 'api-request-blob':
                bh = d.get('hash')
                msg = d.get('message')
                if isinstance(bh, str) and isinstance(msg, dict):
                    blobs[bh] = msg
            elif t == 'api-request':
                reqs_ordered.append(d)
                rid = d.get('id')
                if isinstance(rid, str) and rid:
                    reqs_by_id[rid] = d
            elif t == 'assistant':
                m = d.get('message')
                if not isinstance(m, dict) or m.get('model') == '<synthetic>':
                    continue
                mid = m.get('id') or d.get('requestId')
                if not seen_first:
                    seen_first = True
                    first_mid = mid
                elif first_mid is None or mid != first_mid:
                    break
                if req_ref is None and isinstance(d.get('requestRef'), str) and d.get('requestRef'):
                    req_ref = d.get('requestRef')
                u = m.get('usage') if isinstance(m.get('usage'), dict) else {}
                ctx = sum(u.get(k) or 0 for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens'))
                if ctx:
                    first_ctx = ctx
                    break
    if not first_ctx:
        return None
    if isinstance(req_ref, str) and req_ref:
        req = reqs_by_id.get(req_ref)
    elif len(reqs_ordered) == 1:
        req = reqs_ordered[0]
    else:
        req = None
    sh = req.get('shapeHash') if isinstance(req, dict) else None
    if not isinstance(sh, str) or sh not in shapes:
        return None
    # api-request 의 keep 은 직전 요청 메시지 목록에서 유지할 앞부분 개수(정수)다.
    blob_hashes = None
    cur_msgs = []
    for r in reqs_ordered:
        k = r.get('keep', 0)
        tl = r.get('tail') if r.get('tail') is not None else []
        if isinstance(k, bool) or not isinstance(k, int) or k < 0 or k > len(cur_msgs) or not isinstance(tl, list):
            if r is req:
                return None
            cur_msgs = []
            continue
        cur_msgs = cur_msgs[:k] + tl
        if r is req:
            blob_hashes = cur_msgs
            break
    if blob_hashes is None:
        return None
    for h in blob_hashes:
        if not isinstance(h, str) or h not in blobs:
            return None
    shape = shapes[sh]
    parts = collections.Counter()
    sys_blocks = shape.get('system') if isinstance(shape.get('system'), list) else []
    tools_list = shape.get('tools') if isinstance(shape.get('tools'), list) else []
    parts['system prompt'] = sum(len(json.dumps(b, ensure_ascii=False)) for b in sys_blocks)
    parts['도구 스키마'] = sum(len(json.dumps(t, ensure_ascii=False)) for t in tools_list)
    tool_count = len(tools_list)
    for h in blob_hashes:
        for txt in _extract_block_texts(blobs[h].get('content')):
            raw_hits = sorted(
                (m.start(), m.end(), name)
                for rx, name in SECTION_HEADS
                for m in rx.finditer(txt)
            )
            hits = []
            prev_end = -1
            for start, end, name in raw_hits:
                if start >= prev_end:
                    hits.append((start, name))
                    prev_end = end
            covered = 0
            for i, (pos, name) in enumerate(hits):
                end = hits[i + 1][0] if i + 1 < len(hits) else len(txt)
                parts[name] += end - pos
                covered += end - pos
            parts['그 밖의 메시지(사용자 요청·알림)'] += len(txt) - covered
    if sum(parts.values()) <= 0:
        return None
    return dict(first_ctx=first_ctx, parts=parts, tool_count=tool_count)


def _parse_since_arg(raw):
    dt = parse_utc(raw)
    if dt is None:
        raise argparse.ArgumentTypeError(f'잘못된 날짜 형식(YYYY-MM-DD 또는 ISO 8601): {raw}')
    return dt


def _aliases_input(out_path, input_paths):
    out_norm = os.path.normcase(os.path.abspath(out_path))
    out_exists = os.path.exists(out_path)
    for inp in input_paths:
        if os.path.normcase(os.path.abspath(inp)) == out_norm:
            return inp
        if out_exists and os.path.exists(inp):
            try:
                if os.path.samefile(out_path, inp):
                    return inp
            except OSError:
                pass
    return None


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--root', action='append', default=None, help='세션 기록 폴더 (여러 번 지정 가능, 기본: 이 리포의 ~/.claude/projects 폴더)')
    ap.add_argument('--all-worktrees', action='store_true', help='등록된 모든 git 워크트리와 삭제된 형제 -wt-* 폴더의 세션을 합산한다')
    ap.add_argument('--since', type=_parse_since_arg, default=None, help='YYYY-MM-DD — 그 날짜(UTC) 이후 시작한 세션만')
    ap.add_argument('--json', default=None, help='세션별 원자료를 이 경로에 쓴다')
    ap.add_argument('--breakdown', action='store_true', help='최신 대화형 세션 첫 요청의 구성을 나눠 보인다')
    a = ap.parse_args()

    raw_roots = []
    missing_roots = 0
    if a.all_worktrees:
        discovered, missing_roots = discover_all_worktree_roots()
        raw_roots.extend(discovered)
    if a.root:
        for r in a.root:
            if not os.path.isdir(r):
                raise SystemExit(f'harness-cost: 세션 기록 폴더가 없다: {r} (--root 로 지정한다)')
            base = os.path.basename(os.path.abspath(r).rstrip('\\/')) or 'root'
            raw_roots.append((r, base))
    if not a.all_worktrees and not a.root:
        r = default_root()
        if not os.path.isdir(r):
            raise SystemExit(f'harness-cost: 세션 기록 폴더가 없다: {r} (--root 로 지정한다)')
        raw_roots.append((r, 'main'))

    roots = _finalize_roots(raw_roots)
    if not roots:
        raise SystemExit(f'harness-cost: 집계할 세션 기록 폴더가 없다 (미생성/건너뜀 {missing_roots}개)')
    since = a.since

    session_entries = []
    input_paths = []
    for rt in roots:
        rdir = rt['path']
        sfiles = sorted(glob.glob(os.path.join(rdir, '*.jsonl')))
        for f in sfiles:
            session_entries.append((rt, f))
            input_paths.append(f)
            sid = os.path.basename(f)[:-6]
            for sf in sorted(glob.glob(os.path.join(rdir, sid, 'subagents', '*.jsonl'))):
                input_paths.append(sf)
                meta = sf[:-6] + '.meta.json'
                if os.path.exists(meta):
                    input_paths.append(meta)
    if a.json:
        aliased = _aliases_input(a.json, input_paths)
        if aliased:
            raise SystemExit(f'harness-cost: --json 출력 경로가 입력 파일과 겹친다: {aliased}')

    main_st, sub_st = Stats(), Stats()
    first_ctx, sub_first_ctx, per_session = [], [], []
    sub_kind = collections.Counter()
    skipped = 0
    for rt, f in session_entries:
        rdir = rt['path']
        sid = os.path.basename(f)[:-6]
        start = first_timestamp(f)
        if start is None or (since and start < since):
            skipped += 1
            continue
        n0 = len(main_st.ctx)
        sinfo = scan(f, main_st, set(), track_session=True)
        sess_ctx = main_st.ctx[n0:]
        if sinfo['first_ctx']:
            first_ctx.append(sinfo['first_ctx'])
        subs = sorted(glob.glob(os.path.join(rdir, sid, 'subagents', '*.jsonl')))
        sub_in = 0
        for sf in subs:
            meta = sf[:-6] + '.meta.json'
            kind = 'unknown'
            if os.path.exists(meta):
                try:
                    with open(meta, encoding='utf-8') as mf:
                        mobj = json.load(mf)
                    if isinstance(mobj, dict):
                        at = mobj.get('agentType')
                        if isinstance(at, str) and at:
                            kind = at
                        elif at is not None:
                            print(f'harness-cost: 메타 파일 agentType 이 문자열이 아님: {meta}', file=sys.stderr)
                    else:
                        print(f'harness-cost: 메타 파일이 JSON 객체가 아님: {meta}', file=sys.stderr)
                except (OSError, UnicodeDecodeError, json.JSONDecodeError) as exc:
                    print(f'harness-cost: 메타 파일 읽기 실패({exc}): {meta}', file=sys.stderr)
            sub_kind[kind] += 1
            before_in = sum(sub_st.tok[k] for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens'))
            n1 = len(sub_st.ctx)
            scan(sf, sub_st, set())
            if len(sub_st.ctx) > n1:
                sub_first_ctx.append(sub_st.ctx[n1])
            sub_in += sum(sub_st.tok[k] for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens')) - before_in
        req_n = sinfo['req_count']
        rems = [(req_n - 1) - idx for idx in sinfo['notice_indices']]
        skind, primary_branch = session_kind(sinfo['branch_counts'])
        end_ts = sinfo['last_ts'] or start
        per_session.append(dict(
            session=sid,
            root_label=rt['label'],
            root_key=rt['key'],
            start=start.isoformat(),
            end=end_ts.isoformat(),
            requests=req_n,
            ctx_requests=len(sess_ctx),
            median_ctx=int(statistics.median(sess_ctx)) if sess_ctx else 0,
            kind=skind,
            primary_branch=primary_branch,
            boundary_notices=len(rems),
            remaining_after_notice=rems,
            last_notice_remaining=rems[-1] if rems else None,
            subagents=len(subs),
            subagent_input=sub_in,
            entrypoint=sinfo['entrypoint'] or 'unknown',
            first_ctx=sinfo['first_ctx'],
            ctx_at_3=sinfo['ctx_at_3'],
            ctx_at_5=sinfo['ctx_at_5'],
            early_reads=sinfo['early_reads'],
            read_deltas=sinfo['read_deltas'],
            path=f,
        ))

    if not per_session:
        since_label = since.date().isoformat() if since else None
        root_desc = ', '.join(rt['path'] for rt in roots)
        raise SystemExit(f'harness-cost: 조건에 맞는 세션이 없다 (root={root_desc}, since={since_label})')
    per_session.sort(key=lambda s: (s['start'], s['session'], s['root_key']))

    def tin(st):
        return sum(st.tok[k] for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens'))

    allc = main_st.ctx
    total_in = tin(main_st) + tin(sub_st)
    active = [s for s in per_session if s['requests'] > 0]
    since_str = since.date().isoformat() if since else '전체'
    if len(roots) > 1 or a.all_worktrees:
        by_root = collections.Counter(s['root_label'] for s in per_session)
        with_sessions = sum(1 for rt in roots if by_root[rt['label']] > 0)
        detail = ', '.join(f"{rt['label']}={by_root[rt['label']]}" for rt in roots)
        print(f'집계 루트 {len(roots)}개 (세션 있는 루트 {with_sessions}개, 미생성/건너뜀 {missing_roots}개): {detail}')
    print(f'세션 {len(per_session)}개 (요청 있는 것 {len(active)}, 건너뜀 {skipped}), 서브에이전트 기록 {sum(sub_kind.values())}개, 기간 시작 {since_str}')
    print(f'읽지 못한 줄: 메인 {main_st.bad_lines}, 서브 {sub_st.bad_lines}')
    print('\n[토큰]')
    print(f'  메인 요청 {main_st.requests}  입력 {tin(main_st):,} (캐시 읽기 {main_st.tok["cache_read_input_tokens"] * 100 / max(tin(main_st), 1):.1f}%)  출력 {main_st.tok["output_tokens"]:,}')
    print(f'  서브 요청 {sub_st.requests}  입력 {tin(sub_st):,} (전체 입력의 {tin(sub_st) * 100 / max(total_in, 1):.1f}%)  출력 {sub_st.tok["output_tokens"]:,}')
    print('\n[요청당 컨텍스트 — 메인]')
    if allc:
        print(f'  중앙값 {int(statistics.median(allc)):,}  평균 {int(statistics.mean(allc)):,}  최대 {max(allc):,}')
        first_med = int(statistics.median(first_ctx)) if first_ctx else 0
        print(f'  세션 첫 요청 중앙값 {first_med:,} (서브 {int(statistics.median(sub_first_ctx)) if sub_first_ctx else 0:,})')
        groups = collections.defaultdict(list)
        for s in active:
            if s['first_ctx'] or s['ctx_at_3'] or s['ctx_at_5']:
                groups[s['entrypoint']].append(s)
        for ep in sorted(groups):
            g = groups[ep]
            label = {'cli': '대화형', 'sdk-cli': '비대화형(claude -p)'}.get(ep, ep)
            m1 = [s['first_ctx'] for s in g if s['first_ctx'] > 0]
            m3 = [s['ctx_at_3'] for s in g if s['ctx_at_3'] > 0]
            m5 = [s['ctx_at_5'] for s in g if s['ctx_at_5'] > 0]
            print(f'    {label:18} 세션 {len(g):3}개  첫 요청 중앙값 {int(statistics.median(m1)) if m1 else 0:,}'
                  f'  3번째 {int(statistics.median(m3)) if m3 else 0:,}  5번째 {int(statistics.median(m5)) if m5 else 0:,}')
        bn, bt = collections.Counter(), collections.Counter()
        for c in allc:
            bn[band(c)] += 1
            bt[band(c)] += c
        for _, name in BANDS:
            print(f'  {name:9} 요청 {bn[name]:5} ({bn[name] * 100 / len(allc):4.1f}%)  입력 몫 {bt[name] * 100 / sum(allc):4.1f}%')
    else:
        print('  컨텍스트 기록 없음')
    print('\n[조회 — 메인 + 서브]')
    lk = main_st.lookup + sub_st.lookup
    rd = main_st.reads + sub_st.reads
    print(f'  인덱스 {lk["index"]}  코드 Grep 도구 {lk["code:Grep"]}  셸 grep/rg {lk["code:shell grep"]}  .cs Read {rd["code:.cs"]}')
    print(f'  Read 분류 {dict(rd.most_common())}')
    print('\n[파견 — 메인의 Agent 호출]')
    print(f'  {dict(main_st.agents.most_common())}')
    print(f'  서브에이전트 기록 종류 {dict(sub_kind.most_common())}')
    print('\n[권한·거절·오류 — 메인 + 서브]')
    perm = main_st.perm + sub_st.perm
    print(f'  권한 결정 {dict(perm.most_common())}')
    print(f'  훅 차단(reject/hook) {perm["reject/hook"]}  사용자 거절 문구 {main_st.rejected + sub_st.rejected}')
    errs = main_st.tool_err + sub_st.tool_err
    print(f'  도구 오류 {dict(errs.most_common(8))}')
    print(f'  Unity_RunCommand 호출 {(main_st.tools + sub_st.tools)["mcp:Unity_RunCommand"]}, 오류 {errs["mcp:Unity_RunCommand"]}')

    print('\n[세션 경계 — 메인 (새 세션 권장:)]')
    all_rems = [r for s in active for r in s['remaining_after_notice']]
    noticed = [s for s in active if s['boundary_notices'] > 0]
    if all_rems:
        ok = sum(1 for r in all_rems if r <= 3)
        mid = sum(1 for r in all_rems if 4 <= r <= 19)
        long_ext = sum(1 for r in all_rems if r >= 20)
        sess_ok = [s for s in noticed if s['last_notice_remaining'] <= 3]
        # 종료 시각(end) 이후에 시작한 다른 활성 세션이 실제로 존재하는지 시각으로 비교한다.
        active_starts = [(datetime.fromisoformat(s['start']), (s['root_key'], s['session'])) for s in active]
        followed = sum(
            1 for s in sess_ok
            if any(st > datetime.fromisoformat(s['end']) and key2 != (s['root_key'], s['session']) for st, key2 in active_starts)
        )
        print(f'  권고 세션 {len(noticed)}/{len(active)}개  총 권고 {len(all_rems)}회  남은 요청 중앙값 {int(statistics.median(all_rems))}  최대 {max(all_rems)}')
        print(f'  전체 권고 기준: 0-3요청 내 종료 {ok} ({ok * 100 / len(all_rems):.1f}%)  4-19요청 {mid} ({mid * 100 / len(all_rems):.1f}%)  20+요청 연장 {long_ext} ({long_ext * 100 / len(all_rems):.1f}%)')
        print(f'  세션 마지막 권고 기준: 0-3요청 내 종료 {len(sess_ok)}/{len(noticed)} ({len(sess_ok) * 100 / len(noticed):.1f}%)  종료 시각 이후 새 세션 시작 {followed}/{len(sess_ok)}개')
    else:
        print(f'  권고 세션 0/{len(active)}개  총 권고 0회')

    print('\n[작업 종류별 — 메인 (요청 있는 세션)]')
    by_kind = collections.defaultdict(list)
    for s in active:
        by_kind[s['kind']].append(s)
    for k in KIND_ORDER:
        items = by_kind.get(k)
        if not items:
            continue
        reqs = [s['requests'] for s in items]
        ctxs = [s['median_ctx'] for s in items if s['median_ctx'] > 0]
        med_req = statistics.median(reqs)
        med_ctx = int(statistics.median(ctxs)) if ctxs else 0
        print(f'  {k:9} 세션 {len(items):3}개  요청 중앙값 {med_req:5.1f}  컨텍스트 중앙값 {med_ctx:,}')

    print('\n[세션 초반 문서 Read — 대화형, 처음 5요청]')
    inter = [s for s in active if s['entrypoint'] == 'cli']
    reads = collections.Counter(k for s in inter for k in s['early_reads'])
    deltas = collections.defaultdict(list)
    for s in inter:
        for k, dv in s['read_deltas']:
            deltas[k].append(dv)
    if reads:
        for k, n in reads.most_common(8):
            dv = deltas.get(k)
            extra = f'  통째로 읽은 뒤 증가 중앙값 {int(statistics.median(dv)):,} (n={len(dv)})' if dv else ''
            print(f'  {k:32} {n:3}회 / 대화형 {len(inter)}세션{extra}')
    else:
        print('  기록 없음')

    if a.breakdown:
        print('\n[첫 요청 구성 — 최신 대화형 세션]')
        bd = None
        for s in reversed(inter):
            bd = first_request_breakdown(s['path'])
            if bd:
                print(f'  세션 {s["session"][:8]} ({s["start"][:10]})  실측 {bd["first_ctx"]:,} 토큰')
                break
        if not bd:
            print('  api-request-shape 기록이 있는 대화형 세션이 없다')
        else:
            total = sum(bd['parts'].values())
            for name, c in bd['parts'].most_common():
                extra = f' ({bd["tool_count"]}개)' if name == '도구 스키마' else ''
                print(f'  {name + extra:34} {c:7,} 자 {c * 100 / total:5.1f}%  ≈{int(bd["first_ctx"] * c / total):6,} 토큰')
            print('  (토큰은 글자 비율로 나눈 근사다 — 한글이 많은 CLAUDE.md·MEMORY.md 는 실제 몫이 이보다 크다)')

    if a.json:
        with open(a.json, 'w', encoding='utf-8') as out:
            json.dump([{k: v for k, v in s.items() if k not in ('path', 'root_key')} for s in per_session], out, ensure_ascii=False, indent=1)
        print(f'\n세션별 원자료: {a.json}')


if __name__ == '__main__':
    main()
