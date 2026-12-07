# 하네스 후속 2차 요청서 — 시작 컨텍스트·메인/서브 경우의 수·안 쓰는 에이전트·Codex 소진 대체 (§3-2)

> 2026-12-07 작성 (Claude 메인, 브랜치 `docs/harness-followup-2`, `dev` `1522be6` 기준).
> 사용자 2026-12-07 "하네스 관련해서 계속 개선해보자 … 시작 시 컨텍스트 … agy & claude 각각 메인과 서브일 때의 경우의 수 … 안 쓰는 에이전트도 발전 … codex 가 토큰이 부족할 때 agy 를 임시 리뷰어로" → "ㄱㄱ 권장 순서대로, 요청서 파일도 만들어".
> **이 문서는 구현 승인이 아니다.** 순서는 ① → ④ → ② → ③. 각 Phase 는 0절 결정에 답하고 그 Phase 의 합의 요청서에 명시적 승인을 받은 뒤 진행한다. 하네스 파일(`docs/RULES/CROSS-REVIEW.md` §7-6 목록)을 바꾸는 Phase 는 구현하지 않은 모델의 검토 **+ 사용자 승인**이 필요하다.

---

## 0. 결정 질문 (권고 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| D1 | 쓰지 않는 스킬을 목록에서 숨길까 | (a) `skillOverrides` 로 `user-invocable-only`(모델 목록에서 숨기고 `/이름` 은 남김) (b) `off`(둘 다 숨김) (c) 그대로 | **(a)** — 되돌리기 쉽고 사용자가 직접 부를 길은 남는다 |
| D2 | Artifact 도구(26,593자)를 이 프로젝트에서 끌까 | (a) 끈다 (b) 그대로 | **(a)** — 140세션 중 4세션만 썼다. 필요하면 설정 한 줄로 다시 켠다 |
| D3 | 쓴 적 없는 도구 `SendFeedback`(5,387자)·`ScheduleWakeup`(4,698자)을 deny 로 빼 볼까 | (a) 시험해 보고 스키마가 실제로 빠지면 유지, 안 빠지면 되돌림 (b) 그대로 | **(a)** — `ReportFindings` 는 `/code-review` 가 쓰므로 빼지 않는다 |
| D4 | 설정 위치 | (a) 프로젝트 `.claude/settings.json`(커밋, 두 PC·Orca 서브 공통, 하네스 파일) (b) `.claude/settings.local.json`(이 PC 만) | **(a)** |
| D5 | `MEMORY.md` 정리 | (a) 낡거나 겹치는 항목을 합치고 지운다(목록은 Phase 1 보고에) (b) 그대로 | **(a)** |
| D6 | 큰 셸 출력 규칙("큰 출력은 파일로 받고 필요한 줄만 읽는다") | (a) `docs/RULES/LOOKUP.md` 에 한 줄 (b) 두지 않음 | **(b) 보류** — 요청당 비용의 주원인인지 먼저 잰다(1-1 끝) |

---

## 1. 지금 상태 (실측·근거)

### 1-1. ① Claude 메인 세션 시작 컨텍스트

`python -I -B tools/harness-cost.py --since 2026-12-05 --breakdown` (2026-12-07, 대화형 12세션):

- 세션 첫 요청 중앙값 **54,431** 토큰. 최신 세션(`20cc46c8`) 실측 54,395.
- 첫 요청 구성: 도구 스키마 18개 75,767자(53.4%, ≈29.0k) · Skill 목록 24,015자(16.9%, ≈9.2k) · system prompt 13,779자(9.7%) · Environment·지연 도구·에이전트 목록 9,718자(6.8%) · CLAUDE.md 8,347자(5.9%) · MCP 지침 3,667자 · MEMORY.md 3,644자 · gitStatus 1,201자 · SessionStart 훅 99자. (토큰은 글자 비율 근사, 한글 몫은 더 크다)
- **도구 스키마 내역** (같은 세션 기록의 `api-request-shape.tools`, `json.dumps` 글자 수): Artifact **26,593** · PowerShell 9,751 · SendFeedback 5,387 · AskUserQuestion 5,358 · ScheduleWakeup 4,698 · Bash 4,181 · Agent 3,718 · Grep 3,344 · ReportFindings 2,554 · ListAgents 2,026 · Read 1,996 · Skill 1,857 · ToolSearch 1,481 · Edit 1,032 · Glob 785 · Write 694 · 그 밖 2개 312.
- **도구 사용** (이 프로젝트 세션 기록 140개, `tool_use` 이름으로 grep, 세션 수): Artifact 4 · SendFeedback 0 · ScheduleWakeup 0 · ReportFindings 0 · ListAgents 1 · AskUserQuestion 36 · PowerShell 74.
- **스킬 출처** (`~/.claude/`): claude.ai 계정 동기화 스킬 13개(`skills/synced/…` — built-in-browser·chrome-browser·computer-use·deep-research·docs·docx·google-workspace·import-memory·morning·pdf·pptx·skill-creator·xlsx, frontmatter 합 약 10.3k자), 동기화 플러그인 `cowork-plugin-management` 스킬 2개(약 1.0k자), Orca 스킬 3개(`orca-cli`·`orca-computer-use`·`orchestration`, 약 2.6k자), `unity-mcp-skill`(0.4k자). 나머지는 Claude Code 내장·codex 플러그인 스킬이다. `enabledPlugins` 는 `codex@openai-codex` 하나뿐(`~/.claude/settings.json`).
- **스킬 사용** (같은 140개, `"skill":"…"` grep): `anthropic-skills:chrome-browser` 3 · `update-config` 2 · `orca-cli` 2. 사용자가 `/이름` 으로 부른 경우는 이 집계에 안 잡힐 수 있다(확인 못 함).
- **끌 수 있는 설정** (Claude Code 2.1.337 바이너리 `~/.local/bin/claude.exe` 문자열에서 확인):
  - `skillOverrides`: `'Per-skill listing overrides keyed by skill name. "name-only" lists the skill without its description; "user-invocable-only" hides it from the model but keeps /name; "off" hides it from both. Absent = on.'`
  - Artifact: `'Artifacts are turned off here (the enableArtifact setting, CLAUDE_CODE_DISABLE_ARTIFACT, or a deny rule on Artifact)'`.
  - 그 밖에 이름만 본 것: `CLAUDE_CODE_DISABLE_CLAUDE_API_SKILL`, `CLAUDE_CODE_DISABLE_BUNDLED_SKILLS`, `skillListingBudgetFraction`, `CLAUDE_CODE_USE_POWERSHELL_TOOL`. 동작은 **확인 못 함**.
  - deny 규칙이 도구 스키마를 요청에서 빼는지는 Artifact 문구 말고는 **확인 못 함** → D3 은 실측으로 판정한다.
- 요청당 컨텍스트(같은 측정): 중앙값 190,725, 입력의 63.0% 가 200~400k 요청. 시작 컨텍스트보다 세션 길이가 비용의 큰 몫이다. 셸 출력이 커서 잘린 경우가 이 세션에서도 한 번 있었다(30.5KB). 원인 몫은 재지 않았다(D6 보류 근거).

### 1-2. ④ Codex 소진 때 agy 대체 검토

- 규칙은 이미 있다: `docs/RULES/CROSS-REVIEW.md:27`(소진이 에러 원문으로 확인될 때만), `:91`(claude 구현 → 시각 작업이 아니어도 antigravity 가 대체), `:97`(기록 형식), `docs/DECISIONS.md` 2026-12-06 "Codex 사용량 소진 때 대체 검토".
- 실제로 발동한 기록은 없다(`DECISIONS.md` 에서 `Codex 리뷰 못 함` 은 2026-11 의 400 오류 1건뿐, 소진 아님).
- 미확인: Codex 래퍼의 사용량 소진 출력·종료 코드(`docs/HANDOFF.md` 2절 7번 "`codex-unity.ps1` … 사용량 소진 출력"), agy 대체 검토를 부르는 정확한 형태(`agy-run.ps1` 리뷰 역할 / Orca 서브 세션)의 실행.

### 1-3. ② agy·Claude 메인/서브 경우의 수

- 규칙이 `docs/RULES/SUBAGENTS.md` §7-0(배정 표, "Antigravity 가 메인 세션일 때"), `docs/RULES/WORKTREE.md` §9-4 6·7(Orca 서브 세션·새 워크트리), `docs/RULES/CROSS-REVIEW.md` §7-6(교차 검토)에 흩어져 있다. 네 칸(Claude→Claude 서브, Claude→agy 서브, agy→Claude 서브, agy→agy 서브)을 한눈에 볼 표가 없다.
- 각 칸의 실증 여부는 Phase 3 에서 `DECISIONS.md` 시범 기록(2026-12-02~12-07 Orca 항목)으로 채운다. 지금 이 문서에서는 판정하지 않는다.
- 함께 다룰 것: `sub-launch.ps1 -Status`·`-Close` 실제 파견 출력 확인, **파견 기록 형식 검증 공용화**(`tools/hooks/sparse-cone.ps1:78-86` `Read-DispatchRecord` 와 `tools/sub-launch.ps1:62-96` 요약(줄 번호는 2026-12-07 Phase 3 착수 때 `bcffa13` 기준으로 정정)이 한 함수를 쓰게 — `DECISIONS.md` 2026-12-07 "`sub-launch.ps1` `-Status`·`-Close` …" 남은 것).

### 1-4. ③ 안 쓰는 에이전트

- 12-05 이후 파견: `unity-architect` 2 · `unity-explorer` 2, 나머지(`unity-verifier`·`unity-implementer`·`gameplay-designer`) 0. 11-30 측정은 76세션 파견 0회 5종.
- 원인 후보: 기본값 "사용자가 지시하지 않으면 파견하지 않는다"(CLAUDE.md §7, `SUBAGENTS.md` §7-3)와 콜드 스타트 비용(§7-3). 에이전트 정의의 질 문제라는 근거는 없다.
- 같은 기간 메인의 `Unity_RunCommand` 56회(오류 6) — `unity-verifier` 가 맡을 수 있는 몫이 메인 컨텍스트에 들어왔다.

---

## 2. 단계

| Phase | 주제 | 바꾸는 것 (예상) | 하네스 파일 |
|---|---|---|---|
| 1 | ① 시작 컨텍스트 | `.claude/settings.json`(D1~D4), `~/.claude/projects/…/memory/`(D5, 리포 밖) | 예 |
| 2 | ④ Codex 소진 대체 | 래퍼의 소진 판정·안내(`tools/codex-*.ps1` 쪽, 범위는 Phase 2 요청서에서), agy 대체 검토 시범 1건 | 아마 아님(`tools/hooks/`·`sub-launch.ps1` 밖이면) |
| 3 | ② 메인/서브 표 + 파견 기록 검증 | `docs/RULES/SUBAGENTS.md` §7-0 표, `tools/hooks/sparse-cone.ps1`, `tools/sub-launch.ps1` | 예 |
| 4 | ③ 에이전트 발전 | 역할별 기본 파견 조건 시범(1순위 `unity-verifier`), `.claude/agents/*`, `SUBAGENTS.md` §7-3 | 예 |

Phase 2~4 의 요청서는 앞 Phase 가 끝난 뒤 그때 코드로 다시 쓴다.

---

## 3. Phase 1 합의 요청서

```
목표:      Claude 메인 세션 첫 요청 컨텍스트를 줄인다 (기준 54,395 토큰, 세션 20cc46c8)

건드릴 것:
  .claude/settings.json            (D4=(a)) 아래 키 추가. 기존 hooks·permissions 는 그대로
    - D1: skillOverrides — 숨길 후보(사용 0): anthropic-skills 의 docs·docx·pptx·xlsx·pdf·google-workspace·
          morning·import-memory·deep-research·computer-use·built-in-browser·skill-creator,
          cowork-plugin-management 2종, dataviz, artifact-design·artifact-diagramming·artifact-capabilities(D2=(a)일 때),
          claude-api. 남길 것: chrome-browser(사용 3)·update-config·orca-cli·orchestration·orca-computer-use·
          unity-mcp-skill·codex 스킬·code-review·simplify·loop·schedule 등
          (키 이름 형식 — 접두사 `anthropic-skills:` 포함 여부 — 은 시험으로 확정한다)
    - D2: enableArtifact: false  (또는 같은 효과의 deny 규칙 — 문구가 확인된 쪽 우선)
    - D3: permissions.deny 에 SendFeedback·ScheduleWakeup (시험; 스키마가 안 빠지면 되돌린다)
  MEMORY.md 와 memory/*.md         (D5) 낡은 항목 정리 — 지우거나 합칠 목록을 먼저 보이고 승인 뒤 한다

새로 만들 것: 없음

검증 방법:
  ① 바꾼 뒤 새 세션을 하나 열고(사용자가 /clear 또는 새 탭) 첫 요청을 harness-cost.py --breakdown 으로 다시 잰다.
     도구 스키마 내역(위 1-1 의 스크립트)과 Skill 목록 글자 수를 전후 비교 → 결과를 DECISIONS 에
  ② 숨긴 스킬이 목록에 없는지, 남긴 스킬(orca-cli 등)은 있는지 같은 기록에서 확인
  ③ /code-review·/loop 가 쓰는 도구는 건드리지 않았는지 확인 (ReportFindings 는 deny 하지 않음)
  ④ guard.ps1 훅이 그대로 도는지: 새 세션의 SessionStart 출력 + 보호 파일 편집 시 ask 가 뜨는지 1회
  ⑤ 병합 전 Codex 독립 검토 (하네스 파일: 구현하지 않은 모델 + 사용자 승인)

안 하는 것:
  PowerShell 도구 끄기(74세션 사용), CLAUDE.md 추가 압축, Codex·agy 세션 쪽 설정, claude.ai 계정 동기화 해제,
  user 설정(~/.claude/settings.json) 변경, D6
```

---

## 4. Phase 2 합의 요청서 — ④ Codex 소진 때 agy 대체 검토

> 2026-12-07 작성 (Claude 메인, 브랜치 `docs/harness-followup-2-phase2`, `dev` `058d8cf` 기준). 1-2 를 지금 코드로 다시 조사했다.

### 4-1. 지금 상태 (조사 결과)

- **판정하는 곳이 없다.** `tools/codex-unity.ps1:198-216` `Get-Verdict` 는 companion 종료 코드·turn status·빈 메시지만 보고 `code 13, kind 'error'` 로 묶는다. 소진인지 가르는 코드는 래퍼 4개(`codex-unity`·`codex-wait`·`agy-run`·`agent-relay`) 어디에도 없다(`quota|usage|limit|소진|exhaust` grep, `:24` 주석 "13 error or exhausted" 뿐).
- **소진 문구는 바이너리에 있다** (설치본 `codex-cli 0.174.0`, `codex.exe` 문자열 — 실제 발생은 아직 못 봤다):
  - `You've hit your usage limit.` 와 변형(`… Upgrade to Plus …`, `… Upgrade to Pro …`, `… Visit https://chatgpt.com/settings/usage to purchase more credits`, `… send a request to your admin`, `… for …`, `… or try again at …`)
  - `Usage limit reached. You've reached your usage limit. Increase your limits to continue using codex.`
  - `Your workspace is out of credits. Add credits to continue using Codex.`
  - `Quota exceeded. Check your plan and billing details.`
  - 오류 분류 이름: `usage_limit_exceeded`·`usageLimitExceeded`·`quota_exceeded`·`QuotaExceeded`.
  - 소진이 **아닌** 비슷한 것: `rate_limit_exceeded`·`http_429`·`server_overloaded`·`context_window_exceeded`·`session_budget_exceeded`·spend limit 류(API 키·프로젝트·조직). 잠깐 기다리면 풀리거나 설정 문제라 대체 검토 대상이 아니다(`DECISIONS.md` 2026-12-06 "일반 오류·설정 오류" 와 같은 선).
- **문구가 나오는 자리** (companion `1.0.6` 코드 읽기, 실행 확인 못 함): app-server 의 `error` 알림을 `lib/codex.mjs:537-539` 가 `Codex error: <message>` 진행 줄로 내보낸다 → companion stderr. `task` 의 JSON(`codex-companion.mjs:510-516`)에는 오류 문구가 없고, `adversarial-review` 의 JSON 은 `codex.stderr`(`:430-435`)에 담는다. 그러니 `codex-unity` 는 `.stderr.log`, companion 리뷰는 §7-5 "기다리기" 대로 받는 stderr 파일을 보면 된다.
- **agy 대체 검토를 부르는 형태**는 정해져 있지 않다. 후보는 `tools/agy-run.ps1 -Role ask`(읽기 전용, 셸·MCP 닫힘, 실행 동안 모든 트리 정지)뿐이다 — Orca 서브 세션은 병렬로 일을 넘기는 용도라(`CROSS-REVIEW.md` §7-6 표) 리뷰 한 번에는 무겁다. `ask` 는 셸이 닫혀 `git diff` 를 못 돌리므로 **diff 를 지시서에 넣어야** 한다.

### 4-2. 결정 질문

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| D7 | 소진 판정을 어디에 둘까 | (a) 새 스크립트 `tools/codex-exhausted.ps1 -Log <파일>` 하나 — `codex-unity.ps1` 이 13 일 때 부르고, companion 리뷰 stderr 에는 Claude 가 직접 부른다 (b) `codex-unity.ps1` 안에만 — 리뷰 stderr 는 사람이 읽고 판정 (c) 만들지 않음 — 규칙대로 원문을 읽고 판정 | **(a)** — 리뷰가 소진의 주 경로인데 (b) 는 그 경로를 못 덮는다. 문구 목록이 한 곳에 있어 Codex 업데이트 때 고칠 곳도 하나다 |
| D8 | `codex-unity` 소진의 종료 코드 | (a) 13 그대로, `result.json` 에 `kind: 'exhausted'`·`exhaustedLine: <원문 줄>` 만 더한다 (b) 새 코드 14 | **(a)** — 기존 호출자·`WRAPPERS.md` 표의 13 처리(원문 보고)가 그대로 맞다. 소진이면 원문 줄이 이미 골라져 있을 뿐이다 |
| D9 | agy 대체 검토 시범 | (a) 이 Phase 2 브랜치 자체(`구현: claude`)에 Codex 정식 리뷰와 **별도로** `agy-run -Role ask` 대체 검토를 한 번 돌려 형태를 실증한다 — 시범이라 `검토:` 로 세지 않는다 (b) 실제 소진 때까지 미룬다 | **(a)** — 소진은 언제 올지 몰라, 그때 처음 돌리면 형태 오류와 소진이 겹친다 |
| D10 | 규칙 문서 반영 | (a) `docs/RULES/WRAPPERS.md` "codex-unity" 13 행에 `kind: exhausted` 한 줄, `docs/RULES/CROSS-REVIEW.md` §7-5 소진 항목에 "판정은 `tools/codex-exhausted.ps1`, agy 부르는 형태는 `WRAPPERS.md`" 한 줄, `WRAPPERS.md` §7-6 agy 에 대체 검토 지시서 형태(diff 동봉) (b) `DECISIONS.md` 에만 | **(a)** — 같은 규칙 한 곳 원칙: 실행 절차는 `WRAPPERS.md`, 언제 쓰나는 `CROSS-REVIEW.md` 가 원본이다. 하네스 파일이라 사용자 승인 필요 |

### 4-3. 합의 요청서

```
목표:      Codex 소진을 원문 줄로 자동으로 골라내고, 소진 때 agy 대체 검토를 부르는 형태를 한 번 실증한다

건드릴 것:
  tools/codex-unity.ps1:198-216   Get-Verdict 13 경로에서 codex-exhausted.ps1 로 .stderr.log 를 보고,
                                  맞으면 kind 'exhausted'·exhaustedLine 추가 (코드 13 유지, D8=(a))
  tools/codex-unity.ps1:24        주석 "13 error or exhausted" 에 kind 설명
  docs/RULES/WRAPPERS.md:24       13 행에 kind exhausted 한 줄 (D10, 하네스 파일)
  docs/RULES/WRAPPERS.md §7-6 agy 대체 검토 지시서 형태 3~4줄 (D10)
  docs/RULES/CROSS-REVIEW.md §7-5 "사용량·토큰 소진이면 대체 검토" 끝에 판정 도구 한 줄 (D10)
  docs/DECISIONS.md               결정·실측 기록
  docs/HANDOFF.md                 2절 7번 갱신

새로 만들 것:
  목적: Codex 출력 파일에서 사용량 소진 문구를 찾아 원문 줄을 돌려준다(판정 문구 목록의 단일 원본)
  경로: tools/codex-exhausted.ps1
  형태: PowerShell 5.1 스크립트, -Log <파일> [-Json]. 찾으면 그 줄을 출력하고 exit 0, 없으면 1, 파일 없음·읽기 실패 2.
        문구는 4-1 의 소진 목록만(정규식 배열). rate limit·429·overloaded·context window·spend limit 은 넣지 않는다

검증 방법:
  ① codex-exhausted.ps1 를 %TEMP% 의 가짜 로그로 돌린다 — 4-1 소진 문구 각 1줄(→0, 줄 원문 일치),
     rate limit·429·context window·spend limit 줄(→1), 빈 파일(→1), 없는 경로(→2)
  ② codex-unity.ps1 Get-Verdict 13 경로: 가짜 companion 결과로 kind exhausted / error 가 갈리는지
     (래퍼 전체 실행이 필요하면 2026-11-14 "Codex 샌드박스 계약" 의 가짜 재현 방식을 쓰고, 안 되면 "검증 안 됨" 으로 적는다)
  ③ D9=(a): 이 브랜치 diff 를 넣은 지시서로 agy-run -Role ask 1회 — 종료 코드·result.json·지적 내용을 기록
  ④ 병합 전 Codex 독립 검토(정식 검토) + 하네스 파일 사용자 승인

안 하는 것:
  실제 Codex 소진 재현(못 한다 — 첫 실제 발생 때 원문을 DECISIONS 에 덧붙인다), agent-relay·agy-run·codex-wait 판정 변경,
  companion 플러그인 수정, 소진 시 자동 재시도·자동 전환(사람이 원문을 보고 고르는 것은 그대로), Phase 3·4

배정:      전부 메인 직접 (Claude, 세션 설정). agy 는 ③ 시범 1회만
```

> **범위 축소 (2026-12-07, 사용자 "권고대로")**: Codex 1·2차 리뷰로 `codex-unity.ps1` 자동 판정(D8)은 뺐다 — `task --json` 출력에서 이 실행의 오류 줄을 특정할 수 없다. `codex-exhausted.ps1` 은 리뷰 stderr 의 **후보** 찾기 도구로만 남는다. 상세는 `docs/DECISIONS.md` 2026-12-07 "하네스 후속 2차 Phase 2".

---

## 5. Phase 3 합의 요청서 — ② 메인/서브 표 + 파견 기록 검증 공용화

> 2026-12-07 작성 (Claude 메인, 브랜치 `docs/harness-followup-2-phase3`, `dev` `bcffa13` 기준). 사용자 "Agy파견보내서 괜찮은지 검증 후 진행" → agy 사전 검증(`agy-run -Role ask`, `NEEDS_FIX`) 지적 반영 → "진행하라". 결과·검증은 `docs/DECISIONS.md` 2026-12-07 "하네스 후속 2차 Phase 3".

| # | 질문 | 결정 |
|---|---|---|
| D11 | 네 칸 표 자리 | (a) `docs/RULES/SUBAGENTS.md` §7-0 끝의 색인 표 — 규칙 본문은 링크만, 실증은 DECISIONS 항목 이름 |
| D12 | 실증 빈칸 | (a) Claude 메인 → Claude 서브 읽기 전용 실제 파견 1회. 서브 트리는 이 브랜치 커밋에서 분기(정책 파일 일치 검사) |
| D13 | 형식이 틀린 기록 | (a) 공용 `Get-DispatchRecordProblem` — `Read-DispatchRecord` 는 던짐(guard 차단), 요약은 경고 + 원문 |
| D14 | 옛 참조 | (a) `SUBAGENTS.md §7-5/§7-6` 12줄만 `CROSS-REVIEW.md` 로. `BRANCHING.md §9-4` 46줄은 그대로 |

```
목표:      메인/서브 네 칸을 한 표로 보이고, 파견 기록 형식 검증을 함수 하나로 합쳐 훅과 요약이 같이 쓴다
건드릴 것:  tools/hooks/sparse-cone.ps1(공용 함수·머리 주석), tools/sub-launch.ps1(요약·대상 SHA·startHead),
           옛 참조 5파일(guard·sub-launch·agent-relay·codex-unity·codex-wait), docs/RULES/SUBAGENTS.md §7-0,
           docs/RULES/WORKTREE.md §9-4 6, 이 문서, docs/DECISIONS.md, docs/HANDOFF.md
새로 만들 것: 없음
검증 방법:  가짜 기록 단위 시험(정상·비정상), sub-launch -Status/-Close/-DryRun, 파서·BOM, 실제 Orca 파견 1회,
           병합 전 Codex 독립 검토 + 하네스 파일 사용자 승인
안 하는 것:  BRANCHING.md §9-4 참조, Antigravity→Antigravity 실증, 기록 파일 형식 변경, TOCTOU, 자동 파견 켜기, Phase 4
배정:      메인 직접 (Claude, 세션 설정). D12 만 Orca Claude 서브(claude-opus-5-5 / medium, 읽기 전용, 커밋 금지)
```

---

## 6. Phase 4 합의 요청서 — ③ `unity-verifier` 테스트 실행

> 2026-12-07 작성 (Claude 메인, 브랜치 `docs/harness-followup-2-phase4`, `dev` `281fc32` 기준). 사용자 "Agy에게도 검토시켜봐 Agy도 에이전트를 쓰니깐" → agy 사전 검토 2회(`agy-run -Role ask`, 둘 다 `NEEDS_FIX`, 지적 반영) → 사용자 "진행하라". 결과·검증은 `docs/DECISIONS.md` 2026-12-07 "하네스 후속 2차 Phase 4".

실측 (이 프로젝트 세션 기록 146개, `"subagent_type":"<이름>"` 이 든 세션 수): `unity-reviewer` 28 · `blender-artist` 9 · `unity-implementer` 3 · `unity-explorer`·`unity-architect`·`gameplay-designer` 각 2 · `unity-verifier` 1. 메인 직접 `Unity_RunCommand` 1,896회(70세션). `unity-verifier` 가 안 쓰인 원인: 정의가 상태 변경·플레이 모드 토글을 막아 테스트(`TestRunnerApi.Execute`)를 못 돌렸다.

| # | 질문 | 결정 |
|---|---|---|
| D15 | verifier 가 할 수 있는 일 | (a) ① 조회 ② 파견문이 적은 `Refresh`/지정 경로 `ImportAsset(ForceUpdate)` ③ 파견문 Filter 원문 그대로 `Execute`. ②③ 은 `승인:`·`브랜치:` 관문, 플레이 중이면 거부. 리포 쓰기 없음 |
| D16 | 기본 배정 | (a) 테스트 실행(①·②)은 `배정:` 기본 `unity-verifier`, 고르기는 메인, 한 파견에 Filter 여럿. 지시 없는 파견 예외는 만들지 않는다 |
| D17 | 시범·판정 | (a) 1회 EditMode 소규모(이번), 2회 PlayMode 포함(다음 `Assets/` 작업). 메인 증가량·서브 포함 총 토큰·XML 일치·정의 재로드·`PowerShell` 도구 |
| D18 | 나머지 4종 | (a) 그대로. 규칙 동기화 유지보수 비용은 감수 |
| D19 | `CLAUDE.md:59` | (a) 한 구절 — 승인된 `배정:` 의 verifier 테스트 실행·재임포트는 그 승인으로 갈음, 메인이 파견 전에 코드 전문을 보인다 |
| D20 | 도구 | (a) verifier `tools:` 에 `PowerShell`(`test-runs.ps1 -Record`) — **시범 1회에서 실패**(서브에이전트에 붙지 않음, Bash 경유 `-Filter` 역슬래시 손실). 사용자 "권고대로" 로 F1(a) `-Record` 는 메인이 부르고 `PowerShell` 은 뺀다, F2(a) `판단 불가` 는 `Assets/`·`Packages/`·`ProjectSettings/` 새 변경만, F3 틀린 기록은 남겨 둔다 |
| G1~G4 | Codex 리뷰(needs-attention) 반영 — 사용자 "네추천안은 어떤가" → "ㅇㅋ 진행하라" | G1(a) verifier 는 EditMode 만(PlayMode 는 러너가 씬 저장·임시 씬 삭제), G2 사본은 Console `copy=`, G3 메인이 파견 직전·`-Record` 직전 `git hash-object` 비교, G4 코드 전문을 보이고 그대로 넘긴다. D17 2차 시범은 실제 작업의 EditMode 로 |
| — | CLAUDE.md 를 더 줄이기 (사용자 질문) | 안 한다. 후보 A(§0 Unity MCP 묶음 → `VERIFICATION.md`)는 메인 트리 MCP 를 훅이 통과시켜(`tools/hooks/guard.ps1:861-875`) 금지선을 트리거 뒤로 뺄 수 없고 이득 ~0.2k 토큰. 후보 B(§3·§6-4·§7·§8·§9)는 매 작업 판단에 걸리거나 몇 줄뿐(`docs/DECISIONS.md:349`) |

```
목표:      unity-verifier 가 승인된 배정 안에서 테스트 실행을 맡게 하고 시범한다
건드릴 것:  CLAUDE.md:59, .claude/agents/unity-verifier.md(+ .codex toml sync), docs/RULES/SUBAGENTS.md(§7-0 검증 행·Antigravity 줄·§7-1 표·불릿),
           docs/RULES/CODEX-AGY.md, 이 문서, docs/DECISIONS.md, docs/HANDOFF.md
새로 만들 것: 없음
검증 방법:  sync 뒤 git diff -- .codex, § 참조 해석, 시범 1회, 병합 전 Codex adversarial-review + 하네스 파일 사용자 승인
안 하는 것:  나머지 4종, 지시 없는 자동 파견, 게이트 전체·Device 위임, VERIFICATION.md 본문, Codex 권한 강제, .mat 7개, CLAUDE.md 다른 절 이동
배정:      메인 직접(Claude). 시범만 unity-verifier(claude-opus-5-5 / medium, 리포 쓰기 없음, 커밋 금지)
```
