"""tools/harness-cost.py 회귀 테스트 (표준 라이브러리 unittest, 외부 의존 없음).

실행:
    python -I tools/test_harness_cost.py
"""
import contextlib
import importlib.util
import io
import json
import os
import re
import sys
import tempfile
import unittest
from unittest import mock


def _load_module():
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'harness-cost.py')
    spec = importlib.util.spec_from_file_location('harness_cost', path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


hc = _load_module()


def _write_jsonl(path, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w', encoding='utf-8') as f:
        for row in rows:
            f.write(row if isinstance(row, str) else json.dumps(row, ensure_ascii=False))
            f.write('\n')


def _assistant(mid, ctx, content=None, ts='2026-11-30T00:00:00Z', entrypoint='cli', branch='feature/x', req_ref=None):
    row = {
        'type': 'assistant',
        'timestamp': ts,
        'entrypoint': entrypoint,
        'gitBranch': branch,
        'message': {
            'id': mid,
            'model': 'claude-opus',
            'usage': {'input_tokens': ctx, 'output_tokens': 10},
            'content': content if content is not None else [],
        },
    }
    if req_ref is not None:
        row['requestRef'] = req_ref
    return row


def _read_use(tid, file_path, offset=None, limit=None):
    inp = {'file_path': file_path}
    if offset is not None:
        inp['offset'] = offset
    if limit is not None:
        inp['limit'] = limit
    return {'type': 'tool_use', 'id': tid, 'name': 'Read', 'input': inp}


def _tool_result(tuid, text='ok', is_error=False):
    return {
        'type': 'user',
        'timestamp': '2026-11-30T00:00:01Z',
        'message': {
            'content': [{'type': 'tool_result', 'tool_use_id': tuid, 'content': text, 'is_error': is_error}],
        },
    }


def _run_cli(argv):
    stdout, stderr = io.StringIO(), io.StringIO()
    with mock.patch.object(sys, 'argv', ['harness-cost.py'] + argv):
        with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            try:
                hc.main()
                code = 0
            except SystemExit as exc:
                code = exc.code if isinstance(exc.code, int) else 1
                if isinstance(exc.code, str):
                    stderr.write(exc.code)
    return code, stdout.getvalue(), stderr.getvalue()


class MilestoneTests(unittest.TestCase):
    def test_short_sessions_do_not_borrow_earlier_requests(self):
        with tempfile.TemporaryDirectory() as td:
            cases = [
                ([10], 10, 0, 0),
                ([10, 20], 10, 0, 0),
                ([10, 20, 30], 10, 30, 0),
                ([10, 20, 30, 40], 10, 30, 0),
                ([10, 20, 30, 40, 50], 10, 30, 50),
                ([0, 20, 30, 40, 50], 0, 30, 50),
                ([10, 20, 0, 40, 50], 10, 0, 50),
                ([10, 20, 30, 40, 0], 10, 30, 0),
                ([10, 0, 30, 40], 10, 30, 0),
            ]
            for i, (ctxs, exp1, exp3, exp5) in enumerate(cases):
                p = os.path.join(td, f's{i}.jsonl')
                rows = [_assistant(f'm{j}', c) for j, c in enumerate(ctxs)]
                _write_jsonl(p, rows)
                st = hc.Stats()
                info = hc.scan(p, st, set(), track_session=True)
                self.assertEqual((info['first_ctx'], info['ctx_at_3'], info['ctx_at_5']), (exp1, exp3, exp5), f'case {i}: {ctxs}')

    def test_cli_computes_each_milestone_median_independently(self):
        with tempfile.TemporaryDirectory() as td:
            _write_jsonl(os.path.join(td, 'a.jsonl'), [_assistant('a1', 100)])
            _write_jsonl(os.path.join(td, 'b.jsonl'), [_assistant('b1', 200), _assistant('b2', 250), _assistant('b3', 300)])
            _write_jsonl(os.path.join(td, 'c.jsonl'), [
                _assistant('c1', 0), _assistant('c2', 400), _assistant('c3', 500),
                _assistant('c4', 600), _assistant('c5', 700),
            ])
            code, out, err = _run_cli(['--root', td])
            self.assertEqual(code, 0, err)
            # first_ctx median([100, 200]) = 150; ctx_at_3 median([300, 500]) = 400; ctx_at_5 median([700]) = 700
            self.assertIn('첫 요청 중앙값 150  3번째 400  5번째 700', out)


class ReadAttributionTests(unittest.TestCase):
    def test_parallel_and_replayed_and_failed_and_partial_reads(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            rows = [
                # Turn 0: parallel Reads A + B -> no delta
                _assistant('m0', 1000, [_read_use('t1', '/repo/docs/A.md'), _read_use('t2', '/repo/docs/B.md')]),
                # Replay of same message id with same tool id t1 should not double-count
                _assistant('m0', 1000, [_read_use('t1', '/repo/docs/A.md')]),
                _tool_result('t1'),
                _tool_result('t2'),
                # Turn 1: single whole Read but failed -> no delta
                _assistant('m1', 2000, [_read_use('t3', '/repo/docs/FAIL.md')]),
                _tool_result('t3', 'boom', is_error=True),
                # Turn 2: single partial Read -> no delta
                _assistant('m2', 2500, [_read_use('t4', '/repo/docs/PART.md', offset=1, limit=20)]),
                _tool_result('t4'),
                # Turn 3: single whole Read with intervening user text -> no delta
                _assistant('m3', 3000, [_read_use('t5', '/repo/docs/TEXT.md')]),
                {'type': 'user', 'timestamp': '2026-11-30T00:00:02Z', 'message': {'content': 'extra user prompt'}},
                _tool_result('t5'),
                # Turn 4: isolated successful whole Read -> delta = 4500 - 4000 = +500
                _assistant('m4', 4000, [_read_use('t6', '/repo/docs/HANDOFF.md')]),
                _tool_result('t6'),
                _assistant('m5', 4500),
            ]
            _write_jsonl(p, rows)
            info = hc.scan(p, hc.Stats(), set(), track_session=True)
            self.assertEqual(info['early_reads'], ['docs/A.md', 'docs/B.md', 'docs/FAIL.md', 'docs/PART.md', 'docs/TEXT.md', 'docs/HANDOFF.md'])
            self.assertEqual(info['read_deltas'], [('docs/HANDOFF.md', 500)])

    def test_signed_deltas_and_zero_endpoint_guard(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            rows = [
                # Turn 0: zero delta (1000 -> 1000) retained
                _assistant('m0', 1000, [_read_use('t0', '/repo/docs/ZERO.md')]),
                _tool_result('t0'),
                # Turn 1: negative delta (1000 -> 800) retained
                _assistant('m1', 1000, [_read_use('t1', '/repo/docs/NEG.md')]),
                _tool_result('t1'),
                # Turn 2: next request has 0 ctx -> skipped
                _assistant('m2', 800, [_read_use('t2', '/repo/docs/SKIP.md')]),
                _tool_result('t2'),
                _assistant('m3', 0),
                # Turn 3: unconfirmed Read (no tool_result before next request) -> skipped
                _assistant('m4', 900, [_read_use('t4', '/repo/docs/UNCONFIRMED.md')]),
                _assistant('m5', 1000),
            ]
            _write_jsonl(p, rows)
            info = hc.scan(p, hc.Stats(), set(), track_session=True)
            self.assertEqual(info['read_deltas'], [('docs/ZERO.md', 0), ('docs/NEG.md', -200)])


def _shell_use(tid, cmd, name='Bash'):
    return {'type': 'tool_use', 'id': tid, 'name': name, 'input': {'command': cmd}}


class ShellReadTests(unittest.TestCase):
    def test_shell_read_parsing(self):
        cases = [
            ('cat docs/RULES/WRAPPERS.md', [('/docs/RULES/WRAPPERS.md', True)]),
            ('head -n 40 docs/A.md', [('/docs/A.md', False)]),
            ('tail -20 ./docs/B.md', [('/docs/B.md', False)]),
            ("sed -n '1,20p' docs/RULES/X.md", [('/docs/RULES/X.md', False)]),
            ("sed -e 's/a/b/' docs/C.md", [('/docs/C.md', False)]),
            ("sed -i 's/a/b/' docs/C.md", []),  # 고치기
            ('Get-Content docs\\RULES\\Y.md -Encoding utf8', [('/docs/RULES/Y.md', True)]),
            ('gc -TotalCount 10 docs/D.md', [('/docs/D.md', False)]),
            ('Get-Content -LiteralPath "C:\\r\\docs\\E.md"', [('C:/r/docs/E.md', True)]),
            ('$l = Get-Content docs/F.md -Encoding utf8; $l.Count', [('/docs/F.md', True)]),
            ('cat a.md b.md', [('/a.md', True), ('/b.md', True)]),
            ('git log | head -5', []),                       # 파이프 뒤는 출력 거르기
            ('cat docs/G.md | head -3', [('/docs/G.md', True)]),
            ("cat > out.md <<'EOF'\ncat docs/BODY.md\nEOF", []),  # 리다이렉트 대상·heredoc 본문
            ("git commit -F - <<'EOF'\nhead x.md\nEOF\ncat docs/H.md", [('/docs/H.md', True)]),
            ("$m = @'\ncat docs/IN.md\n'@\ngc docs/I.md", [('/docs/I.md', True)]),
            ('cat $f docs/*.md', []),                        # 변수·와일드카드
            ('category docs/J.md', []),
            ('cd tools && cat ../docs/K.md', [('/../docs/K.md', True)]),
            ('(Get-Content docs/RULES/L.md).Count', [('/docs/RULES/L.md', True)]),
            # Codex 2026-12-06 지적: 따옴표 속 heredoc 표식, 주석, 붙은 옵션 값
            ("printf '%s\\n' '<<EOF'\ncat docs/RULES/BRANCHING.md", [('/docs/RULES/BRANCHING.md', True)]),
            ('ls  # cat docs/RULES/COMMENT.md', []),
            ('# cat docs/RULES/COMMENT.md\ncat docs/M.md', [('/docs/M.md', True)]),
            ('Get-Content -Tail:2 docs/RULES/WORKTREE.md', [('/docs/RULES/WORKTREE.md', False)]),
            ('Get-Content -Path:docs/N.md', [('/docs/N.md', True)]),
            ("sed -n 's/#x/y/p' docs/O.md", [('/docs/O.md', False)]),
            ('head -n 10 docs/RULES/WORKTREE.md; cat docs/RULES/WORKTREE.md',
             [('/docs/RULES/WORKTREE.md', False), ('/docs/RULES/WORKTREE.md', True)]),
        ]
        for cmd, exp in cases:
            self.assertEqual(hc.shell_reads(cmd), exp, cmd)

    def test_scan_counts_shell_reads_as_file_reads_and_rules(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            rows = [
                _assistant('m0', 1000, [_shell_use('t1', 'cat docs/RULES/WRAPPERS.md docs/HANDOFF.md'),
                                        _read_use('t2', '/repo/docs/RULES/WRAPPERS.md', offset=10, limit=5)]),
                # 같은 tool_use id 재기록은 docs/RULES 집계에서 한 번만
                _assistant('m0', 1000, [_shell_use('t1', 'cat docs/RULES/WRAPPERS.md docs/HANDOFF.md')]),
                _tool_result('t1'),
                _tool_result('t2'),
                _assistant('m1', 2000, [_shell_use('t3', 'Get-Content docs/RULES/VERIFICATION.md -TotalCount 5', 'PowerShell')]),
                _tool_result('t3'),
                # 셸 읽기만 있는 턴은 증가(read_deltas)에 넣지 않는다
                _assistant('m2', 3000, [_shell_use('t4', 'cat docs/RULES/BRANCHING.md')]),
                _tool_result('t4'),
                # 한 호출 안에서 부분 읽기 뒤 통째 읽기 — 둘 다 센다. 이 기록이 다시 나와도 한 번만.
                _assistant('m3', 3500, [_shell_use('t5', 'head -n 10 docs/RULES/WORKTREE.md && cat docs/RULES/WORKTREE.md')]),
                _assistant('m3', 3500, [_shell_use('t5', 'head -n 10 docs/RULES/WORKTREE.md && cat docs/RULES/WORKTREE.md')]),
                _tool_result('t5'),
                # 실패·거절·결과 없음은 셸 읽기·RULES 집계에서 뺀다
                _assistant('m4', 4000, [_shell_use('t6', 'cat docs/RULES/FAILED.md'),
                                        _shell_use('t7', 'cat docs/RULES/REJECTED.md'),
                                        _read_use('t8', '/repo/docs/RULES/READFAIL.md'),
                                        _shell_use('t9', 'cat docs/RULES/NORESULT.md')]),
                _tool_result('t6', 'boom', is_error=True),
                _tool_result('t7', "The user doesn't want to proceed with this tool use."),
                _tool_result('t8', 'denied', is_error=True),
                _assistant('m5', 4500),
            ]
            _write_jsonl(p, rows)
            st = hc.Stats()
            info = hc.scan(p, st, set(), track_session=True)
            self.assertEqual(info['early_reads'], ['docs/RULES/WRAPPERS.md', 'docs/HANDOFF.md', 'docs/RULES/WRAPPERS.md',
                                                   'docs/RULES/VERIFICATION.md', 'docs/RULES/BRANCHING.md',
                                                   'docs/RULES/WORKTREE.md', 'docs/RULES/WORKTREE.md',
                                                   'docs/RULES/READFAIL.md'])  # Read 도구는 예전처럼 실패도 센다
            self.assertEqual(info['read_deltas'], [])
            self.assertEqual(info['rules_docs'], ['docs/RULES/BRANCHING.md', 'docs/RULES/VERIFICATION.md',
                                                  'docs/RULES/WORKTREE.md', 'docs/RULES/WRAPPERS.md'])
            self.assertEqual(st.rules['docs/RULES/WRAPPERS.md'], 2)       # 셸 1 + Read 1 (재기록 제외)
            self.assertEqual(st.rules_shell['docs/RULES/WRAPPERS.md'], 1)
            self.assertEqual(st.rules_whole['docs/RULES/WRAPPERS.md'], 1)  # Read 는 부분
            self.assertEqual(st.rules_whole['docs/RULES/VERIFICATION.md'], 0)
            self.assertEqual((st.rules['docs/RULES/WORKTREE.md'], st.rules_whole['docs/RULES/WORKTREE.md']), (2, 1))
            for k in ('FAILED', 'REJECTED', 'READFAIL', 'NORESULT'):
                self.assertEqual(st.rules[f'docs/RULES/{k}.md'], 0, k)
            self.assertEqual(st.shell_reads, 6)  # t1 2 + t3 1 + t4 1 + t5 2 (재등장 제외)
            self.assertEqual(dict(st.shell_dropped), {'failed': 2, 'unconfirmed': 1})

    def test_confirmed_flag_and_quote_aware_splitting(self):
        cases = [
            # (명령, mode, 기대 [(경로, 통째, 결과 확인 가능)])
            ('true || cat docs/RULES/WORKTREE.md', 'bash', [('/docs/RULES/WORKTREE.md', True, False)]),
            ('cat missing.md; cat docs/RULES/WORKTREE.md', 'bash',
             [('/missing.md', True, False), ('/docs/RULES/WORKTREE.md', True, True)]),
            ('cd tools && cat ../docs/K.md', 'bash', [('/../docs/K.md', True, True)]),
            ('cat docs/A.md && echo ok | grep ok', 'bash', [('/docs/A.md', True, True)]),
            ('Get-Content docs/A.md | Select-Object -First 5', 'ps', [('/docs/A.md', True, False)]),
            # Codex 2026-12-06 2차 재현 입력
            ("Write-Output 'x; cat docs/RULES/WORKTREE.md; y'", 'ps', []),
            ('Get-Content -Path:"docs/RULES/WORKTREE.md" -Tail:2', 'ps', [('/docs/RULES/WORKTREE.md', False, True)]),
            ('echo "a\n<<EOF b"\ncat docs/P.md', 'bash', [('/docs/P.md', True, True)]),
            ("# @'\ncat docs/Q.md", 'ps', [('/docs/Q.md', True, True)]),
            ("$s = 'it''s'\n# cat docs/NO.md\ngc docs/R.md", 'ps', [('/docs/R.md', True, True)]),
        ]
        for cmd, mode, exp in cases:
            self.assertEqual(hc.shell_read_calls(cmd, mode), exp, cmd)

    def test_duplicated_session_logs_count_once(self):
        with tempfile.TemporaryDirectory() as td:
            rows = [
                _assistant('m0', 1000, [_shell_use('t1', 'cat docs/RULES/BRANCHING.md')]),
                _tool_result('t1'),
                _assistant('m1', 2000),
            ]
            pa, pb = os.path.join(td, 'a.jsonl'), os.path.join(td, 'b.jsonl')
            _write_jsonl(pa, rows)
            _write_jsonl(pb, rows)
            st, counted = hc.Stats(), set()
            ia = hc.scan(pa, st, set(), track_session=True, counted=counted)
            ib = hc.scan(pb, st, set(), track_session=True, counted=counted)
            self.assertEqual(st.rules['docs/RULES/BRANCHING.md'], 1)
            self.assertEqual(st.shell_reads, 1)
            self.assertEqual(st.shell_dropped['duplicate'], 1)
            self.assertEqual((ia['rules_docs'], ib['rules_docs']), (['docs/RULES/BRANCHING.md'], ['docs/RULES/BRANCHING.md']))
            # CLI 경로는 message.id 집합이 같은 두 기록 중 하나(b)를 복제 전신으로 빼고 한 세션으로 센다
            # (2026-12-07 S3=(b) 로 바뀐 기대값 — 전에는 "읽은 세션 2/2"·"복제 기록 1").
            # 기록 사이 tool_use id 중복 제거의 CLI 경로는 CloneRecordTests 의 진짜 분기 쌍이 본다.
            code, out, err = _run_cli(['--root', td])
            self.assertEqual(code, 0, err)
            self.assertRegex(out, r'docs/RULES/BRANCHING\.md\s+1회 \(Read 0, 셸 1, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/1')
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 0)', out)
            self.assertRegex(out, r'복제 기록 제외 1개 \(message\.id 부분집합, 넘겨받은 서브에이전트 기록 0개\)\n  \S+/b ⊆ \S+/a\n')
            self.assertIn('복제 기록 0', out)

    def test_compound_reads_are_not_counted(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            _write_jsonl(p, [
                _assistant('m0', 1000, [_shell_use('t1', 'true || cat docs/RULES/WORKTREE.md'),
                                        _shell_use('t2', 'cat missing.md; cat docs/RULES/BRANCHING.md')]),
                _tool_result('t1'),
                _tool_result('t2'),
                _assistant('m1', 2000),
            ])
            st = hc.Stats()
            info = hc.scan(p, st, set(), track_session=True)
            self.assertEqual(st.rules['docs/RULES/WORKTREE.md'], 0)
            self.assertEqual(st.rules['docs/RULES/BRANCHING.md'], 1)
            self.assertEqual(st.shell_dropped['compound'], 2)
            self.assertEqual(st.rules_compound['docs/RULES/WORKTREE.md'], 1)
            self.assertEqual(st.rules_compound['docs/RULES/BRANCHING.md'], 0)
            self.assertEqual(info['early_reads'], ['docs/RULES/BRANCHING.md'])

    def test_rules_size_read_error_is_loud(self):
        with tempfile.TemporaryDirectory() as td:
            _write_jsonl(os.path.join(td, 'a.jsonl'), [
                _assistant('a1', 100, [_shell_use('t1', 'cat docs/RULES/WRAPPERS.md')]),
                _tool_result('t1'),
            ])
            real_open = open

            def fake_open(path, *args, **kwargs):
                if str(path).replace('\\', '/').endswith('docs/RULES/WRAPPERS.md'):
                    raise PermissionError(13, 'denied')
                return real_open(path, *args, **kwargs)

            with mock.patch('builtins.open', fake_open):
                code, out, err = _run_cli(['--root', td])
            self.assertEqual(code, 0, err)
            self.assertRegex(out, r'docs/RULES/WRAPPERS\.md\s+1회 .* 크기 측정 불가')
            self.assertIn('docs/RULES 문서 크기를 재지 못했다', err)

    def test_cli_prints_rules_section(self):
        with tempfile.TemporaryDirectory() as td:
            _write_jsonl(os.path.join(td, 'a.jsonl'), [
                _assistant('a1', 100, [_shell_use('t1', 'cat docs/RULES/WRAPPERS.md')]),
                _tool_result('t1'),
                _assistant('a2', 200),
            ])
            code, out, err = _run_cli(['--root', td])
            self.assertEqual(code, 0, err)
            self.assertIn('[docs/RULES 문서별 읽기', out)
            self.assertRegex(out, r'docs/RULES/WRAPPERS\.md\s+1회 \(Read 0, 셸 1, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/1  크기 [\d,]+자')
            self.assertIn('읽기 분류 (Read + 셸 읽기 1)', out)


class CloneRecordTests(unittest.TestCase):
    """복제 세션 기록 제외 (2026-12-07 S3=(b)): message.id 부분집합 기록은 빼고, 진짜 분기는 둘 다 두고 경고한다."""

    def test_find_clone_records_subset_equal_fork_and_empty(self):
        k = lambda s: (s, 'r')
        # 진부분집합은 빠지고, 사슬이면 가장 큰 상위 집합으로 간다
        ex, forks = hc.find_clone_records([(k('s1'), {'m1'}), (k('s2'), {'m1', 'm2'}), (k('s3'), {'m1', 'm2', 'm3'})])
        self.assertEqual(ex, {k('s1'): k('s3'), k('s2'): k('s3')})
        self.assertEqual(forks, [])
        # 같은 집합이면 키가 앞선 하나만 남는다(입력 순서와 무관)
        ex, forks = hc.find_clone_records([(k('b'), {'m1', 'm2'}), (k('a'), {'m2', 'm1'})])
        self.assertEqual(ex, {k('b'): k('a')})
        self.assertEqual(forks, [])
        # 같은 집합 둘이 더 큰 집합의 부분집합이면 둘 다 큰 집합으로 간다
        ex, _ = hc.find_clone_records([(k('a'), {'m1'}), (k('c'), {'m1'}), (k('b'), {'m1', 'm2'})])
        self.assertEqual(ex, {k('a'): k('b'), k('c'): k('b')})
        # 진짜 분기(양쪽에 고유 id)는 둘 다 남고 경고 목록에만 오른다. 상위 집합이 둘이면 큰 것으로 간다
        ex, forks = hc.find_clone_records([(k('f1'), {'m0', 'm1'}), (k('f2'), {'m0', 'm2', 'm3'}), (k('x'), {'m0'})])
        self.assertEqual(ex, {k('x'): k('f2')})
        self.assertEqual(forks, [(k('f1'), k('f2'), 1, 1, 2)])
        # message.id 가 없는 기록은 비교하지 않는다(다른 빈 기록과도 같은 집합으로 묶지 않는다)
        ex, forks = hc.find_clone_records([(k('e1'), set()), (k('e2'), set()), (k('s'), {'m1'})])
        self.assertEqual((ex, forks), ({}, []))

    def test_session_message_ids_skips_synthetic_missing_and_broken(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            syn = _assistant('syn1', 0)
            syn['message']['model'] = '<synthetic>'
            noid = _assistant(None, 50)
            noid['requestId'] = 'req1'
            _write_jsonl(p, [_assistant('m1', 10), _assistant('m1', 10), syn, noid, '{broken', _tool_result('t1')])
            self.assertEqual(hc.session_message_ids(p), {'m1'})

    def test_cli_excludes_clone_keeps_fork_and_idless_and_moves_subagents(self):
        with tempfile.TemporaryDirectory() as td:
            root = os.path.join(td, 'proj')
            read_rows = [_assistant('m0', 1000, [_shell_use('t1', 'cat docs/RULES/BRANCHING.md')]), _tool_result('t1')]
            # orig 은 clone 의 상위 집합. 서브에이전트 기록은 clone 쪽에만 있거나(only) 둘 다에 있다(same)
            _write_jsonl(os.path.join(root, 'orig.jsonl'), read_rows + [_assistant('m1', 2000), _assistant('m2', 3000)])
            _write_jsonl(os.path.join(root, 'clone.jsonl'), read_rows + [_assistant('m1', 2000)])
            _write_jsonl(os.path.join(root, 'orig', 'subagents', 'agent-same.jsonl'), [_assistant('sa1', 10)])
            _write_jsonl(os.path.join(root, 'clone', 'subagents', 'agent-same.jsonl'), [_assistant('sa1', 10)])
            _write_jsonl(os.path.join(root, 'clone', 'subagents', 'agent-only.jsonl'), [_assistant('so1', 20)])
            # 진짜 분기: 같은 도구 호출 t9 를 공유하고 각자 고유 응답이 있다
            fork_head = [_assistant('f0', 500, [_shell_use('t9', 'cat docs/RULES/LOOKUP.md')]), _tool_result('t9')]
            _write_jsonl(os.path.join(root, 'fork1.jsonl'), fork_head + [_assistant('f1', 600)])
            _write_jsonl(os.path.join(root, 'fork2.jsonl'), fork_head + [_assistant('f2', 700)])
            # message.id 가 없는 기록(requestId 만) — 비교하지 않고 그대로 센다
            noid = _assistant(None, 800)
            noid['requestId'] = 'req-x'
            _write_jsonl(os.path.join(root, 'noid.jsonl'), [noid])
            out_json = os.path.join(td, 'out.json')
            code, out, err = _run_cli(['--root', root, '--json', out_json])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 4개 (요청 있는 것 4, 건너뜀 0), 서브에이전트 기록 2개', out)
            self.assertIn('복제 기록 제외 1개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 1개)\n  proj/clone ⊆ proj/orig\n', out)
            self.assertIn('경고: 진짜 분기로 보고 둘 다 셈 — proj/fork1 ↔ proj/fork2 (공유 message.id 1, 고유 1/1)', out)
            self.assertNotIn('noid ⊆', out)
            # clone 의 m0·m1 은 다시 세지 않는다: orig 3 + fork1 2 + fork2 2 + noid 1
            self.assertIn('메인 요청 8  입력 9,100', out)
            # 진짜 분기 쌍이 공유한 t9 는 한 번만 세고, 두 세션 모두 읽은 세션으로 남는다
            self.assertRegex(out, r'docs/RULES/LOOKUP\.md\s+1회 \(Read 0, 셸 1, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 2/4')
            self.assertIn('복제 기록 1', out)
            self.assertRegex(out, r'docs/RULES/BRANCHING\.md\s+1회 \(Read 0, 셸 1, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/4')
            with open(out_json, encoding='utf-8') as f:
                rows = {r['session']: r for r in json.load(f)}
            self.assertEqual(sorted(rows), ['fork1', 'fork2', 'noid', 'orig'])
            self.assertEqual(rows['orig']['subagents'], 2)
            self.assertEqual(rows['orig']['subagent_input'], 30)
            self.assertEqual(rows['noid']['requests'], 1)

    def test_mixed_request_id_and_unique_tool_result_not_excluded(self):
        # Codex 지적 1 재현: 공유 assistant id + 고유 requestId(1,234 토큰) + 유일한 성공 RULES 읽기가 있는 기록은
        # 복제로 제외하지 않고 둘 다 세며 경고한다.
        with tempfile.TemporaryDirectory() as td:
            root = os.path.join(td, 'proj')
            shared_call = _assistant('m0', 1000, [_shell_use('t1', 'cat docs/RULES/WORKTREE.md')])
            req_only = _assistant(None, 1234)
            req_only['requestId'] = 'req-unique-1'
            _write_jsonl(os.path.join(root, 'keeper.jsonl'), [shared_call, _assistant('m1', 2000)])
            _write_jsonl(os.path.join(root, 'cand.jsonl'), [shared_call, _tool_result('t1'), req_only])
            code, out, err = _run_cli(['--root', root])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 2개 (요청 있는 것 2, 건너뜀 0)', out)
            self.assertIn('복제 기록 제외 0개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 0개)', out)
            self.assertIn('경고: 애매한 복제 후보로 보고 둘 다 셈 — proj/cand ↔ proj/keeper', out)
            # keeper(m0 1000 + m1 2000) + cand(m0 1000 + req-unique-1 1234) = 4요청, 5,234 토큰
            self.assertIn('메인 요청 4  입력 5,234', out)
            self.assertRegex(out, r'docs/RULES/WORKTREE\.md\s+1회 \(Read 0, 셸 1, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/2')

    def test_unique_tool_result_keeps_both_and_more_complete_same_id_wins(self):
        # 도구 결과만 다른 경우(후보에만 성공 tool_result) 제외하지 않고 경고하며,
        # 같은 message.id 집합에서 한쪽이 이벤트를 모두 품으면 사전순과 무관하게 더 완전한 쪽이 남는다.
        with tempfile.TemporaryDirectory() as td:
            r1 = os.path.join(td, 'r1')
            shared_call = _assistant('m0', 500, [_read_use('t1', '/repo/docs/RULES/VERIFICATION.md')])
            _write_jsonl(os.path.join(r1, 'keeper.jsonl'), [shared_call, _tool_result('t1', 'err', is_error=True), _assistant('m1', 600)])
            _write_jsonl(os.path.join(r1, 'cand.jsonl'), [shared_call, _tool_result('t1')])
            code, out, err = _run_cli(['--root', r1])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 2개 (요청 있는 것 2, 건너뜀 0)', out)
            self.assertIn('복제 기록 제외 0개', out)
            self.assertIn('경고: 애매한 복제 후보로 보고 둘 다 셈 — r1/cand ↔ r1/keeper', out)
            self.assertRegex(out, r'docs/RULES/VERIFICATION\.md\s+1회 \(Read 1, 셸 0, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/2')

            r2 = os.path.join(td, 'r2')
            _write_jsonl(os.path.join(r2, 'a_short.jsonl'), [shared_call])
            _write_jsonl(os.path.join(r2, 'b_full.jsonl'), [shared_call, _tool_result('t1')])
            code, out, err = _run_cli(['--root', r2])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 0)', out)
            self.assertIn('복제 기록 제외 1개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 0개)\n  r2/a_short ⊆ r2/b_full\n', out)
            self.assertRegex(out, r'docs/RULES/VERIFICATION\.md\s+1회 \(Read 1, 셸 0, 통째 1\)  복합 명령 판별 불가 0  읽은 세션 1/1')

    def test_truncated_keeper_subagent_replaced_by_complete_clone_subagent(self):
        # Codex 지적 2 재현 (잘린 keeper 자식): 같은 파일명이어도 제외 부모 쪽 자식이 더 완전하면 그쪽을 남긴다.
        with tempfile.TemporaryDirectory() as td:
            root = os.path.join(td, 'proj')
            _write_jsonl(os.path.join(root, 'keeper.jsonl'), [_assistant('m0', 1000), _assistant('m1', 2000)])
            _write_jsonl(os.path.join(root, 'clone.jsonl'), [_assistant('m0', 1000)])
            _write_jsonl(os.path.join(root, 'keeper', 'subagents', 'agent-a.jsonl'), [_assistant('sa1', 100)])
            _write_jsonl(os.path.join(root, 'clone', 'subagents', 'agent-a.jsonl'), [_assistant('sa1', 100), _assistant('sa2', 400)])
            out_json = os.path.join(td, 'out.json')
            code, out, err = _run_cli(['--root', root, '--json', out_json])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 0), 서브에이전트 기록 1개', out)
            self.assertIn('복제 기록 제외 1개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 1개)\n  proj/clone ⊆ proj/keeper\n', out)
            self.assertIn('서브 요청 2  입력 500', out)
            with open(out_json, encoding='utf-8') as f:
                rows = {r['session']: r for r in json.load(f)}
            self.assertEqual(rows['keeper']['subagents'], 1)
            self.assertEqual(rows['keeper']['subagent_input'], 500)

    def test_same_subagent_from_multiple_excluded_parents_counted_once(self):
        # Codex 지적 2 재현 (여러 제외 부모의 같은 자식): keeper 에 없는 자식이 둘 이상의 제외 부모에 있으면 한 번만 센다.
        with tempfile.TemporaryDirectory() as td:
            root = os.path.join(td, 'proj')
            _write_jsonl(os.path.join(root, 'keeper.jsonl'), [_assistant('m0', 1000), _assistant('m1', 2000), _assistant('m2', 3000)])
            _write_jsonl(os.path.join(root, 'clone1.jsonl'), [_assistant('m0', 1000)])
            _write_jsonl(os.path.join(root, 'clone2.jsonl'), [_assistant('m0', 1000), _assistant('m1', 2000)])
            _write_jsonl(os.path.join(root, 'clone1', 'subagents', 'agent-b.jsonl'), [_assistant('sb1', 50)])
            _write_jsonl(os.path.join(root, 'clone2', 'subagents', 'agent-b.jsonl'), [_assistant('sb1', 50)])
            out_json = os.path.join(td, 'out.json')
            code, out, err = _run_cli(['--root', root, '--json', out_json])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 0), 서브에이전트 기록 1개', out)
            self.assertIn('복제 기록 제외 2개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 1개)', out)
            self.assertIn('서브 요청 1  입력 50', out)
            with open(out_json, encoding='utf-8') as f:
                rows = {r['session']: r for r in json.load(f)}
            self.assertEqual(rows['keeper']['subagents'], 1)
            self.assertEqual(rows['keeper']['subagent_input'], 50)

    def test_diverged_subagents_both_kept_with_warning(self):
        # 같은 파일명의 자식이 서로 다른 고유 이벤트를 가지면 둘 다 보존하고 경고한다.
        with tempfile.TemporaryDirectory() as td:
            root = os.path.join(td, 'proj')
            _write_jsonl(os.path.join(root, 'keeper.jsonl'), [_assistant('m0', 1000), _assistant('m1', 2000)])
            _write_jsonl(os.path.join(root, 'clone.jsonl'), [_assistant('m0', 1000)])
            _write_jsonl(os.path.join(root, 'keeper', 'subagents', 'agent-c.jsonl'), [_assistant('sc0', 100), _assistant('sc1', 200)])
            _write_jsonl(os.path.join(root, 'clone', 'subagents', 'agent-c.jsonl'), [_assistant('sc0', 100), _assistant('sc2', 300)])
            out_json = os.path.join(td, 'out.json')
            code, out, err = _run_cli(['--root', root, '--json', out_json])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 0), 서브에이전트 기록 2개', out)
            self.assertIn('복제 기록 제외 1개 (message.id 부분집합, 넘겨받은 서브에이전트 기록 1개)', out)
            self.assertIn('경고: 서브에이전트 기록이 겹치지만 둘 다 셈 — proj/keeper: agent-c.jsonl ↔ agent-c.jsonl', out)
            self.assertIn('서브 요청 4  입력 700', out)
            with open(out_json, encoding='utf-8') as f:
                rows = {r['session']: r for r in json.load(f)}
            self.assertEqual(rows['keeper']['subagents'], 2)
            self.assertEqual(rows['keeper']['subagent_input'], 700)


class BreakdownTests(unittest.TestCase):
    def test_matches_request_ref_keep_prefix_and_repeated_and_lookalike_headings(self):
        with tempfile.TemporaryDirectory() as td:
            p = os.path.join(td, 's.jsonl')
            intro = (
                'intro\n'
                'Contents of /repo/CLAUDE.md.bak (ignored):\nfake\n'
                '# Environment\nuser markdown\n'
                '# Environment variables\nfake2\n'
            )
            claude_sec1 = 'Contents of /repo/CLAUDE.md (project instructions):\nAAA\n'
            git_sec = '# gitStatus\nBBB\n'
            claude_sec2 = 'Contents of /repo/CLAUDE.md:\nCCC\n'
            text = intro + claude_sec1 + git_sec + claude_sec2
            keep_text = 'keep-prefix\n'
            rows = [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['sys'], 'tools': [{'name': 'Read'}]}},
                {'type': 'api-request-blob', 'hash': 'b_keep', 'message': {'content': keep_text}},
                {'type': 'api-request-blob', 'hash': 'b_wrong', 'message': {'content': 'wrong'}},
                {'type': 'api-request-blob', 'hash': 'b_right', 'message': {'content': [
                    text,
                    {'type': 'text', 'text': None},
                    12345,
                ]}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': 'sh1', 'keep': 0, 'tail': ['b_keep', 'b_wrong']},
                {'type': 'api-request', 'id': 'r2', 'shapeHash': 'sh1', 'keep': 1, 'tail': ['b_right']},
                # Streaming first assistant: line 1 has 0 usage, line 2 (same mid) has final usage
                _assistant('m1', 0, req_ref='r2'),
                _assistant('m1', 10000, req_ref='r2'),
            ]
            _write_jsonl(p, rows)
            bd = hc.first_request_breakdown(p)
            self.assertIsNotNone(bd)
            self.assertEqual(bd['first_ctx'], 10000)
            self.assertEqual(bd['tool_count'], 1)
            self.assertEqual(bd['parts']['CLAUDE.md'], len(claude_sec1) + len(claude_sec2))
            self.assertEqual(bd['parts']['gitStatus'], len(git_sec))
            self.assertEqual(bd['parts']['그 밖의 메시지(사용자 요청·알림)'], len(keep_text) + len(intro))
            self.assertNotIn('Environment·지연 도구·에이전트 목록', bd['parts'])

    def test_missing_blob_zero_total_zero_first_list_shapehash_and_ambiguous_legacy_return_none(self):
        with tempfile.TemporaryDirectory() as td:
            # Missing blob
            p1 = os.path.join(td, 'missing.jsonl')
            _write_jsonl(p1, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['s'], 'tools': []}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': 'sh1', 'tail': ['absent']},
                _assistant('m1', 1000, req_ref='r1'),
            ])
            self.assertIsNone(hc.first_request_breakdown(p1))

            # Zero attributable chars
            p2 = os.path.join(td, 'zero.jsonl')
            _write_jsonl(p2, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': [], 'tools': []}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': 'sh1', 'tail': []},
                _assistant('m1', 1000, req_ref='r1'),
            ])
            self.assertIsNone(hc.first_request_breakdown(p2))

            # Ambiguous legacy (2 requests, no requestRef)
            p3 = os.path.join(td, 'ambig.jsonl')
            _write_jsonl(p3, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['s'], 'tools': []}},
                {'type': 'api-request', 'shapeHash': 'sh1', 'tail': []},
                {'type': 'api-request', 'shapeHash': 'sh1', 'tail': []},
                _assistant('m1', 1000),
            ])
            self.assertIsNone(hc.first_request_breakdown(p3))

            # Zero-usage first request must NOT fall through to second request
            p4 = os.path.join(td, 'zero_first.jsonl')
            _write_jsonl(p4, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['s'], 'tools': []}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': 'sh1', 'tail': []},
                _assistant('m1', 0, req_ref='r1'),
                {'type': 'api-request', 'id': 'r2', 'shapeHash': 'sh1', 'tail': []},
                _assistant('m2', 2000, req_ref='r2'),
            ])
            self.assertIsNone(hc.first_request_breakdown(p4))

            # Non-string shapeHash (list) must not raise TypeError
            p5 = os.path.join(td, 'list_sh.jsonl')
            _write_jsonl(p5, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['s'], 'tools': []}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': ['sh1'], 'tail': []},
                _assistant('m1', 1000, req_ref='r1'),
            ])
            self.assertIsNone(hc.first_request_breakdown(p5))

            # ID-less zero-usage first response must NOT pair its requestRef with next response's usage
            p6 = os.path.join(td, 'idless_first.jsonl')
            _write_jsonl(p6, [
                {'type': 'api-request-shape', 'shapeHash': 'sh1', 'shape': {'system': ['s1'], 'tools': []}},
                {'type': 'api-request-shape', 'shapeHash': 'sh2', 'shape': {'system': ['s2'], 'tools': []}},
                {'type': 'api-request', 'id': 'r1', 'shapeHash': 'sh1', 'tail': []},
                {'type': 'assistant', 'timestamp': '2026-11-30T00:00:00Z', 'requestRef': 'r1',
                 'message': {'model': 'claude-opus', 'usage': {'input_tokens': 0}, 'content': []}},
                {'type': 'api-request', 'id': 'r2', 'shapeHash': 'sh2', 'tail': []},
                _assistant('m2', 2000, req_ref='r2'),
            ])
            self.assertIsNone(hc.first_request_breakdown(p6))


class RootResolutionTests(unittest.TestCase):
    def test_linked_worktree_resolves_main_repo_with_spaces(self):
        main_path = os.path.abspath(os.path.join('C:\\', 'My Projects', 'Proto Harness')) if os.name == 'nt' else '/tmp/My Projects/Proto Harness'
        porcelain = f'worktree {main_path}\x00HEAD abc\x00branch refs/heads/dev\x00\x00worktree /other\x00'.encode('utf-8')
        fake = mock.Mock(returncode=0, stdout=porcelain)
        with mock.patch.object(hc.subprocess, 'run', return_value=fake) as mrun:
            root = hc.default_root()
        mrun.assert_called_once()
        expected = os.path.join(os.path.expanduser('~'), '.claude', 'projects', re.sub(r'[:\\/]', '-', main_path))
        self.assertEqual(root, expected)

    def test_explicit_root_bypasses_git(self):
        with tempfile.TemporaryDirectory() as td:
            _write_jsonl(os.path.join(td, 's1.jsonl'), [_assistant('m1', 500)])
            with mock.patch.object(hc.subprocess, 'run') as mrun:
                code, _, err = _run_cli(['--root', td])
            self.assertEqual(code, 0, err)
            mrun.assert_not_called()


class CliContractTests(unittest.TestCase):
    def test_inactive_session_json_schema_and_no_path(self):
        with tempfile.TemporaryDirectory() as td:
            _write_jsonl(os.path.join(td, 'empty.jsonl'), [{'type': 'user', 'timestamp': '2026-11-30T00:00:00Z'}])
            out_json = os.path.join(td, 'out.json')
            code, _, err = _run_cli(['--root', td, '--json', out_json])
            self.assertEqual(code, 0, err)
            with open(out_json, encoding='utf-8') as f:
                data = json.load(f)
            self.assertEqual(len(data), 1)
            row = data[0]
            self.assertEqual(row['requests'], 0)
            self.assertNotIn('path', row)
            self.assertEqual(row['read_deltas'], [])
            self.assertIsInstance(row['first_ctx'], int)
            self.assertIsInstance(row['ctx_at_3'], int)
            self.assertIsInstance(row['ctx_at_5'], int)

    def test_no_matching_sessions_and_invalid_since_and_json_alias(self):
        with tempfile.TemporaryDirectory() as td:
            inp = os.path.join(td, 's1.jsonl')
            _write_jsonl(inp, [_assistant('m1', 100, ts='2026-11-29T15:00:00+00:00')])

            # No qualifying sessions
            code, _, err = _run_cli(['--root', td, '--since', '2026-12-01'])
            self.assertNotEqual(code, 0)
            self.assertIn('조건에 맞는 세션이 없다', err)

            # Invalid --since -> argparse error (exit 2)
            code, _, err = _run_cli(['--root', td, '--since', 'not-a-date'])
            self.assertEqual(code, 2)
            self.assertIn('잘못된 날짜 형식', err)

            # Overflowing --since UTC conversion -> argparse error (exit 2), not OverflowError
            code, _, err = _run_cli(['--root', td, '--since', '9999-12-31T23:59:59-01:00'])
            self.assertEqual(code, 2)
            self.assertIn('잘못된 날짜 형식', err)

            # --json aliases input file -> rejected before opening/truncating
            with open(inp, encoding='utf-8') as f:
                before = f.read()
            code, _, err = _run_cli(['--root', td, '--json', inp])
            self.assertNotEqual(code, 0)
            self.assertIn('겹친다', err)
            with open(inp, encoding='utf-8') as f:
                self.assertEqual(f.read(), before)

    def test_mixed_offsets_and_malformed_jsonl_and_meta(self):
        with tempfile.TemporaryDirectory() as td:
            # 2026-11-30T08:00:00+09:00 == 2026-11-29T23:00:00Z -> before 2026-11-30 UTC
            _write_jsonl(os.path.join(td, 'early_kst.jsonl'), [_assistant('m0', 100, ts='2026-11-30T08:00:00+09:00')])
            # Naive UTC + malformed JSONL lines + bad subagent meta
            _write_jsonl(os.path.join(td, 'ok.jsonl'), [
                '{bad json',
                '123',
                _assistant('m1', 500, ts='2026-11-30T01:00:00'),
            ])
            sub_dir = os.path.join(td, 'ok', 'subagents')
            _write_jsonl(os.path.join(sub_dir, 'sub1.jsonl'), [_assistant('sm1', 200, ts='2026-11-30T01:01:00Z')])
            with open(os.path.join(sub_dir, 'sub1.meta.json'), 'w', encoding='utf-8') as f:
                f.write('[1, 2, 3]')
            _write_jsonl(os.path.join(sub_dir, 'sub2.jsonl'), [_assistant('sm2', 200, ts='2026-11-30T01:02:00Z')])
            with open(os.path.join(sub_dir, 'sub2.meta.json'), 'w', encoding='utf-8') as f:
                f.write('{"agentType": ["bad"]}')
            _write_jsonl(os.path.join(sub_dir, 'sub3.jsonl'), [_assistant('sm3', 200, ts='2026-11-30T01:03:00Z')])
            with open(os.path.join(sub_dir, 'sub3.meta.json'), 'wb') as f:
                f.write(b'\xff\xfe')
            code, out, err = _run_cli(['--root', td, '--since', '2026-11-30'])
            self.assertEqual(code, 0, err)
            self.assertIn('세션 1개 (요청 있는 것 1, 건너뜀 1)', out)
            self.assertIn('읽지 못한 줄: 메인 2, 서브 0', out)
            self.assertIn('sub1.meta.json', err)
            self.assertIn('sub2.meta.json', err)
            self.assertIn('sub3.meta.json', err)


class WorktreeAggregationTests(unittest.TestCase):
    def test_all_worktrees_combines_registered_and_archived_and_skips_missing(self):
        with tempfile.TemporaryDirectory() as home:
            base = os.path.join(home, 'ws')
            main_repo = os.path.abspath(os.path.join(base, 'ProtoHarness'))
            wt_live = os.path.abspath(os.path.join(base, 'ProtoHarness-wt', 'live'))
            wt_missing = os.path.abspath(os.path.join(base, 'ProtoHarness-wt', 'missing'))
            wt_archived = os.path.abspath(os.path.join(base, 'ProtoHarness-wt', 'old'))

            with mock.patch.object(hc.os.path, 'expanduser', return_value=home):
                main_dir = hc._project_dir_for_repo(main_repo)
                live_dir = hc._project_dir_for_repo(wt_live)
                archived_dir = hc._project_dir_for_repo(wt_archived)
                _write_jsonl(os.path.join(main_dir, 's_main.jsonl'), [_assistant('m1', 100, ts='2026-12-01T01:00:00Z')])
                _write_jsonl(os.path.join(live_dir, 's_live.jsonl'), [_assistant('m2', 200, ts='2026-12-01T02:00:00Z')])
                _write_jsonl(os.path.join(archived_dir, 's_old.jsonl'), [_assistant('m3', 300, ts='2026-12-01T03:00:00Z')])

                porcelain = (
                    f'worktree {main_repo}\x00HEAD aaa\x00branch refs/heads/dev\x00\x00'
                    f'worktree {wt_live}\x00HEAD bbb\x00branch refs/heads/feature/a\x00\x00'
                    f'worktree {wt_missing}\x00HEAD ccc\x00branch refs/heads/feature/b\x00\x00'
                ).encode('utf-8')
                fake = mock.Mock(returncode=0, stdout=porcelain, stderr=b'')
                out_json = os.path.join(home, 'out.json')
                with mock.patch.object(hc.subprocess, 'run', return_value=fake):
                    code, out, err = _run_cli(['--all-worktrees', '--json', out_json])

            self.assertEqual(code, 0, err)
            self.assertIn('집계 루트 3개 (세션 있는 루트 3개, 미생성/건너뜀 1개)', out)
            with open(out_json, encoding='utf-8') as f:
                rows = json.load(f)
            self.assertEqual(len(rows), 3)
            by_sid = {r['session']: r['root_label'] for r in rows}
            self.assertEqual(by_sid, {
                's_main': 'main',
                's_live': 'wt:live',
                's_old': 'wt-archived:old',
            })
            for r in rows:
                self.assertNotIn('path', r)
                self.assertNotIn('root_key', r)

    def test_all_worktrees_git_failure_exits_loudly(self):
        fake_fail = mock.Mock(returncode=128, stdout=b'', stderr=b'fatal: not a git repository')
        with mock.patch.object(hc.subprocess, 'run', return_value=fake_fail):
            code, _, err = _run_cli(['--all-worktrees'])
        self.assertNotEqual(code, 0)
        self.assertIn('git worktree list 실패', err)

        with mock.patch.object(hc.subprocess, 'run', side_effect=hc.subprocess.TimeoutExpired('git', 5)):
            code, _, err = _run_cli(['--all-worktrees'])
        self.assertNotEqual(code, 0)
        self.assertIn('git worktree list 실행 실패', err)

    def test_same_basename_worktrees_disambiguate_label_and_session_key(self):
        with tempfile.TemporaryDirectory() as home:
            base = os.path.join(home, 'ws')
            main_repo = os.path.abspath(os.path.join(base, 'ProtoHarness'))
            wt_a = os.path.abspath(os.path.join(base, 'ProtoHarness-wt', 'task'))
            wt_b = os.path.abspath(os.path.join(base, 'orca', 'task'))

            with mock.patch.object(hc.os.path, 'expanduser', return_value=home):
                dir_a = hc._project_dir_for_repo(wt_a)
                dir_b = hc._project_dir_for_repo(wt_b)
                _write_jsonl(os.path.join(dir_a, 'same-sid.jsonl'), [
                    _assistant('m1', 100, [{'type': 'text', 'text': '새 세션 권장: 완료'}], ts='2026-12-01T01:00:00Z'),
                ])
                _write_jsonl(os.path.join(dir_b, 'same-sid.jsonl'), [
                    _assistant('m2', 200, ts='2026-12-01T02:00:00Z'),
                ])

                porcelain = (
                    f'worktree {main_repo}\x00HEAD aaa\x00\x00'
                    f'worktree {wt_a}\x00HEAD bbb\x00\x00'
                    f'worktree {wt_b}\x00HEAD ccc\x00\x00'
                ).encode('utf-8')
                fake = mock.Mock(returncode=0, stdout=porcelain, stderr=b'')
                out_json = os.path.join(home, 'out.json')
                with mock.patch.object(hc.subprocess, 'run', return_value=fake):
                    code, out, err = _run_cli(['--all-worktrees', '--json', out_json])

            self.assertEqual(code, 0, err)
            self.assertIn('종료 시각 이후 새 세션 시작 1/1개', out)
            with open(out_json, encoding='utf-8') as f:
                rows = json.load(f)
            self.assertEqual(len(rows), 2)
            labels = [r['root_label'] for r in rows]
            self.assertEqual(len(set(labels)), 2)
            for lbl in labels:
                self.assertRegex(lbl, r'^wt:task#[0-9a-f]{6}$')
                self.assertNotIn(home, lbl)
                self.assertNotIn(os.sep, lbl)

    def test_multiple_explicit_roots_and_dedup_and_missing_error(self):
        with tempfile.TemporaryDirectory() as td:
            dir_a = os.path.join(td, 'root_a')
            dir_b = os.path.join(td, 'root_b')
            missing = os.path.join(td, 'does_not_exist')
            _write_jsonl(os.path.join(dir_a, 'sa.jsonl'), [_assistant('m1', 100, ts='2026-12-01T01:00:00Z')])
            _write_jsonl(os.path.join(dir_b, 'sb.jsonl'), [_assistant('m2', 200, ts='2026-12-01T02:00:00Z')])

            out_json = os.path.join(td, 'out.json')
            with mock.patch.object(hc.subprocess, 'run') as mrun:
                code, out, err = _run_cli(['--root', dir_a, '--root', dir_b, '--root', dir_a, '--json', out_json])
            self.assertEqual(code, 0, err)
            mrun.assert_not_called()
            self.assertIn('집계 루트 2개 (세션 있는 루트 2개, 미생성/건너뜀 0개)', out)
            with open(out_json, encoding='utf-8') as f:
                rows = json.load(f)
            self.assertEqual(len(rows), 2)
            self.assertEqual({r['root_label'] for r in rows}, {'root_a', 'root_b'})

            with mock.patch.object(hc.subprocess, 'run') as mrun:
                code, _, err = _run_cli(['--root', dir_a, '--root', missing])
            self.assertNotEqual(code, 0)
            self.assertIn('세션 기록 폴더가 없다', err)
            mrun.assert_not_called()

    def test_json_alias_guard_covers_all_roots(self):
        with tempfile.TemporaryDirectory() as td:
            dir_a = os.path.join(td, 'root_a')
            dir_b = os.path.join(td, 'root_b')
            _write_jsonl(os.path.join(dir_a, 'sa.jsonl'), [_assistant('m1', 100)])
            inp_b = os.path.join(dir_b, 'sb.jsonl')
            _write_jsonl(inp_b, [_assistant('m2', 200)])
            with open(inp_b, encoding='utf-8') as f:
                before = f.read()
            code, _, err = _run_cli(['--root', dir_a, '--root', dir_b, '--json', inp_b])
            self.assertNotEqual(code, 0)
            self.assertIn('겹친다', err)
            with open(inp_b, encoding='utf-8') as f:
                self.assertEqual(f.read(), before)

    def test_all_worktrees_projects_dir_listdir_error_exits_loudly(self):
        with tempfile.TemporaryDirectory() as home:
            base = os.path.join(home, 'ws')
            main_repo = os.path.abspath(os.path.join(base, 'ProtoHarness'))
            projects_dir = os.path.join(home, '.claude', 'projects')
            os.makedirs(projects_dir, exist_ok=True)
            porcelain = f'worktree {main_repo}\x00HEAD aaa\x00branch refs/heads/dev\x00\x00'.encode('utf-8')
            fake = mock.Mock(returncode=0, stdout=porcelain, stderr=b'')
            with mock.patch.object(hc.os.path, 'expanduser', return_value=home), \
                 mock.patch.object(hc.subprocess, 'run', return_value=fake), \
                 mock.patch.object(hc.os, 'listdir', side_effect=PermissionError('access denied')):
                code, _, err = _run_cli(['--all-worktrees'])
            self.assertNotEqual(code, 0)
            self.assertIn('기록 폴더 목록을 읽지 못했다', err)
            self.assertIn(projects_dir, err)


if __name__ == '__main__':
    unittest.main()
