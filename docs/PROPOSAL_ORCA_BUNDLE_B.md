# Orca 묶음 B 구현 요청서 (§3-2)

> 2026-12-03 작성 (Antigravity 서브 세션 `gemini-4-neon-medium`, 브랜치 `docs/proposal-orca-bundle-b`, 기준 `dev` SHA `32efe67f85665d7abe8a51d56bd61f86d8a76552`).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(B1~B6)에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ", "진행" 등)을 받은 뒤 구현을 시작한다(`CLAUDE.md` §3-3).
> 근거 원본: `docs/HANDOFF.md:38`, `docs/DECISIONS.md:94`, `docs/PROPOSAL_ORCA_MODEL_ROUTING.md:72-74`, `docs/RULES/BRANCHING.md:67,78`, `docs/RULES/SUBAGENTS.md:23,34,41,201`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_TUTORIAL_VISUALS.md`, `docs/PROPOSAL_HARNESS_FOLLOWUP.md` (`CLAUDE.md` §2).
> 모든 코드·문서 줄 번호는 이 워크트리(`32efe67f85665d7abe8a51d56bd61f86d8a76552`) 안의 파일을 직접 읽어 확인했다(메인 작업 트리 파일은 읽지 않았다).

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| B1 | 열린 Orca 파견 기록(`%LOCALAPPDATA%\protoharness\sub-dispatch\*.json`)이 있을 때 거부 범위 | **(a)** `docs/RULES/BRANCHING.md:78` 현행 규칙대로 `tools/agy-run.ps1`·`tools/agent-relay.ps1` **둘 다** 열린 파견 기록이 1건이라도 있으면(폴더 조회 실패 포함 fail-closed) 즉시 `exit 2`로 거부 · **(b)** `agy-run.ps1`은 전체 열린 파견 거부(전역 `for-each-ref` 대조 때문), `agent-relay.ps1`은 현재 작업 트리(`$repoRoot`)의 파견 기록만 거부(다른 트리의 파견은 허용) | **(a)**. `docs/RULES/BRANCHING.md:78`("열린 파견이 있는 동안 `agy-run`·`agent-relay` 를 돌리지 않는다")과 `tools/sub-launch.ps1:80-83`의 대칭을 그대로 맞춘다. (b)는 `agent-relay`가 `Local\protoharness-agent-relay` 뮤텍스를 잡는 동안 새 파견을 막으면서 기존 파견과는 공존하게 해 규칙(`BRANCHING.md:78`) 재정의가 필요하다. **단, (a) 선택 시 운영상 영향 3건**을 감수한다: ① 서브 세션 작업의 병합 전 `agent-relay -Role review`를 돌리려면 먼저 해당 파견을 `-Close -Ended`로 닫아야 한다(다른 트리에 열린 파견이 1건만 있어도 차단), ② `NEEDS_FIX` → 서브 수정 → 재검토 왕복 시 매번 파견을 닫고 다시 띄워야 한다, ③ `orca` 실행 실패(`exit 13`)로 파견 기록이 남으면(`BRANCHING.md:71`) 닫기 전까지 모든 트리의 `agent-relay`·`agy-run`이 차단된다(상세는 3-2 위험) |
| B2 | `tools/agent-relay.ps1`의 `-Effort` 기본값 동작 | **(a)** `-Effort`를 생략하면 `-Role review`는 `high`, `-Role ask`는 `medium`으로 결정(명시 지정 시 지정값 존중, 빈 문자열은 `ValidateSet` 거부) + `result.json`에 `effort` 필드 및 콘솔 요약에 `effort=<값>` 추가 · **(b)** 기본값 `medium` 유지, `result.json`·콘솔에 `effort` 기록만 추가 | **(a)**. `docs/RULES/SUBAGENTS.md:23,34`에서 독립 교차 검토(`-Role review`)는 `-Effort high`가 표준이며, `docs/PROPOSAL_ORCA_MODEL_ROUTING.md:74`·`docs/DECISIONS.md:94`도 "review 기본 노력 high + `result.json`에 `effort` 기록"으로 정리돼 있다. `$PSBoundParameters.ContainsKey('Effort')`로 분기하면 명시 호출(`-Effort medium` 등) 호환성도 유지된다 |
| B3 | `tools/agy-run.ps1 -Resume` 시 `-Model` 대조 방식 | **(a)** 엄격 대조: 앞 실행 `result.json`의 `model`이 비어 있거나 이번 `-Model`과 대소문자 포함(`-cne`) 다르면 `resumed.txt` 생성 전에 즉시 `exit 2`로 거부 · **(b)** `-Model`을 명시 지정했을 때만 대조해 불일치 시 `exit 2`, 생략 시 앞 실행 `model` 자동 상속 | **(a)**. `tools/agy-run.ps1:323-325`의 기존 `-Resume` 대조(`repo`·`role`·`branch`·`-Allow`·`approval`)가 모두 명시 일치 거부 방식이다. 1회차를 `gemini-4-neon-medium`으로 돌리고 2회차에 `-Model`을 빼먹어 기본값(`gemini-4-neon-high`, `:44`)으로 조용히 바뀌는 실수를 시끄럽게 막는다(`CLAUDE.md` §5) |
| B4 | `tools/harness-cost.py`의 워크트리 세션 합산 범위 및 기본 동작 | **(a)** 기본 실행은 현행 유지(메인 경로만 집계, 기준선 연속성·`test_harness_cost.py:283-291` 호환). `--all-worktrees`(현재 `git worktree list` 전체 + 삭제된 형제 `<main>-wt-*` 폴더 탐색) 및 `--root` 복수 지정(`action='append'`) 추가, `--json` 각 행에 `root_label` 추가 · **(b)** `--all-worktrees`가 현재 `git worktree list`에 등록된 트리만 합산(삭제된 과거 트리는 `--root` 수동 지정) · **(c)** 기본 실행 자체를 전체 워크트리 합산으로 변경(`--main-only` 추가) | **(a)**. `docs/RULES/BRANCHING.md:84`에 따라 다 쓴 서브 트리는 바로 삭제되므로, 등록 트리만 보면 삭제된 서브 트리 세션이 빠진다. 반면 Orca 워크스페이스 경로는 머신마다 다를 수 있어 하드코딩하지 않고(`CLAUDE.md:20`), 삭제된 Orca 트리는 반복 가능한 `--root`로 명시 포함하게 둔다. 기본 실행 유지로 `docs/DECISIONS.md` 기존 기준선과 단절되지 않는다 |
| B5 | 보호 문서(`docs/RULES/SUBAGENTS.md`·`docs/RULES/BRANCHING.md`) 문구 정합화 처리 | **(a)** Phase 1(비보호 `tools/` 4파일 + `docs/DECISIONS.md`·`docs/HANDOFF.md`)과 Phase 2(보호 `docs/RULES/` 2파일)를 **별도 브랜치·별도 승인**으로 분리(단, Phase 1·2를 연달아 병합해 규칙 문서와 코드의 불일치 기간을 최소화) · **(b)** Phase 1·2를 같은 브랜치에서 진행(보호 파일 포함이므로 Claude 세션에서 편집 + 사용자 승인 + 독립 모델 검토) | **(a)**. Phase 1의 6파일은 모두 `docs/RULES/SUBAGENTS.md:181` 보호 하네스 목록 밖이라 Antigravity 서브에서 바로 구현할 수 있고, `CLAUDE.md` §9-2(314-316줄)에 따라 기능 브랜치 병합 전에 `HANDOFF`·`DECISIONS`도 함께 갱신한다. 보호 문서 문구 갱신만 Phase 2로 떼어 Claude 세션(§7-6, `guard.ps1`은 Antigravity의 `docs/RULES/` 편집을 deny)과 사용자 승인을 깔끔히 분리한다 |
| B6 | Phase 1·2 실행 세션 기본 배정 | **(a)** Phase 1 = Antigravity 서브(`gemini-4-neon-medium`, sparse 트리 `feature/orca-bundle-b`, 독립 검토: Claude `claude-opus-5-5 high`) · Phase 2 = Claude 서브(`claude-opus-5-5`, `medium`, sparse 트리 `docs/orca-bundle-b-rules`, 독립 검토: Codex + 사용자 승인) · **(b)** Phase 1을 Claude 서브(`claude-opus-5-5`, `medium`, 독립 검토: Codex)로 변경하거나 Phase 2를 Claude 메인에서 직접 진행 | **(a)**. `docs/RULES/SUBAGENTS.md` §7-0에 따라 비보호 `tools/`·비보호 문서 구현은 Antigravity 서브로 Claude 토큰을 아끼고, 보호 문서(`docs/RULES/`)는 `guard.ps1`이 Claude 세션만 허용하므로 Claude 서브에 배정한다 |

---

## 1. 지금 코드 상태 (`32efe67f85665d7abe8a51d56bd61f86d8a76552` 기준)

### 1-1. 열린 Orca 파견 확인 (`tools/sub-launch.ps1` · `tools/agent-relay.ps1` · `tools/agy-run.ps1`)

1. **파견 기록의 위치와 수명 주기**:
   - 경로 계산의 단일 원본은 `tools/hooks/sparse-cone.ps1:88-93`의 `Get-DispatchRecordPath`다. 트리 절대 경로를 정규화(`GetFullPath` + `/` + 소문자)해 SHA1 해시로 `%LOCALAPPDATA%\protoharness\sub-dispatch\<40자리sha1>.json`을 반환한다.
   - `tools/sub-launch.ps1:174-194`가 파견 시 `FileMode::CreateNew`·`FileShare::None`으로 `<sha1>.json`을 한 번에 쓰고(`worktree`, `branch`, `sha`, `startHead`, `commit`, `allow`, `agent`, `model`, `effort`, `approval`, `promptSha256`, `prompt`, `startedAt`), 부속 파일 `.prompt.md`(`:164,194`)와 `.launch.txt`(`:184,199`)를 옆에 둔다.
   - `tools/sub-launch.ps1:63-73`의 `-Close -Ended`는 부속 파일(`.launch.txt`, `.prompt.md`)을 먼저 지우고(`:69`) 예약 기록(`.json`)을 마지막에 삭제한다(`:70`).
2. **현재 방향성 공백 (단방향 잠금 검사)**:
   - `tools/sub-launch.ps1:79-83`은 파견을 띄울 때 `[System.Threading.Mutex]::TryOpenExisting('Local\protoharness-agent-relay', [ref]$m)`으로 `agy-run`·`agent-relay` 실행 중 여부를 확인해 거부(`exit 2`)한다.
   - 반면 `tools/agent-relay.ps1:796-808`은 `Local\protoharness-agent-relay` 뮤텍스만 획득할 뿐 `sparse-cone.ps1`을 읽지 않고 `%LOCALAPPDATA%\protoharness\sub-dispatch\`도 보지 않는다.
   - `tools/agy-run.ps1:303-313` 역시 `Local\protoharness-agent-relay`·`Local\protoharness-agy-run` 두 뮤텍스만 획득하며 파견 기록 폴더를 보지 않는다.
   - `tools/sub-launch.ps1`은 `orca agent launch` 직후 종료되므로 서브 세션이 도는 동안 뮤텍스를 들고 있지 않다. 결과적으로 열린 Orca 파견이 있어도 `agent-relay.ps1`·`agy-run.ps1`이 그대로 실행되어 `docs/RULES/BRANCHING.md:78` 규칙이 기계로 강제되지 않는다. 특히 `agy-run.ps1:192-194`는 모든 워크트리가 공유하는 `for-each-ref`를 앞뒤로 대조하므로 다른 워크트리의 ref 변경이 곧장 `exit 12` 계약 위반을 유발한다(실제 사례: `docs/PROPOSAL_ORCA_MODEL_ROUTING.md:4` — "실행 중 다른 워크트리의 ref 변경"으로 `exit 12` 발생; 열린 Orca 서브 세션이 커밋·브랜치를 바꾸면 같은 경로로 충돌한다).
3. **확인 못 한 것**:
   - 실제 이 머신의 `%LOCALAPPDATA%\protoharness\sub-dispatch\` 폴더 내용(이 워크트리 밖 사용자 로컬 경로이므로 읽지 않았다, `CLAUDE.md` §4-1).

### 1-2. `tools/agent-relay.ps1`의 노력(Effort) 기본값 및 결과 기록

1. **파라미터 기본값**:
   - `tools/agent-relay.ps1:46-47`에서 `[ValidateSet('low', 'medium', 'high', 'xhigh', 'max')] [string]$Effort = 'medium'`으로 고정돼 있어 `-Role review`에서도 `-Effort`를 생략하면 `medium`으로 `--effort`에 전달된다(`:552-553`, `:865`).
   - 헤더 사용법 주석(`:5`)도 `[-Effort medium]`으로 적혀 있다.
   - `docs/RULES/SUBAGENTS.md:23,34`는 독립 교차 검토(`-Role review`)에 `-Effort high`를 요구하며, `SUBAGENTS.md:41`은 현재 "기본 `medium` — 독립 리뷰면 `-Effort high` 를 적는다"로 돼 있다.
2. **결과 파일·콘솔 요약 누락**:
   - `tools/agent-relay.ps1:911-939`의 `$summary`(`result.json`)에는 `model`(`:922`)은 있으나 `effort` 필드가 없다.
   - `tools/agent-relay.ps1:962`의 콘솔 요약 줄(`agent-relay 완료: target=... role=... exit=... verdict=... session=... duration=...s`)에도 `effort`가 없다.
3. **확인 못 한 것**:
   - `claude -p --output-format json`의 `raw.json` 안에 실제 실행된 effort 값이 포함되는지 여부는 이 작업에서 `claude` CLI를 실행하지 않아 **확인 못 했다**(`CLAUDE.md` §4-1). 따라서 `result.json`의 `effort`는 `agent-relay.ps1`이 `--effort`로 요청한 값이다.

### 1-3. `tools/agy-run.ps1 -Resume`의 모델 대조

1. **현재 `-Resume` 대조 항목**:
   - `tools/agy-run.ps1:44`는 `[string]$Model = 'gemini-4-neon-high'`, `:247`은 `^gemini-` 패턴을 검사한다.
   - `tools/agy-run.ps1:439`는 `result.json`에 `model = $Model`을 이미 기록한다.
   - 그러나 `tools/agy-run.ps1:314-337`의 `-Resume` 검증 블록은 `exitCode`(`:322`), `repo`·`role`·`branch`(`:323`), `allow`(`:324`), `approval`(`:325`), `round`(`:326`), `conversationId`(`:327`)만 대조하고 **`$prev.model`과 `$Model`의 일치 여부는 검사하지 않는다.**
   - 콘솔 요약(`:453`)에도 `model`이 출력되지 않는다.
2. **확인 못 한 것**:
   - `agy --conversation <id> --model <다른 모델> -p ...` 호출 시 `agy` CLI 자체가 모델 변경을 허용하는지 거부하는지는 `agy` CLI를 실행하지 않아 **확인 못 했다**(`CLAUDE.md` §4-1). 래퍼 차원에서 차단해 일관성을 보장한다.

### 1-4. `tools/harness-cost.py`의 워크트리 합산

1. **현재 단일 루트 구조**:
   - `tools/harness-cost.py:88-103`의 `_main_worktree_path(repo)`는 `git -C <repo> worktree list --porcelain -z`의 **첫 번째** `worktree ` 항목(메인 작업 트리)만 반환한다.
   - `tools/harness-cost.py:106-109`의 `default_root()`는 `main_repo` 한 경로에 대해서만 `~/.claude/projects/<re.sub(r'[:\\/]', '-', main_repo)>`를 돌려준다.
   - `tools/harness-cost.py:510`의 `--root`는 단일 문자열(`default=None`)이며, `:516-521`은 폴더 1개만 검사·글롭한다.
   - `tools/harness-cost.py:530-533`의 `--json` 입력 겹침 검사(`_aliases_input`)도 단일 `root`의 파일 목록만 수집한다.
   - `tools/harness-cost.py:580-601`의 `per_session` 딕셔너리에는 어느 루트(메인 vs 워크트리)에서 온 세션인지 구분하는 필드가 없다(`path`는 `:729`에서 JSON 출력 시 제외된다).
2. **기존 회귀 테스트 계약 (`tools/test_harness_cost.py`)**:
   - 총 11개 테스트(`MilestoneTests` 2, `ReadAttributionTests` 2, `BreakdownTests` 2, `RootResolutionTests` 2, `CliContractTests` 3)가 있다.
   - `test_harness_cost.py:283-291`(`test_linked_worktree_resolves_main_repo_with_spaces`): `hc.default_root()`가 단일 메인 경로 문자열을 반환하고 `subprocess.run`을 1회 호출함을 단언한다.
   - `test_harness_cost.py:293-299`(`test_explicit_root_bypasses_git`): `--root <폴더>` 지정 시 `subprocess.run`이 호출되지 않음을 단언한다.
   - `test_harness_cost.py:303-318`(`test_inactive_session_json_schema_and_no_path`): `--json` 행에 `path` 키가 없음을 단언한다.
3. **확인 못 한 것**:
   - Claude Code가 공백·점(`.`)·한글 등이 포함된 워크트리 경로를 `~/.claude/projects/` 폴더명으로 인코딩할 때 `re.sub(r'[:\\/]', '-', path)`와 완전히 일치하는지 여부는 이 머신의 `~/.claude/projects/`를 읽지 않아 **확인 못 했다**(`CLAUDE.md` §4-1). 현행 `harness-cost.py:109`의 규칙을 그대로 따른다.

---

## 2. 단계별 구현 계획

### 단계 1 — `tools/agent-relay.ps1`·`tools/agy-run.ps1`: 열린 Orca 파견 확인 (B1=(a))

- **공통 조회 방식 (보호 파일 `tools/hooks/sparse-cone.ps1` 무수정)**:
  - 두 스크립트에서 `tools/hooks/sparse-cone.ps1`을 dot-source한다(`. (Join-Path $PSScriptRoot 'hooks\sparse-cone.ps1')`).
  - `$env:LOCALAPPDATA`가 비어 있으면 fail-closed로 `Exit-Guard`(`exit 2`).
  - 파견 기록 디렉터리는 `Split-Path -Parent (Get-DispatchRecordPath $repoRoot)`로 구해 `sparse-cone.ps1:88-93`의 단일 원본 경로 규칙을 재사용한다.
- **검사 함수 (`Assert-NoOpenOrcaDispatch`)**:
  - **호출 시점**: `Local\protoharness-agent-relay` 뮤텍스를 획득한 **직후**, `runDir` 생성 및 `resumed.txt` 생성 **이전**:
    - `tools/agent-relay.ps1`: `:808` 직후(`:810` `$relayRoot` 검사 이전).
    - `tools/agy-run.ps1`: `:313` 직후(`:314` `-Resume` 검사 이전).
  - **판정 로직 (fail-closed)**:
    1. 디렉터리가 없으면 통과(열린 파견 0건).
    2. `Get-ChildItem -LiteralPath $dispatchDir -File -ErrorAction Stop`이 예외를 던지면 `Exit-Guard "열린 Orca 파견 기록 폴더를 읽지 못했다($dispatchDir): ..."` (`exit 2`).
    3. 결과 중 `.Name -match '\.json$'`(또는 `.Extension -ieq '.json'`)인 파일만 추린다 — 부속 파일 `.json.prompt.md`, `.json.launch.txt`는 제외한다.
    4. 1건 이상 있으면 각 파일의 `worktree`·`branch`·`agent`·`startedAt`을 best-effort로 읽어(읽기/파싱 실패·공유 위반이면 파일명 + `(읽기 실패/쓰는 중)` 표기) 요약 메시지와 함께 `Exit-Guard "열린 Orca 파견이 N건 있다(...). 끝난 뒤 tools/sub-launch.ps1 -Close -Ended -Worktree <경로> 로 닫는다 (docs/RULES/BRANCHING.md §9-4 6)."`로 즉시 `exit 2` 종료한다.
  - **보장**: CLI 미호출, 산출물 폴더 미생성, `agy-run`의 `resumed.txt` 미생성, `finally`에서 뮤텍스 정상 해제.

### 단계 2 — `tools/agent-relay.ps1`: 노력 기본값 분기 및 결과 기록 (B2=(a))

- **파라미터 및 결정 로직 (`tools/agent-relay.ps1:46-47`, `:764` 부근)**:
  - `[ValidateSet('low', 'medium', 'high', 'xhigh', 'max')] [string]$Effort = 'medium'` 선언은 유지한다(빈 문자열 `-Effort ''`은 바인딩 단계에서 거부).
  - 인자 검사 구간에서 `$effectiveEffort`를 확정한다:
    ```powershell
    $effectiveEffort = if ($PSBoundParameters.ContainsKey('Effort')) {
        $Effort
    } elseif ($Role -eq 'review') {
        'high'
    } else {
        'medium'
    }
    ```
  - `:865`의 `Invoke-ClaudeReadOnly` 호출에 `$Effort` 대신 `$effectiveEffort`를 넘긴다.
- **결과 기록 및 콘솔 출력**:
  - `$summary`(`:911-939`)의 `model` 다음 줄(`:922` 뒤)에 `effort = $effectiveEffort`를 추가한다.
  - 콘솔 요약(`:962`)에 `effort=$effectiveEffort`를 추가한다:
    `agent-relay 완료: target=$Target role=$Role effort=$effectiveEffort exit=$finalExit verdict=$summaryVerdict session=$($summary.sessionId) duration=$($summary.durationSec)s`
  - 헤더 주석(`:5`)의 예시를 `[-Effort high|medium]` 및 기본값 설명(`review` 기본 `high`, `ask` 기본 `medium`)으로 갱신한다.
- **종료 코드·에러 계약**: 기존 `13 > 12 > 0` 및 가드 거부 `exit 2` 계약 불변.

### 단계 3 — `tools/agy-run.ps1`: `-Resume` 모델 대조 (B3=(a))

- **대조 추가 (`tools/agy-run.ps1:323-328` 사이, `:330` `resumed.txt` 생성 이전)**:
  ```powershell
  if ([string]::IsNullOrWhiteSpace([string]$prev.model)) {
      Exit-Guard "앞 실행의 결과에 model 이 없다: $prevPath"
  }
  if ([string]$prev.model -cne $Model) {
      Exit-Guard "앞 실행의 모델($($prev.model))과 이번 -Model($Model)이 다르다. 이어 가기는 모델을 바꾸지 않는다."
  }
  ```
- **콘솔 요약 보강 (`:453`)**:
  - `model=$Model`을 출력 줄에 추가한다:
    `agy-run: exit=$exitCode status=$($result.status) role=$Role model=$Model round=$round/$maxRounds changed=$($changedAllowed -join ',') dir=$runDir`
- **보장**: 모델 불일치 또는 `prev.model` 누락 시 `resumed.txt`와 새 `$runDir`를 만들지 않고 `exit 2`로 종료한다(`result.json`의 `model` 기록은 `:439`에 이미 존재).

### 단계 4 — `tools/harness-cost.py` 및 `tools/test_harness_cost.py`: 워크트리 세션 합산 (B4=(a))

- **경로·루트 탐색 함수 (`tools/harness-cost.py:88-110` 부근)**:
  - 기존 `default_root()` 시그니처·반환값(메인 경로 1개 문자열) 및 `_main_worktree_path(repo)`의 기본 실행 fallback(`os.path.abspath(repo)`)은 그대로 유지한다(`test_harness_cost.py:283-291` 호환).
  - `_project_dir_for_repo(repo_path)`: `os.path.join(os.path.expanduser('~'), '.claude', 'projects', re.sub(r'[:\\/]', '-', os.path.abspath(repo_path)))` 헬퍼로 분리.
  - `_worktree_paths(repo)`: `git -C <repo> worktree list --porcelain -z`에서 등록된 모든 `worktree ` 경로를 순서대로 반환(첫 항목이 메인). 명시 옵트인 `--all-worktrees`에서 `git worktree list`가 실패(0이 아닌 종료 코드, 빈 출력, `OSError`, 타임아웃 등)하면 부분 합계를 정상처럼 출력하지 말고 원인 에러를 보고하고 즉시 종료(`SystemExit`, `CLAUDE.md` §5)한다.
  - `discover_all_worktree_roots(repo=None)`:
    1. `_worktree_paths(repo)`의 모든 등록 트리 경로를 `_project_dir_for_repo`로 변환(첫 항목은 기본 라벨 `'main'`, 나머지는 `'wt:' + os.path.basename(p)`).
    2. `~/.claude/projects/` 안에서 메인 리포 인코딩 이름 + `-wt-*` 패턴과 일치하는 기존 디렉터리(이미 `git worktree remove`로 지워진 형제 `ProtoHarness-wt/<이름>` 과거 세션)를 추가로 탐색(기본 라벨 `'wt-archived:' + suffix`).
    3. `os.path.normcase(os.path.abspath(d))` 및 `os.path.samefile`(존재 시)로 중복 제거하고, 각 고유 루트에 내부 식별자 `root_key`(예: 정규화된 프로젝트 디렉터리 키 또는 경로 해시)를 부여한다.
    4. 서로 다른 두 워크트리(예: `ProtoHarness-wt/task`와 Orca 워크스페이스 `task`)가 같은 basename을 가져 기본 `root_label`이 충돌하면, 충돌하는 `root_label`에 정규화 경로 기반의 짧은 구분자(예: 짧은 해시 접미사 `wt:task#<short-hash>`)를 붙여 절대 경로를 노출하지 않으면서 고유하게 구분한다.
    5. 실제로 존재하는 디렉터리만 집계 대상으로 반환하고, 존재하지 않는 등록 트리 폴더는 건너뛴 수로 별도 집계.
- **CLI 옵션 변경 (`tools/harness-cost.py:508-535`)**:
  - `--root`: `action='append', default=None`으로 변경(1회 지정 시 기존과 완전히 동일하게 동작하며 `git` 미호출 — `test_harness_cost.py:293-299` 유지; 복수 지정 시 지정된 모든 폴더를 중복 제거 후 합산; 명시 지정한 폴더 중 하나라도 `os.path.isdir`가 거짓이면 즉시 `SystemExit`로 시끄럽게 실패).
  - `--all-worktrees`: `action='store_true'` 추가. `--root`와 함께 주면 `discover_all_worktree_roots()` 결과에 명시 `--root`들을 합집합(중복 제거)으로 더해 삭제된 Orca 트리 등도 함께 합산 가능.
- **집계·중복·출력 계약 (`:521-606`, `:615`, `:727-730`)**:
  - 모든 대상 루트에서 `*.jsonl`과 `<sid>/subagents/*.jsonl`·`.meta.json`을 수집해 `input_paths`를 만든 뒤 `_aliases_input(a.json, input_paths)`를 검사한다.
  - `per_session` 각 행에 고유하게 구분된 `root_label` 필드 추가(단일 `--root` 지정 시 해당 폴더의 basename, 기본 실행 시 `'main'`, 같은 basename 충돌 시 짧은 해시 접미사로 구분해 절대 경로 미노출). `path`와 내부 `root_key`는 JSON 출력에서 제외(`:729`).
  - 내부 루트별 그룹핑 및 세션 경계(`:670-674`): 서로 다른 루트에 같은 `session` UUID나 같은 basename이 올 가능성에 대비해 출력용 `root_label`이 아니라 고유 루트 식별자 `root_key`를 사용해 `(s['root_key'], s['session'])` 튜플로 자기 자신을 구분한다.
  - 콘솔 상단(`:615` 부근): 루트가 2개 이상이거나 `--all-worktrees`일 때 `집계 루트 N개 (세션 있는 루트 M개, 미생성/건너뜀 K개): <라벨별 세션 수>` 한 줄을 추가 출력한다.
- **회귀 테스트 추가 (`tools/test_harness_cost.py`)**:
  1. `test_all_worktrees_combines_registered_and_archived_and_skips_missing`: `git worktree list` 모의(메인 + linked 2개 중 1개 폴더 미생성) + 과거 `-wt-old` 폴더 1개 → 3개 폴더 합산, 중복 제거, `root_label` 확인.
  2. `test_all_worktrees_git_failure_exits_loudly`: `--all-worktrees` 실행 시 `git worktree list` 실패/타임아웃이 부분 합계 대신 `SystemExit`로 시끄럽게 실패함을 확인(기본 단일 실행의 fallback 유지와 대조).
  3. `test_same_basename_worktrees_disambiguate_label_and_session_key`: 서로 다른 경로의 같은 basename 워크트리 2개(예: `.../ProtoHarness-wt/task`와 `.../orca/task`)가 충돌 없이 짧은 해시 접미사로 고유 `root_label`(절대 경로 미포함)을 받고, 같은 `session` UUID라도 내부 `root_key`로 분리됨을 확인.
  4. `test_multiple_explicit_roots_and_dedup_and_missing_error`: `--root A --root B --root A` 중복 제거·합산 + 존재하지 않는 `--root` 1개 포함 시 실패(`SystemExit`) + `git` 미호출 확인.
  5. `test_json_alias_guard_covers_all_roots`: 두 번째 `--root` 안의 `.jsonl` 경로를 `--json`에 넘기면 덮어쓰기 전에 거부 확인.
  6. 기존 테스트 11건 전부 무수정 통과.

### 단계 5 — (Phase 2, B5=(a) 시 별도 브랜치) 보호 문서 문구 정합화

- `docs/RULES/SUBAGENTS.md:41`: `tools/agent-relay.ps1` 노력 기본값 설명을 "`-Role review` 기본 `high`, `-Role ask` 기본 `medium`"으로 갱신.
- `docs/RULES/SUBAGENTS.md:201`: `tools/agy-run.ps1 -Resume` 대조 항목에 "모델" 추가.
- `docs/RULES/BRANCHING.md:67`: `tools/harness-cost.py`의 `--all-worktrees`·복수 `--root` 옵션 안내 1줄 추가.
- `docs/RULES/BRANCHING.md:78`: "(반대 방향 확인은 두 스크립트를 고치는 묶음 B)"를 단순 "구현 완료"가 아니라 "기존 예약 기록이 있으면 거부하지만, 동시 시작 직렬화는 보장하지 않는다(완전 직렬화는 `tools/sub-launch.ps1` 보호 파일 별도 합의)"로 갱신해 3-1의 TOCTOU 경합 한계를 유지한다.

---

## 3. 위험 및 검증 기준

### 3-1. 보호 파일 접촉 여부 및 분리 전략

- **보호 하네스 파일 목록 (`docs/RULES/SUBAGENTS.md:181`)**: `CLAUDE.md`, `AGENTS.md`, `.claude/settings*.json`, `.claude/agents/`, `.codex/`, `.agents/`, `tools/hooks/`, `tools/sub-launch.ps1`, `docs/RULES/`.
- **Phase 1 대상 파일 6개**(`tools/agent-relay.ps1`, `tools/agy-run.ps1`, `tools/harness-cost.py`, `tools/test_harness_cost.py`, `docs/DECISIONS.md`, `docs/HANDOFF.md`)는 **모두 보호 하네스 목록 밖**이다(`CLAUDE.md` §9-2:314-316에 따라 기능 브랜치 병합 전에 `HANDOFF`를 고치고, TOCTOU 한계·검증 기록도 Phase 1 완료 시 `DECISIONS`에 남긴다).
  - `tools/hooks/sparse-cone.ps1`을 수정하지 않고 dot-source + `Split-Path -Parent (Get-DispatchRecordPath $repoRoot)`로 경로를 얻는다.
  - `tools/sub-launch.ps1`을 수정하지 않는다.
- **남는 경합 한계(TOCTOU)**: `tools/sub-launch.ps1:80`이 뮤텍스 존재를 확인한 직후 `:94-157`의 git·파견문 검사를 수행하는 구간(구체 소요 시간은 측정하지 않아 **확인 못 했다**, `CLAUDE.md` §4-1)에 `agent-relay.ps1` 또는 `agy-run.ps1`이 뮤텍스를 잡고 `:186` `CreateNew` 직전에 디렉터리를 통과하면 동시에 시작될 여지가 이론상 남는다. 이를 완전히 닫으려면 `sub-launch.ps1`(보호 파일)이 예약 파일 생성까지 뮤텍스를 잡아야 하므로, 묶음 B에서는 이 한계를 Phase 1 완료 시 `docs/DECISIONS.md`에 명시하고 필요 시 별도 보호 파일 합의로 다룬다.
- **Phase 2 대상 파일 2개**(`docs/RULES/SUBAGENTS.md`, `docs/RULES/BRANCHING.md`, 필요 시 Phase 2 완료 기록으로 `docs/DECISIONS.md`·`docs/HANDOFF.md`)는 **보호 파일**을 포함한다. `tools/hooks/guard.ps1`이 Antigravity·Codex의 보호 파일 편집을 `deny`하므로, Phase 2는 **Claude 세션**에서 사용자 명시 승인 + 구현하지 않은 모델(Codex)의 독립 검토로 별도 처리한다(`docs/RULES/SUBAGENTS.md` §7-6).

### 3-2. 위험 요소

1. **B1=(a)의 운영상 제약**: 열린 파견 기록이 1건이라도 있으면 모든 트리의 `agent-relay`·`agy-run`을 차단하므로 다음 세 가지 운영상 영향이 생긴다.
   - ① 서브 세션 작업의 병합 전 `agent-relay -Role review`를 돌리려면 먼저 해당 파견을 `tools/sub-launch.ps1 -Close -Ended`로 닫아야 한다(다른 트리에 열린 파견이 1건만 있어도 차단).
   - ② 리뷰 결과 `NEEDS_FIX` → 서브 수정 → 재검토 왕복 시 매번 파견을 닫고 다시 띄워야 한다.
   - ③ `orca` 실행 실패(`exit 13`)로 파견 기록이 남으면(`docs/RULES/BRANCHING.md:71`) 수동으로 닫기 전까지 모든 트리의 `agent-relay`·`agy-run`이 차단된다.
2. **B5=(a) 시 규칙 문서와 코드의 일시 불일치**: Phase 1을 먼저 `dev`에 병합하면 Phase 2 병합 전까지 `docs/RULES/SUBAGENTS.md:41`·`:201` 및 `docs/RULES/BRANCHING.md:67`·`:78`의 문구와 실제 코드 동작이 일시적으로 어긋난다. 이를 줄이기 위해 **병합 순서는 Phase 1 병합 직후 Phase 2를 연달아 병합**한다(불일치 기간 자체를 없애려면 B5=(b) 선택).
3. **PowerShell 5.1 인코딩·줄바꿈**: `tools/agent-relay.ps1:28`과 `tools/agy-run.ps1:32`는 **UTF-8 with BOM**(CRLF)으로 저장해야 Windows PowerShell 5.1에서 한글 리터럴이 깨지지 않는다. 편집 후 BOM 유무와 `[System.Management.Automation.Language.Parser]::ParseFile` 문법 검사를 반드시 확인한다.
4. **부속 파일 오탐**: `%LOCALAPPDATA%\protoharness\sub-dispatch\`에는 `.json` 외에 `.json.prompt.md`, `.json.launch.txt`가 함께 놓인다(`sub-launch.ps1:164,184`). 필터가 `.json*`로 넓으면 오탐이 생기므로 정확히 `.json`으로 끝나는 파일만 열린 파견으로 본다.
5. **`agy-run.ps1 -Resume`의 `resumed.txt` 소모**: 모델 대조가 `resumed.txt` 생성(`:331`) 뒤에 오면 오타 1회로 재개 슬롯이 영구 소진된다. 반드시 `:330` 이전에 배치하고 테스트로 `resumed.txt` 미생성을 검증한다.
6. **`harness-cost.py`의 `default_root()` 및 `--root` 호환성**: 기존 테스트 11건 중 `default_root()` 반환 타입(str)과 단일 `--root`의 `git` 미호출 계약을 깨뜨리지 않아야 한다.

### 3-3. 검증 방법 (`CLAUDE.md` §9-2 문서 검증 + 도구 실실행)

Phase 1·2 모두 `Assets/`·`Packages/`·`ProjectSettings/`에 닿지 않으므로 Unity 컴파일·PlayMode 테스트 대신 `CLAUDE.md` §9-2 **문서 검증 + 도구 실제 실행 결과**를 병합 보고에 붙인다(`docs/RULES/SUBAGENTS.md:105` — Tier 표 대상 외).

> **중요 (`docs/RULES/BRANCHING.md:78` 충돌 해소)**: Orca 서브 세션이 Phase 1을 구현하는 동안에는 서브 자신의 파견이 열려 있으므로, 서브 세션 안에서 `agent-relay`·`agy-run`을 실행하면 `BRANCHING.md:78`("열린 파견이 있는 동안 돌리지 않는다")과 충돌한다. 따라서 서브 세션은 코드·테스트 작성, 문법/BOM 확인, `test_harness_cost.py` 실행까지만 수행하고 커밋하며, **실제 `agent-relay`·`agy-run` 실행 검증(아래 3·4항)은 서브 파견을 `-Close -Ended`로 닫은 뒤 메인 세션이 수행한다.**

1. **비-Unity 범위 증거**: `git diff --name-only dev...HEAD` 전체 출력(`Assets/`·`Packages/`·`ProjectSettings/` 0건).
2. **`tools/harness-cost.py` 단위 테스트**: `python -I tools/test_harness_cost.py` 전체 통과(기존 11건 + 신규 5건). 실제 저장소에서 `python -I tools/harness-cost.py --since 2026-12-01` 및 `--all-worktrees` 실행 결과 확인(세션 기록이 없는 환경이면 그 사실을 원문으로 보고).
3. **`tools/agent-relay.ps1` 실실행 검증 (서브 파견 `-Close -Ended` 후 메인 세션 수행)**:
   - 문법 검사(`Parser::ParseFile`) 에러 0 + UTF-8 BOM 확인(서브 세션에서 사전 확인 가능).
   - **환경 격리**: `tools/agent-relay.ps1:811`이 호출하는 `[System.IO.Path]::GetTempPath()`는 Windows에서 `TMP`가 `TEMP`보다 우선하므로, 테스트 프로세스에서 `LOCALAPPDATA`와 함께 **`TEMP`와 `TMP`를 모두** 임시 스크래치 폴더로 설정하고 실행 전 `[System.IO.Path]::GetTempPath()` 해석 경로가 해당 스크래치 폴더임을 확인한다.
   - 격리된 환경에서 다음 항목을 검증한다:
     - 열린 파견 `.json` 1건 존재 시 `exit 2`, 산출물 폴더 미생성, stderr에 파견 정보와 `-Close -Ended` 안내 출력 확인.
     - `.json.prompt.md`·`.json.launch.txt`만 있을 때는 오탐하지 않음 확인.
     - 모의 `claude.cmd`(PATH 선두 주입)로 `-Role review`(생략 → `--effort high`, `result.json` `effort == "high"`, 콘솔 `effort=high`), `-Role ask`(생략 → `--effort medium`, `result.json` `effort == "medium"`), `-Role review -Effort low`(명시 → `--effort low`, `result.json` `effort == "low"`) 3건 검증.
4. **`tools/agy-run.ps1` 실실행 검증 (서브 파견 `-Close -Ended` 후 메인 세션 수행)**:
   - 문법 검사(`Parser::ParseFile`) 에러 0 + UTF-8 BOM 확인(서브 세션에서 사전 확인 가능).
   - **실실행 전제 조건 및 환경 격리**: `tools/agy-run.ps1:257-258`은 `agy` 실행 파일이 PATH에 있어야 통과하고, `:262-266`은 지시서 파일에 `승인: <...>` 및 현재 브랜치와 일치하는 `브랜치: <이름>` 헤더가 있어야 뮤텍스·열린 파견·`-Resume` 검사(`:303-337`)에 도달한다. 또한 `:297`이 쓰는 `[System.IO.Path]::GetTempPath()`는 Windows에서 `TMP`가 `TEMP`보다 우선하므로, 테스트 프로세스에서 `LOCALAPPDATA`·`TEMP`·`TMP`를 모두 임시 스크래치 폴더로 설정하고 실행 전 `[System.IO.Path]::GetTempPath()` 해석 경로를 확인한다. `agy`가 PATH에 없거나 실제 `agy`를 호출하지 않고 모의 실행이 필요할 때는 **모의 `agy.cmd`를 임시 폴더에 두고 PATH 선두에 주입**한다.
   - 격리된 임시 `LOCALAPPDATA`에 열린 파견 `.json` 존재 시 `exit 2`, `runDir`·`resumed.txt` 미생성 확인.
   - 격리된 임시 `<GetTempPath>\protoharness-agy-run\<prevRunId>\result.json` 선행 픽스처로 `-Resume` 검증:
     - **선행 픽스처 유효성 전제**: `tools/agy-run.ps1:318-327`에서 모델 검사 전에 다른 필드(`exitCode`, `repo`, `role`, `branch`, `allow`, `approval`, `round`, `conversationId`) 불일치/오류로도 `exit 2`가 나므로, 두 음성 테스트의 선행 `result.json` 픽스처는 **모델 외 모든 필드가 현재 호출과 일치하고 유효해야 한다**.
     - 음성 테스트 ① `model` 불일치(`prev.model: gemini-4-neon-medium` vs `-Model gemini-4-neon-high`) → `exit 2`, `resumed.txt` 미생성, `runDir` 미생성, **stderr의 모델 불일치 전용 진단 문구** 단언.
     - 음성 테스트 ② `prev.model` 누락/빈 값 → `exit 2`, `resumed.txt` 미생성, `runDir` 미생성, **stderr의 모델 누락 전용 진단 문구** 단언.
     - 양성 대조군: **같은 선행 픽스처**에 일치하는 `-Model`을 주고(모의 `agy.cmd` 사용) 모델 가드를 통과해 `resumed.txt` 생성 및 모의 실행 경로에 도달함을 확인한다(실제 `agy` 호출은 사용자 승인 시 1회 실측 — 미실측 시 "확인 못 했다"고 명시).
5. **문서 검증 (`CLAUDE.md` §9-2)**: Phase 2에서 수정한 `§` 참조가 모두 `CLAUDE.md`·`docs/RULES/` 제목으로 해석됨을 확인.
6. **독립 교차 검토 (`docs/RULES/SUBAGENTS.md` §7-6, `CLAUDE.md` §9-2)**:
   - Phase 1 (B6=(a)): `구현: antigravity` → 서브 파견을 `-Close -Ended`로 닫아 기록을 지우기 전에 파견 기록의 `startHead`와 서브 최종 SHA를 확보한 뒤(`docs/RULES/BRANCHING.md:82`), 파견을 닫고 기능 브랜치(`feature/orca-bundle-b`) 체크아웃에서 `tools/agent-relay.ps1 -Role review -Base <startHead> -RunId <고유ID> -Model claude-opus-5-5 -Effort high`로 `검토: claude`를 실행한다(`-RunId` 필수, `tools/agent-relay.ps1:771-775`). 병합 직전에 브랜치 HEAD가 검토된 최종 SHA와 일치함을 확인한다(`docs/RULES/BRANCHING.md:82`).
   - Phase 2 (보호 파일, B6=(a)): `구현: claude` → `검토: codex` + **사용자 명시 승인**.

---

## 4. 합의 요청서 (§3-2)

```text
목표:        Orca 묶음 B 4건(agent-relay·agy-run 의 열린 Orca 파견 거부, agent-relay review 노력 기본값 high 및 result.json/콘솔 기록, agy-run -Resume 모델 대조, harness-cost.py 워크트리 합산 옵션 및 회귀 테스트)을 구현한다.
건드릴 것:
  [Phase 1 — 비보호 tools/·문서 브랜치, feature/orca-bundle-b]
  - tools/agent-relay.ps1:5, 46-47, 764-815, 865, 911-939, 962 (열린 파견 거부, review 기본 effort high, result.json·콘솔 effort 기록)
  - tools/agy-run.ps1:303-337, 453 (열린 파견 거부, -Resume 모델 일치 대조, 콘솔 model 출력)
  - tools/harness-cost.py:88-110, 508-616, 670-674, 727-730 (--all-worktrees 및 복수 --root 합산, root_label 기록)
  - tools/test_harness_cost.py (워크트리 합산·git 실패 종료·같은 basename 충돌·복수 --root·--json 겹침 회귀 테스트 5건 추가)
  - docs/DECISIONS.md, docs/HANDOFF.md (Phase 1 결정·검증·TOCTOU 한계 기록 및 병합 전 HANDOFF 갱신, CLAUDE.md §9-2:314-316)
  [Phase 2 — 보호 문서 정합화, B5=(a) 별도 브랜치 docs/orca-bundle-b-rules (Phase 1 병합 직후 연달아 병합)]
  - docs/RULES/SUBAGENTS.md:41, 201 (agent-relay effort 기본값·agy-run -Resume 모델 대조 문구 반영)
  - docs/RULES/BRANCHING.md:67, 78 (harness-cost.py 워크트리 옵션·열린 파견 반대 방향 확인 반영 및 동시 시작 직렬화 미보장 TOCTOU 한계 유지)
  - (필요 시) docs/DECISIONS.md, docs/HANDOFF.md (Phase 2 보호 문서 완료 기록 및 묶음 B 최종 항목 정리)
새로 만들 것: 없음
검증 방법:
  1) git diff --name-only dev...HEAD 전체 출력 (Assets/·Packages/·ProjectSettings/ 0건)
  2) python -I tools/test_harness_cost.py 전체 통과 (기존 11건 + 신규 5건) 및 실제 저장소 실행 출력
  3) PowerShell 5.1 문법 검사 + UTF-8 BOM 확인 (agent-relay.ps1, agy-run.ps1)
  4) 실제 agent-relay·agy-run 실행 검증은 서브 파견을 -Close -Ended 로 닫은 뒤 메인 세션이 수행(docs/RULES/BRANCHING.md:78 준수): 임시 스크래치 폴더로 LOCALAPPDATA 및 TEMP·TMP 를 모두 설정하고 실행 전 [System.IO.Path]::GetTempPath() 해석 경로를 확인(agent-relay.ps1:811, agy-run.ps1:297 — Windows에서 TMP 우선), 지시서 헤더(승인:·브랜치:, agy-run.ps1:262-266), 모의 claude.cmd·agy.cmd(PATH 선두 주입, agy-run.ps1:257-258), 모델 외 모든 필드가 유효한 -Resume 선행 픽스처로 거부(exit 2)·모델 전용 stderr 단언·일치 모델 양성 대조군·노력 분기·result.json 스키마·resumed.txt 미생성 실실행 결과 첨부
  5) Phase 2: CLAUDE.md §9-2 문서 검증 (§ 참조 전수 해석) + 독립 교차 검토(§7-6) + 보호 파일 사용자 승인
안 하는 것:  tools/sub-launch.ps1·tools/hooks/sparse-cone.ps1·tools/hooks/guard.ps1 수정(TOCTOU 완전 차단은 별도 합의),
             구현 병렬 2단계, 비-sparse Orca 트리(nautilus·ridgehead) 정리, Assets/·Unity 에디터·MCP 작업
배정:
  - Phase 1 (비보호 tools/·DECISIONS·HANDOFF): Antigravity 서브 세션 / gemini-4-neon-medium / medium / 브랜치 feature/orca-bundle-b (sparse 트리) / 쓰기 범위: tools/agent-relay.ps1, tools/agy-run.ps1, tools/harness-cost.py, tools/test_harness_cost.py, docs/DECISIONS.md, docs/HANDOFF.md / 커밋 허용 (실제 agent-relay·agy-run 실행 검증은 서브 파견 -Close -Ended 후 메인 세션 수행) / 독립 검토: Claude (-Close -Ended 전 startHead·최종 SHA 확보 → 닫기 → 기능 브랜치 체크아웃에서 agent-relay -Role review -Base <startHead> -RunId <고유ID> -Model claude-opus-5-5 -Effort high, 병합 전 검토 SHA 일치 확인)
  - Phase 2 (보호 docs/RULES/ 및 필요 시 Phase 2 완료 기록): Claude 서브 세션 / claude-opus-5-5 / medium / 브랜치 docs/orca-bundle-b-rules (sparse 트리) / 쓰기 범위: docs/RULES/SUBAGENTS.md, docs/RULES/BRANCHING.md (필요 시 docs/DECISIONS.md, docs/HANDOFF.md) / 커밋 허용 / 독립 검토: Codex + 사용자 승인(§7-6)
```
