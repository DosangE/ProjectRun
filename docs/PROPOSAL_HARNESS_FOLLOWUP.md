# 하네스 · 규칙 · 도구 정비 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 5건 + 2차 4건(Claude 구현 Phase A 병합 검토자를 §7-6 에 맞춰 **Codex** 로 고정, H1(a) 역할 참조 목록에 `AGENTS.md:47`·`blender-artist.md:3`·`HANDOFF.md:36,38` 추가 및 `CLAUDE.md:309` 검증 근거 분리, Phase A 승인서에 `docs/DECISIONS.md` 및 Phase A·B 각각의 `git diff --name-only dev...HEAD` 전체 출력 첨부 추가, H2 누락 테스트명 `Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed` 명시 및 `T/` 접두사 정의)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 이 작업은 보호 하네스 파일(`.claude/`, `docs/RULES/`, `tools/hooks/`) 변경을 포함하므로 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인을 받은 뒤 진행한다(`docs/RULES/SUBAGENTS.md` §7-6: 구현하지 않은 모델 검토 **+ 사용자 승인** 필수).
> 근거 원본: `docs/HANDOFF.md:12,35-40`, `docs/DECISIONS.md:159,163,166-171,175,246,250,254-260,438,1384`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| H1 | 76세션 파견 0회인 `.claude/agents/` 5종(`unity-explorer`·`unity-architect`·`unity-verifier`·`unity-implementer`·`gameplay-designer`) 정리 여부 | **(a)** 5종 삭제 + 고아 `.codex/agents/*.toml` 5개 삭제 + 잔존 역할 참조(`.claude/agents/blender-artist.md:3,41,89`, `AGENTS.md:47`, `docs/RULES/CONVENTIONS.md:31`, `CLAUDE.md:325`, `docs/HANDOFF.md:12,36,38`, `docs/RULES/SUBAGENTS.md` §7-1) 동시 갱신 · **(b)** 5종 유지하고 `.claude/agents/unity-architect.md:15` 에 `docs/RULES/` 금지 조항만 보강 | **(b) 기본값 — (a) 는 별도 일괄 승인 시 진행** `tools/sync-agents.ps1:109-134` 는 원본 없는 TOML 을 경고만 하고 `-Check` 는 고아 파일이 있으면 1을 반환하므로(`CLAUDE.md:309` 검증 근거), 5종 삭제 시 `.codex/agents/*.toml` 수동/승인 삭제와 위 6개 문서의 역할 참조 정리가 함께 필요하다. `first_ctx` 토큰 절감은 ~0.6k(962자)로 작으므로(`docs/DECISIONS.md:1384`) 먼저 (b)로 보호 경로 공백을 닫고, (a)는 사용자가 삭제 범위를 확정한 뒤 진행하는 편이 안전하다 |
| H2 | `docs/RULES/VERIFICATION.md` §4-4 영향 평가(`:102-104`)에 `OnValidate` 변경 시 `CreateInstance`·공용 fixture grep 기준 추가 여부 | **(a)** §4-4 영향 평가에 "SO `OnValidate` 변경 시 `CreateInstance<T>` 호출과 공용 fixture 를 찾아 영향받는 테스트를 선택" 1줄 추가(근거: `RunnerProfile` 변경 시 누락됐던 `T/ChainRushCornerSwingTests.cs:328` `Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed` 사례, `docs/DECISIONS.md:159,163,175`) · **(b)** 현행 유지 | **(a)** `RunnerProfile` `OnValidate` 강화 때 실제 테스트가 빠졌던 회귀를 §4-4 영향 평가 절차에 직접 연결해 재발을 막는다 |
| H3 | 작업 공간 및 브랜치 분리 (`tools/select-tests.ps1` 포함 여부) | **(a)** Phase A(보호 하네스 파일 정비)와 Phase B(`tools/select-tests.ps1` 보강, 메인 전용)를 별도 브랜치로 분리 · **(b)** 메인 작업 트리 1개 브랜치에서 순차 진행 | **(a)** `tools/select-tests.ps1` 은 `Assets/` 가 필요해 메인 전용이고(`docs/RULES/BRANCHING.md:28-33`) Tier 표 제외(`SUBAGENTS.md:67`)인 반면, Phase A 는 보호 하네스 파일이라 사용자 승인 + 독립 모델 검토가 별도로 필요하다 |

---

## 1. 지금 코드와 문서 상태 (근거)

1. **`.claude/agents/` 7종 및 유지보수 공백 (`docs/HANDOFF.md:12,36,38`, `docs/DECISIONS.md:1384`)**
   - 7종 중 `blender-artist.md`, `unity-reviewer.md` 2종만 실파견 이력; 나머지 5종은 76세션 파견 0회(합계 962자, ~0.6k 토큰).
   - `.claude/agents/unity-architect.md:13-15`: `docs/` 아래 기존 파일 수정만 허용하면서 절대 쓰지 않는 곳(`:15`)에 보호 경로 `docs/RULES/` (`docs/RULES/SUBAGENTS.md:140`)가 누락.
   - 5종을 삭제(H1=(a))할 경우 역할 참조가 남는 곳: `.claude/agents/blender-artist.md:3,41,89`, `AGENTS.md:47`, `docs/RULES/CONVENTIONS.md:31`, `CLAUDE.md:325`, `docs/HANDOFF.md:12,36,38`, `docs/RULES/SUBAGENTS.md` §7-1, 그리고 `tools/sync-agents.ps1:109-134` 가 고아로 경고하는 `.codex/agents/*.toml` 5개(`CLAUDE.md:309` 는 동기화 검증 근거).

2. **`tools/agent-relay.ps1` vs `docs/RULES/SUBAGENTS.md:163` 계약 문구 불일치 (`docs/DECISIONS.md:246,250,254-260`)**
   - 실제 `tools/agent-relay.ps1:21-26,707-725,738,930-937` 계약: 우선순위 `13 > 12 > 0` (`code != 0` 또는 `is_error == true` 면 JSON 필드 누락이어도 `exit 13`), `-Role ask` 는 항상 `verdict = null`, `files.*` 는 실제 생성된 경로만 기록.
   - `docs/RULES/SUBAGENTS.md:163` 은 위 세 가지를 누락.
   - 미확인: 실제 `claude` CLI 프로세스가 시작된 뒤 실패하는 경로(기존 25건은 모의 `claude.cmd` 사용, `docs/DECISIONS.md:260`; 래퍼 인자·가드 거부는 CLI 미호출 `exit 2`).

3. **`tools/select-tests.ps1` 매핑 보강 후보 (`docs/DECISIONS.md:163,166-171,175`, `docs/HANDOFF.md:39`)**
   - 인자 계약(`tools/select-tests.ps1:24-26,285-291`): 입력 인자는 `-Range` 하나다(`-Files` 인자 없음).
   - `tools/select-tests.ps1:82`: `Track/(LapCounter|TrackDefinition)\.cs$` 가 같은 행에 묶여 있다. `LapCounter` 에만 `ChainRushBotRaceTests` (`T/ChainRushBotRaceTests.cs:430-435`)를 보강하려면 `LapCounter` 와 `TrackDefinition` 행을 분리해야 한다.
   - `tools/select-tests.ps1:53,65`: `TrackLook_*` / `Race/TrackLook.cs` 에 `ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards` (`T/ChainRushFlowTests.cs:1226,1233`) 누락.

4. **검증 규칙 및 미확인 실증·보류 항목 (`docs/HANDOFF.md:36-40`, `docs/DECISIONS.md:438`)**
   - `docs/RULES/VERIFICATION.md:102-104` (§4-4 영향 평가): SO `OnValidate` 변경 시 `CreateInstance`·공용 fixture grep 기준 미기재.
   - `tools/hooks/guard.ps1:356-386`: `Invoke-GitQuery` 프로덕션 타임아웃 경로 미실증. `.claude/settings.json:35,46`·`.codex/hooks.json:9`·`.agents/hooks.json:16` `onFailure: block` 지원 여부 미확인.
   - `T/TestLogs.cs:15-29`: 실제 `com.unity.ai.assistant` 경고 발생 시 `AssertNoUnexpected()` 통과 미실증.
   - **별도 보류·관측 목록 (`docs/HANDOFF.md:37-40`)**:
     - `.agents/` 정의(Antigravity 시범 ② 다음 아트 킷 렌더 검수 1건 뒤), `AGENTS.md` 훅 미확인(`allow`·`ask`·훅 실패 — `AGENTS.md` 갱신은 보호 파일 변경이므로 별도 승인·독립 검토 필수)
     - Codex `/hooks` 신뢰 화면, 재리뷰 6건·3차 대응 재리뷰, `codex-unity.ps1` sparse 사용·10 뒤 `-ResumeLast`·사용량 소진 출력, `codex-wait.ps1` 10분 무활동(3)·자정 넘김, `codex -c mcp_servers.blender.enabled=true` 실호출
     - `agy-run` linked 트리 위반 탐지(`config`·`info/exclude`·`hooks`·`config.worktree`·`.git`·ref)·`-Role fix`·`-Resume`
     - `D:/PCUBE` Unity relay 2개 해소 경위, `unity-reviewer` 작업 트리=HEAD 실제 파견 기록, SessionStart `resume` 트리거·서브에이전트 훅, Tier 표 5~10건 적용 뒤 100줄 문턱·경로 재검토, `Device` 테스트 다음 마일스톤 XML 확인.

---

## 2. 단계별 실행 계획

### Phase A. 보호 하네스 파일 정합화 (Claude 세션 + 사용자 승인 + 독립 모델 검토)
1. `docs/RULES/SUBAGENTS.md:163`: `tools/agent-relay.ps1` 실제 계약(우선순위 `13 > 12 > 0`, `ask` `verdict=null`, `files.*` 존재 불변식)으로 문구 정합화.
2. `docs/RULES/VERIFICATION.md:102-104` (§4-4 영향 평가, H2=(a)): SO `OnValidate` 변경 시 `CreateInstance<T>` 호출과 공용 fixture 를 찾아 영향받는 테스트를 선택하는 기준 1줄 추가(`RunnerProfile` 변경 시 누락됐던 `T/ChainRushCornerSwingTests.cs:328` `Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed` 사례 연결).
3. `.claude/agents/` 정비 (H1):
   - **H1=(b) (기본값)**: `.claude/agents/unity-architect.md:15` 에 `docs/RULES/` 금지 추가 → `tools/sync-agents.ps1` 실행 → `tools/sync-agents.ps1 -Check` 종료 코드 0 + `git diff -- .codex` 확인(`CLAUDE.md:309`).
   - **H1=(a) (사용자 선택 시)**: 5종 `.claude/agents/*.md` 삭제 + 고아 `.codex/agents/*.toml` 5개 삭제(승인 필수) + 잔존 역할 참조 6곳(`.claude/agents/blender-artist.md:3,41,89`, `AGENTS.md:47`, `docs/RULES/CONVENTIONS.md:31`, `CLAUDE.md:325`, `docs/HANDOFF.md:12,36,38`, `docs/RULES/SUBAGENTS.md` §7-1) 동시 갱신 → `tools/sync-agents.ps1 -Check` 종료 코드 0 + `git diff -- .codex` 확인.
4. **`tools/agent-relay.ps1` 실제 `claude` CLI 실패 경로 1회 실측**: 래퍼 가드(`exit 2`)가 아닌 **실제 `claude` 프로세스가 시작된 뒤 실패하는 사례**(예: 유효하지 않은 `-Resume <없는세션ID>` 또는 타임아웃)로 실행해 `exit 13`, `verdict = null`, `stderr` 원문, `files.*` 실존 여부를 확인하고, 모의 25건과 실제 CLI 관측 1건을 구분해 `docs/DECISIONS.md` 에 기록한다.

### Phase B. `tools/select-tests.ps1` 보강 (메인 작업 트리, 별도 브랜치)
1. `tools/select-tests.ps1:82`: `LapCounter.cs` 와 `TrackDefinition.cs` 행을 분리해 `LapCounter.cs` 에 `ChainRushBotRaceTests` 를 추가.
2. `tools/select-tests.ps1:53,65`: 두 `TrackLook` 경로에 `ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards` 추가.
3. **실증 검증 (`-Range`)**: `LapCounter.cs`, `TrackLook_*.asset`, `Race/TrackLook.cs` 변경이 들어 있는 실제 git 이력 범위를 `-Range <from>..<to>` 로 넘겨 `tools/select-tests.ps1` 을 실행하고 출력된 선택 목록을 병합 보고에 붙인다(`CLAUDE.md` §9-2).

### Phase C. 미확인 실증 · 보류 항목 (기회 발생 시 개별 합의·기록)
- 위 1절 4번의 보류·관측 목록은 해당 작업 중 자연스럽게 관측해 `docs/DECISIONS.md` 에 기록한다.
- **`AGENTS.md` 갱신**이 필요한 항목은 보호 파일 변경(`docs/RULES/SUBAGENTS.md:138-142`)이므로 해당 시점에 별도 승인 + 독립 모델 검토를 거친다.

---

## 3. 위험 및 검증 기준

- **보호 파일 규칙 (`docs/RULES/SUBAGENTS.md` §7-6)**:
  - Phase A 는 하네스 파일(`.claude/agents/`, `docs/RULES/`)을 수정하므로 **구현하지 않은 모델의 독립 검토 + 사용자 승인**이 모두 필요하다.
  - `tools/hooks/guard.ps1` 이 Antigravity/Codex 의 보호 파일 편집을 `deny` 하므로 Phase A 편집은 **Claude 세션**에서 수행하고, §7-6 교차 검토 표(`SUBAGENTS.md:135,138,164`)에 따라 병합 검토자는 **Codex** 로 고정하며 사용자 승인을 함께 남긴다.
- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**:
  - Phase A·B 모두 `Assets/`·`Packages/`·`ProjectSettings/` 무변경 → Tier 표 대상 외(`SUBAGENTS.md:67`), `CLAUDE.md` §9-2 **문서 검증**(§ 참조 해석 + `sync-agents.ps1 -Check` 0 + `git diff -- .codex` + 도구 실실행 출력) + 독립 검토.
- **금지선 (§0)**: `.codex/agents/*.toml` 직접 수정 금지(`tools/sync-agents.ps1` 로만 생성; H1=(a) 고아 삭제는 명시적 승인 후), 셸 우회로 보호 파일 쓰기 금지(`CLAUDE.md` §3-4).

---

## 4. Phase A · B 합의 요청서 (§3-2)

```text
목표:        하네스 문서·에이전트 정의의 확인된 불일치(SUBAGENTS.md:163 계약, VERIFICATION.md §4-4
             OnValidate 영향 평가, unity-architect.md docs/RULES/ 금지)와 tools/select-tests.ps1
             누락 매핑 2건을 정비한다.
건드릴 것:
  [Phase A — Claude 세션(보호 파일 승인)]
  - docs/RULES/SUBAGENTS.md:163 (agent-relay 계약 정합화)
  - docs/RULES/VERIFICATION.md:102-104 (H2=(a) OnValidate CreateInstance·fixture grep 1줄 추가)
  - .claude/agents/unity-architect.md:15 + .codex/agents/unity-architect.toml (H1=(b) 기본값, sync-agents.ps1 재생성)
    ※ H1=(a) 선택 시: 5종 .md + 고아 .codex/agents/*.toml 5개 삭제,
      blender-artist.md:3,41,89·AGENTS.md:47·CONVENTIONS.md:31·CLAUDE.md:325·HANDOFF.md:12,36,38·SUBAGENTS.md §7-1 갱신 추가
  - docs/DECISIONS.md (실제 claude CLI 프로세스 실패 실측 1건과 모의 25건 구분 기록)
  [Phase B — 메인 작업 트리, 별도 브랜치]
  - tools/select-tests.ps1:53,65,82 (LapCounter/TrackDefinition 행 분리 + LapCounter·TrackLook 매핑 2건 추가)
새로 만들 것: 없음
검증 방법:
  1) Phase A·B 각각의 병합 보고에 git diff --name-only dev...HEAD 전체 출력 첨부 (Assets/·Packages/·ProjectSettings/ 0건, CLAUDE.md:308)
  2) 문서 검증(CLAUDE.md §9-2): § 참조 전수 해석 + tools/sync-agents.ps1 -Check 종료 코드 0 + git diff -- .codex 확인
  3) Phase A: agent-relay.ps1 실제 claude CLI 프로세스 실패 1회 실측 (exit 13, verdict=null, stderr, files.* 실존)
  4) Phase B: tools/select-tests.ps1 -Range <실제이력범위> 로 LapCounter 및 두 TrackLook 경로 선택 출력 검증
  5) Phase A: 병합 검토자 Codex (§7-6) + 하네스 파일 사용자 승인; Phase B: §7-6 독립 검토(구현 모델 확정 후 지정)
안 하는 것:  CLAUDE.md 축소(별도 합의), PC 사용자 설정(MCP·MEMORY.md), guard.ps1 코드 변경,
             Phase C 보류·관측 항목(AGENTS.md 보호 파일 변경 포함), Assets/·씬·프리팹 변경
```
