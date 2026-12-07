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
- 함께 다룰 것: `sub-launch.ps1 -Status`·`-Close` 실제 파견 출력 확인, **파견 기록 형식 검증 공용화**(`tools/hooks/sparse-cone.ps1:115-124` `Read-DispatchRecord` 와 `tools/sub-launch.ps1:62-80` 요약이 한 함수를 쓰게 — `DECISIONS.md` 2026-12-07 "`sub-launch.ps1` `-Status`·`-Close` …" 남은 것).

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
