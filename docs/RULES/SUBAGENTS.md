# 서브에이전트 운영 — CLAUDE.md §7-0 · §7-1 · §7-2 · §7-3 · §7-4

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다.
> **읽는 시점**: 서브에이전트·Orca 서브 세션을 파견하기 전, 파견·서브 세션의 에이전트·모델·노력을 정할 때. Codex·Antigravity 를 부르거나 교차 검토할 때의 §7-5·§7-6 은 2026-12-07 `docs/RULES/CROSS-REVIEW.md` 로 옮겼다.
> 파견 기본값(사용자가 지시하지 않으면 파견하지 않는다, 예외 있음)·착수 한 줄·**병렬 절대 금지**는 CLAUDE.md §7 에 있다. 파견 여부는 그쪽에서 먼저 판단하고, 세부 기준은 아래 §7-3 이다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md 에 사본을 두지 않는다.

### 7-0. 작업별 배정·모델·노력

요청을 받으면 착수 한 줄(CLAUDE.md §7)로 `분류 → 대상 → 에이전트 / 모델 / 노력` 을 알린다. 파견·서브 세션이 있으면 §3-2 요청서의 `배정:` 줄에 적고 계획 승인과 함께 받는다(아래 "자동 파견" 의 두 에이전트는 `배정:` 에 없어도 된다). 단계마다 따로 묻지 않는다 (`docs/DECISIONS.md` 2026-12-02 "작업별 모델 배정과 Orca 서브 세션").

**모델 ID** — 규칙 문서에서 Claude·Gemini 모델 ID 는 이 표에만 적는다. 다른 곳은 왼쪽 이름으로 가리킨다. `배정:` 줄과 명령에는 전체 ID 를 넣는다.

| 이름 | 전체 ID | 바꿀 때 함께 고칠 곳 |
|---|---|---|
| Claude 모델 | `claude-opus-5-6` | `.claude/agents/*.md` 의 `model:` 7개 → `tools/sync-agents.ps1` |
| Gemini 기본 | `gemini-4-neon-medium` | `tools/sub-launch.ps1`·`tools/agy-run.ps1` 의 허용 목록 |
| Gemini 검수 | `gemini-4-neon-high` | 위와 같다. `tools/agy-run.ps1` 의 `-Model` 기본값도 |

- 두 스크립트는 이 표의 Gemini 두 개만 받는다(그 밖의 Gemini·오케스트레이터 모델은 거부). Fable 계열은 쓰지 않는다 (사용자 2026-12-23).

| 분류 | 기본 배정 | 모델 / 노력 | 부르는 방법 | 승인 |
|---|---|---|---|---|
| 소규모 조회 (1–2 파일, 위치 찾기) | 메인 직접 | 세션 설정 | — | 불필요 |
| 대량 탐색 (독립 영역 3개 이상, CLAUDE.md §7-3) | `unity-explorer` | opus / medium | Agent | 불필요 (아래 "자동 파견") |
| 설계 (시뮬 규칙·공개 API·새 시스템) | 메인, 또는 `unity-architect`·`gameplay-designer` | opus / high | 메인 직접 또는 Agent | 메인이면 §3 합의, Agent 면 §3 합의 + `배정:` |
| 구현 (`Assets/` 의 표현·흐름, `docs/RULES/CROSS-REVIEW.md` §7-5 Tier 2·4) | `unity-implementer` | opus / medium | Agent | §3 합의 + `배정:` |
| 구현 (`Assets/` 의 `docs/RULES/CROSS-REVIEW.md` §7-5 Tier 1 경로·공개 API) | `unity-implementer` | opus / **high** (호출 때 `effort: high`) | Agent | §3 합의 + `배정:` |
| 구현 (`tools/`·`docs/`·하네스 — `Assets/` 밖) | 메인 직접, 또는 Orca 서브 세션 | 세션 설정 / Claude 모델 medium·Gemini 기본 | 메인 또는 `tools/sub-launch.ps1` | §3 합의 (+ 서브면 `배정:`) |
| 검증 (Unity MCP) — **EditMode** 테스트 실행(CLAUDE.md §9-2 ①·②, 고르기는 메인) | `unity-verifier` (기본, §7-1 "`unity-verifier` 로 테스트를 돌릴 때") | opus / medium | Agent | 승인된 요청서의 `검증 방법:` (아래 "자동 파견") 또는 `배정:` |
| 검증 (Unity MCP) — PlayMode 테스트 실행, 컴파일·Console 단발 확인, §3-2 요청서 없는 작업 | 메인 직접 | 세션 설정 | — | 불필요 |
| 체크리스트 리뷰 | `unity-reviewer` | opus / high | Agent | `docs/RULES/CROSS-REVIEW.md` §7-5 "리뷰 규모" Tier 1~3 은 병합 전 1회 지시 없이(CLAUDE.md §7-3 예외) |
| 독립 교차 검토 — claude 구현 | Codex `adversarial-review`. Codex 사용량 소진(원문 확인)이면 `docs/RULES/CROSS-REVIEW.md` §7-5 "Codex 가 실패하면 시끄럽게"·§7-6 교차 검토 표의 대체 검토 | `gpt-6.2-sol` / config 의 `model_reasoning_effort` | companion (§7-5) | §7-5 표대로 병합 전 1회 지시 없이(CLAUDE.md §7-3 예외) |
| 독립 교차 검토 — antigravity 구현 | Codex 리뷰(공통 필수). `docs/RULES/CROSS-REVIEW.md` §7-5 "리뷰 규모" Tier 1 `Assets/` 변경·하네스 파일 변경이면 Claude 도. Codex 사용량 소진(원문 확인)이면 §7-5 "Codex 가 실패하면 시끄럽게"·§7-6 교차 검토 표의 대체 검토 | Codex `gpt-6.2-sol` / config 의 `model_reasoning_effort`, Claude 모델 / high | Codex: Claude 세션·Antigravity 메인 모두 companion `adversarial-review`(형태는 §7-5 "쓰는 곳"). Claude: `agent-relay.ps1 -Target claude -Role review -Model <Claude 모델> -Effort high` 또는 Claude 세션 | 병합 조건(§7-6 교차 검토 표, CLAUDE.md §9-2 `검토:`). 방식은 §7-5 "리뷰 규모" |
| 독립 교차 검토 — codex 구현 | Claude | Claude 모델 / high | `unity-reviewer` 또는 `agent-relay.ps1 -Target claude -Role review -Model <Claude 모델> -Effort high` | 병합 조건(`docs/RULES/CROSS-REVIEW.md` §7-6 교차 검토 표, CLAUDE.md §9-2 `검토:`). 방식은 §7-5 "리뷰 규모" |
| 외부 조사·시각 검수 | Antigravity 서브 세션 | Gemini 기본 (시각 검수는 Gemini 검수) | `tools/sub-launch.ps1` (`docs/RULES/WORKTREE.md` §9-4 6) | `배정:` |
| 비-Unity 조사·설계 초안 (병렬, 쓰기 없음) | Claude 또는 Antigravity 서브 세션 | Claude 모델 medium / Gemini 기본 | `tools/sub-launch.ps1` | `배정:` |

- **High 올림 기준** — 사전에 기계적으로 판정한다. 구현 대상이 `docs/RULES/CROSS-REVIEW.md` §7-5 Tier 1 경로에 닿거나 공개 API(다른 스크립트가 부르는 시그니처)를 바꾸면 high. Tier 판정의 30줄 문턱은 여기서 쓰지 않는다. Medium 으로 시작했다가 작업 중 닿으면 CLAUDE.md §3-3 대로 멈추고 배정을 다시 올린다. High 로 올릴 때는 착수 줄에 이유 한 줄을 붙인다.
- **Unity 작업은 메인 트리 하나에서 직렬**이다(CLAUDE.md §9-2). 서브 세션은 Unity 경로를 쓰지 않고 Unity·Blender MCP 를 부르지 않는다 — 구현·컴파일·테스트는 메인 세션 몫이다. 병렬로 넘길 수 있는 일이면 착수 줄에 `병렬 후보: <에이전트>` 를 붙인다.
- **자동 파견** (시범, 2026-12-23~) — 아래는 사용자 지시를 따로 기다리지 않고 메인이 파견한다. 착수 한 줄에 `자동 파견: <에이전트> — <조건>` 을 적고, 사용자가 파견하지 말라고 하면 하지 않는다.
  - `unity-explorer`: 독립 영역 3개 이상을 훑고 결론만 필요할 때(§7-3 "파견한다"). 1–2 파일이거나 이 대화에서 이미 읽은 것이면 직접 한다. 파견문의 `승인:` 줄은 `자동 파견(§7-0), 읽기 전용` 이다.
  - `unity-verifier`: 사용자가 승인한 §3-2 요청서의 `검증 방법:` 에 EditMode 테스트가 있을 때. §7-1 "`unity-verifier` 로 테스트를 돌릴 때" 의 절차(코드 전문을 먼저 보이기 포함)는 그대로다. 요청서에 없는 테스트·PlayMode 는 자동으로 맡기지 않는다. 재임포트는 요청서에 호출 종류(`Refresh`·`ImportAsset`)와 대상이 적혀 있을 때만 파견문에 넣는다. `승인:` 줄에는 그 요청서의 승인과 승인된 실행(테스트, 있으면 재임포트)을 적는다.
  - 자동 파견한 작업의 보고(CLAUDE.md §8)에는 에이전트와 되묻기·재작업 횟수를 적는다. 파견 횟수와 토큰은 세션 기록에서 `tools/harness-cost.py --since 2026-12-23` 으로 구하고, 세려고 파일을 고치지 않는다. 두 에이전트가 합쳐 5회 쌓이면 유지·되돌림을 사용자에게 묻는다. `docs/HANDOFF.md` 2절 7번의 실적은 그 파일을 어차피 갱신하는 작업에서만 함께 고친다.
- **Orca 서브 세션 띄우기** — 승인된 `배정:` 줄에 있으면 메인이 따로 묻지 않고 `tools/sub-launch.ps1` 로 띄운다(`docs/RULES/WORKTREE.md` §9-4 6 의 시범은 2026-12-03 통과). `배정:` 에 없으면 사용자가 지시할 때만 띄운다.
- `tools/agy-run.ps1` 은 자동으로 부르지 않는다(`docs/RULES/CROSS-REVIEW.md` §7-6, 실행하는 동안 모든 트리가 멈춘다).
- **사용자가 Orca 에서 직접 연 Codex·Antigravity 세션**도 같은 표를 따른다. 입구는 `AGENTS.md` 다.
- **Antigravity 가 메인 세션일 때** (사용자 2026-12-03, `docs/DECISIONS.md` 2026-12-03 "Orca Antigravity 메인 세팅"):
  - Unity 전체 메인 작업(탐색·설계·구현·Unity MCP 검증·테스트 실행)을 메인 트리에서 직렬로 직접 한다. 표의 `unity-*` Agent 행(테스트 실행 포함)은 메인 직접으로 읽는다. 할 수 있는 일의 범위는 `docs/RULES/CROSS-REVIEW.md` §7-6 "쓰는 곳" 표의 구현 행이다.
  - `.claude/agents/` 서브에이전트는 Claude 전용이다. 비-Unity 병렬 작업은 `tools/sub-launch.ps1` 로 Claude·Antigravity Orca 서브 세션에 맡긴다(`docs/RULES/WORKTREE.md` §9-4 6).
  - 병합 전 자동 검토(사용자 지시 없이 1회, `docs/DECISIONS.md` 2026-12-05 "하네스 보호 문서 정합화"): ① **공통 필수 Codex** — `구현:` 에 `codex` 가 없는 모든 변경(`docs/RULES/CROSS-REVIEW.md` §7-6 "문서 면제" 는 뺀다. `구현: antigravity` 의 비-Unity·Tier 1~4, Claude 서브에 위임한 `구현: claude` 포함)은 Claude 세션과 같은 `node <cc> adversarial-review --wait --base dev`(`docs/RULES/CROSS-REVIEW.md` §7-5 "쓰는 곳")를 부른다. `구현: antigravity` 의 Tier 2~4 는 같은 명령에 §7-5 "쓰는 곳" 의 체크리스트 초점을 붙여 부르고 이 1회로 끝낸다. ② **Claude 독립 검토·체크리스트** — `구현: antigravity` 의 §7-5 "리뷰 규모" Tier 1 `Assets/` 변경, 하네스 파일 변경(§7-6), 또는 `구현: codex` 일 때 `tools/agent-relay.ps1 -Target claude -Role review -Base dev -RunId <고유ID> -PromptFile <지시서> -Model <Claude 모델> -Effort high` 를 더한다. 누가 `검토:` 가 되는지는 §7-6 교차 검토 표다.
  - Antigravity 세션에서 `git` 쓰기, `tools/sub-launch.ps1`·`orca` CLI, `tools/agent-relay.ps1`, `node <cc> adversarial-review` 는 샌드박스 밖(`BypassSandbox: true`)에서 실행해야 한다.
- 하네스 파일(`docs/RULES/CROSS-REVIEW.md` §7-6 목록)을 바꾸는 배정은 어느 행이든 구현하지 않은 모델의 검토와 **사용자 승인**이 함께 필요하다(§7-6 교차 검토 표).

**메인/서브 조합 (Orca 서브 세션)** — 색인이다. 규칙 본문은 각 칸이 가리키는 곳에 있고 여기에 옮겨 적지 않는다. 띄우는 법·막는 장치는 넷 모두 `docs/RULES/WORKTREE.md` §9-4 6, 병합 전 검토는 `구현:` 기준으로 `docs/RULES/CROSS-REVIEW.md` §7-6 교차 검토 표다.

| 메인 → 서브 | 이 칸에서 다른 것 | 실증 (`docs/DECISIONS.md`) |
|---|---|---|
| Claude → Claude | — | 읽기 전용: 2026-12-02 "작업별 모델 배정과 Orca 서브 세션"(12-03 시범), 2026-12-07 "하네스 후속 2차 Phase 3" |
| Claude → Antigravity | Gemini 모델만, Orca 권한 모드 확인(exit 14), MCP 는 `.agents/hooks.json` 매처 | 읽기 전용: 같은 12-02 항목(12-03 시범 4회). 쓰기·커밋: 2026-12-07 "RULES 분할 2단계 — SUBAGENTS.md 2분할" |
| Antigravity → Claude | 메인이 `sub-launch.ps1`·`orca` 를 샌드박스 밖에서 실행. Antigravity 메인의 하네스 파일 처리는 `docs/RULES/CROSS-REVIEW.md` §7-6 "Antigravity 메인에서 하네스 파일을 고칠 때" | 쓰기·커밋: 2026-12-03 "Orca Antigravity 메인 세팅" |
| Antigravity → Antigravity | 위 둘째·셋째 행의 차이를 함께 적용 | 쓰기·커밋: 2026-12-04 "3D 봉 준비 링 가림 수정 · 튜토리얼 표시 개선"(요청서 초안 `docs/PROPOSAL_ORCA_BUNDLE_B.md`, 커밋 `60f9de6`, 병합 `ae2f180` `검토: claude, codex`) |

- 서브 세션이 아닌 일회성 호출(`tools/agy-run.ps1`·`tools/agent-relay.ps1`·Codex companion)과의 차이는 `docs/RULES/CROSS-REVIEW.md` §7-6 "Orca 서브 세션과 `agy-run` 의 차이" 다.

**모델·노력을 넘기는 곳**
- Claude 서브에이전트: frontmatter(`.claude/agents/<이름>.md`)가 기본값이다. 호출 때 넘긴 `effort` 가 frontmatter 를 이긴다(Claude Code v2.1.292 이상, 공식 문서 sub-agents). 환경 변수 `CLAUDE_CODE_EFFORT_LEVEL`·`CLAUDE_CODE_SUBAGENT_EFFORT` 는 둘 다 이기므로 설정하지 않는다. 호출 때 `model` 은 별칭만 받으므로 모델은 frontmatter 의 전체 ID 로 둔다.
- Codex companion: `--model` 만 받는다. 노력은 `~/.codex/config.toml` 의 `model_reasoning_effort` 이고, 보고에는 "노력: config `<값>`" 으로 적는다.
- `tools/agy-run.ps1`: `-Model`(기본 Gemini 검수). `tools/agent-relay.ps1`: `-Model`·`-Effort`(생략하면 `-Role review` 는 `high`, `-Role ask` 는 `medium`. 실제 값은 `result.json` 의 `effort` 와 콘솔 요약 `effort=` 에 남는다, `tools/agent-relay.ps1:832`·`:986`·`:1026`).
- Orca 서브 세션: `tools/sub-launch.ps1 -Model -Effort`. 실제로 돈 모델·노력이 요청값과 같은지는 시범에서 대조한다. 확인하기 전에는 보고에 "요청값만 확인" 이라고 적는다.
- 메인 세션의 모델·노력은 사용자의 세션 설정(`/model`)이다. 규칙은 바꾸지 않는다.

### 7-1. 7종

| 에이전트 | 작업 | 쓰기 | 모델 | 노력 |
|---|---|---|---|---|
| `unity-explorer` | 탐색 | ❌ | Claude 모델 | medium |
| `unity-architect` | 구조 분석 | `docs/` 만 | Claude 모델 | high |
| `unity-reviewer` | 리뷰 (§0/§1/§5/§4-4 체크리스트) | ❌ | Claude 모델 | high |
| `unity-implementer` | 생성 | `Assets/` | Claude 모델 | medium (§7-0 기준이면 호출 때 high) |
| `unity-verifier` | 검증 (Unity MCP)·테스트 실행 | 리포 ❌ (에디터가 쓰는 테스트 결과 XML 만) | Claude 모델 | medium |
| `blender-artist` | 모델링 (Blender MCP) | `art-src/` 만 | Claude 모델 | high |
| `gameplay-designer` | 기획 (피드백 → 가설·변경안·플레이테스트 설계·요청서 초안) | ❌ | Claude 모델 | high |

- `blender-artist` 는 사용자의 열린 Blender 하나에 붙는다. 같은 Blender 를 두 에이전트(Claude·Codex 포함)가 동시에 쓰지 않는다. 결과를 `Assets/` 로 옮기는 것은 승인받은 `unity-implementer` 작업이다 (`docs/DECISIONS.md` 2026-11-09 "Blender 아트 에이전트").

- `gameplay-designer` 를 쓰는 때: 플레이 피드백이 들어왔거나 구현 전에 선택지가 갈릴 때. 파견 여부는 §7-3(사용자가 지시할 때)을 따른다. 파견문에는 `git rev-parse HEAD` 값을 적는다 — 이 에이전트는 Bash 가 없어 인덱스 신선도를 스스로 확인하지 못한다. 역할 경계와 응답 형식은 정의(`.claude/agents/gameplay-designer.md`)가 원본이다 (`docs/DECISIONS.md` 2026-11-09 "기획 에이전트").

- **`unity-verifier` 로 테스트를 돌릴 때** (`docs/DECISIONS.md` 2026-12-07 "하네스 후속 2차 Phase 4"): 허용하는 실행과 관문은 정의(`.claude/agents/unity-verifier.md` "허용하는 실행")가 원본이다. 메인은 다음을 지킨다.
  - EditMode 만 맡긴다. PlayMode 는 테스트 러너가 수정된 씬 저장을 묻고 임시 씬(`InitTestScene*`, `.gitignore` 대상)을 저장·삭제해 verifier 의 금지와 맞지 않는다(2026-12-07 Codex 지적, `com.unity.test-framework` `TaskList.cs`·`CreateBootstrapSceneTask.cs`·`DeleteBootstrapSceneTask.cs`). 이 임시 씬을 §0 위반으로 보지 않는 예외는 메인 직접 PlayMode 에만 해당한다(CLAUDE.md §0 "Unity MCP 도구").
  - 파견문에 `승인:`·`브랜치:` 줄, Filter 마다 `Unity_RunCommand` **코드 전문**(순서대로, 한 파견에 여럿), 재임포트가 필요하면 그 코드 전문, 기다림 상한, 파견 전 `git status --porcelain=v1` 원문을 적는다. 테스트 고르기(`docs/RULES/VERIFICATION.md` §4-4 영향 평가)는 파견 전에 메인이 끝낸다.
  - 테스트 코드 전문은 아래 그대로이고 `<Filter>` 자리만 바꾼다(`testMode` 는 `TestMode.EditMode`). 맨 앞에서 Play 중이거나 수정된 씬이 있으면 실행하지 않고 끝낸다. `Unity_RunCommand` 는 `CommandScript : IRunCommand` 를 요구하고 빠진 import 를 스스로 보정할 수 있으므로(2026-12-07 Codex 지적) using 까지 다 적은 이 전문을 쓴다: `using UnityEngine; using UnityEditor; using UnityEngine.SceneManagement; using UnityEditor.TestTools.TestRunner.Api; internal class CommandScript : IRunCommand { public void Execute(ExecutionResult result) { if (EditorApplication.isPlayingOrWillChangePlaymode) { result.LogWarning("playing — 실행 안 함"); return; } for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) { result.LogWarning("수정된 씬 — 실행 안 함"); return; } ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(<Filter>)); result.Log("Execute 호출됨"); } }`
  - 파견 전에 그 코드 전문을 사용자에게 보이고, 결과가 올 때까지 에디터에서 씬을 고치거나 Play·테스트를 하지 말아 달라고 알린다 — 씬 검사 뒤에도 러너의 `SaveModifiedSceneTask`(EditMode 포함)가 저장 확인 창을 띄울 수 있고, 다른 실행이 먼저 끝나면 그 결과 줄과 섞인다(메인 직접 실행에도 같은 위험). 파견문의 전문은 보인 것과 같아야 한다(CLAUDE.md §0 `Unity_RunCommand`).
  - 파견 직전에 `git status --porcelain=v1 -uall --no-renames` 로 `Assets/`·`Packages/`·`ProjectSettings/` 아래 파일 **목록**을 펼치고 파일마다 `git hash-object` 값을 떠 둔다(쓰지 않는 읽기, `-uall` 이라 새 폴더 안 파일까지). `-Record` 직전에 같은 방법으로 다시 떠서 HEAD·경로 목록·해시 중 하나라도 다르거나 목록·해시를 뜨다 실패하면 기록하지 않고 보고한다 — `M` 표시가 그대로여도 내용이 바뀐 것을 잡는다(2026-12-07 Codex 지적, `tools/test-runs.ps1:15-17`).
  - 파견부터 메인이 마지막 `-Record` 를 마칠 때까지 메인은 Unity MCP 를 부르지 않고(CLAUDE.md §7 병렬 절대 금지 2), `Assets/`·`Packages/`·`ProjectSettings/` 를 고치지 않으며, 브랜치를 바꾸거나 Codex `-Unity` 실행을 띄우지 않는다(`tools/test-runs.ps1:17` — 기록 시점의 작업 트리를 그 실행의 코드로 본다).
  - 결과를 받으면 실행마다 돌려받은 XML 사본(`copy=` 경로)·실행 직전 시각·Filter 원문으로 메인이 PowerShell 도구에서 `tools/test-runs.ps1 -Record` 를 부른다(`docs/RULES/VERIFICATION.md` §4-4 "실행 기록"). verifier 는 부르지 않는다 — 서브에이전트에 `PowerShell` 도구가 붙지 않고, Bash 를 거치면 `-Filter` 의 역슬래시가 깨졌다(2026-12-07 시범).
  - `-Record` 전에 사본 XML 의 `test-case` `fullname` 이 모두 그 실행 Filter 의 `groupNames` 정규식에 맞는지 본다. 하나라도 어긋나면 다른 실행의 결과로 보고 기록하지 않는다(콜백 로그에 실행 ID 가 없다, `ChainRushSceneBuilder.cs` `TestCallbacks` — 2026-12-07 Codex 지적).
  - XML 값을 사본 파일과, 끝날 때 `git status` 를 파견 전 원문과 직접 대조한다(§7-4). verifier 의 `판단 불가` 는 `Assets/`·`Packages/`·`ProjectSettings/` 아래 새 변경만 센다.
- 읽기 전용 에이전트(`unity-explorer`·`unity-reviewer`·`gameplay-designer`)는 Bash 가 없다. git 값은 메인이 파견문에 넣는다 (`docs/DECISIONS.md` 2026-11-15 "읽기 전용 에이전트의 Bash").
  - `unity-reviewer`: 메인이 `git diff <base>...HEAD` 를 scratchpad 파일로 저장하고, 파견문에 그 **파일 경로와 base·HEAD 해시**, 작업 트리가 HEAD 와 같은지, **전체 `git diff --name-status <base>...HEAD` 출력**(그리고 `tools/select-tests.ps1` 변경이나 새 PlayMode 테스트가 있으면 `tools/select-tests.ps1 -Range <base>...HEAD` 실행 출력)을 적는다. 없으면 리뷰어는 리뷰하지 않고 되묻는다. 병합 전 리뷰(`docs/RULES/CROSS-REVIEW.md` §7-5 "리뷰 규모")는 그 브랜치를 체크아웃하고 `Assets/` 에 커밋 안 한 변경이 없는 상태에서 파견한다 — 작업 트리가 HEAD 와 다르면 리뷰어가 `리뷰 미완료` 로 답하고, 그 결과는 병합 리뷰로 세지 않는다.
  - `unity-explorer`: 인덱스(`index/symbols.tsv`)를 쓰게 할 때만 `git rev-parse HEAD` 값을 적는다. 없으면 코드 `Grep` 으로 찾는다.

- 모델·노력은 `.claude/agents/<이름>.md` frontmatter 의 `model`·`effort` 가 원본이고 이 표는 그 요약이다. 별칭(`opus`) 대신 전체 ID 로 고정해 별칭이 가리키는 모델이 바뀌어도 따라가지 않는다 (`docs/DECISIONS.md` 2026-10-10 "서브에이전트 모델·노력 고정"). `unity-explorer`·`unity-implementer`·`unity-verifier` 의 노력은 2026-12-02 에 medium 으로 내렸고, 올리는 기준은 §7-0 이다 (`docs/DECISIONS.md` 2026-12-02 "작업별 모델 배정과 Orca 서브 세션").

### 7-2. 병렬 / 직렬

**병렬 OK** — 읽기 전용이고 영역이 겹치지 않을 때만.
- 탐색 여러 갈래, 파일별 리뷰, 서로 다른 시스템 조사

**직렬 필수** — 앞의 결과가 뒤의 입력일 때.
- `구조 분석 → 생성 → 검증`. 뒤집으면 근거 없는 코드가 나온다.
- `리뷰 → 수정 → 재검증`

### 7-3. 파견 기준

서브에이전트는 **콜드 스타트**다. 이 대화를 전혀 모르는 상태에서 컨텍스트를 처음부터 다시 쌓는다. 파견 비용이 직접 하는 비용보다 큰 경우가 많다.

**파견한다**
- 독립 영역 **3개 이상**을 훑어야 할 때
- 결론만 필요하고 중간 파일 덤프는 필요 없을 때
- 대량 읽기로 메인 컨텍스트를 더럽히면 안 될 때

**직접 한다**
- 1–2 파일이면 그냥 읽는다
- 이미 이 대화에서 읽은 것
- **사용자가 파견을 지시하지 않았을 때** ← 현재 기본값(CLAUDE.md §7 에 남김). 예외는 병합 전 리뷰 둘, 승인된 `배정:` 줄, §7-0 "자동 파견" 이다 — `docs/RULES/CROSS-REVIEW.md` §7-5 "리뷰 규모" Tier 1~3 의 `unity-reviewer` 1회, 같은 절 표의 Codex 설계 리뷰 1회, CLAUDE.md §3-2 요청서의 `배정:` 줄에 적어 승인받은 파견·Orca 서브 세션.

### 7-4. 파견할 때 지키는 것

- 에이전트는 이 대화를 모른다. 파견 프롬프트에 **경로·범위·판정 기준·안 할 것**을 전부 적는다. "아까 그거" 같은 지시는 통하지 않는다.
- 돌아온 결과를 그대로 믿지 않는다. **`경로:줄` 근거가 없는 주장은 되묻는다.** → §4-1
- 에이전트가 규칙 위반을 저질렀으면 결과를 버리고 보고한다. 조용히 고쳐 쓰지 않는다.

### 7-5. Codex

→ `docs/RULES/CROSS-REVIEW.md` §7-5 (2026-12-07 옮김)

### 7-6. Antigravity·교차 검토

→ `docs/RULES/CROSS-REVIEW.md` §7-6 (2026-12-07 옮김)
