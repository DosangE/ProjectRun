# Orca 메인 + sparse 서브 세션 병렬 개발 · 작업별 모델·노력 배정 (§3-2 합의 요청서 초안, v4 — 본문은 v3, Codex v3 반박에 따른 변경은 9절이 우선)

> 2026-12-02 · 브랜치 `docs/orca-model-routing` (§9-4 sparse, 기준 `dev` `6c4e4ce`). 원 지시서: 메인 체크아웃의 `docs/projectrun_model_routing_task.md`(추적 안 됨).
> 설계 검토: Antigravity `agy-run -Role ask -Model gemini-4-neon-high` RunId `routing-plan-1` (exit 12 — 실행 중 다른 워크트리의 ref 변경).
> 계획 반박: Codex `adversarial-review --model gpt-6.2-sol` on v1 → `needs-attention` (high 7 · medium 1). v3 는 사용자 지시(2026-12-02 "orca에서 메인 세션에서 진행하는동안 sub로 워크트리(sparse트리)로 작업")로 **Orca 전체 체크아웃(v1·v2 의 ⓑ)을 버리고 §9-4 sparse 트리를 서브 세션 자리로 쓴다.** 반박의 처리는 7절.

> **사용자 결정 (2026-12-02, "추천대로 가+나 / 1. ㅇㅇ … 5. ㅇㅇ / 반박리뷰도 새로 진행")**: Q0 (가+나), Q1~Q5 추천안. 적용함: Q4 (`externalWorktreeVisibility: show`). 구현 승인은 v3 반박·답을 붙인 뒤 받는다(§7-5).

## 0. 구조

```
메인 체크아웃 (Unity 에디터 1개, MCP)     ← Orca 메인 세션. Unity 작업은 여기서만, 직렬
 ├ ProtoHarness-wt/<이름>  (§9-4 sparse)  ← Orca 서브 세션 (claude·antigravity·codex)
 └ ProtoHarness-wt/<이름>  (§9-4 sparse)  ← Orca 서브 세션
```

- 사용자 목적: 메인을 Claude 로 두고, **Claude 토큰을 아끼려고** 서브 세션을 병렬로 돌린다 (사용자 2026-12-02).
- 확인한 사실 (2026-12-02):
  - Orca 는 git 으로 만든 sparse 트리를 인식한다: `orca worktree show --worktree path:…/ProtoHarness-wt/orca-model-routing` → `isSparse: true`, `isMainWorktree: false`.
  - `orca agent installed` → `claude`·`codex`·`antigravity`·`copilot`.
  - `orca agent launch --agent <id> --worktree <선택자> [--prompt] [--model <id> [--effort]]` 가 있는 워크트리에 세션을 띄운다(`--help`). 실제로 띄워 보지는 않았다.
- Orca 의 `orca worktree create` 는 전체 체크아웃을 만든다(`nautilus` 실측: 556 MB, "not sparse"). 이 저장소에서는 쓰지 않는다.

## 1. 이미 정한 것 (사용자 2026-12-02)

| # | 결정 | 사용자 말 |
|---|---|---|
| D1 | `unity-explorer`·`unity-implementer`·`unity-verifier` `effort: medium`. Tier 1 경로·공개 API 에 닿으면 파견 때 `effort: high`. 2026-10-10 "모두 high"(`docs/archive/DECISIONS-2026-10.md:1804`) 개정. 호출별 `effort` 가 frontmatter 를 이긴다(`code.claude.com/docs/en/sub-agents`, v2.1.292+, 이 PC 2.1.334) | "추천대로" |
| D2 | Antigravity 는 별도 세션(Orca)으로 병렬. Claude 의 `agy-run` 자동 호출 경로는 닫은 채 | "'나'를 원한다" |
| D3 | 서브 세션은 §9-4 sparse 트리에서 (v2 의 Orca 전체 체크아웃 ⓑ 를 대체) | "sub로 워크트리(sparse트리…)로 작업" |
| D4 | 도구 보강(5절 묶음 B)은 별도 브랜치 | "B 추천 받아들이겠다" |
| D5 | 병렬 브랜치의 `HANDOFF.md`·`DECISIONS.md` 충돌은 §9-4 4 대로 최신 `dev` 를 기능 브랜치에 먼저 병합해 푼다 | "해법대로" |
| D6 | 트리 위치는 `git worktree list` 로 본다(Orca 표시 아님 — 2026-12-02 Orca 가 메인을 `refs/heads/dev` 로 표시, git 은 `feature/ui-visual-fixes`). 다 쓴 서브 트리는 지운다 | "이것도 명시해줘", "다쓰면 지우겠다" |
| D7 | 메인 Claude 가 배정표대로 서브 세션을 직접 띄운다 | "에이전트 보낼때 자동화를 희망" |

## 2. 서브 세션이 하는 것 / 못 하는 것

sparse 트리에는 `Assets/`·`Packages/`·`ProjectSettings/`·`art-src/` 가 **디스크에 없다.** 그래서 Unity 쓰기·에디터 자동 실행 코드·테스트 증거 문제(Codex F4~F6)가 서브 쪽에서는 생기지 않는다.

| 한다 | 못 한다 (메인 세션 몫) |
|---|---|
| 조사(코드는 `git show dev:<경로>`·`git grep -n <패턴> dev -- Assets/` 로 읽는다 — 메인 트리는 다른 브랜치라 그 파일을 읽지 않는다), 설계·요청서(`docs/PROPOSAL_*`), 기획 초안, 외부 조사(출처 URL), 다른 브랜치 리뷰(`git diff`), 하네스·`tools/`·`docs/` 변경, 아트 요청서 | `Assets/` 구현, Unity 컴파일·테스트·MCP, Blender, `select-tests.ps1`·`reindex.ps1`·`test-runs.ps1`(§9-4 1) |

토큰 분산: 메인(Claude)은 Unity 구현·검증에 집중하고, 조사·설계·리뷰·문서 같은 읽기 위주의 큰 작업을 서브(주로 antigravity·codex)가 맡는다. 서브는 Claude 일 수도 있다(그때는 토큰 분산이 아니라 병렬화).

## 3. 서브 세션 한 번의 흐름 (§9-4 에 더함)

1. **배정**: 메인이 착수 줄에 `병렬 후보: <에이전트>/<모델>` 을 적고, §3-2 요청서의 `배정:` 줄(세션별 에이전트·모델·노력·브랜치·쓰기 범위·커밋 허용 여부)로 계획과 함께 승인받는다.
2. **트리**: 메인이 §9-4 3 절차로 sparse 트리와 브랜치(§9-1 이름, `dev` 에서)를 만든다 — git 명령을 하나씩 셸로(훅이 판정).
3. **파견문**: scratchpad 에 쓴다. `승인:`·`브랜치:` 줄(§3-4), 경로·범위·판정 기준·안 할 것(§7-4), 서브 규칙(위 2절, MCP 금지, 메인 트리 경로를 읽거나 쓰지 않음, 끝나면 `SUB-STATUS: done|question|blocked` 한 줄).
4. **띄우기**: `orca agent launch --agent <id> --worktree path:<트리> --model <id> [--effort <수준>] --prompt "<파견문 경로>를 읽고 수행"`. 모델: antigravity `gemini-4-neon-medium|high`, codex `gpt-6.2-sol`, claude 는 `claude-opus-5-5`.
5. **결과**: 메인이 `orca agent read` 로 끝을 확인하고, 서브 트리의 diff 를 읽는다(§7-4 — 믿지 않고 확인). 교차 검토는 §7-6 표대로(서브가 antigravity 면 Claude 가 검토).
6. **커밋·병합**: 커밋은 `배정:` 줄이 허용했을 때만 서브가 하고, 아니면 메인이 사용자 지시로. 병합은 사용자가 시킬 때 §9-4 4(메인이 기능 브랜치를 잡고 있으면 경우 B: 서브 트리에서 `dev` 로 전환해 병합).
7. **지우기**: 병합(또는 폐기 승인) 뒤 §9-4 4 "지울 때" 대로. 보고 끝에 지우기를 권한다(D6).

동시에 지키는 것: 서브가 돌 때 `agy-run` 은 쓰지 않는다(모든 트리 동결 — `SUBAGENTS.md` §7-6). `agent-relay` 는 잠금이 하나라 트리 사이에서도 한 번에 하나. 한 트리에 쓰는 세션은 하나.

## 4. 묶음 A — 변경 (이 요청서 승인 뒤, 이 브랜치)

| 파일 | 변경 |
|---|---|
| `CLAUDE.md` | 맨 위 표에 §7-0 행. §0 Git 에 "Orca 새 워크트리는 §9-4 7 의 설정 스크립트가 sparse 로 바꾸는 경로로만 쓴다(Q0 가)" — 일반 `git worktree add`·`sparse-checkout` 금지는 그대로, 예외는 그 스크립트 하나. §3-2 형식에 `배정:` 줄. §7-3 에 착수 한 줄 `분류 → 대상 → 에이전트 / 모델 / 노력` (High 면 이유, 병렬 후보)과 자동 vs 승인 경계(자동 = 현행 병합 전 리뷰 2종 + 메인 직접 조사; 서브 세션은 `배정:` 승인으로) |
| `docs/RULES/SUBAGENTS.md` | §7-0 신설: 배정표(원 지시서 8행 + `unity-reviewer` 체크리스트 행 분리), High 올림 기준(Tier 1 경로·공개 API, 사전 판정이라 30줄 문턱 없음, 착수 뒤 닿으면 §3-3), 메인 세션 노력은 세션 설정, 실행 인자(`agy-run -Model gemini-4-neon-medium|high`, `agent-relay -Model claude-opus-5-5 -Effort high`, Codex `adversarial-review --model gpt-6.2-sol` — `--effort` 없음, config 값), 서브 세션 파견문 형식. §7-1 노력 열. §7-6 "쓰는 곳"에 "Orca 서브 세션(§9-4)" 행과 `agy-run` 과의 차이 |
| `docs/RULES/BRANCHING.md` | §9-4 에 6 "Orca 서브 세션" 추가 — 위 3절 흐름, 2절 범위, D6. §9-4 7 "Orca 로 만든 트리" — Q0 (가): Orca 가 만든 직후 설정 스크립트가 sparse 로 바꾸고 §9-4 3 의 검사(목록 일치·금지 폴더 없음)를 같이 한다, 실패하면 에이전트를 띄우지 않고 그 트리를 쓰지 않는다. 허용 경로 목록은 §9-4 1 그대로(복사하지 않음) |
| `tools/orca-setup.ps1` (새) | Orca 설정 스크립트(Q0 가). 대상이 메인이 아닌 linked 트리이고 깨끗한지 확인 → `git sparse-checkout init --cone` → `set docs tools .claude .codex .agents` → 목록·금지 폴더 검사, 단계마다 종료 코드. 메인 트리나 변경이 있는 트리에서는 아무것도 하지 않고 실패. Orca 앱 설정(사용자): 설정 스크립트 = 이 파일, 에이전트는 설정이 끝난 뒤 시작(`setupAgentStartupPolicy` — 값 이름은 확인 못 함), 기존 `pnpm install` 제거 |
| `.claude/agents/unity-explorer.md` · `unity-implementer.md` · `unity-verifier.md` | `effort: medium` (D1) |
| `.claude/settings.json` | PreToolUse 매처에 `mcp__unity-mcp__.*|mcp__UnityMCP__.*|mcp__blender__.*` → `guard.ps1`. 두 Unity 서버 이름이 다 있다(`~/.claude.json`) |
| `tools/hooks/guard.ps1` | 세션 폴더가 메인 트리(`Get-WorktreeRoots` 첫 항목)가 아니면 Unity·Blender MCP 호출 deny |
| `AGENTS.md` | Codex·Antigravity 절: Orca 서브 세션 규칙 입구(§9-4 6·§7-0). Codex 훅(`Bash|apply_patch`)·agy 훅(`run_command|edit_file|write_file`)은 MCP 를 못 본다 → 서브에서 Unity·Blender MCP 를 부르지 않는다. `Assisted-by: Antigravity (<모델>)` |
| `docs/DECISIONS.md` · `docs/HANDOFF.md` | 결정 기록(v1·v2 의 ⓑ 를 버린 이유 포함), HANDOFF ⓐ~ⓓ |

## 5. 묶음 B — 별도 브랜치 (범위 아님)

`agent-relay.ps1`: review 기본 노력 high + `result.json` 에 `effort` 기록. `agy-run.ps1`: `-Resume` 때 `-Model` 일치 검사. `harness-cost.py`: 서브 트리 세션 폴더(`~/.claude/projects/C--Users-User-Desktop-PCUBE-ProtoHarness-wt-*`) 합산 — 지금 `:109` 는 메인 경로만.

## 6. 검증 방법

- 문서 검증(§9-2): 바뀐 `§` 참조가 제목으로 풀린다. `tools/sync-agents.ps1 -Check`, `git diff -- .codex` 의도한 것만.
- 훅 실측(실행 결과 필수): `guard.ps1` 에 PreToolUse JSON 을 넣어 {메인 경로, sparse 트리 경로} × {`mcp__unity-mcp__Unity_RunCommand`, `mcp__UnityMCP__read_console`, `mcp__blender__look`, 일반 Edit} 판정표.
- `orca-setup.ps1` 실측: Orca 로 새 워크트리 1개를 만들어 설정 스크립트가 sparse 로 바꾸는지(`git sparse-checkout list`, 금지 폴더 없음, `orca worktree show` → `isSparse: true`), 메인 트리 경로를 주면 거부하는지, 에이전트가 설정 전에 시작하지 않는지.
- 실세션 시범 1회(사용자 승인 뒤): 이 sparse 트리에 `orca agent launch --agent antigravity --model gemini-4-neon-medium` 으로 읽기 전용 과제 1건. 확인할 것 — 세션이 그 트리에서 뜨는지, 모델 ID 를 받는지, `.agents/hooks.json` 훅이 도는지, `orca agent read` 로 결과를 읽는지. Claude 서브 1회로 MCP deny 확인.
- 사례 6개(원 지시서)를 §7-0 으로 읽기 전용 재판정.
- 교차 검토: 하네스 파일이라 구현(claude) 아닌 codex 의 구현 후 리뷰 + 사용자 승인 (§7-6).

## 7. Codex 반박(v1)의 처리

| # | 반박 요지 | v3 |
|---|---|---|
| F1 | 셸·자식 프로세스의 다른 트리 쓰기를 못 잡는다 | sparse 트리에도 있던 한계(§9-4 5). 서브 쓰기 범위가 비-Unity 라 커밋 전·병합 전 diff 검사(§9-4 4)로 잡는다 |
| F2 | MCP 매처 누락(`UnityMCP`), Codex·agy 훅은 MCP 를 못 본다 | 두 이름을 매처에. Codex·agy 서브는 규칙 + 도구 승인 거절. 런처에서 숨기는 방법은 확인 못 함 |
| F3 | pre-commit 설치·`-n` 우회 | 서브에 `Assets/` 가 없어 pre-commit 을 두지 않는다 |
| F4·F5·F6 | `.cs` 자동 실행 코드, 코드 브랜치 통합 검증, 테스트 증거 연결 | 서브가 `Assets/` 를 쓰지 않으므로 해당 없음. `Assets/` 구현은 메인 세션 직렬 그대로 |
| F7 | 일괄 승인으로 세션별 실행 계약이 보존되지 않는다 | `배정:` 줄에 세션별 쓰기 범위·커밋 허용을 넣고, 파견문 형식(3절 3)을 §7-0 에 둔다. Codex 서브는 읽기 전용만(쓰기 계약은 `codex-unity.ps1 -Write` 그대로) |
| F8 | §0 Git 과 전체 체크아웃 충돌, 허용 목록 이중화 | 전체 체크아웃을 계속 쓰지는 않는다. Q0 (가) 를 위해 §0 Git 에 예외 하나(`orca-setup.ps1` 이 바로 sparse 로 바꾸는 경로). 허용 목록은 §9-4 1 한 곳 |

## 8. 사용자가 정할 것

| # | 질문 | 추천 |
|---|---|---|
| Q0 | 서브 트리를 누가 어떻게 만드나 — **(가)** Orca 의 새 워크트리 기능(앱 버튼·`orca worktree create`)으로 만들고, Orca 설정 스크립트가 만든 직후 그 트리를 sparse 로 바꾼다(`tools/orca-setup.ps1` 새로, §0 의 sparse-checkout 금지에 이 경로 예외 추가, Orca `setupAgentStartupPolicy` 를 설정 끝난 뒤 에이전트 시작으로) · **(나)** 메인 Claude(또는 사용자)가 §9-4 절차로 만들고 Orca 는 표시·세션 띄우기만 · **(가+나)** 손으로는 (가), 자동 파견은 (나) | **(가+나)**. (가) 는 Orca 쓰던 방식 그대로지만 처음에 전체(556 MB, LFS 포함)를 꺼냈다가 지우는 시간이 들고, 설정 스크립트가 어떤 셸·순서로 도는지 확인 못 했다 — 시범 1회로 확인. (나) 는 규칙 변경 없이 지금 된다 |
| Q1 | 서브 세션 자동 파견(D7)을 이번에 켤지 | 예 — 서브가 Unity 를 못 건드려 위험이 작다. 시범 1회(6절) 통과가 조건 |
| Q2 | 서브의 커밋 | `배정:` 줄에 허용을 적은 세션만 서브가 자기 브랜치에 커밋. 병합·푸시는 계속 사용자 지시 |
| Q3 | Codex 서브는 읽기 전용(조사·리뷰)만 | 예 (§7-5 쓰기 계약 유지) |
| Q4 | Orca 사이드바에 git 으로 만든 트리 표시(`orca repo set --external-worktree-visibility show`) | 예 — 서브 세션을 눈으로 본다. Orca 설정만 바뀜 |
| Q5 | 이미 있는 Orca 전체 체크아웃 `nautilus`(이 세션이 도는 곳, 변경 없음)·`ridgehead` | 이 세션이 끝난 뒤 지운다. `ridgehead` 는 그 세션의 작업 상태를 먼저 본다 |

## 9. Codex 반박(v3)과 답 → v4 변경

Codex `adversarial-review --model gpt-6.2-sol` on v3 → `needs-attention` (high 5 · medium 3). 인용 줄 대조: `guard.ps1:631-638` 커밋은 `main`/`dev` 만 거부, `:416` cone 목록이 guard 안에 따로 있음, `:87-113` 다른 트리 편집은 보호 파일만 판정 — 모두 맞다.

| # | 반박 요지 | 답 (v4) |
|---|---|---|
| G1 high | Q0 (가) 는 전체 체크아웃 뒤에야 검사하고, 실패·취소·느린 설정 때 세션이 시작될 수 있다 | 수용. **(나) 를 먼저 쓰고, (가) 는 시범을 통과한 뒤 켠다.** 시범 통과 조건: 느린 설정·전환 실패·취소·재시도에서 에이전트가 시작되지 않고, 실패한 트리는 상태를 보고한 채 쓰지 않는다. 그 전에는 Orca "새 워크트리" 를 이 저장소에서 쓰지 않는다 |
| G2 high | §0 예외가 Orca 생성 자체와 스크립트 안 git 을 통제하지 못하고, "깨끗한 linked 트리" 로는 방금 만든 트리인지 모른다 | 수용. 설정 스크립트는 대상 저장소·등록 루트·브랜치·기준 SHA(=`dev`)·HEAD 일치, git 환경 재지정(`GIT_*`) 없음, 미추적·무시 파일 없음을 확인한 뒤에만 바꾼다. 다른 linked 트리·기존 트리를 주면 거부하는 시험을 넣는다. §0 에는 §9-4 7 참조 한 줄만 둔다 |
| G3 high | Orca 로 띄운 세션은 기존 래퍼의 읽기 전용·MCP 차단을 받지 않는다 | 수용. **파견 래퍼 `tools/sub-launch.ps1`(새, 하네스 보호 목록에 추가)** 이 `orca agent launch` 를 감싼다: 파견문의 `승인:`·`브랜치:`·허용 경로·커밋 허용·대상 SHA 줄, 트리가 sparse 이고 브랜치가 일치하는지 확인 후에만 띄운다. Codex 서브는 Orca 로 띄우지 않고 기존 companion(읽기 전용 샌드박스)을 쓴다. Antigravity 서브는 시범에서 MCP 호출·범위 밖 쓰기가 실제로 막히거나 승인 요청으로 멈추는지 확인한 뒤에만 자동 파견한다 |
| G4 high | 다른 트리(메인 `Assets/`)에 쓴 것은 서브 diff 에 안 남아 F4~F6 이 다시 열린다 | 일부 수용. `guard.ps1` 에 "메인이 아닌 트리의 세션은 자기 트리 밖 경로를 Edit/Write 하지 못한다"(보호 파일만이 아니라 전부)를 넣는다 — 편집 도구 경로는 막힌다. **셸·자식 프로세스의 다른 트리 쓰기는 기계로 막지 못하는 남은 위험**이다(§9-4 5 에 이미 적힌 한계). 사용자 판단: 이 위험을 받아들이고 파견문 금지 + 메인 세션이 예상 밖 `git status` 변경을 보면 멈추는 것으로 갈지(8절 Q6) |
| G5 high | 커밋 승인과 독립 검토가 같은 변경에 묶이지 않는다 | 수용. `guard.ps1`: 메인이 아닌 트리에서 `git commit` 은 스테이지된 경로가 §9-4 1 목록 안이고 브랜치가 파견문의 브랜치일 때만, `--no-verify`·`-n` 금지. 메인은 파견 때 고정한 base SHA 부터 서브의 최종 HEAD SHA 까지 전체 diff 를 검토하고, 그 SHA 를 병합 보고에 적는다. SHA 가 바뀌면 다시 검토 |
| G6 medium | `git show dev:` 는 움직이는 `dev`·LFS 포인터·미커밋 코드를 반영하지 못한다 | 수용. 파견문에 대상 SHA 를 고정하고 근거에 SHA 를 붙인다. LFS 실물·미커밋·Unity 상태가 필요하면 메인이 스냅샷·결과를 넘긴다 |
| G7 medium | cone 목록이 guard·§9-4·새 스크립트로 갈리고, 새 스크립트가 하네스 보호 밖이다 | 수용. 목록을 `tools/hooks/sparse-cone.ps1`(새) 하나에 두고 guard·설정 스크립트가 읽는다. 설정 스크립트는 `tools/hooks/orca-setup.ps1` 로 둬 하네스 보호 경로 안에 넣는다. §9-4 1 은 그 파일을 참조 |
| G8 medium | 검증이 실제 런타임의 모델·노력을 확인하지 않는다 | 수용. 시범에서 `orca agent show`·세션 기록에 남는 모델·노력 값을 요청값과 대조한다. Claude 서브에이전트의 노력은 기록으로 확인할 수 있는지 확인 못 했다 — 못 하면 "요청값, 실행값 확인 못 함" 으로 따로 표시한다 |

**v4 의 4절 변경표 추가분**: `tools/sub-launch.ps1`(새), `tools/hooks/sparse-cone.ps1`(새), `tools/hooks/orca-setup.ps1`(새, `tools/orca-setup.ps1` 대신), `guard.ps1` 추가 판정(자기 트리 밖 Edit/Write, 서브 커밋 경로·브랜치, `-n`), `guard.ps1` 하네스 보호 목록에 `tools/sub-launch.ps1`.
**v4 의 6절 추가분**: 거부 사례 — 파견문 줄 누락·불일치, 브랜치 불일치, 범위 밖 커밋, 자기 트리 밖 Edit, Unity·Blender MCP, (가) 실패·취소 경로. 통과해야 Q1 자동 파견·Q0 (가) 를 켠다.
**8절 추가 질문**: Q6 — G4 의 남은 위험(서브의 셸이 메인 트리에 쓰는 것)을 받아들이는가. 추천: 받아들인다. 이미 sparse 트리 작업에 같은 위험이 있었고(§9-4 5), 편집 도구 경로는 막히며, 서브는 Unity 경로를 읽기·쓰기할 이유가 없다.
