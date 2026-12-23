# Codex·Antigravity·교차 검토 — CLAUDE.md §7-5 · §7-6

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다. 2026-12-07 `docs/RULES/SUBAGENTS.md` 에서 옮겼다(`docs/DECISIONS.md` 2026-12-07 "RULES 분할 2단계 — SUBAGENTS.md 2분할").
> **읽는 시점**: Codex·Antigravity 를 부르기 전, 그 둘로 작업하거나 교차 검토하기 전, 병합 전 리뷰 규모(Tier 1~4)·독립 검토자(`검토:`)·하네스 파일 규칙을 확인할 때.
> 파견·배정·7종·파견 기준(§7-0~§7-4)은 `docs/RULES/SUBAGENTS.md` 에 있다. 래퍼 실행 상세는 `docs/RULES/WRAPPERS.md`, 도구 사실은 `docs/RULES/CODEX-AGY.md` 다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md·`docs/RULES/SUBAGENTS.md` 에 사본을 두지 않는다.

### 7-5. Codex

`codex` 플러그인(`/codex:*`)은 다른 모델 계열의 에이전트를 부른다. 구현자(Claude)와 다른 눈이 필요한 곳에만 쓴다 (`docs/DECISIONS.md` 2026-10-26 "Codex 역할"). Codex 쪽 설정·훅 사실은 `docs/RULES/CODEX-AGY.md` 에 있다. Codex 로 검증 에이전트(`unity-verifier` 등)를 돌리기 전에는 그 문서를 읽는다 — Codex 에서는 `tools:` 쓰기 차단이 걸리지 않는다.

**쓰는 곳** — 모두 읽기 전용이다.

| 용도 | 명령 (`<cc>` = 플러그인의 `scripts/codex-companion.mjs`) | 언제 | 에이전트가 스스로 부르나 |
|---|---|---|---|
| 계획 반박 | `node <cc> adversarial-review --wait <초점>` | §3-2 합의 요청서를 `docs/` 파일로 둔 뒤, 승인 **전에**. 반박과 그에 대한 답을 요청서에 붙여 승인을 받는다 | 사용자가 지시할 때만 |
| 설계·정합성 리뷰 | `node <cc> adversarial-review --wait --base dev <초점>` | `feature → dev` 병합 전. §0/§1/§5/§4-4 체크리스트는 아래 "리뷰 규모" 대로 맡는다 | **`구현:` 에 `codex` 가 없는 브랜치는 1회 지시 없이 부른다**(시각 작업을 사용자가 `antigravity` 검수 하나로 독립 검토하게 정했으면 생략해도 된다). 다시 부르는 것은 지시가 있을 때만 |
| ↳ Antigravity 메인 세션 | 위 행과 **같은** `node <cc> adversarial-review --wait --base dev [<초점>]` (사용자 2026-12-09 "antigravity가 메인일때도 클로드가 메인일때의 리뷰처럼", `docs/DECISIONS.md` 2026-12-09 "Antigravity 메인도 반박 리뷰"). `<cc>` 는 Claude Code 가 설치한 플러그인의 `~/.claude/plugins/cache/openai-codex/codex/<버전>/scripts/codex-companion.mjs` 이고 실행할 때 구한다(버전 폴더가 여럿이면 가장 높은 것). Claude 세션 밖에서는 `CLAUDE_PLUGIN_DATA` 가 없어 작업 기록을 `%TEMP%/codex-companion` 에 둔다(플러그인 `scripts/lib/state.mjs:9-10`). 리뷰 sandbox 는 companion 이 `read-only` 로 고정한다(`codex-companion.mjs:414`). 네이티브 `codex review` 는 반박 지시가 없는 기본 리뷰라 쓰지 않는다. `<cc>` 를 찾지 못하거나 실행이 실패하면 아래 "Codex 가 실패하면 시끄럽게" 를 따른다 | `구현:` 에 `codex` 가 없는 모든 변경(`구현: antigravity` 의 비-Unity·Tier 1~4, Antigravity 메인에서 Claude 서브에 위임한 `구현: claude` 변경 포함)의 `feature → dev` 병합 전 (`docs/RULES/SUBAGENTS.md` §7-0 "Antigravity 가 메인 세션일 때"). **형태**: 체크리스트 초점이 없으면(비-Unity 등) 초점 없이 부른다. `구현: antigravity` 의 Tier 2~4 처럼 아래 "리뷰 규모" 체크리스트를 맡길 때는 초점에 `.claude/agents/unity-reviewer.md` 체크리스트를 바뀐 줄에 대조하라고 적는다(companion 은 `--base` 와 초점을 함께 받는다 — 같은 파일 사용법 줄 `adversarial-review [--base <ref>] … [focus text]`) | 1회 지시 없이 부른다. 다시 부르는 것은 지시가 있을 때만 |
| 넓은 탐색 | `node <cc> task --wait "<읽기 전용 …>"` | `docs/RULES/SUBAGENTS.md` §7-3 "파견한다" 에 해당할 때(독립 영역 3개 이상 등). 1–2 파일은 직접 읽는다 — Codex 는 호출 한 번의 고정비가 크다(2026-10-26 T1: 파일 2개에 입력 407k) | 사용자가 지시할 때만 (§7-3) |
| 막혔을 때 진단 | `node <cc> task --wait "<읽기 전용 …>"` | §4-5 에서 3번 실패한 뒤, 보고하는 다음 후보 중 하나로 | 사용자가 지시할 때만 |

- **에이전트는 스크립트를 Bash 로 직접 부른다.** 플러그인 에이전트 `codex:codex-rescue` 와 `/codex:rescue` 는 쓰지 않는다. 전달만 하는 데 Claude 토큰이 든다(2026-10-26 T1 약 29k). 게다가 실패하면 "return nothing"(`agents/codex-rescue.md`)이라 빈 결과가 돌아온다. `<cc>` 위치는 플러그인 설치 경로라 머신마다 다르다. 실행할 때 구한다 (CLAUDE.md 맨 위).
- **`task` 에 `--write` 를 붙이지 않는다.** 없으면 `read-only` sandbox 로 돈다(`codex-companion.mjs` `sandbox: request.write ? "workspace-write" : "read-only"`). 리뷰는 늘 `read-only` 다.
- 사용자는 같은 일을 슬래시 명령(`/codex:adversarial-review`·`/codex:review`·`/codex:rescue`)으로 직접 할 수 있다.
- Codex 결과도 `docs/RULES/SUBAGENTS.md` §7-4 와 같이 다룬다. `경로:줄` 근거가 없는 주장은 되묻는다.
- **Codex 가 실패하면 시끄럽게** (§5): 호출이 0 이 아닌 코드로 끝나거나, 오류를 내거나(사용량 소진 포함), 결과가 비면 그 원문을 보고에 `Codex 리뷰 못 함: <원문>` 으로 적는다. 리뷰 없이 병합할지는 사용자에게 묻는다. 조용히 건너뛰거나 Claude 리뷰만으로 대신했다고 쓰지 않는다.
  - **사용량·토큰 소진이면 대체 검토** (`docs/DECISIONS.md` 2026-12-06 "Codex 사용량 소진 때 대체 검토"): 실패 원인이 토큰·사용량 소진(quota·limit·usage exhausted 등)임이 **에러 원문으로 확인될 때만**, 리뷰 없이 병합할지 묻는 대신 그 변경을 **구현하지 않은 다른 모델 계열**로 대체 검토할 수 있다. 누가 대신하는지는 §7-6 교차 검토 표다. 이때도 `Codex 리뷰 못 함: <소진 원문>` 은 보고에 남긴다. 일반 오류·설정 오류·빈 결과·임의 생략에는 적용하지 않는다 — 그때는 위대로 사용자에게 묻는다. 구현자와 같은 계열의 리뷰(예: Claude 구현에 `unity-reviewer`)는 대체 검토가 아니다. companion 리뷰 stderr 파일은 `tools/codex-exhausted.ps1 -Log <stderr 파일>` 로 **후보**를 찾는다(exit 0 이면 출력 줄이 후보) — 그 줄이 이번 실행의 오류 원문인지 사람이 대조해 확인한 뒤에만 소진으로 본다. `codex-unity.ps1` 은 자동 판정하지 않는다(`docs/RULES/WRAPPERS.md` "codex-unity" 종료 코드 13 행). agy 를 부르는 형태는 `docs/RULES/WRAPPERS.md` §7-6 "Codex 소진 대체 검토로 부를 때" 다.
- **리뷰 규모**: §0/§1/§5/§4-4 체크리스트(`.claude/agents/unity-reviewer.md`)를 누가 맡을지는 `dev...HEAD` 를 아래 표에 위에서부터 대어 **처음 맞는 행 하나**로 정한다 (`docs/DECISIONS.md` 2026-10-26 "리뷰 규모", 2026-11-28 "`unity-reviewer` 위험 우선 4단"). 누가 독립 검토자(`검토:`)인지는 이 표가 아니라 §7-6 교차 검토 표가 정한다.
  - **판정은 `tools/review-tier.ps1 -Impl <구현:>` 로 한다** (2026-12-23). 커밋한 `dev...HEAD` 로 행·검토자·명령을 출력한다. 종료 코드 3(확인 필요)이면 출력된 후보 줄(공개 시그니처, 기존 테스트에서 고친 줄)을 읽고 정하고, 확인하지 않으면 높은 쪽 행을 따른다. 규칙의 원본은 아래 표다 — 표를 고치면 스크립트도 고친다.
  - 줄 수를 세는 대상 `CODE`: `git diff --name-status dev...HEAD -- ':(glob)Assets/**/*.cs' ':(glob)Assets/**/*.asmdef' ':(glob)Assets/**/*.asmref' ':(glob)Assets/**/*.shader' ':(glob)Assets/**/*.hlsl' ':(glob)Assets/**/*.compute' 'tools/select-tests.ps1'`. 줄 수는 그 행이 말하는 파일군 전체의 `git diff --numstat` 추가+삭제 **합계**다(파일마다 따로 세지 않는다).
  - 표의 경로: `Runtime/Net/**`·`Runtime/ChainRush/Control/**`·`Editor/ChainRush/**`·`Tests/PlayMode/TestLogs.cs` 는 `Assets/_Project/Scripts/` 기준, 그 밖의 이름(`Ticks.cs`·`Motion/**`·`Flow/**`·`ChainRushHud.cs` 등)은 `Assets/_Project/Scripts/Runtime/ChainRush/` 기준이다.
  - 비-코드 에셋(`.prefab`·`.unity`·`.asset`·`.mat`·`.fbx`·`.png`·`.meta`)과 `Packages/`·`ProjectSettings/` 는 줄 수에 넣지 않는다. 메인이 전체 `git diff --name-status dev...HEAD` 로 §0 금지 파일·`.meta` 짝·`Assets/TutorialInfo/` 접촉을 늘 본다.
  - `Assets/`·`Packages/`·`ProjectSettings/` 에 닿지 않는 브랜치(`tools/select-tests.ps1` 만 바꾼 것 포함)는 이 표의 대상이 아니다. CLAUDE.md §9-2 문서 검증(도구는 실제 실행 결과)과 §7-6 독립 검토만 한다.

  | 행 | 조건 (`dev...HEAD`) | 체크리스트를 맡는 쪽 |
  |---|---|---|
  | **Tier 1** 고위험 | 하나라도: ① `.asmdef`·`.asmref` 변경, 또는 `Assets/_Project/Scripts/` 밖의 `.cs` ② 틱·직렬화·프로토콜·입력 핵심(`Ticks.cs`, `SimSnapshot.cs`, `RacerState.cs`, `RunnerProfile.cs`, `Runtime/Net/**`, `Runtime/ChainRush/Control/**`) 변경 — 줄 수 무관 ③ 코어 시뮬·레이스·봇·트랙(`Motion/**`, `Bots/**`, `Track/**`, `Race/**` 중 `TrackLook.cs`·`CircuitScenery.cs` 제외, 루트 `RunnerMotor.cs`·`GrappleController.cs`·`ChainRushGame.cs`) 합산 **> 30줄**, 또는 새 파일·삭제·이동·공개 시그니처 변경 ④ 에디터 빌더(`Editor/ChainRush/**`) 새 `.cs` 또는 합산 **> 100줄** ⑤ 테스트 무결성: `Tests/PlayMode/TestLogs.cs`, `tools/select-tests.ps1`(`Assets/` 변경과 함께 바꾼 경우만 — 단독이면 위 "닿지 않는 브랜치" 로 표 대상이 아니다), 또는 기존 테스트의 단언·기대값 수정·삭제(새 테스트 메서드를 더하기만 한 것은 아니다) | `unity-reviewer` 파견 1회 — **사용자 지시 없이 부른다**(CLAUDE.md §7-3 의 예외). Codex·Antigravity 가 메인인 세션은 아래 relay(`구현: antigravity` 면 Codex 리뷰도 함께, `docs/RULES/SUBAGENTS.md` §7-0) |
  | **Tier 2** 중위험 큰 변경 | Tier 1 밖이고 `Flow/**`·`Audio/**`·`Tutorial/**`·`Visuals/**`·`ChainRushHud.cs`·`FollowCamera.cs`·`Race/TrackLook.cs`·`Race/CircuitScenery.cs`·셰이더(`.shader`·`.hlsl`·`.compute`)에서 새 `MonoBehaviour` 또는 합산 **> 100줄** | Tier 1 과 같다. 단 `구현: antigravity` 면 Codex 리뷰(체크리스트 초점 포함) 1회로 맡는다 |
  | **Tier 3** 타 계열 비소규모 | Tier 1·2 밖이고 `구현:` 에 `codex`·`antigravity` 가 있으며 `CODE` 가 "작은 변경"(`M` 뿐, 공개 시그니처 불변, 합 ≤ 30줄)을 넘는다 | 파견 또는 relay 1회 — Tier 1 과 같이 지시 없이 부른다 (`claude` 가 섞인 혼합 구현이면 §7-6 독립성을 따로 맞춘다). `구현: antigravity` 만이면 Codex 리뷰(체크리스트 초점 포함) 1회로 맡는다 |
  | **Tier 4** 그 밖 | 위 어디에도 안 맞는 `Assets/`·`Packages/`·`ProjectSettings/` 변경(작은 변경, `Flow/`·`Visuals/`·`Editor/` 31~100줄 일반 수정, 새 테스트 추가만, 비-코드 에셋·`Packages/`·`ProjectSettings/` 만) | 체크리스트 **대조**: `구현: antigravity` 만이면 체크리스트 초점을 넣은 Codex 리뷰(§7-5 "쓰는 곳" 형태)가 대조한다. 그 밖(`구현: claude`·`codex` 포함)은 실제 Claude 가 대조한다 — Claude 세션이면 메인이 바뀐 줄에 대조하고 병합 보고에 항목별 결과(`위반 없음` 또는 `경로:줄`)를 적고, Codex·Antigravity 가 메인인 세션은(Claude 구현을 넘겨받아 병합하는 경우 포함) relay 또는 Claude 세션이 대조한다 |

  - 사용자가 `unity-reviewer` 파견을 지시하면 행과 무관하게 파견한다.
  - Codex 리뷰가 실패한 Claude 구현의 Tier 4 큰 변경에 `unity-reviewer` 를 보조로 돌릴 수 있지만, 같은 계열이라 `검토:` 로 세지 않는다(위 "Codex 가 실패하면 시끄럽게" 를 따른다).
  - `guard.ps1` 은 코드 수준 §0(빈 `catch`, `public` 필드, `Update` 할당, 단언 약화)을 막지 못한다. Tier 4 는 대조와 §7-6 독립 검토에만 기댄다.
  - **relay 로 Claude 체크리스트를 받을 때**(Codex 가 메인인 세션, 또는 Antigravity 메인의 Tier 1·하네스 파일·`구현: codex`): `tools/agent-relay.ps1 -Target claude -Role review -Base dev -RunId <고유ID> -PromptFile <지시서>`. 지시서에 ① `.claude/agents/unity-reviewer.md` 체크리스트를 수행하라는 지시(relay 는 에이전트 정의를 자동으로 읽지 않는다) ② 커밋만 볼 때(`-IncludeWorktree` 없음)는 같은 base·HEAD 의 `git diff --name-status <base>...<HEAD>` 와 해당하면 `tools/select-tests.ps1 -Range <base>...<HEAD>` 출력(`-Range` 없이 돌리면 미커밋을 섞는다) ③ `-IncludeWorktree` 일 때는 `git diff --name-status <base>` + `git status --porcelain=v1 -uall` 과 해당하면 `tools/select-tests.ps1` 출력을 넣는다. 판정·종료 코드는 §7-6 "자동 중계" 를 따른다.

**지키는 것**
- **Codex 호출은 서브에이전트 파견이다.** `docs/RULES/SUBAGENTS.md` §7-3(기본은 사용자가 지시할 때만. 예외 목록은 그 절이 원본이고, 그중 §7-0 "자동 파견" 에 Codex 는 들지 않는다)과 §3-4(`승인:`·`브랜치:` 줄을 요청 첫머리에)를 그대로 적용한다. 플러그인 에이전트 `codex:codex-rescue` 의 설명("Proactively use")은 이 프로젝트에서 따르지 않는다.
- **쓰기 작업은 맡기지 않는다.** Codex 에 쓰기를 맡기는 것은 그 자체가 §3 합의 대상이다. Codex 기본 지침은 "되돌릴 수 있는 작업과 수정은 허락을 묻지 말고 진행" 쪽이라(2026-10-26 세션 기록 `base_instructions`) §3 과 방향이 반대다.
- **합의해서 쓰기를 맡길 때는 `tools/codex-unity.ps1 -PromptFile <파일> -Write` 로만 부른다** (Unity MCP 허락이 없어도. `docs/DECISIONS.md` 2026-11-14 "Codex 샌드박스 계약"). companion 에 `--write` 를 직접 붙이지 않는다. `--write` 샌드박스는 `.git`·`.codex`·`.agents` 가 읽기 전용이고 승인 정책이 `never` 라 권한을 올릴 수 없기 때문이다.
  - **지시서·계약·판정·종료 코드별 복구** → `docs/RULES/WRAPPERS.md` "codex-unity".
  - **기다리기**: 실행마다 새 `-RunId <이름>` 을 준다(이어 가기 포함). 스크립트를 `run_in_background` 로 띄우고, 기다리는 쪽은 `tools/codex-wait.ps1 -Result <지시서>.<RunId>.result.json` 을 따로 `run_in_background` 로 둔다(기본 무활동 10분·상한 90분). 백그라운드 껍데기의 완료 알림만 믿지 않는다(2026-11-13 Codex 가 끝난 뒤 36분 "돌고 있음").
    - `codex-wait.ps1` 은 결과 파일이 생기면 0, 활동 신호(Codex 세션 로그 크기·`Editor.log` 크기·`git status`·`-Watch` 파일 크기)가 10분 동안 하나도 바뀌지 않으면 3, 상한이면 4 로 끝난다(`docs/DECISIONS.md` 2026-11-14 "Codex 무활동 알림"). 3 은 알리기만 한다 — Codex 를 멈추지 않는다. 세션 로그는 이 실행 것만 센다: 새 실행은 스크립트를 띄우기 2분 전부터 생긴 로그(그래서 `codex-unity.ps1` 과 같은 턴에 띄운다), `-ResumeLast` 이어 가기는 앞 결과의 `threadId` 를 `-Thread` 로 준다. `Editor.log`·`git status` 는 다른 세션도 바꿀 수 있어, 같은 트리에서 다른 세션이 일하면 무활동을 늦게 잡을 수 있다.
    - 3·4 를 받거나 코드 11·12·13 결과가 오면 보고 **첫 줄**에 `Codex 멈춤: <이유> / <한 조치>` 를 쓴다. 3 은 출력의 마지막 Codex 이벤트를 붙이고, 사용자가 멈추라고 하지 않으면 같은 명령으로 다시 기다린다.
    - companion 리뷰(`adversarial-review`)는 세션 로그를 남기지 않는다. stderr 를 파일로 받아(`> <out> 2> <err>; echo done > <done>`) `-Result <done> -Watch <err>` 로 기다린다 — stderr 에 단계마다 `[codex] Running command` 줄이 쌓인다.
    - 결과 파일은 맨 마지막에 한 번에 생긴다. 스크립트가 강제 종료되면 감시 프로세스가 `13 killed` 로 남긴다.
    - 같은 자리에 `.sent.md`(보낸 지시서)·`.out.md`(Codex 마지막 메시지)·`.stderr.log` 가 남는다.
    - 같은 `RunId` 의 파일이 이미 있으면 스크립트는 그 파일을 지우지 않고 곧바로 멈춘다. 지시서가 없을 때와 `RunId` 가 잘못됐을 때도 결과 파일 없이 곧바로 멈춘다. 그래서 `codex-wait.ps1` 에 상한이 있고(4), 껍데기가 결과 파일 없이 끝났으면 그 출력 원문을 13 으로 보고한다.
- **Unity 에디터는 한 번에 한쪽만 쓴다.** Claude 와 Codex 는 같은 relay 로 같은 에디터에 붙는다. 한쪽이 Unity MCP 를 쓰는 동안 다른 쪽은 쓰지 않는다 (CLAUDE.md §7 병렬 절대 금지 2번).
- **Codex 의 Unity MCP 는 사용자가 그 작업에서 허락할 때만 연다** (사용자 2026-11-06 "쓸 순 있지만 내가 너에게 명령할때 codex로 구현하고 mcp 활용하라고 사용 허락할때만"). "codex로 구현" 만으로는 허락이 아니다. 허락이 있으면 `tools/codex-unity.ps1 -PromptFile <파일> [-Write] -Unity` 로 부르고, 지시서에 `Unity MCP: 이 실행에서 허용` 줄과 쓸 수 있는 도구를 적는다. 허락이 없으면 `-Unity` 를 빼고(쓰기면 위 스크립트, 읽기 전용이면 companion 을 그대로) 지시서에 `Unity MCP: 허용 안 됨` 을 적는다. 스크립트는 `-Unity` 를 준 실행 동안만 `~/.codex/config.toml` 의 도구 승인을 `approve` 로 두고 끝나면 되돌린다. 서버 이름은 머신마다 달라(`unity_mcp`, `unity-mcp`) relay 를 쓰는 서버를 찾아 쓴다. 스크립트가 강제 종료돼도 따로 띄운 감시 프로세스가 지운다. 전원이 끊긴 뒤에는 `-Status` 로 보고 `-Close` 로 닫는다. 승인을 설정에 남겨 두지 않는다.
- **Codex 의 Blender MCP 는 평소 꺼 두고, 사용자가 그 작업에서 허락할 때만 한 실행 동안 연다** (사용자 2026-11-14 "codex로 구현하라" + 방식 "가"). `~/.codex/config.toml` 에 `[mcp_servers.blender]`(`uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`)를 `enabled = false` 로 등록해 둔다(`codex mcp list` 에 `disabled`). 사용자 설정이라 PC 마다 등록한다 — `D:/PCUBE` PC 는 2026-11-14. 허락이 있으면 `tools/codex-unity.ps1 -PromptFile <파일> [-Write] -Blender` 로 부르고, 지시서에 `Blender MCP: 이 실행에서 허용` 줄을 적는다. 스크립트는 그 실행 동안만 서버를 `enabled = true` 로 바꾸고 `blender-artist` 와 같은 도구 4개(`get_addon_status`·`get_scene_info`·`execute_blender_code`·`look`)에 `approve` 를 준 뒤 되돌린다. 외부 에셋·생성형 도구(`search_assets`·`import_asset`·`generate_3d`)는 승인하지 않는다. 닫는 방식(finally·감시 프로세스·`-Status`/`-Close`)과 표지는 `-Unity` 와 같아서, 한쪽이 열려 있으면 다른 실행은 열지 못하고 오류로 끝난다. 설정 파일의 검사·쓰기·복원은 잠금 하나(`Local\protoharness-codex-unity` 뮤텍스)로 묶고 임시 파일을 옮겨 쓴다. 실행의 finally·감시 프로세스는 자기가 소유한 문만 닫고, `-Close` 는 소유와 상관없이 닫는다. Blender 는 하나다 — Codex 가 쓰는 동안 Claude(메인·`blender-artist`)는 Blender 를 부르지 않는다. 지시서에는 `blender-artist` 정의의 쓰기 범위·세이프 모드·저장 규칙을 옮겨 적는다(Codex 는 그 정의를 읽지 않는다).
  - **사용자가 Codex 를 직접 쓸 때**(Claude 한도·토큰 불균형): 설정은 `enabled = false` 그대로 두고 그 세션만 `codex -c mcp_servers.blender.enabled=true` 로 켠다(`-c` 는 그 실행에만 `config.toml` 값을 덮어쓴다). 자주 쓰면 같은 값을 `~/.codex/<이름>.config.toml` 에 두고 `codex -p <이름>` 으로 얹어도 된다. 설정 파일의 `enabled` 를 손으로 `true` 로 바꿔 두지 않는다 — 닫힌 동안에도 `search_assets`·`generate_3d` 가 목록에 남는다. 대화형이라 도구 승인은 사용자가 그때마다 한다. 이때도 Blender 는 하나다 — Claude 는 그동안 Blender 를 부르지 않는다 (`docs/DECISIONS.md` 2026-11-14 "Codex 직접 사용 때 Blender MCP").
  - 실측 (2026-11-14, `D:/PCUBE`, codex-cli 0.165.0, 읽기 실행 `-Effort low`): ① 닫힘 — `blender` 서버가 도구 목록에 없음 ② `-Blender` — `get_addon_status` 성공(`5.2.3 LTS`, 텔레메트리 false, 라이브러리·생성기 off), 승인 안 한 `search_assets` 는 `MCP tool call requires approval, but approval policy is never` ③ 다시 닫힘 — 서버 없음. 실행 뒤 설정 파일은 열기 전과 같았다(`-Status` `closed`).
- **stop 리뷰 게이트(`/codex:setup --enable-review-gate`)는 켜지 않는다.** 파일을 고친 턴마다 끝에서 Codex 리뷰가 돌고 최대 900초를 기다린다(플러그인 `hooks/hooks.json`). 켜려면 합의한다.

### 7-6. Antigravity·교차 검토

Antigravity(`agy`)는 세 번째 모델 계열(Gemini)이다 (`docs/DECISIONS.md` 2026-11-25 "Antigravity 편입과 교차 검토"). 설정·훅 사실은 `docs/RULES/CODEX-AGY.md` 에 있다. Claude·Codex 와 같은 규칙(`CLAUDE.md`, `docs/RULES/`)을 따르고 사본을 만들지 않는다.

**쓰는 곳** — 사용자가 지시하거나, 승인된 `배정:` 줄(`docs/RULES/SUBAGENTS.md` §7-0)에 있을 때만 쓴다.

| 용도 | 쓰기 | 지키는 것 |
|---|---|---|
| 조사 (외부 API·패키지 문서·레퍼런스가 필요한 작업) | ❌ | 출처 URL 을 붙인다. 코드에 대한 말은 `경로:줄` (`docs/RULES/SUBAGENTS.md` §7-4) |
| 시각 검수 (렌더·스크린샷) | ❌ | 지적만 한다. 채택은 사용자가 정한다 |
| 막혔을 때 진단 (§4-5 에서 3번 실패한 뒤) | ❌ | 가설과 확인 방법을 나눠 적는다 |
| 작은 구현 (UI·`tools/`·`fix/`) — `tools/agy-run.ps1`(`-Role fix`)·Orca 서브 세션 | ✅ | §3 합의와 §9 브랜치. 서브 세션은 비-Unity sparse 트리만(`docs/RULES/WORKTREE.md` §9-4). 시뮬·씬·프리팹·에셋은 맡기지 않는다 |
| Unity 전체 메인 작업 — **Antigravity 가 메인 세션일 때** | ✅ | 메인 트리에서 직렬로, 시뮬·씬·프리팹·에셋 포함. §3 합의·CLAUDE.md §0·§9 를 지킨다. 병합 전 검토는 `docs/RULES/SUBAGENTS.md` §7-0 "Antigravity 가 메인 세션일 때" |

- 무인 실행(`/goal`·`/schedule`)과 같은 작업 트리의 병렬 쓰기는 하지 않는다. 예외는 아래 "Claude 가 agy 를 부를 때" 하나다. `--dangerously-skip-permissions`·Turbo·`always-proceed` 로 돌리지 않는다.
- 검토·검수는 **Gemini 모델로** 한다. Antigravity 안에서 Claude 모델을 고르면 다른 계열이 아니다.
- Antigravity 가 만든 커밋에는 `Assisted-by: Antigravity (<모델 이름>)` 줄을 붙인다. git 작성자가 사용자와 같아 이 줄이 없으면 누가 썼는지 남지 않는다.
- Unity·Blender MCP 는 사용자가 그 작업에서 허락할 때만 쓴다. 에디터와 Blender 는 한 번에 한쪽만 쓴다 (CLAUDE.md §7 병렬 절대 금지).
- **Antigravity 의 Blender MCP** — 사용자 머신 로컬 `~/.gemini/config/mcp_config.json` 에 `blender`(`uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`)를 등록해 둔다(사용자 설정이라 PC 마다). 메인 트리에서만 사용자 허락 아래 쓴다 — 서브 트리에서는 `guard.ps1` 이 막는다(`docs/RULES/WORKTREE.md` §9-4 6). 외부 에셋·생성형 도구(`search_assets`·`import_asset`·`generate_3d`)는 쓰지 않는다(`.claude/agents/blender-artist.md` 와 같은 제약). 이 금지는 메인 트리에서 **규칙으로만 지킨다** — `guard.ps1` 은 메인 트리의 MCP 호출을 통과시키므로 기계로 막지 않는다. 다른 도구와 동시에 쓰지 않는다.
- **Antigravity 메인에서 하네스 파일을 고칠 때** — 아래 `guard.ps1` 이 Antigravity 의 편집을 deny 한다. 우회하지 않고 승인된 Claude 서브 세션(sparse 트리, `docs/RULES/WORKTREE.md` §9-4 6)이나 사용자에게 맡긴다.
- 작업 트리 하나에 쓰는 도구는 한 번에 하나다. 다른 도구로 넘길 때는 쓰던 쪽이 커밋하거나 남은 변경을 보고한 뒤 넘긴다. 비-Unity sparse worktree(`docs/RULES/WORKTREE.md` §9-4)는 별도 작업 트리로 본다.

**교차 검토** — 구현한 모델 계열은 그 변경의 검토자가 될 수 없다. 병합 메시지에 `구현:`·`검토:` 를 적는다 (CLAUDE.md §9-2).

| 구현 | 검토 |
|---|---|
| claude | codex. 시각 작업이면 antigravity 도 된다. **Codex 사용량 소진(원문 확인, §7-5)이면** 시각 작업이 아니어도 antigravity(Gemini 모델)가 대체 검토한다 |
| antigravity | codex (공통 필수 — 비-Unity(`tools/select-tests.ps1` 단독 포함)는 `--base dev` Codex 리뷰 1회, Tier 2~4 는 체크리스트 초점을 넣은 Codex 리뷰 1회, 형태는 §7-5 "쓰는 곳". Antigravity 자체 대조는 세지 않는다). §7-5 "리뷰 규모" Tier 1 고위험 `Assets/` 변경(`tools/select-tests.ps1` 을 `Assets/` 변경과 함께 바꾼 것 포함)이면 claude 도 필수 (`agent-relay -Role review -Effort high` 또는 Claude 세션). **Codex 사용량 소진(원문 확인, §7-5)이면** claude 가 대체 검토한다(`agent-relay.ps1 -Target claude -Role review -Effort high` 또는 Claude 세션) — Tier 2~4·비-Unity 는 `.claude/agents/unity-reviewer.md` 체크리스트를 포함한 1회, Tier 1·하네스 파일은 위 필수 claude 검토로 갈음하고 소진 원문을 보고에 함께 적는다 |
| codex | claude |
| 하네스 파일 | 구현하지 않은 모델 **+ 사용자 승인** |
| 문서만 (아래 "문서 면제") | 없음 — 누가 구현했든 병합 전 리뷰를 부르지 않는다 |

- **문서 면제** (사용자 2026-12-23, `docs/DECISIONS.md` "리뷰 Tier 판정 스크립트와 문서 면제"): `dev...HEAD` 의 모든 파일(이동이면 옮기기 전 경로도)이 `docs/` 아래이고 `docs/RULES/` 가 하나도 없으면 병합 전 리뷰를 부르지 않는다. 하네스 파일·`tools/`·그 밖의 파일이 하나라도 섞이면 면제하지 않는다. 병합 메시지에 `검토: 없음 — 문서 면제` 로 적고, 문서 검증(`docs/RULES/BRANCHING.md` §9-2)과 §3-1 합의(`docs/DECISIONS.md` 확정 항목 변경)는 그대로 한다. 사용자가 리뷰를 지시하면 부른다. §7-5 "쓰는 곳" 과 `docs/RULES/SUBAGENTS.md` §7-0 의 "모든 변경" 보다 이 줄이 앞선다.
- 하네스 파일: `CLAUDE.md`, `AGENTS.md`, `.claude/settings*.json`, `.claude/agents/`, `.codex/`, `.agents/`, `tools/hooks/`, `tools/sub-launch.ps1`, `docs/RULES/`. `tools/hooks/guard.ps1` 이 파일 편집 도구로 고치는 것을 Claude 는 ask, Codex·Antigravity 는 deny 로 잡는다. 셸로 쓰는 것은 잡지 못한다 — 셸로 돌아가지 않는다 (CLAUDE.md §3-4).
- **Codex 소진 대체 검토** (§7-5 "Codex 가 실패하면 시끄럽게"): 혼합 구현 등으로 `구현:` 에 없는 계열이 Codex 말고 남아 있지 않으면 대체할 수 없다 — 기존대로 사용자에게 묻고 `검토: 없음 — <사용자 말>` 로 적는다. 단, 혼합 구현이 하네스 파일을 바꿨으면 면제하지 않고 Codex 리뷰가 가능해질 때까지 병합을 미룬다(세 계열 모두 구현한 경우만 아래 혼합 구현 줄의 면제를 따른다). 대체 검토를 했으면 병합 메시지의 `검토:` 줄 값은 기존 형식(`claude`·`antigravity`) 그대로 쓰고(`tools/hooks/session-start.ps1` 이 이름으로 읽는다), 병합 메시지 본문·보고·`docs/DECISIONS.md` 에 `Codex 리뷰 못 함: <소진 원문>` 과 대체 사유를 함께 남긴다. 사유 줄은 `검토:` 로 시작하지 않게 쓴다 — 그 스크립트는 `검토:` 로 시작하는 줄이 정확히 하나일 때만 읽고, 둘이면 기록 없음으로 알린다.
- codex 가 구현한 브랜치에서는 §7-5 의 병합 전 Codex 리뷰가 같은 계열이라 부르지 않고 `검토:` 로도 세지 않는다. Claude 검토는 §7-5 "리뷰 규모" 표를 따른다(사용자가 Codex 를 직접 쓰는 세션이면 relay 또는 Claude 세션 대조).
- 혼합 구현(예: `구현: claude, codex`)의 독립 검토자는 `구현:` 에 없는 모델 계열이다. `구현:` 에 있는 계열의 리뷰(예: `구현: claude, codex` 의 `unity-reviewer`·Codex 리뷰)는 체크리스트·설계 보조일 뿐 `검토:` 로 세지 않고, 없는 계열의 리뷰는 센다(예: `구현: claude, antigravity` 의 Codex 리뷰는 `검토: codex`). 혼합 구현이 하네스 파일을 바꿨으면 사용자 한 사람이 모델 검토와 승인을 겸하지 않는다 — 구현하지 않은 모델이 없을 때(세 계열 모두 구현)만 사용자가 `검토: 없음 — <사용자 말>` 로 면제한다(CLAUDE.md §9-2).
- 검토자는 지적만 하고 고치지 않는다. 고치는 것은 구현한 쪽이거나 사용자가 정한다.

**Orca 서브 세션과 `agy-run` 의 차이** — 병렬로 일 하나를 통째로 넘길 때는 Orca 서브 세션(`tools/sub-launch.ps1`, `docs/RULES/WORKTREE.md` §9-4 6)을 쓴다. `agy-run` 은 Claude 작업 도중의 짧은 질문·검수용이다.

| | `agy-run` | Orca 서브 세션 |
|---|---|---|
| 형태 | 비대화형 한 번, 왕복 최대 2번 | 자기 sparse 트리의 일반 세션 |
| 다른 트리 | 실행하는 동안 모든 트리가 멈춘다 | 멈추지 않는다 |
| 쓰기 | `-Allow` 파일만, 셸·MCP 닫힘 | 자기 트리의 허용 경로만(`guard.ps1`), Unity·Blender MCP 거부 |
| Claude 토큰 | 지시서·결과 읽기·검증까지 | 파견문과 최종 검토 |

**Claude 가 agy 를 부를 때 (`tools/agy-run.ps1`)** — 사용자가 agy 에 맡기라고 지시한 작업만 (`docs/DECISIONS.md` 2026-11-25 "Claude 가 agy 를 부르는 실행"). 시뮬은 위 표대로 맡기지 않는다(스크립트는 판정하지 못한다). 실행·지시서·실행 중 제약·종료 코드·왕복 → `docs/RULES/WRAPPERS.md` "Claude 가 agy 를 부를 때".

**자동 중계 (`tools/agent-relay.ps1`, `review`/`ask` 전용)** — 비대화형 읽기 전용 교차 검토·질의와 결과(세션ID·토큰·비용)를 파일로 주고받는다 (`docs/DECISIONS.md` 2026-11-25 "Claude 비대화형 교차 검토 중계 스크립트"). 쓰기(`fix`)·자동 왕복 루프는 두지 않는다. §7-6 교차 검토 표와 다른 조합(예: Codex 사용량 소진 대체가 아닌데 시각 작업이 아닌 `claude` 구현을 `agy` 가 검토)은 병합의 독립 검토(`검토:`)로 세지 않는다. 실행·가드·종료 코드와 판정 → `docs/RULES/WRAPPERS.md` "자동 중계".
