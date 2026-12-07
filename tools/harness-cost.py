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
  · 파일 읽기 (2026-12-06): Read 도구에 더해 Bash/PowerShell 의 cat·head·tail·sed·Get-Content(gc) 로 파일을 읽은 것도 센다.
    셸 명령을 && ; || 줄바꿈 | 로 나눈 조각 가운데 파이프 뒤가 아닌 것만, 인자 중 파일 경로로 보이는 것(변수·와일드카드 제외)만 센다.
    리다이렉트 대상(`cat > f <<EOF` 의 f)·heredoc/here-string 본문·따옴표 밖 # 주석은 읽기가 아니다. cat·Get-Content(줄 수 옵션 없음)는
    통째, 나머지는 부분 읽기로 본다(문자열 근사). 셸 읽기는 오류·거절 없이 tool_result 가 돌아온 호출만 세고, 나머지는 "세지 않은 셸 읽기" 로
    따로 보인다. 같은 tool_use 기록이 다시 나오면 한 번만 처리하고, 한 호출 안에서 같은 파일을 두 번 읽으면 두 번 센다.
    호출이 성공해도 그 읽기의 실행·성공을 판별할 수 없는 복합 명령(`a; cat f; b`, `cat f | head`, `x || cat f`)은 "복합 명령" 으로,
    다른 세션 기록 파일에 복제된 같은 tool_use id 는 "복제 기록" 으로 빼고 센다. 구분자·주석·heredoc(Bash)·here-string(PowerShell)은
    따옴표 밖에서만 보고, 따옴표 상태는 줄을 넘어 이어진다.
  · 세션 초반 문서 읽기 (대화형, 처음 5요청): 파일별 횟수(Read + 셸 읽기)와, Read 도구로 오프셋 없이 통째로 읽은 턴의
    다음 요청 컨텍스트 증가 중앙값(셸 읽기는 증가 계산에 넣지 않는다). 증가에는 같은 턴의 다른 도구 결과도 섞일 수 있다(근사).
  · docs/RULES 문서별 읽기 (메인 + 서브, 전체 요청): 성공한 호출의 횟수(Read·셸·통째), 읽은 메인 세션 수, 지금 리포의 파일 글자 수.
    같은 tool_use 기록의 재등장은 한 번만 센다. (Read 도구의 `읽기 분류`·세션 초반 읽기는 예전처럼 실패한 호출도 센다.)
  · --breakdown: 최신 대화형 세션 첫 요청의 구성(system·도구 스키마·CLAUDE.md·MEMORY.md·Environment·MCP 지침·Skill 목록 등)을
    기록의 api-request-shape / api-request-blob 에서 글자 수로 나누고, 실측 토큰을 글자 비율로 나눠 붙인다(항목별 토큰은 근사).
  · 복제 세션 기록 제외 (2026-12-07, docs/DECISIONS.md "RULES 분할 2단계"): 기간 조건을 통과한 메인 세션 기록마다
    (합성 `<synthetic>` 이 아닌 assistant 줄의) message.id 집합과 관련 이벤트(대체 requestId 요청·토큰 유무·tool_use·
    tool_result 결과·permissionDecision·세션 경계 권고)를 모은다. message.id 는 후보 찾기에만 쓰고, 집합이 비어 있지 않고
    다른 기록이 후보의 message.id 와 관련 이벤트를 모두 담고 있을 때만 그 후보를 복제 전신으로 보고 세션 집계(세션 수·
    토큰·요청·초반 읽기·읽은 세션)에서 뺀다. message.id 와 관련 이벤트가 모두 같은 기록이 여럿이면 세션 ID(파일 이름)
    사전순 → 루트 키 순으로 가장 앞선 하나만 남긴다. 상위 기록이 여럿이면 가장 큰 것(같으면 같은 순서로 앞선 것)을
    남는 기록으로 삼는다. 뺀 기록의 서브에이전트 기록은 남는 기록의 서브에이전트 기록과 한데 모아 같은 기준으로 비교해,
    확인된 사본은 더 완전한 쪽 하나만 남기고 갈라진 기록은 둘 다 세며 경고한다. 뺀 건수와 쌍을 출력한다.
    message.id 가 없는 기록은 비교하지 않고 그대로 센다. message.id 를 공유하지만 어느 쪽도 관련 이벤트를 모두 담지
    못하는 쌍(진짜 분기 또는 애매한 후보)은 둘 다 세고 경고한다.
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
# 셸 파일 읽기: 조각 머리의 명령 (앞의 `$x = `·`(`·`&` 는 건너뛴다).
SHELL_READ_HEAD = re.compile(r'^\s*(?:\$[\w:]+\s*=\s*)?[(&]?\s*(cat|head|tail|sed|get-content|gc)(?=\s|$)(.*)$', re.I | re.S)
SHELL_TOKEN = re.compile(r'"([^"]*)"|\'([^\']*)\'|(\S+)')
REDIRECT = re.compile(r'^\d*(?:>>?|<<?-?|<<<|>&\d*)')
# 다음 토큰을 값으로 받는 옵션. Get-Content 는 아래 GC_FLAGS 밖의 옵션이 모두 값을 받는다.
VALUE_OPTS = {'head': {'-n', '-c', '--lines', '--bytes'}, 'tail': {'-n', '-c', '--lines', '--bytes'},
              'sed': {'-e', '-f', '--expression', '--file', '-l'}, 'cat': set()}
GC_FLAGS = {'-raw', '-wait', '-force', '-asbytestream'}
GC_PARTIAL = ('-tot', '-hea', '-tai', '-fir', '-las')
RULES_PREFIX = 'docs/RULES/'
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


def _looks_like_path(tok):
    if not tok or any(ch in tok for ch in '$*?`{}') or tok in ('-', '.', '..'):
        return False
    t = tok.replace('\\', '/')
    return '/' in t or '.' in t.rsplit('/', 1)[-1]


def _norm_shell_path(tok):
    """셸 인자를 Read 도구의 file_path 처럼 분류할 수 있게 한다: 역슬래시 → /, 앞 ./ 제거, 상대 경로는 / 를 붙인다."""
    p = tok.replace('\\', '/')
    while p.startswith('./'):
        p = p[2:]
    if not p.startswith('/') and not re.match(r'^[A-Za-z]:/', p) and not p.startswith('~'):
        p = '/' + p
    return p


def _segment_reads(text, tool, whole):
    """한 명령 조각(머리 명령 뒤 인자 문자열)에서 읽은 파일 경로를 뽑는다. sed -i 면 빈 목록."""
    seg = []
    script_given = False
    skip_next = False
    path_next = False
    for tm in SHELL_TOKEN.finditer(text):
        quoted = tm.group(3) is None
        tok = tm.group(1) if tm.group(1) is not None else (tm.group(2) if tm.group(2) is not None else tm.group(3))
        if skip_next:
            skip_next = False
            continue
        if not quoted and ')' in tok:
            tok = tok.split(')', 1)[0]  # `(Get-Content f).Count` 의 닫는 괄호 뒤는 경로가 아니다
        if path_next:
            path_next = False
            if _looks_like_path(tok):
                seg.append(_norm_shell_path(tok))
            continue
        if not quoted and REDIRECT.match(tok):
            if REDIRECT.fullmatch(tok):
                skip_next = True  # `> f`·`<< EOF` — 대상은 읽은 파일이 아니다
            continue
        if not quoted and tok.startswith('-') and tok != '-':
            low = tok.lower()
            if tool == 'get-content':
                opt, sep, _ = low.partition(':')  # `-Tail:2`·`-Path:f` — 값이 붙어 있으면 다음 토큰을 건너뛰지 않는다
                if opt in ('-path', '-literalpath', '-pa', '-lit'):
                    if sep:
                        val = _unquote(tok[len(opt) + 1:])  # `-Path:"f"` 의 따옴표를 뗀다
                        if _looks_like_path(val):
                            seg.append(_norm_shell_path(val))
                    else:
                        path_next = True
                elif opt not in GC_FLAGS:
                    if opt.startswith(GC_PARTIAL):
                        whole = False
                    if not sep:
                        skip_next = True
            else:
                if tool == 'sed' and (low.startswith('-i') or low.startswith('--in-place')):
                    return [], whole  # sed -i 는 고치기다 — 읽기로 세지 않는다
                if tool == 'sed' and (low in ('-e', '-f', '--expression', '--file') or low.startswith(('--expression=', '--file='))):
                    script_given = True
                if low in VALUE_OPTS[tool]:
                    skip_next = True
            continue
        if tool == 'sed' and not script_given:
            script_given = True  # 첫 위치 인자는 sed 스크립트다
            continue
        if _looks_like_path(tok):
            seg.append(_norm_shell_path(tok))
    return seg, whole


def _unquote(s):
    if len(s) >= 2 and s[0] == s[-1] and s[0] in ('"', "'"):
        return s[1:-1]
    return s


HEREDOC_AT = re.compile(r'<<-?[ \t]*([\'"]?)([A-Za-z_]\w*)\1')
HERESTRING_AT = re.compile(r'@([\'"])[ \t]*\r?\n')


def _split_commands(cmd, mode='auto'):
    """셸 명령을 따옴표·주석·heredoc·here-string 을 지키며 [(조각, 뒤 구분자)] 로 나눈다. 구분자는 && || ; | 줄바꿈, 마지막은 None.

    mode: 'bash'(역슬래시 이스케이프·heredoc), 'ps'(백틱 이스케이프·here-string, 역슬래시는 글자), 'auto'(둘 다 인식, 역슬래시는 글자).
    따옴표 상태는 줄을 넘어 이어진다. 구분자·# 주석·heredoc/here-string 시작은 따옴표 밖에서만 본다. 본문과 주석은 버린다.
    """
    bash_like = mode in ('bash', 'auto')
    ps_like = mode in ('ps', 'auto')
    segs, cur = [], []
    pending = []  # 다음 줄부터 건너뛸 heredoc 종료 표식
    quote = None
    i, n = 0, len(cmd)

    def flush(sep):
        segs.append((''.join(cur), sep))
        cur.clear()

    while i < n:
        ch = cmd[i]
        if quote:
            cur.append(ch)
            if ch == quote:
                quote = None
            elif quote == '"' and i + 1 < n and ((mode == 'bash' and ch == '\\') or (ps_like and ch == '`')):
                cur.append(cmd[i + 1])
                i += 1
            i += 1
            continue
        if ch == '\n':
            flush('\n')
            i += 1
            while pending and i < n:  # heredoc 본문 줄을 종료 표식까지 건너뛴다
                j = cmd.find('\n', i)
                line = cmd[i:j if j >= 0 else n]
                i = n if j < 0 else j + 1
                if line.strip() == pending[0]:
                    pending.pop(0)
            continue
        if ps_like and ch == '@':
            hs = HERESTRING_AT.match(cmd, i)
            if hs:
                end = re.compile(r'(?m)^' + hs.group(1) + '@').search(cmd, hs.end())
                i = end.end() if end else n  # here-string 본문은 버린다
                continue
        if ch in ('"', "'"):
            quote = ch
            cur.append(ch)
            i += 1
            continue
        if mode == 'bash' and ch == '\\' and i + 1 < n:
            cur.append(ch)
            cur.append(cmd[i + 1])
            i += 2
            continue
        if ps_like and ch == '`' and i + 1 < n:
            cur.append(' ' if cmd[i + 1] == '\n' else cmd[i:i + 2])  # 백틱 줄 잇기
            i += 2
            continue
        if ch == '#' and (i == 0 or cmd[i - 1] in ' \t\n;|&('):
            j = cmd.find('\n', i)
            i = n if j < 0 else j  # 주석은 줄 끝까지 버린다 (줄바꿈은 구분자로 남긴다)
            continue
        if bash_like and cmd.startswith('<<', i) and not cmd.startswith('<<<', i):
            hm = HEREDOC_AT.match(cmd, i)
            if hm:
                pending.append(hm.group(2))
                cur.append(hm.group(0))
                i = hm.end()
                continue
        two = cmd[i:i + 2]
        if two in ('&&', '||'):
            flush(two)
            i += 2
            continue
        if ch in (';', '|'):
            flush(ch)
            i += 1
            continue
        cur.append(ch)
        i += 1
    flush(None)
    # 빈 조각을 빼고, 뒤에 명령이 없는 구분자는 None 으로 본다.
    real = [(t, s) for t, s in segs if t.strip()]
    if real:
        real[-1] = (real[-1][0], None)
    return real


def shell_read_calls(cmd, mode='auto'):
    """셸 명령에서 파일 읽기를 뽑는다: [(분류용 경로, 통째로 읽었나, 결과 확인 가능)]. 문자열 근사다.

    파이프 뒤 조각(앞 명령 출력 거르기)은 읽기로 보지 않는다. 결과 확인 가능 = 그 읽기가 실패하면 호출 전체가 0 이 아닌 코드로
    끝나는 자리: 명령에 || 가 없고, 읽기 뒤 구분자가 모두 && (그 뒤 파이프 단계 포함)이며 읽기 바로 뒤가 파이프가 아니다.
    그 밖(`a; cat f; b`, `cat f | head`, `x || cat f`)은 호출이 성공해도 그 읽기가 실행·성공했는지 모른다.
    """
    segs = _split_commands(cmd or '', mode)
    has_or = any(s == '||' for _, s in segs)
    out = []
    for k, (text, sep) in enumerate(segs):
        if k > 0 and segs[k - 1][1] == '|':
            continue
        m = SHELL_READ_HEAD.match(text)
        if not m:
            continue
        tool = m.group(1).lower()
        if tool == 'gc':
            tool = 'get-content'
        paths, whole = _segment_reads(m.group(2), tool, tool in ('cat', 'get-content'))
        if not paths:
            continue
        rest = [s for _, s in segs[k + 1:]]
        confirmed = (not has_or and sep != '|' and sep in ('&&', None)
                     and all(s in ('&&', '|', None) for s in rest))
        out.extend((p, whole, confirmed) for p in paths)
    return out


def shell_reads(cmd, mode='auto'):
    """shell_read_calls 에서 결과 확인 가능 여부를 뺀 [(분류용 경로, 통째로 읽었나)]."""
    return [(p, w) for p, w, _ in shell_read_calls(cmd, mode)]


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
        self.shell_reads = 0                      # 성공한 셸 호출의 파일 읽기
        self.shell_dropped = collections.Counter()  # 세지 않은 셸 읽기: failed(오류·거절)·unconfirmed(결과 없음·id 없음)·compound·duplicate
        self.rules = collections.Counter()        # docs/RULES/<f> 별 읽기 횟수 (Read + 셸)
        self.rules_shell = collections.Counter()  # 그중 셸 읽기
        self.rules_whole = collections.Counter()  # 그중 통째 읽기
        self.rules_compound = collections.Counter()  # 성공한 복합 명령 안이라 읽었는지 판별 못 한 것 (위 횟수에 넣지 않음)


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


def session_record_signature(path):
    """복제 판정용 기록 지문 (assistant message.id 집합, 관련 이벤트 Counter).

    assistant_ids 는 후보 찾기에만 쓰고, 실제 제외는 관련 이벤트(대체 requestId 요청·토큰 유무·tool_use·
    tool_result 결과·permissionDecision·세션 경계 권고)까지 모두 남는 기록에 포함됨이 확인될 때만 한다.
    깨진 줄은 건너뛴다(scan 이 따로 센다).
    """
    assistant_ids = set()
    events = collections.Counter()
    with open(path, encoding='utf-8') as f:
        for line in f:
            try:
                d = json.loads(line)
            except json.JSONDecodeError:
                continue
            if not isinstance(d, dict):
                continue
            t = d.get('type')
            m = d.get('message')
            if not isinstance(m, dict):
                m = {}
            if t == 'assistant':
                is_syn = m.get('model') == '<synthetic>'
                raw_mid = m.get('id')
                raw_rid = d.get('requestId')
                mid = (raw_mid if isinstance(raw_mid, str) and raw_mid else None) or (
                    raw_rid if isinstance(raw_rid, str) and raw_rid else None
                )
                if not is_syn:
                    if isinstance(raw_mid, str) and raw_mid:
                        assistant_ids.add(raw_mid)
                    if mid:
                        events[('req', mid)] = 1
                        u = m.get('usage') if isinstance(m.get('usage'), dict) else {}
                        tok_sum = sum(
                            u.get(k) or 0
                            for k in ('input_tokens', 'cache_creation_input_tokens', 'cache_read_input_tokens', 'output_tokens')
                        )
                        if tok_sum > 0:
                            events[('req_usage', mid)] = 1
                content = m.get('content')
                for b in content if isinstance(content, list) else []:
                    if not isinstance(b, dict):
                        continue
                    bt = b.get('type')
                    if bt == 'text':
                        if not is_syn and mid:
                            txt = b.get('text')
                            if isinstance(txt, str) and BOUNDARY_LINE.search(txt):
                                events[('boundary', mid)] = 1
                    elif bt == 'tool_use':
                        name = b.get('name') or '?'
                        tid = b.get('id')
                        if isinstance(tid, str) and tid:
                            events[('tool_use', tid, name)] = 1
                        else:
                            inp = b.get('input') if isinstance(b.get('input'), dict) else {}
                            events[('tool_use_noid', name, json.dumps(inp, sort_keys=True, ensure_ascii=False))] += 1
            elif t == 'user':
                pdx = d.get('permissionDecision')
                if isinstance(pdx, dict):
                    events[('perm', pdx.get('decision'), pdx.get('source'))] += 1
                c = m.get('content')
                if isinstance(c, list):
                    for b in c:
                        if isinstance(b, dict) and b.get('type') == 'tool_result':
                            txt = text_of(b.get('content'))
                            tuid = b.get('tool_use_id')
                            if "doesn't want to proceed" in txt:
                                outcome = 'rejected'
                            elif b.get('is_error'):
                                outcome = 'error'
                            else:
                                outcome = 'ok'
                            if isinstance(tuid, str) and tuid:
                                events[('tool_result', tuid, outcome)] = 1
                            else:
                                events[('tool_result_noid', outcome)] += 1
    return assistant_ids, events


def session_message_ids(path):
    """기록의 (합성이 아닌) assistant message.id 집합. 깨진 줄은 건너뛴다(scan 이 따로 센다)."""
    return session_record_signature(path)[0]


def _events_contained(sub, sup):
    """sub 의 모든 관련 이벤트가 sup 에 같은 수 이상으로 들어 있으면 True."""
    return all(sup.get(k, 0) >= v for k, v in sub.items())


def _events_extra_count(a, b):
    """a 에만 더 있는 관련 이벤트 수."""
    return sum(max(0, v - b.get(k, 0)) for k, v in a.items())


def find_clone_records(records):
    """records: [(정렬 키, message.id 집합)] 또는 [(정렬 키, message.id 집합, 관련 이벤트 Counter)].

    복제 전신 기록과 남긴 겹침 쌍(진짜 분기·애매한 후보)을 찾는다.
    반환 (excluded, forks):
      excluded — {뺄 기록의 키: 남는 기록의 키}. 빈 message.id 집합은 비교하지 않는다.
                 message.id 와 관련 이벤트가 모두 같으면 키가 가장 앞선 하나만 남기고,
                 다른 기록이 message.id 와 관련 이벤트를 모두 담고 있으면 상위 기록 중 가장 큰 것
                 (같으면 키가 앞선 것)을 남는 기록으로 삼는다.
      forks    — [(키 a, 키 b, 공유 message.id 수, a 고유 message.id 수, b 고유 message.id 수)]:
                 남는 기록끼리 message.id 를 공유하지만 포함 관계가 확인되지 않아 둘 다 남긴 쌍.
    """
    normalized = []
    for rec in records:
        if len(rec) == 2:
            key, ids = rec
            fids = frozenset(ids)
            ev = collections.Counter({('req', mid): 1 for mid in fids})
        else:
            key, ids, raw_ev = rec
            fids = frozenset(ids)
            ev = raw_ev if isinstance(raw_ev, collections.Counter) else collections.Counter(raw_ev)
        normalized.append((key, fids, ev))

    groups = collections.OrderedDict()
    for key, fids, ev in sorted(normalized, key=lambda r: r[0]):
        if fids:
            sig_key = (fids, frozenset(ev.items()))
            groups.setdefault(sig_key, []).append((key, fids, ev))
    excluded = {}
    reps = []  # (대표 키, fids, ev)
    for items in groups.values():
        rep_key, rep_ids, rep_ev = items[0]
        reps.append((rep_key, rep_ids, rep_ev))
        for k, _, _ in items[1:]:
            excluded[k] = rep_key
    rep_keeper = {}
    for key, ids, ev in reps:
        sup = [
            (len(oids), sum(oev.values()), okey)
            for okey, oids, oev in reps
            if okey != key and ids <= oids and _events_contained(ev, oev)
        ]
        if sup:
            best = min(sup, key=lambda x: (-x[0], -x[1], x[2]))[2]
            rep_keeper[key] = best
            excluded[key] = best
    for k, v in list(excluded.items()):
        excluded[k] = rep_keeper.get(v, v)
    survivors = [(k, ids, ev) for k, ids, ev in reps if k not in rep_keeper]
    forks = []
    for i, (ka, a, _) in enumerate(survivors):
        for kb, b, _ in survivors[i + 1:]:
            shared = len(a & b)
            if shared:
                forks.append((ka, kb, shared, len(a - b), len(b - a)))
    return excluded, forks


def resolve_keeper_subagents(own_subs, inherited_subs):
    """keeper 자신의 서브에이전트 기록과 제외된 부모에게서 넘겨받은 후보를 함께 비교해 남길 목록을 고른다.

    확인된 사본은 더 완전한 쪽 하나만 남기고(동치면 keeper 것 우선), 갈라지거나 애매한 기록은 둘 다 남긴다.
    반환 (kept_paths, moved_count, sub_forks):
      kept_paths  — keeper 에 최종 배정할 서브에이전트 jsonl 경로 목록.
      moved_count — kept_paths 중 제외된 부모에게서 온(own_subs 밖의) 기록 수.
      sub_forks   — [(path_a, path_b, shared, only_a, only_b, ev_only_a, ev_only_b)].
    """
    if not inherited_subs:
        return list(own_subs), 0, []
    entries = []
    for idx, p in enumerate(own_subs):
        entries.append(((0, os.path.basename(p), idx), p, True))
    for idx, p in enumerate(inherited_subs):
        entries.append(((1, os.path.basename(p), idx), p, False))
    sigs = {}
    records = []
    key_to_entry = {}
    for key, p, is_own in entries:
        ids, ev = session_record_signature(p)
        sigs[key] = (ids, ev)
        records.append((key, ids, ev))
        key_to_entry[key] = (p, is_own)
    excluded, forks = find_clone_records(records)
    kept = [(p, is_own) for key, p, is_own in entries if key not in excluded]
    kept_paths = [p for p, _ in kept]
    moved_count = sum(1 for _, is_own in kept if not is_own)
    sub_forks = []
    for ka, kb, shared, only_a, only_b in forks:
        ev_a, ev_b = sigs[ka][1], sigs[kb][1]
        sub_forks.append((
            key_to_entry[ka][0],
            key_to_entry[kb][0],
            shared,
            only_a,
            only_b,
            _events_extra_count(ev_a, ev_b),
            _events_extra_count(ev_b, ev_a),
        ))
    return kept_paths, moved_count, sub_forks


def scan(path, st, seen, track_session=False, counted=None):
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
    ok_tids = set()       # 오류·거절 없이 tool_result 가 돌아온 tool_use id
    read_tids = set()     # 셸 읽기·docs/RULES 집계에서 이미 처리한 tool_use id (같은 기록의 재등장은 통째로 건너뛴다)
    pending = []          # (tid, 셸 읽기의 read_kind 또는 None(Read 도구), 묶은 이름, 통째) — 성공한 호출만 끝에서 센다
    rules_docs = set()    # 이 기록에서 (성공한 호출로) 읽은 docs/RULES 문서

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
                        if tid is None or tid not in read_tids:
                            if tid is not None:
                                read_tids.add(tid)
                            rk = early_read_key(inp.get('file_path'))
                            if rk.startswith(RULES_PREFIX):
                                pending.append((tid, None, rk, not inp.get('offset') and not inp.get('limit'), True))
                        if track_session and mid in mid_to_idx and mid_to_idx[mid] < 5:
                            if tid is None or tid not in seen_early_tids:
                                if tid is not None:
                                    seen_early_tids.add(tid)
                                whole = not inp.get('offset') and not inp.get('limit')
                                rk = early_read_key(inp.get('file_path'))
                                early_reads.append((mid_to_idx[mid], rk, whole, None))
                                turn_reads[mid_to_idx[mid]].append((tid, rk, whole))
                    elif name == 'Grep':
                        where = f"{inp.get('path', '')} {inp.get('glob', '')}"
                        st.lookup['index' if 'symbols.tsv' in where else 'code:Grep'] += 1
                    elif name in ('Bash', 'PowerShell'):
                        cmd = str(inp.get('command', ''))
                        if INDEX_SHELL.search(cmd): st.lookup['index'] += 1
                        elif file_searches(cmd): st.lookup['code:shell grep'] += 1  # 명령 단위 (Grep 도구 1회와 같은 단위)
                        if tid is not None and tid in read_tids:
                            continue  # 같은 tool_use 기록의 재등장 — 셸 읽기는 이미 처리했다
                        if tid is not None:
                            read_tids.add(tid)
                        early = (track_session and mid in mid_to_idx and mid_to_idx[mid] < 5
                                 and (tid is None or tid not in seen_early_tids))
                        if early and tid is not None:
                            seen_early_tids.add(tid)
                        mode = 'bash' if name == 'Bash' else 'ps'
                        for sp, whole, confirmed in shell_read_calls(cmd, mode):  # 파일 단위, 한 호출 안의 재읽기도 각각
                            rk = early_read_key(sp)
                            pending.append((tid, read_kind(sp), rk, whole, confirmed))
                            if early:
                                early_reads.append((mid_to_idx[mid], rk, whole,
                                                    (tid if tid is not None else object(), confirmed)))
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
                            else:
                                if tuid is not None:
                                    ok_tids.add(tuid)
                                if track_session and 0 < req_count <= 5 and tuid is not None:
                                    ok_tids_by_turn[req_count - 1].add(tuid)

    def succeeded(tid):
        return tid in ok_tids and tid not in failed_tids

    # 셸 읽기와 docs/RULES 집계는 성공했고 그 읽기의 결과를 확인할 수 있는 호출만 센다.
    # 실패·거절은 failed, 결과가 없거나 id 가 없으면 unconfirmed, 호출은 성공했지만 복합 명령이라 그 읽기를 판별 못 하면 compound,
    # 앞서 스캔한 다른 기록(복제된 세션 기록)에서 이미 센 tool_use id 면 duplicate.
    prior = set(counted) if counted is not None else set()
    counted_now = set()
    for tid, skind, key, whole, confirmed in pending:
        if not succeeded(tid):
            if skind is not None:
                st.shell_dropped['failed' if tid in failed_tids else 'unconfirmed'] += 1
            continue
        if not confirmed:
            if tid not in prior:
                st.shell_dropped['compound'] += 1
                if key.startswith(RULES_PREFIX):
                    st.rules_compound[key] += 1
            if counted is not None:
                counted_now.add(tid)
            continue
        if key.startswith(RULES_PREFIX):
            rules_docs.add(key)  # 세션별 "읽었나" 는 복제 기록이어도 그 세션의 사실이다
        if tid in prior:
            if skind is not None:
                st.shell_dropped['duplicate'] += 1
            continue
        if counted is not None:
            counted_now.add(tid)
        if skind is not None:
            st.reads[skind] += 1
            st.shell_reads += 1
        if key.startswith(RULES_PREFIX):
            st.rules[key] += 1
            if skind is not None:
                st.rules_shell[key] += 1
            if whole:
                st.rules_whole[key] += 1
    if counted is not None:
        counted |= counted_now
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
                    early_reads=[key for _, key, _, gate in early_reads
                                 if gate is None or (succeeded(gate[0]) and gate[1])],
                    read_deltas=read_deltas,
                    rules_docs=sorted(rules_docs))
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
    read_counted = set()  # 셸 읽기·docs/RULES 집계에서 이미 센 tool_use id — 복제된 세션 기록 사이에서 한 번만
    first_ctx, sub_first_ctx, per_session = [], [], []
    sub_kind = collections.Counter()
    skipped = 0
    eligible = []
    for rt, f in session_entries:
        start = first_timestamp(f)
        if start is None or (since and start < since):
            skipped += 1
            continue
        eligible.append((rt, f, start))
    # 복제 전신 기록 제외 (머리 독스트링 "복제 세션 기록 제외"). 키 = (세션 ID, 루트 키) — 동치면 이 순서로 앞선 것이 남는다.
    rec_key = {f: (os.path.basename(f)[:-6], rt['key']) for rt, f, _ in eligible}
    key_rec = {rec_key[f]: (rt, f) for rt, f, _ in eligible}
    rec_sigs = {rec_key[f]: session_record_signature(f) for _, f, _ in eligible}
    clone_of, forks = find_clone_records([(k, ids, ev) for k, (ids, ev) in rec_sigs.items()])

    def rec_label(k):
        return f'{key_rec[k][0]["label"]}/{k[0][:8]}'

    inherited_subs_by_keeper = collections.defaultdict(list)  # 남는 기록 경로 → 뺀 기록들의 서브에이전트 후보
    for ck, kk in sorted(clone_of.items()):
        crt, _ = key_rec[ck]
        _, kf = key_rec[kk]
        for sf in sorted(glob.glob(os.path.join(crt['path'], ck[0], 'subagents', '*.jsonl'))):
            inherited_subs_by_keeper[kf].append(sf)
    moved_subs = 0
    sub_fork_warnings = []
    for rt, f, start in eligible:
        if rec_key[f] in clone_of:
            continue
        rdir = rt['path']
        sid = os.path.basename(f)[:-6]
        n0 = len(main_st.ctx)
        sinfo = scan(f, main_st, set(), track_session=True, counted=read_counted)
        sess_ctx = main_st.ctx[n0:]
        if sinfo['first_ctx']:
            first_ctx.append(sinfo['first_ctx'])
        own_subs = sorted(glob.glob(os.path.join(rdir, sid, 'subagents', '*.jsonl')))
        subs, moved_here, sub_forks_here = resolve_keeper_subagents(own_subs, inherited_subs_by_keeper.get(f, []))
        moved_subs += moved_here
        for sf_item in sub_forks_here:
            sub_fork_warnings.append((rec_key[f], sf_item))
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
            scan(sf, sub_st, set(), counted=read_counted)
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
            rules_docs=sinfo['rules_docs'],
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
    print(f'복제 기록 제외 {len(clone_of)}개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 {moved_subs}개)'
          + ''.join(f'\n  {rec_label(ck)} ⊆ {rec_label(kk)}' for ck, kk in sorted(clone_of.items())))
    for ka, kb, shared, only_a, only_b in forks:
        if only_a > 0 and only_b > 0:
            print(f'경고: 진짜 분기로 보고 둘 다 셈 — {rec_label(ka)} ↔ {rec_label(kb)}'
                  f' (공유 message.id {shared}, 고유 {only_a}/{only_b})')
        else:
            ev_only_a = _events_extra_count(rec_sigs[ka][1], rec_sigs[kb][1])
            ev_only_b = _events_extra_count(rec_sigs[kb][1], rec_sigs[ka][1])
            print(f'경고: 애매한 복제 후보로 보고 둘 다 셈 — {rec_label(ka)} ↔ {rec_label(kb)}'
                  f' (공유 message.id {shared}, 고유 message.id {only_a}/{only_b}, 고유 이벤트 {ev_only_a}/{ev_only_b})')
    for kk, (pa, pb, shared, only_a, only_b, ev_only_a, ev_only_b) in sub_fork_warnings:
        print(f'경고: 서브에이전트 기록이 겹치지만 둘 다 셈 — {rec_label(kk)}:'
              f' {os.path.basename(pa)} ↔ {os.path.basename(pb)}'
              f' (공유 message.id {shared}, 고유 message.id {only_a}/{only_b}, 고유 이벤트 {ev_only_a}/{ev_only_b})')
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
    dropped = main_st.shell_dropped + sub_st.shell_dropped
    print(f'  읽기 분류 (Read + 셸 읽기 {main_st.shell_reads + sub_st.shell_reads}) {dict(rd.most_common())}')
    print(f'  세지 않은 셸 읽기: 실패·거절 {dropped["failed"]}  결과 없음 {dropped["unconfirmed"]}'
          f'  복합 명령(판별 불가) {dropped["compound"]}  복제 기록 {dropped["duplicate"]}')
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

    print('\n[세션 초반 문서 읽기 — 대화형, 처음 5요청, Read + 셸]')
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

    print('\n[docs/RULES 문서별 읽기 — 메인 + 서브, 전체 요청]')
    rules = main_st.rules + sub_st.rules
    rules_shell = main_st.rules_shell + sub_st.rules_shell
    rules_whole = main_st.rules_whole + sub_st.rules_whole
    rules_compound = main_st.rules_compound + sub_st.rules_compound
    rules_sess = collections.Counter(k for s in active for k in s['rules_docs'])
    rules_dir = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'docs', 'RULES')
    names = set(rules) | set(rules_compound)
    try:
        names |= {RULES_PREFIX + n for n in os.listdir(rules_dir) if n.lower().endswith('.md')}
    except OSError as exc:
        print(f'harness-cost: docs/RULES 목록을 읽지 못했다({exc}): {rules_dir} — 크기 없이 읽은 문서만 보인다', file=sys.stderr)
    if names:
        for k in sorted(names, key=lambda x: (-rules[x], x)):
            fp = os.path.join(rules_dir, k[len(RULES_PREFIX):])
            try:
                with open(fp, encoding='utf-8') as rf:
                    size = f'{len(rf.read()):,}자'
            except FileNotFoundError:
                size = '지금 리포에 없음'
            except (OSError, UnicodeDecodeError) as exc:
                print(f'harness-cost: docs/RULES 문서 크기를 재지 못했다({exc}): {fp}', file=sys.stderr)
                size = '측정 불가'
            print(f'  {k:32} {rules[k]:4}회 (Read {rules[k] - rules_shell[k]}, 셸 {rules_shell[k]}, 통째 {rules_whole[k]})'
                  f'  복합 명령 판별 불가 {rules_compound[k]}'
                  f'  읽은 세션 {rules_sess[k]}/{len(active)}  크기 {size}')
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
