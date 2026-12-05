# 서브에이전트 운영 — CLAUDE.md §7-0 · §7-1 · §7-2 · §7-3 · §7-4 · §7-5 · §7-6

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다.
> **읽는 시점**: 서브에이전트·Orca 서브 세션을 파견하거나 Codex·Antigravity 를 부르기 전, 그 둘로 작업하거나 교차 검토하기 전, 단계별 에이전트·모델·노력을 고를 때.
> 파견 기본값(사용자가 지시하지 않으면 파견하지 않는다)·착수 한 줄·**병렬 절대 금지**는 CLAUDE.md §7 에 있다. 파견 여부는 그쪽에서 먼저 판단하고, 세부 기준은 아래 §7-3 이다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md 에 사본을 두지 않는다.

### 7-0. 작업별 배정·모델·노력

요청을 받으면 착수 한 줄(CLAUDE.md §7-3)로 `분류 → 대상 → 에이전트 / 모델 / 노력` 을 알린다. 파견·서브 세션이 있으면 §3-2 요청서의 `배정:` 줄에 적고 계획 승인과 함께 받는다. 단계마다 따로 묻지 않는다 (`docs/DECISIONS.md` 2026-12-02 "작업별 모델 배정과 Orca 서브 세션").

| 분류 | 기본 배정 | 모델 / 노력 | 부르는 방법 | 승인 |
|---|---|---|---|---|
| 소규모 조회 (1–2 파일, 위치 찾기) | 메인 직접 | 세션 설정 | — | 불필요 |
| 대량 탐색 (독립 영역 3개 이상, CLAUDE.md §7-3) | `unity-explorer` | opus / medium | Agent | `배정:` 또는 사용자 지시 |
| 설계 (시뮬 규칙·공개 API·새 시스템) | 메인, 또는 `unity-architect`·`gameplay-designer` | opus / high | 메인 직접 또는 Agent | 메인이면 §3 합의, Agent 면 §3 합의 + `배정:` |
| 구현 (`Assets/` 의 표현·흐름, §7-5 Tier 2·4) | `unity-implementer` | opus / medium | Agent | §3 합의 + `배정:` |
| 구현 (`Assets/` 의 §7-5 Tier 1 경로·공개 API) | `unity-implementer` | opus / **high** (호출 때 `effort: high`) | Agent | §3 합의 + `배정:` |
| 구현 (`tools/`·`docs/`·하네스 — `Assets/` 밖) | 메인 직접, 또는 Orca 서브 세션 | 세션 설정 / `claude-opus-5-5` medium·`gemini-4-neon-medium` | 메인 또는 `tools/sub-launch.ps1` | §3 합의 (+ 서브면 `배정:`) |
| 검증 (Unity MCP) | `unity-verifier` | opus / medium | Agent | `배정:` |
| 체크리스트 리뷰 | `unity-reviewer` | opus / high | Agent | §7-5 "리뷰 규모" Tier 1~3 은 병합 전 1회 지시 없이(CLAUDE.md §7-3 예외) |
| 독립 교차 검토 — claude 구현 | Codex `adversarial-review` | `gpt-6.2-sol` / config 의 `model_reasoning_effort` | companion (§7-5) | §7-5 표대로 병합 전 1회 지시 없이(CLAUDE.md §7-3 예외) |
| 독립 교차 검토 — antigravity 구현 | Codex 리뷰(공통 필수). §7-5 "리뷰 규모" Tier 1 `Assets/` 변경·하네스 파일 변경이면 Claude 도 | Codex `gpt-6.2-sol` / config 의 `model_reasoning_effort`, Claude `claude-opus-5-5` / high | Codex: Claude 세션은 companion `adversarial-review`, Antigravity 메인은 네이티브 `codex --sandbox read-only review`(형태는 §7-5 "쓰는 곳"). Claude: `agent-relay.ps1 -Target claude -Role review -Model claude-opus-5-5 -Effort high` 또는 Claude 세션 | 병합 조건(§7-6 교차 검토 표, CLAUDE.md §9-2 `검토:`). 방식은 §7-5 "리뷰 규모" |
| 독립 교차 검토 — codex 구현 | Claude | `claude-opus-5-5` / high | `unity-reviewer` 또는 `agent-relay.ps1 -Target claude -Role review -Model claude-opus-5-5 -Effort high` | 병합 조건(§7-6 교차 검토 표, CLAUDE.md §9-2 `검토:`). 방식은 §7-5 "리뷰 규모" |
| 외부 조사·시각 검수 | Antigravity 서브 세션 | `gemini-4-neon-medium` (시각 검수는 `gemini-4-neon-high`) | `tools/sub-launch.ps1` (`docs/RULES/BRANCHING.md` §9-4 6) | `배정:` |
| 비-Unity 조사·설계 초안 (병렬, 쓰기 없음) | Claude 또는 Antigravity 서브 세션 | `claude-opus-5-5` medium / `gemini-4-neon-medium` | `tools/sub-launch.ps1` | `배정:` |

- **High 올림 기준** — 사전에 기계적으로 판정한다. 구현 대상이 §7-5 Tier 1 경로에 닿거나 공개 API(다른 스크립트가 부르는 시그니처)를 바꾸면 high. Tier 판정의 30줄 문턱은 여기서 쓰지 않는다. Medium 으로 시작했다가 작업 중 닿으면 CLAUDE.md §3-3 대로 멈추고 배정을 다시 올린다. High 로 올릴 때는 착수 줄에 이유 한 줄을 붙인다.
- **Unity 작업은 메인 트리 하나에서 직렬**이다(CLAUDE.md §9-2). 서브 세션은 Unity 경로를 쓰지 않고 Unity·Blender MCP 를 부르지 않는다 — 구현·컴파일·테스트는 메인 세션 몫이다. 병렬로 넘길 수 있는 일이면 착수 줄에 `병렬 후보: <에이전트>` 를 붙인다.
- **자동 파견** — 승인된 `배정:` 에 따라 메인이 `tools/sub-launch.ps1` 로 서브 세션을 띄우는 것은 `docs/RULES/BRANCHING.md` §9-4 6 의 시범을 통과한 뒤에 켠다. 그 전에는 사용자가 지시할 때만 띄운다. `tools/agy-run.ps1` 은 자동으로 부르지 않는다(아래 §7-6, 실행하는 동안 모든 트리가 멈춘다).
- **사용자가 Orca 에서 직접 연 Codex·Antigravity 세션**도 같은 표를 따른다. 입구는 `AGENTS.md` 다.
- **Antigravity 가 메인 세션일 때** (사용자 2026-12-03, `docs/DECISIONS.md` 2026-12-03 "Orca Antigravity 메인 세팅"):
  - Unity 전체 메인 작업(탐색·설계·구현·Unity MCP 검증)을 메인 트리에서 직렬로 직접 한다. 표의 `unity-*` Agent 행은 메인 직접으로 읽는다. 할 수 있는 일의 범위는 §7-6 "쓰는 곳" 표의 구현 행이다.
  - `.claude/agents/` 서브에이전트는 Claude 전용이다. 비-Unity 병렬 작업은 `tools/sub-launch.ps1` 로 Claude·Antigravity Orca 서브 세션에 맡긴다(`docs/RULES/BRANCHING.md` §9-4 6).
  - 병합 전 자동 검토(사용자 지시 없이 1회, `docs/DECISIONS.md` 2026-12-05 "하네스 보호 문서 정합화"): ① **공통 필수 Codex** — `구현:` 에 `codex` 가 없는 모든 변경(`구현: antigravity` 의 비-Unity·Tier 1~4, Claude 서브에 위임한 `구현: claude` 포함)은 `codex --sandbox read-only review --base dev`(§7-5 "쓰는 곳")를 부른다. `구현: antigravity` 의 Tier 2~4 는 §7-5 "쓰는 곳" 의 체크리스트 초점 형태(`--base` 없이 지시에 범위를 적는다)로 부르고 이 1회로 끝낸다. ② **Claude 독립 검토·체크리스트** — `구현: antigravity` 의 §7-5 "리뷰 규모" Tier 1 `Assets/` 변경, 하네스 파일 변경(§7-6), 또는 `구현: codex` 일 때 `tools/agent-relay.ps1 -Target claude -Role review -Base dev -RunId <고유ID> -PromptFile <지시서> -Model claude-opus-5-5 -Effort high` 를 더한다. 누가 `검토:` 가 되는지는 §7-6 교차 검토 표다.
  - Antigravity 세션에서 `git` 쓰기, `tools/sub-launch.ps1`·`orca` CLI, `tools/agent-relay.ps1`, `codex --sandbox read-only review` 는 샌드박스 밖(`BypassSandbox: true`)에서 실행해야 한다.
- 하네스 파일(§7-6 목록)을 바꾸는 배정은 어느 행이든 구현하지 않은 모델의 검토와 **사용자 승인**이 함께 필요하다(§7-6 교차 검토 표).

**모델·노력을 넘기는 곳**
- Claude 서브에이전트: frontmatter(`.claude/agents/<이름>.md`)가 기본값이다. 호출 때 넘긴 `effort` 가 frontmatter 를 이긴다(Claude Code v2.1.292 이상, 공식 문서 sub-agents). 환경 변수 `CLAUDE_CODE_EFFORT_LEVEL`·`CLAUDE_CODE_SUBAGENT_EFFORT` 는 둘 다 이기므로 설정하지 않는다. 호출 때 `model` 은 별칭만 받으므로 모델은 frontmatter 의 전체 ID 로 둔다.
- Codex companion: `--model` 만 받는다. 노력은 `~/.codex/config.toml` 의 `model_reasoning_effort` 이고, 보고에는 "노력: config `<값>`" 으로 적는다.
- `tools/agy-run.ps1`: `-Model`(기본 `gemini-4-neon-high`). `tools/agent-relay.ps1`: `-Model`·`-Effort`(생략하면 `-Role review` 는 `high`, `-Role ask` 는 `medium`. 실제 값은 `result.json` 의 `effort` 와 콘솔 요약 `effort=` 에 남는다, `tools/agent-relay.ps1:832`·`:986`·`:1026`).
- Orca 서브 세션: `tools/sub-launch.ps1 -Model -Effort`. 실제로 돈 모델·노력이 요청값과 같은지는 시범에서 대조한다. 확인하기 전에는 보고에 "요청값만 확인" 이라고 적는다.
- 메인 세션의 모델·노력은 사용자의 세션 설정(`/model`)이다. 규칙은 바꾸지 않는다.

### 7-1. 7종

| 에이전트 | 작업 | 쓰기 | 모델 | 노력 |
|---|---|---|---|---|
| `unity-explorer` | 탐색 | ❌ | `claude-opus-5-5` | medium |
| `unity-architect` | 구조 분석 | `docs/` 만 | `claude-opus-5-5` | high |
| `unity-reviewer` | 리뷰 (§0/§1/§5/§4-4 체크리스트) | ❌ | `claude-opus-5-5` | high |
| `unity-implementer` | 생성 | `Assets/` | `claude-opus-5-5` | medium (§7-0 기준이면 호출 때 high) |
| `unity-verifier` | 검증 (Unity MCP) | ❌ | `claude-opus-5-5` | medium |
| `blender-artist` | 모델링 (Blender MCP) | `art-src/` 만 | `claude-opus-5-5` | high |
| `gameplay-designer` | 기획 (피드백 → 가설·변경안·플레이테스트 설계·요청서 초안) | ❌ | `claude-opus-5-5` | high |

- `blender-artist` 는 사용자의 열린 Blender 하나에 붙는다. 같은 Blender 를 두 에이전트(Claude·Codex 포함)가 동시에 쓰지 않는다. 결과를 `Assets/` 로 옮기는 것은 승인받은 `unity-implementer` 작업이다 (`docs/DECISIONS.md` 2026-11-09 "Blender 아트 에이전트").

- `gameplay-designer` 를 쓰는 때: 플레이 피드백이 들어왔거나 구현 전에 선택지가 갈릴 때. 파견 여부는 §7-3(사용자가 지시할 때)을 따른다. 파견문에는 `git rev-parse HEAD` 값을 적는다 — 이 에이전트는 Bash 가 없어 인덱스 신선도를 스스로 확인하지 못한다. 역할 경계와 응답 형식은 정의(`.claude/agents/gameplay-designer.md`)가 원본이다 (`docs/DECISIONS.md` 2026-11-09 "기획 에이전트").

- 읽기 전용 에이전트(`unity-explorer`·`unity-reviewer`·`gameplay-designer`)는 Bash 가 없다. git 값은 메인이 파견문에 넣는다 (`docs/DECISIONS.md` 2026-11-15 "읽기 전용 에이전트의 Bash").
  - `unity-reviewer`: 메인이 `git diff <base>...HEAD` 를 scratchpad 파일로 저장하고, 파견문에 그 **파일 경로와 base·HEAD 해시**, 작업 트리가 HEAD 와 같은지, **전체 `git diff --name-status <base>...HEAD` 출력**(그리고 `tools/select-tests.ps1` 변경이나 새 PlayMode 테스트가 있으면 `tools/select-tests.ps1 -Range <base>...HEAD` 실행 출력)을 적는다. 없으면 리뷰어는 리뷰하지 않고 되묻는다. 병합 전 리뷰(§7-5 "리뷰 규모")는 그 브랜치를 체크아웃하고 `Assets/` 에 커밋 안 한 변경이 없는 상태에서 파견한다 — 작업 트리가 HEAD 와 다르면 리뷰어가 `리뷰 미완료` 로 답하고, 그 결과는 병합 리뷰로 세지 않는다.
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
- **사용자가 파견을 지시하지 않았을 때** ← 현재 기본값(CLAUDE.md §7 에 남김). 예외는 병합 전 리뷰 둘과 승인된 `배정:` 줄이다 — §7-5 "리뷰 규모" Tier 1~3 의 `unity-reviewer` 1회, 같은 절 표의 Codex 설계 리뷰 1회, CLAUDE.md §3-2 요청서의 `배정:` 줄에 적어 승인받은 파견·Orca 서브 세션.

### 7-4. 파견할 때 지키는 것

- 에이전트는 이 대화를 모른다. 파견 프롬프트에 **경로·범위·판정 기준·안 할 것**을 전부 적는다. "아까 그거" 같은 지시는 통하지 않는다.
- 돌아온 결과를 그대로 믿지 않는다. **`경로:줄` 근거가 없는 주장은 되묻는다.** → §4-1
- 에이전트가 규칙 위반을 저질렀으면 결과를 버리고 보고한다. 조용히 고쳐 쓰지 않는다.

### 7-5. Codex

`codex` 플러그인(`/codex:*`)은 다른 모델 계열의 에이전트를 부른다. 구현자(Claude)와 다른 눈이 필요한 곳에만 쓴다 (`docs/DECISIONS.md` 2026-10-26 "Codex 역할"). Codex 쪽 설정·훅 사실은 `docs/RULES/CODEX-AGY.md` 에 있다. Codex 로 검증 에이전트(`unity-verifier` 등)를 돌리기 전에는 그 문서를 읽는다 — Codex 에서는 `tools:` 쓰기 차단이 걸리지 않는다.

**쓰는 곳** — 모두 읽기 전용이다.

| 용도 | 명령 (`<cc>` = 플러그인의 `scripts/codex-companion.mjs`) | 언제 | 에이전트가 스스로 부르나 |
|---|---|---|---|
| 계획 반박 | `node <cc> adversarial-review --wait <초점>` | §3-2 합의 요청서를 `docs/` 파일로 둔 뒤, 승인 **전에**. 반박과 그에 대한 답을 요청서에 붙여 승인을 받는다 | 사용자가 지시할 때만 |
| 설계·정합성 리뷰 | `node <cc> adversarial-review --wait --base dev <초점>` | `feature → dev` 병합 전. §0/§1/§5/§4-4 체크리스트는 아래 "리뷰 규모" 대로 맡는다 | **`구현:` 에 `codex` 가 없는 브랜치는 1회 지시 없이 부른다**(시각 작업을 사용자가 `antigravity` 검수 하나로 독립 검토하게 정했으면 생략해도 된다). 다시 부르는 것은 지시가 있을 때만 |
| ↳ Antigravity 메인 세션 | 네이티브 `codex --sandbox read-only review --base dev` (플러그인 `<cc>` 는 Claude 세션 것이다. 옵션 없이 실행하면 기본 프로필의 `workspace-write` 로 돌아 읽기 전용 리뷰 규칙에 어긋난다 — 2026-12-03 실측) | `구현:` 에 `codex` 가 없는 모든 변경(`구현: antigravity` 의 비-Unity·Tier 1~4, Antigravity 메인에서 Claude 서브에 위임한 `구현: claude` 변경 포함)의 `feature → dev` 병합 전 (§7-0 "Antigravity 가 메인 세션일 때"). **형태**: 체크리스트 초점이 없으면(비-Unity 등) `--base dev` 만 주고 지시는 주지 않는다 — `--base` 와 리뷰 지시(PROMPT 인자)는 함께 받지 않는다(2026-12-05 실측 `the argument '--base <BRANCH>' cannot be used with '[PROMPT]'`). `구현: antigravity` 의 Tier 2~4 처럼 아래 "리뷰 규모" 체크리스트 초점을 넘길 때는 `--base` 를 빼고 `codex --sandbox read-only review "<지시>"` 의 지시에 범위 `git diff dev...HEAD` 와 `.claude/agents/unity-reviewer.md` 체크리스트를 적거나, `codex exec --sandbox read-only "<지시>"` 를 쓴다 | 1회 지시 없이 부른다. 다시 부르는 것은 지시가 있을 때만 |
| 넓은 탐색 | `node <cc> task --wait "<읽기 전용 …>"` | §7-3 "파견한다" 에 해당할 때(독립 영역 3개 이상 등). 1–2 파일은 직접 읽는다 — Codex 는 호출 한 번의 고정비가 크다(2026-10-26 T1: 파일 2개에 입력 407k) | 사용자가 지시할 때만 (§7-3) |
| 막혔을 때 진단 | `node <cc> task --wait "<읽기 전용 …>"` | §4-5 에서 3번 실패한 뒤, 보고하는 다음 후보 중 하나로 | 사용자가 지시할 때만 |

- **에이전트는 스크립트를 Bash 로 직접 부른다.** 플러그인 에이전트 `codex:codex-rescue` 와 `/codex:rescue` 는 쓰지 않는다. 전달만 하는 데 Claude 토큰이 든다(2026-10-26 T1 약 29k). 게다가 실패하면 "return nothing"(`agents/codex-rescue.md`)이라 빈 결과가 돌아온다. `<cc>` 위치는 플러그인 설치 경로라 머신마다 다르다. 실행할 때 구한다 (CLAUDE.md 맨 위).
- **`task` 에 `--write` 를 붙이지 않는다.** 없으면 `read-only` sandbox 로 돈다(`codex-companion.mjs` `sandbox: request.write ? "workspace-write" : "read-only"`). 리뷰는 늘 `read-only` 다.
- 사용자는 같은 일을 슬래시 명령(`/codex:adversarial-review`·`/codex:review`·`/codex:rescue`)으로 직접 할 수 있다.
- Codex 결과도 §7-4 와 같이 다룬다. `경로:줄` 근거가 없는 주장은 되묻는다.
- **Codex 가 실패하면 시끄럽게** (§5): 호출이 0 이 아닌 코드로 끝나거나, 오류를 내거나(사용량 소진 포함), 결과가 비면 그 원문을 보고에 `Codex 리뷰 못 함: <원문>` 으로 적는다. 리뷰 없이 병합할지는 사용자에게 묻는다. 조용히 건너뛰거나 Claude 리뷰만으로 대신했다고 쓰지 않는다.
- **리뷰 규모**: §0/§1/§5/§4-4 체크리스트(`.claude/agents/unity-reviewer.md`)를 누가 맡을지는 `dev...HEAD` 를 아래 표에 위에서부터 대어 **처음 맞는 행 하나**로 정한다 (`docs/DECISIONS.md` 2026-10-26 "리뷰 규모", 2026-11-28 "`unity-reviewer` 위험 우선 4단"). 누가 독립 검토자(`검토:`)인지는 이 표가 아니라 §7-6 교차 검토 표가 정한다.
  - 줄 수를 세는 대상 `CODE`: `git diff --name-status dev...HEAD -- ':(glob)Assets/**/*.cs' ':(glob)Assets/**/*.asmdef' ':(glob)Assets/**/*.asmref' ':(glob)Assets/**/*.shader' ':(glob)Assets/**/*.hlsl' ':(glob)Assets/**/*.compute' 'tools/select-tests.ps1'`. 줄 수는 그 행이 말하는 파일군 전체의 `git diff --numstat` 추가+삭제 **합계**다(파일마다 따로 세지 않는다).
  - 표의 경로: `Runtime/Net/**`·`Runtime/ChainRush/Control/**`·`Editor/ChainRush/**`·`Tests/PlayMode/TestLogs.cs` 는 `Assets/_Project/Scripts/` 기준, 그 밖의 이름(`Ticks.cs`·`Motion/**`·`Flow/**`·`ChainRushHud.cs` 등)은 `Assets/_Project/Scripts/Runtime/ChainRush/` 기준이다.
  - 비-코드 에셋(`.prefab`·`.unity`·`.asset`·`.mat`·`.fbx`·`.png`·`.meta`)과 `Packages/`·`ProjectSettings/` 는 줄 수에 넣지 않는다. 메인이 전체 `git diff --name-status dev...HEAD` 로 §0 금지 파일·`.meta` 짝·`Assets/TutorialInfo/` 접촉을 늘 본다.
  - `Assets/`·`Packages/`·`ProjectSettings/` 에 닿지 않는 브랜치(`tools/select-tests.ps1` 만 바꾼 것 포함)는 이 표의 대상이 아니다. CLAUDE.md §9-2 문서 검증(도구는 실제 실행 결과)과 §7-6 독립 검토만 한다.

  | 행 | 조건 (`dev...HEAD`) | 체크리스트를 맡는 쪽 |
  |---|---|---|
  | **Tier 1** 고위험 | 하나라도: ① `.asmdef`·`.asmref` 변경, 또는 `Assets/_Project/Scripts/` 밖의 `.cs` ② 틱·직렬화·프로토콜·입력 핵심(`Ticks.cs`, `SimSnapshot.cs`, `RacerState.cs`, `RunnerProfile.cs`, `Runtime/Net/**`, `Runtime/ChainRush/Control/**`) 변경 — 줄 수 무관 ③ 코어 시뮬·레이스·봇·트랙(`Motion/**`, `Bots/**`, `Track/**`, `Race/**` 중 `TrackLook.cs`·`CircuitScenery.cs` 제외, 루트 `RunnerMotor.cs`·`GrappleController.cs`·`ChainRushGame.cs`) 합산 **> 30줄**, 또는 새 파일·삭제·이동·공개 시그니처 변경 ④ 에디터 빌더(`Editor/ChainRush/**`) 새 `.cs` 또는 합산 **> 100줄** ⑤ 테스트 무결성: `Tests/PlayMode/TestLogs.cs`, `tools/select-tests.ps1`(`Assets/` 변경과 함께 바꾼 경우만 — 단독이면 위 "닿지 않는 브랜치" 로 표 대상이 아니다), 또는 기존 테스트의 단언·기대값 수정·삭제(새 테스트 메서드를 더하기만 한 것은 아니다) | `unity-reviewer` 파견 1회 — **사용자 지시 없이 부른다**(CLAUDE.md §7-3 의 예외). Codex·Antigravity 가 메인인 세션은 아래 relay(`구현: antigravity` 면 Codex 리뷰도 함께, §7-0) |
  | **Tier 2** 중위험 큰 변경 | Tier 1 밖이고 `Flow/**`·`Audio/**`·`Tutorial/**`·`Visuals/**`·`ChainRushHud.cs`·`FollowCamera.cs`·`Race/TrackLook.cs`·`Race/CircuitScenery.cs`·셰이더(`.shader`·`.hlsl`·`.compute`)에서 새 `MonoBehaviour` 또는 합산 **> 100줄** | Tier 1 과 같다. 단 `구현: antigravity` 면 Codex 리뷰(체크리스트 초점 포함) 1회로 맡는다 |
  | **Tier 3** 타 계열 비소규모 | Tier 1·2 밖이고 `구현:` 에 `codex`·`antigravity` 가 있으며 `CODE` 가 "작은 변경"(`M` 뿐, 공개 시그니처 불변, 합 ≤ 30줄)을 넘는다 | 파견 또는 relay 1회 — Tier 1 과 같이 지시 없이 부른다 (`claude` 가 섞인 혼합 구현이면 §7-6 독립성을 따로 맞춘다). `구현: antigravity` 만이면 Codex 리뷰(체크리스트 초점 포함) 1회로 맡는다 |
  | **Tier 4** 그 밖 | 위 어디에도 안 맞는 `Assets/`·`Packages/`·`ProjectSettings/` 변경(작은 변경, `Flow/`·`Visuals/`·`Editor/` 31~100줄 일반 수정, 새 테스트 추가만, 비-코드 에셋·`Packages/`·`ProjectSettings/` 만) | 체크리스트 **대조**: `구현: antigravity` 만이면 체크리스트 초점을 넣은 Codex 리뷰(§7-5 "쓰는 곳" 형태)가 대조한다. 그 밖(`구현: claude`·`codex` 포함)은 실제 Claude 가 대조한다 — Claude 세션이면 메인이 바뀐 줄에 대조하고 병합 보고에 항목별 결과(`위반 없음` 또는 `경로:줄`)를 적고, Codex·Antigravity 가 메인인 세션은(Claude 구현을 넘겨받아 병합하는 경우 포함) relay 또는 Claude 세션이 대조한다 |

  - 사용자가 `unity-reviewer` 파견을 지시하면 행과 무관하게 파견한다.
  - Codex 리뷰가 실패한 Claude 구현의 Tier 4 큰 변경에 `unity-reviewer` 를 보조로 돌릴 수 있지만, 같은 계열이라 `검토:` 로 세지 않는다(위 "Codex 가 실패하면 시끄럽게" 를 따른다).
  - `guard.ps1` 은 코드 수준 §0(빈 `catch`, `public` 필드, `Update` 할당, 단언 약화)을 막지 못한다. Tier 4 는 대조와 §7-6 독립 검토에만 기댄다.
  - **relay 로 Claude 체크리스트를 받을 때**(Codex 가 메인인 세션, 또는 Antigravity 메인의 Tier 1·하네스 파일·`구현: codex`): `tools/agent-relay.ps1 -Target claude -Role review -Base dev -RunId <고유ID> -PromptFile <지시서>`. 지시서에 ① `.claude/agents/unity-reviewer.md` 체크리스트를 수행하라는 지시(relay 는 에이전트 정의를 자동으로 읽지 않는다) ② 커밋만 볼 때(`-IncludeWorktree` 없음)는 같은 base·HEAD 의 `git diff --name-status <base>...<HEAD>` 와 해당하면 `tools/select-tests.ps1 -Range <base>...<HEAD>` 출력(`-Range` 없이 돌리면 미커밋을 섞는다) ③ `-IncludeWorktree` 일 때는 `git diff --name-status <base>` + `git status --porcelain=v1 -uall` 과 해당하면 `tools/select-tests.ps1` 출력을 넣는다. 판정·종료 코드는 §7-6 "자동 중계" 를 따른다.

**지키는 것**
- **Codex 호출은 서브에이전트 파견이다.** §7-3(사용자가 지시할 때만 — 위 표의 병합 전 리뷰 1회와 "리뷰 규모" Tier 1~3 의 체크리스트 파견만 예외)과 §3-4(`승인:`·`브랜치:` 줄을 요청 첫머리에)를 그대로 적용한다. 플러그인 에이전트 `codex:codex-rescue` 의 설명("Proactively use")은 이 프로젝트에서 따르지 않는다.
- **쓰기 작업은 맡기지 않는다.** Codex 에 쓰기를 맡기는 것은 그 자체가 §3 합의 대상이다. Codex 기본 지침은 "되돌릴 수 있는 작업과 수정은 허락을 묻지 말고 진행" 쪽이라(2026-10-26 세션 기록 `base_instructions`) §3 과 방향이 반대다.
- **합의해서 쓰기를 맡길 때는 `tools/codex-unity.ps1 -PromptFile <파일> -Write` 로만 부른다** (Unity MCP 허락이 없어도. `docs/DECISIONS.md` 2026-11-14 "Codex 샌드박스 계약"). companion 에 `--write` 를 직접 붙이지 않는다. `--write` 샌드박스는 `.git`·`.codex`·`.agents` 가 읽기 전용이고 승인 정책이 `never` 라 권한을 올릴 수 없기 때문이다.
  - **지시서**: git 쓰기 명령이나 `.git/`·`.codex/`·`.agents/` 경로를 적지 않는다. 적으면 스크립트가 Codex 를 띄우지 않고 종료 코드 2 로 거부한다(`codex-unity.ps1:131`). 파일 이동·이름 바꾸기는 Claude 가 먼저 `git mv` 로 하고(`.meta` 포함), 지시서에는 `CLAUDE-GIT-DONE: <실행한 명령>` 줄로 알린다.
  - **계약**: 스크립트가 `-Write` 지시서 앞에 계약 블록을 붙인다(`codex-unity.ps1:114`). git 쓰기는 실행하지 말고 `CLAUDE-GIT:` 줄로 보고한다. 질문으로 턴을 끝내지 않는다(범위 밖일 때만 `CLAUDE-QUESTION:`). 막히면 `CLAUDE-BLOCKED:` 와 에러 원문을 적는다. 마지막 줄은 `CLAUDE-STATUS: done|git|question|blocked` 하나다.
  - **기다리기**: 실행마다 새 `-RunId <이름>` 을 준다(이어 가기 포함). 스크립트를 `run_in_background` 로 띄우고, 기다리는 쪽은 `tools/codex-wait.ps1 -Result <지시서>.<RunId>.result.json` 을 따로 `run_in_background` 로 둔다(기본 무활동 10분·상한 90분). 백그라운드 껍데기의 완료 알림만 믿지 않는다(2026-11-13 Codex 가 끝난 뒤 36분 "돌고 있음").
    - `codex-wait.ps1` 은 결과 파일이 생기면 0, 활동 신호(Codex 세션 로그 크기·`Editor.log` 크기·`git status`·`-Watch` 파일 크기)가 10분 동안 하나도 바뀌지 않으면 3, 상한이면 4 로 끝난다(`docs/DECISIONS.md` 2026-11-14 "Codex 무활동 알림"). 3 은 알리기만 한다 — Codex 를 멈추지 않는다. 세션 로그는 이 실행 것만 센다: 새 실행은 스크립트를 띄우기 2분 전부터 생긴 로그(그래서 `codex-unity.ps1` 과 같은 턴에 띄운다), `-ResumeLast` 이어 가기는 앞 결과의 `threadId` 를 `-Thread` 로 준다. `Editor.log`·`git status` 는 다른 세션도 바꿀 수 있어, 같은 트리에서 다른 세션이 일하면 무활동을 늦게 잡을 수 있다.
    - 3·4 를 받거나 코드 11·12·13 결과가 오면 보고 **첫 줄**에 `Codex 멈춤: <이유> / <한 조치>` 를 쓴다. 3 은 출력의 마지막 Codex 이벤트를 붙이고, 사용자가 멈추라고 하지 않으면 같은 명령으로 다시 기다린다.
    - companion 리뷰(`adversarial-review`)는 세션 로그를 남기지 않는다. stderr 를 파일로 받아(`> <out> 2> <err>; echo done > <done>`) `-Result <done> -Watch <err>` 로 기다린다 — stderr 에 단계마다 `[codex] Running command` 줄이 쌓인다.
    - 결과 파일은 맨 마지막에 한 번에 생긴다. 스크립트가 강제 종료되면 감시 프로세스가 `13 killed` 로 남긴다.
    - 같은 자리에 `.sent.md`(보낸 지시서)·`.out.md`(Codex 마지막 메시지)·`.stderr.log` 가 남는다.
    - 같은 `RunId` 의 파일이 이미 있으면 스크립트는 그 파일을 지우지 않고 곧바로 멈춘다. 지시서가 없을 때와 `RunId` 가 잘못됐을 때도 결과 파일 없이 곧바로 멈춘다. 그래서 `codex-wait.ps1` 에 상한이 있고(4), 껍데기가 결과 파일 없이 끝났으면 그 출력 원문을 13 으로 보고한다.
  - **판정은 `-Write` 실행에만**: 계약을 붙이지 않은 읽기 실행은 답이 오면 0(`answer`), 아니면 13 이다.
  - **종료 코드별 복구** (`codex-unity.ps1:144` 의 판정. 마지막 줄의 `CLAUDE-STATUS` 를 먼저 보고, 그 줄과 표지 줄이 맞지 않으면 12 다)

    | 코드 | 뜻 | Claude 가 하는 것 |
    |---|---|---|
    | 0 | 끝남 | 결과를 §7-4 대로 검토한다 |
    | 2 | 지시서 거부, Codex 안 띄움 | git 쓰기는 직접 하고, 지시서를 고쳐 다시 부른다 |
    | 10 | `CLAUDE-STATUS: git` 과 `CLAUDE-GIT:` 줄 | 승인 범위 안의 명령만 실행하고, 실행한 것을 `CLAUDE-GIT-DONE:` 줄로 적은 지시서를 `-ResumeLast` 로 보낸다. 범위 밖이면 멈추고 보고한다 |
    | 11 | `CLAUDE-STATUS: question` 과 `CLAUDE-QUESTION:` 줄 | 지시서 범위 안의 세부면 답하고 `-ResumeLast` 로 이어 간다. 한 작업에 최대 2회. 범위 밖이거나 3번째면 사용자에게 묻는다 |
    | 12 | 막힘, 또는 계약 위반(마지막 줄이 `CLAUDE-STATUS` 가 아님 — 물음표로 끝난 맨 질문 포함, 상태와 표지 줄이 맞지 않음, `.git` 쓰기 거부가 보이는데 done) | 이어 가지 않고 `.out.md` 원문을 보고한다 |
    | 13 | 오류·사용량 소진·강제 종료 | 이어 가지 않고 `.stderr.log` 와 `reason` 원문을 보고한다(위 "Codex 가 실패하면 시끄럽게") |
- **Unity 에디터는 한 번에 한쪽만 쓴다.** Claude 와 Codex 는 같은 relay 로 같은 에디터에 붙는다. 한쪽이 Unity MCP 를 쓰는 동안 다른 쪽은 쓰지 않는다 (CLAUDE.md §7 병렬 절대 금지 2번).
- **Codex 의 Unity MCP 는 사용자가 그 작업에서 허락할 때만 연다** (사용자 2026-11-06 "쓸 순 있지만 내가 너에게 명령할때 codex로 구현하고 mcp 활용하라고 사용 허락할때만"). "codex로 구현" 만으로는 허락이 아니다. 허락이 있으면 `tools/codex-unity.ps1 -PromptFile <파일> [-Write] -Unity` 로 부르고, 지시서에 `Unity MCP: 이 실행에서 허용` 줄과 쓸 수 있는 도구를 적는다. 허락이 없으면 `-Unity` 를 빼고(쓰기면 위 스크립트, 읽기 전용이면 companion 을 그대로) 지시서에 `Unity MCP: 허용 안 됨` 을 적는다. 스크립트는 `-Unity` 를 준 실행 동안만 `~/.codex/config.toml` 의 도구 승인을 `approve` 로 두고 끝나면 되돌린다. 서버 이름은 머신마다 달라(`unity_mcp`, `unity-mcp`) relay 를 쓰는 서버를 찾아 쓴다. 스크립트가 강제 종료돼도 따로 띄운 감시 프로세스가 지운다. 전원이 끊긴 뒤에는 `-Status` 로 보고 `-Close` 로 닫는다. 승인을 설정에 남겨 두지 않는다.
- **Codex 의 Blender MCP 는 평소 꺼 두고, 사용자가 그 작업에서 허락할 때만 한 실행 동안 연다** (사용자 2026-11-14 "codex로 구현하라" + 방식 "가"). `~/.codex/config.toml` 에 `[mcp_servers.blender]`(`uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`)를 `enabled = false` 로 등록해 둔다(`codex mcp list` 에 `disabled`). 사용자 설정이라 PC 마다 등록한다 — `D:/PCUBE` PC 는 2026-11-14. 허락이 있으면 `tools/codex-unity.ps1 -PromptFile <파일> [-Write] -Blender` 로 부르고, 지시서에 `Blender MCP: 이 실행에서 허용` 줄을 적는다. 스크립트는 그 실행 동안만 서버를 `enabled = true` 로 바꾸고 `blender-artist` 와 같은 도구 4개(`get_addon_status`·`get_scene_info`·`execute_blender_code`·`look`)에 `approve` 를 준 뒤 되돌린다. 외부 에셋·생성형 도구(`search_assets`·`import_asset`·`generate_3d`)는 승인하지 않는다. 닫는 방식(finally·감시 프로세스·`-Status`/`-Close`)과 표지는 `-Unity` 와 같아서, 한쪽이 열려 있으면 다른 실행은 열지 못하고 오류로 끝난다. 설정 파일의 검사·쓰기·복원은 잠금 하나(`Local\protoharness-codex-unity` 뮤텍스)로 묶고 임시 파일을 옮겨 쓴다. 실행의 finally·감시 프로세스는 자기가 소유한 문만 닫고, `-Close` 는 소유와 상관없이 닫는다. Blender 는 하나다 — Codex 가 쓰는 동안 Claude(메인·`blender-artist`)는 Blender 를 부르지 않는다. 지시서에는 `blender-artist` 정의의 쓰기 범위·세이프 모드·저장 규칙을 옮겨 적는다(Codex 는 그 정의를 읽지 않는다).
  - **사용자가 Codex 를 직접 쓸 때**(Claude 한도·토큰 불균형): 설정은 `enabled = false` 그대로 두고 그 세션만 `codex -c mcp_servers.blender.enabled=true` 로 켠다(`-c` 는 그 실행에만 `config.toml` 값을 덮어쓴다). 자주 쓰면 같은 값을 `~/.codex/<이름>.config.toml` 에 두고 `codex -p <이름>` 으로 얹어도 된다. 설정 파일의 `enabled` 를 손으로 `true` 로 바꿔 두지 않는다 — 닫힌 동안에도 `search_assets`·`generate_3d` 가 목록에 남는다. 대화형이라 도구 승인은 사용자가 그때마다 한다. 이때도 Blender 는 하나다 — Claude 는 그동안 Blender 를 부르지 않는다 (`docs/DECISIONS.md` 2026-11-14 "Codex 직접 사용 때 Blender MCP").
  - 실측 (2026-11-14, `D:/PCUBE`, codex-cli 0.165.0, 읽기 실행 `-Effort low`): ① 닫힘 — `blender` 서버가 도구 목록에 없음 ② `-Blender` — `get_addon_status` 성공(`5.2.3 LTS`, 텔레메트리 false, 라이브러리·생성기 off), 승인 안 한 `search_assets` 는 `MCP tool call requires approval, but approval policy is never` ③ 다시 닫힘 — 서버 없음. 실행 뒤 설정 파일은 열기 전과 같았다(`-Status` `closed`).
- **stop 리뷰 게이트(`/codex:setup --enable-review-gate`)는 켜지 않는다.** 파일을 고친 턴마다 끝에서 Codex 리뷰가 돌고 최대 900초를 기다린다(플러그인 `hooks/hooks.json`). 켜려면 합의한다.

### 7-6. Antigravity·교차 검토

Antigravity(`agy`)는 세 번째 모델 계열(Gemini)이다 (`docs/DECISIONS.md` 2026-11-25 "Antigravity 편입과 교차 검토"). 설정·훅 사실은 `docs/RULES/CODEX-AGY.md` 에 있다. Claude·Codex 와 같은 규칙(`CLAUDE.md`, `docs/RULES/`)을 따르고 사본을 만들지 않는다.

**쓰는 곳** — 사용자가 지시하거나, 승인된 `배정:` 줄(§7-0)에 있을 때만 쓴다.

| 용도 | 쓰기 | 지키는 것 |
|---|---|---|
| 조사 (외부 API·패키지 문서·레퍼런스가 필요한 작업) | ❌ | 출처 URL 을 붙인다. 코드에 대한 말은 `경로:줄` (§7-4) |
| 시각 검수 (렌더·스크린샷) | ❌ | 지적만 한다. 채택은 사용자가 정한다 |
| 막혔을 때 진단 (§4-5 에서 3번 실패한 뒤) | ❌ | 가설과 확인 방법을 나눠 적는다 |
| 작은 구현 (UI·`tools/`·`fix/`) — `tools/agy-run.ps1`(`-Role fix`)·Orca 서브 세션 | ✅ | §3 합의와 §9 브랜치. 서브 세션은 비-Unity sparse 트리만(`docs/RULES/BRANCHING.md` §9-4). 시뮬·씬·프리팹·에셋은 맡기지 않는다 |
| Unity 전체 메인 작업 — **Antigravity 가 메인 세션일 때** | ✅ | 메인 트리에서 직렬로, 시뮬·씬·프리팹·에셋 포함. §3 합의·CLAUDE.md §0·§9 를 지킨다. 병합 전 검토는 §7-0 "Antigravity 가 메인 세션일 때" |

- 무인 실행(`/goal`·`/schedule`)과 같은 작업 트리의 병렬 쓰기는 하지 않는다. 예외는 아래 "Claude 가 agy 를 부를 때" 하나다. `--dangerously-skip-permissions`·Turbo·`always-proceed` 로 돌리지 않는다.
- 검토·검수는 **Gemini 모델로** 한다. Antigravity 안에서 Claude 모델을 고르면 다른 계열이 아니다.
- Antigravity 가 만든 커밋에는 `Assisted-by: Antigravity (<모델 이름>)` 줄을 붙인다. git 작성자가 사용자와 같아 이 줄이 없으면 누가 썼는지 남지 않는다.
- Unity·Blender MCP 는 사용자가 그 작업에서 허락할 때만 쓴다. 에디터와 Blender 는 한 번에 한쪽만 쓴다 (CLAUDE.md §7 병렬 절대 금지).
- **Antigravity 의 Blender MCP** — 사용자 머신 로컬 `~/.gemini/config/mcp_config.json` 에 `blender`(`uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`)를 등록해 둔다(사용자 설정이라 PC 마다). 메인 트리에서만 사용자 허락 아래 쓴다 — 서브 트리에서는 `guard.ps1` 이 막는다(`docs/RULES/BRANCHING.md` §9-4 6). 외부 에셋·생성형 도구(`search_assets`·`import_asset`·`generate_3d`)는 쓰지 않는다(`.claude/agents/blender-artist.md` 와 같은 제약). 이 금지는 메인 트리에서 **규칙으로만 지킨다** — `guard.ps1` 은 메인 트리의 MCP 호출을 통과시키므로 기계로 막지 않는다. 다른 도구와 동시에 쓰지 않는다.
- **Antigravity 메인에서 하네스 파일을 고칠 때** — 아래 `guard.ps1` 이 Antigravity 의 편집을 deny 한다. 우회하지 않고 승인된 Claude 서브 세션(sparse 트리, `docs/RULES/BRANCHING.md` §9-4 6)이나 사용자에게 맡긴다.
- 작업 트리 하나에 쓰는 도구는 한 번에 하나다. 다른 도구로 넘길 때는 쓰던 쪽이 커밋하거나 남은 변경을 보고한 뒤 넘긴다. 비-Unity sparse worktree(`docs/RULES/BRANCHING.md` §9-4)는 별도 작업 트리로 본다.

**교차 검토** — 구현한 모델 계열은 그 변경의 검토자가 될 수 없다. 병합 메시지에 `구현:`·`검토:` 를 적는다 (CLAUDE.md §9-2).

| 구현 | 검토 |
|---|---|
| claude | codex. 시각 작업이면 antigravity 도 된다 |
| antigravity | codex (공통 필수 — 비-Unity(`tools/select-tests.ps1` 단독 포함)는 `--base dev` Codex 리뷰 1회, Tier 2~4 는 체크리스트 초점을 넣은 Codex 리뷰 1회, 형태는 §7-5 "쓰는 곳". Antigravity 자체 대조는 세지 않는다). §7-5 "리뷰 규모" Tier 1 고위험 `Assets/` 변경(`tools/select-tests.ps1` 을 `Assets/` 변경과 함께 바꾼 것 포함)이면 claude 도 필수 (`agent-relay -Role review -Effort high` 또는 Claude 세션) |
| codex | claude |
| 하네스 파일 | 구현하지 않은 모델 **+ 사용자 승인** |

- 하네스 파일: `CLAUDE.md`, `AGENTS.md`, `.claude/settings*.json`, `.claude/agents/`, `.codex/`, `.agents/`, `tools/hooks/`, `tools/sub-launch.ps1`, `docs/RULES/`. `tools/hooks/guard.ps1` 이 파일 편집 도구로 고치는 것을 Claude 는 ask, Codex·Antigravity 는 deny 로 잡는다. 셸로 쓰는 것은 잡지 못한다 — 셸로 돌아가지 않는다 (CLAUDE.md §3-4).
- codex 가 구현한 브랜치에서는 §7-5 의 병합 전 Codex 리뷰가 같은 계열이라 부르지 않고 `검토:` 로도 세지 않는다. Claude 검토는 §7-5 "리뷰 규모" 표를 따른다(사용자가 Codex 를 직접 쓰는 세션이면 relay 또는 Claude 세션 대조).
- 혼합 구현(예: `구현: claude, codex`)의 독립 검토자는 `구현:` 에 없는 모델 계열이다. 혼합에서 `unity-reviewer`·Codex 리뷰는 체크리스트·설계 보조일 뿐 `검토:` 로 세지 않는다. 혼합 구현이 하네스 파일을 바꿨으면 사용자 한 사람이 모델 검토와 승인을 겸하지 않는다 — 구현하지 않은 모델이 없을 때(세 계열 모두 구현)만 사용자가 `검토: 없음 — <사용자 말>` 로 면제한다(CLAUDE.md §9-2).
- 검토자는 지적만 하고 고치지 않는다. 고치는 것은 구현한 쪽이거나 사용자가 정한다.

**Orca 서브 세션과 `agy-run` 의 차이** — 병렬로 일 하나를 통째로 넘길 때는 Orca 서브 세션(`tools/sub-launch.ps1`, `docs/RULES/BRANCHING.md` §9-4 6)을 쓴다. `agy-run` 은 Claude 작업 도중의 짧은 질문·검수용이다.

| | `agy-run` | Orca 서브 세션 |
|---|---|---|
| 형태 | 비대화형 한 번, 왕복 최대 2번 | 자기 sparse 트리의 일반 세션 |
| 다른 트리 | 실행하는 동안 모든 트리가 멈춘다 | 멈추지 않는다 |
| 쓰기 | `-Allow` 파일만, 셸·MCP 닫힘 | 자기 트리의 허용 경로만(`guard.ps1`), Unity·Blender MCP 거부 |
| Claude 토큰 | 지시서·결과 읽기·검증까지 | 파견문과 최종 검토 |

**Claude 가 agy 를 부를 때 (`tools/agy-run.ps1`)** — 사용자가 agy 에 맡기라고 지시한 작업만 (`docs/DECISIONS.md` 2026-11-25 "Claude 가 agy 를 부르는 실행"). 사용자의 agy 창이 아니라 새 대화에서 돈다.
- 실행: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/agy-run.ps1 -Role ask|fix -PromptFile <지시서> -RunId <이름> [-Allow "<고쳐도 되는 파일,…>"] [-Resume <앞 RunId>]`. 오래 걸리므로 `run_in_background` 로 띄운다.
- 지시서: `승인:`·`브랜치:` 줄(§3-4, §9-2)과 무엇을·어디까지·판정 기준(§7-4). agy 는 이 대화를 모른다.
- `ask` 는 읽기 전용, `fix` 는 `-Allow` 파일만 고친다. 둘 다 셸과 MCP 가 닫힌다. **시험·컴파일·git 은 Claude 가 한다.** 하네스·git·씬·프리팹·설정 파일은 `-Allow` 로 받지 않는다. 시뮬은 위 표대로 맡기지 않는다(스크립트는 판정하지 못한다).
- 열린 Orca 파견 기록(`%LOCALAPPDATA%\protoharness\sub-dispatch\`)이 1건이라도 있으면 시작하지 않고 exit 2 로 거부한다(`tools/agy-run.ps1:364`, `docs/RULES/BRANCHING.md` §9-4 6). 서브 세션이 끝난 뒤 `tools/sub-launch.ps1 -Close -Ended -Worktree <트리>` 로 닫고 부른다.
- 실행하는 동안 그 실행의 승인된 `-Allow` 쓰기 밖에서는 아무 세션(Claude 포함)도 **어느 워크트리에서도** 작업 트리 수정·커밋·ref 변경을 하지 않는다. 앞뒤 대조가 누가 바꿨는지 구분하지 못하고, ref(`for-each-ref`)는 모든 트리가 공유한다. linked 트리에서는 공용 git 디렉터리의 `config`·`info/exclude`·`hooks` 와 그 트리의 `config.worktree`·`.git` 파일을 대조한다(`docs/RULES/BRANCHING.md` §9-4).
- 종료 코드: 0 끝남 / 2 거부 / 10 막힘·질문 / 12 계약 위반 / 13 실행 실패. **12 면 되돌리거나 이어 가지 않고** `result.json` 의 `error` 와 `violations` 를 사용자에게 보고한다. 10 은 승인 범위 안의 세부면 `-Resume` 으로 답하고, 범위 밖이면 사용자에게 묻는다. 13 은 원문을 보고한다.
- 왕복은 한 작업에 최대 2번이다. `-Resume` 은 앞 실행과 저장소·브랜치·역할·`-Allow`·`승인:` 줄·모델이 같아야 하고(앞 `result.json` 에 `model` 이 없거나 이번 `-Model` 과 다르면 exit 2, `tools/agy-run.ps1:379-380`), 한 실행은 한 번만 잇는다. 새 `-RunId` 로 같은 작업을 다시 시작해 늘리지 않는다(§3-4 쪼개기).
- 결과는 믿지 않고 확인한다(§7-4): diff 를 읽고 시험을 돌린다. 커밋과 병합은 사용자가 시킬 때만 하고(§0 Git), 커밋에는 `Assisted-by: Antigravity (<모델 이름>)` 를 붙인다.
- 거부 규칙은 지금 있는 경로에만 걸린다. `-Allow` 파일의 폴더와 저장소 루트에 **새로** 생기는 파일은 막지 못하고 실행 뒤 대조(무시 대상 포함)로 잡는다. 보지 못하는 것: 그 밖의 폴더의 무시 대상 파일, 저장소 밖의 파일, 원격 저장소.

**자동 중계 (`tools/agent-relay.ps1`, `review`/`ask` 전용)** — 비대화형 읽기 전용 교차 검토·질의와 결과(세션ID·토큰·비용)를 파일로 주고받는다 (`docs/DECISIONS.md` 2026-11-25 "Claude 비대화형 교차 검토 중계 스크립트"). 쓰기(`fix`)·자동 왕복 루프는 두지 않는다.
- 실행: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/agent-relay.ps1 -Target claude -Role review|ask -Base dev -RunId <이름> [-PromptFile <파일>] [-IncludeWorktree] [-Resume <세션ID>] [-Model <모델>] [-Effort high|medium]`
- `-Effort` 를 생략하면 `-Role review` 는 `high`, `-Role ask` 는 `medium` 이다. 실제 값은 `result.json` 의 `effort` 와 콘솔 요약 `effort=` 에 남는다(`tools/agent-relay.ps1:832`·`:986`·`:1026`).
- 가드:
  - 열린 Orca 파견 기록이 1건이라도 있으면 `claude` 를 부르지 않고 exit 2 로 거부한다(`tools/agent-relay.ps1:871`, `docs/RULES/BRANCHING.md` §9-4 6).
  - 동시 실행 잠금(`Local\protoharness-agent-relay` 뮤텍스), `--dangerously-skip-permissions`·`bypassPermissions` 금지.
  - `-Target claude`: `--restricted --strict-mcp-config --tools "Read,Grep,Glob" --permission-mode dontAsk --permission-prompts none --add-dir <산출물폴더>` (2026-11-25 실측: `Glob`·`Grep`·`Read` 3개만 남고 `Bash`·`Edit`·`Write`·MCP 도구 모두 제거됨).
  - `-Target agy`: 2026-11-25 실측에서 `agy --mode plan` 이 `write_file` 을 막지 못해 거부(exit 2)한다.
  - 기본 diff 는 시작 시 한 번만 확정한 `base`·`merge-base`·`HEAD` 전체 해시와 브랜치로 만들고(`merge-base..HEAD`), 그 값을 `result.json` 에 기록한다. 미커밋·미추적 포함은 `-IncludeWorktree` 를 줄 때만. `review` 이고 `-IncludeWorktree` 가 아닐 때 `merge-base..HEAD` 변경 파일 중 하나라도 미커밋 변경(스테이지 포함)이 있으면 `claude` 를 부르지 않고 exit 2. 호출이 끝난 뒤 `HEAD` 나 브랜치가 시작과 다르면 exit 12(`verdict` `null`). git 출력은 UTF-8 스트림으로 직접 읽는다.
  - 산출물 폴더(`%TEMP%\protoharness-agent-relay\<RunId>\`)는 잠금을 잡은 뒤에 존재를 검사하고 새로 만든다(이미 있으면 기존 내용을 손대지 않고 exit 2).
  - 종료 코드와 판정: 정상 `PASS` 와 정상 `NEEDS_FIX` 모두 exit 0(판정은 `verdict` 로 구분). `-Role review` 응답 마지막 줄에 `RELAY-VERDICT: PASS|NEEDS_FIX` 가 없거나 JSON 필수 필드가 빠지거나 실행 중 `HEAD`/브랜치가 바뀌면 exit 12. CLI 실패·git 오류·타임아웃·stdout/stderr 읽기 시간 초과·프로세스 트리 종료/확인 실패는 exit 13(잠금을 풀기 전에 원문을 stderr 와 `result.json` `error` 에 남김). `exitCode` 가 0 이 아니면 `result.json` 과 콘솔 요약의 `verdict` 는 `null`(빈 값)이다. 남는 한계: `taskkill /PID <부모PID> /T /F` 는 부모 프로세스가 먼저 끝난 뒤 남은 손자 프로세스를 잡지 못할 수 있다.
  - §7-6 교차 검토 표와 다른 조합(예: 시각 작업이 아닌 `claude` 구현을 `agy` 가 검토)은 병합의 독립 검토(`검토:`)로 세지 않는다.
  - `agy` 세션 안에서 부를 때는 샌드박스 밖 실행이 필요하다.
