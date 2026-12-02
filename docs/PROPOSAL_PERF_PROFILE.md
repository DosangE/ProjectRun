# 프레임 · 성능 측정 후속 작업 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 5건 + 2차 4건(로딩 계측을 씬 로드 전 시작으로 분리해 `GO!` 조건 충돌 해소, 기본 게이트 `skipped` 확인을 마일스톤으로 이관 및 Tier 4 구현 계열별 대조 명시, PC·Unity 버전 효과 분리 비교 조건 구체화, SKYWAY 정점 211개 차이 "거의 같은데" 및 `R/Race/RaceField.cs:253` 접두사 정정)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:29-30,44,72-74`, `docs/DECISIONS.md:59,126-128,615,626,683,716-720,748,755-771`, `docs/archive/HANDOFF-2026-11-30.md:50,86`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| P1 | 에디터 측정 도구의 배치와 Tier 경로 | **(a)** 기존 `T/ChainRushRaceFieldTests.cs` (`:375-428` 기존 `UnityStats` 측정 테스트 옆)에 `[Explicit]` 벤치마크 메서드만 추가(새 파일·`select-tests.ps1` 수정 없음 → **Tier 4**) · **(b)** 신규 `T/ChainRushPerfBenchTests.cs` + `tools/select-tests.ps1` 등록(**Tier 1 ⑤**) · **(c)** 리포 코드 추가 없이 `Unity_RunCommand` 스크래치 탐침만 실행해 결과만 `docs/DECISIONS.md` 에 기록 | **(a)** 새 PlayMode 테스트 파일을 `tools/select-tests.ps1` 에 등록하지 않으면 선택 범위가 `전체` 로 떨어지고(`tools/select-tests.ps1:296-307`), 같은 브랜치에서 선택기를 고치면 Tier 1 ⑤ 가 된다(`docs/RULES/SUBAGENTS.md:71`). 기존 `ChainRushRaceFieldTests` 에 `[Explicit]` 메서드만 더하면 고정 조건(해상도·포커스·CPU/Render/Physics/GUI/GC) 재현성과 Tier 4 경량 검증을 동시에 확보한다 |
| P2 | 플레이어 빌드 측정 포함 여부 | **(a)** Phase A(에디터 측정: 주행 중·이펙트·봇전 4명·SKYWAY 반복 대조·PALM 2단계) 완료 후 Phase B 에서 플레이어 빌드 1회 측정(별도 승인) · **(b)** 이번 한 번에 플레이어 빌드까지 포함 | **(a)** `UnityStats` 는 에디터 Game View 전용이고 PlayMode 테스트 어셈블리는 `UNITY_INCLUDE_TESTS` 가 필요해(`T/ProtoHarness.Tests.PlayMode.asmdef:5-7`) 플레이어 빌드용 수집 경로(`ProfilerRecorder`·런타임 로그)가 별도로 필요하다. 또한 플레이어 빌드는 `ProjectSettings`·`Assets/Settings/*.asset` 자동 변경 복구가 따르므로(`docs/HANDOFF.md:74`) Phase B 로 분리한다 |
| P3 | 봇전 4명 측정 시 상대 월드 `Light` 영향 확인 | **(a)** 현행 `RaceAssembler.cs:112-117,218-227,398-405` 그대로 **로딩 구간(Awake→Start 전)** 과 **정상 주행 구간(`HideAllButTheRunner()` 이후)** 을 따로 계측해 `Physics.Simulate`·`Render`·활성 `Light` 수를 분리 기록(`Awake` 조기 비활성화 전후 비교는 별도 승인) · **(b)** 정상 주행 구간 프레임만 기록 | **(a)** `Awake()` 는 상대 `Camera`·`AudioListener` 만 끄고 `Light` 는 `Start()` 의 `HideAllButTheRunner()` (`:404`)에서 끈다. 정상 주행 구간만 세면 `HANDOFF.md:28` 의 `Awake` 조기 비활성화 효과를 판별할 수 없으므로 로딩 구간과 정상 주행 구간을 분리해 잰다 |

---

## 1. 지금 코드와 기존 측정 기록 (근거)

1. **기존 5트랙 출발선 기준선 (2026-11-20, `docs/DECISIONS.md:755-771`)**
   - 조건: 에디터 `6000.3.19f1`, `C:/Users/User/Desktop/PCUBE`, Time Attack(상대 0명), 출발선 정지(`0.0 m`), 60틱 워밍업 + 600표본, 로비 플레이 진입 후 `EditorApplication.update` 에 탐침 부착(`docs/archive/HANDOFF-2026-11-30.md:50`). **Game View 해상도와 카운트다운 종료 여부는 11-20 당시 미기록.**
   - 결과(`statsFrame` / p99 / batches / 화면 `UnityStats.vertices`):
     - STADIUM `5.27 ms` / `12.12` / `405` / `5,476,855`
     - SKYWAY `4.43 ms` / `11.75` / `451` / `1,728,248`
     - FINGER `3.87 ms` / `9.33` / `369` / `773,344`
     - PALM `3.40 ms` / `12.87` / `822` / `1,235,243`
     - SUMMIT `5.01 ms` / `11.70` / `666` / `2,357,015`

2. **미해결 이상치 및 공백 (`docs/HANDOFF.md:29-30,44`, `docs/DECISIONS.md:59,126-128,615,626,770`)**
   - **SKYWAY 출발선 저하 (`4.43 → 9.40 ms`, 2026-11-22)**: `16 Ground streets` (`Ed/SkywayEnvironmentBuilder.cs:158`) OFF 화면 정점(`1,728,459`)이 11-20(`1,728,248`)과 거의 같은데(211개 차) `statsFrame 9.40 ms` (`dt 9.44`, `render 7.10`)가 나왔다. 11-20 해상도·카운트다운 조건이 미기록이라 **과거 차이는 재현·확정이 불가능할 수 있으며**, 동일 빌드에서 해상도·거리 ON/OFF 순서를 바꿔 반복 대조해 현재 원인을 분리한다.
   - **PALM 2단계 이후 미측정 및 p99 스파이크**: PALM 1단계(`768×432`)에서 after #1 `p99 25.83 ms` 스파이크 뒤 after #2 는 `15.23 ms` 로 내려갔다(`docs/DECISIONS.md:126-128`). PALM 2단계 장식 **재빌드 정점 수 `855,540`** (`docs/DECISIONS.md:59`, 화면 `UnityStats.vertices` 와 별도 지표) 이후 화면 정점·프레임은 미측정이다.
   - **고스트 · 개인 기록 격리 필요 (`R/Flow/RaceAssembler.cs:38-39,64-72,455-484,500-532`, `R/ChainRushHud.cs:363-370`)**: 레이스는 기본 고스트를 불러오고 비봇전 결승은 개인 기록과 고스트 파일을 갱신할 수 있다. `T/ChainRushFlowTests.cs:63,2838-2842` 처럼 기록 키와 고스트 폴더를 격리하고, 고스트 유무와 카운트다운·`GO!` 종료 시점을 측정 시작 조건으로 명시해야 한다.
   - **리포 내 기존 측정**: `T/ChainRushRaceFieldTests.cs:375-428` (`Measure_DrawBatches_AloneAndWithThreeOpponents_ClosedAndOpenFace`)만 `UnityStats` 배치/정점을 재고 프레임 시간은 재지 않는다(`:380`).

---

## 2. 단계별 실행 계획

### Phase A. 고정 조건 `[Explicit]` 에디터 벤치마크 + 전 시나리오 측정
1. **측정 메서드 추가 (`T/ChainRushRaceFieldTests.cs`, P1=(a))**:
   - `ProfilerRecorder` (`Main Thread`, `Render Thread`, `Physics.Simulate`, `GUI.Repaint`, `GC Reserved/Alloc`) + `UnityStats` (`frameTime`, `renderTime`, `batches`, `setPassCalls`, `vertices`) + `Time.unscaledDeltaTime` + Game View 해상도 + 포커스 상태를 함께 기록하는 `[Explicit]` 메서드 3종 추가.
   - **공통 격리 조건**: `BestRecords` 키·고스트 폴더 격리, 고스트 OFF/ON 명시, 창 포커스 상실 시 무효 처리. **정상 주행/출발선 표본**은 카운트다운·`GO!` 종료 후 워밍업 60프레임 + 600표본을 수집하고, **로딩 구간 계측**은 씬 로드 직전에 시작해 `Start()` 의 `HideAllButTheRunner()` (`R/Flow/RaceAssembler.cs:225`) 전후 조명 비활성화 상태와 로딩 시간을 별도로 기록한다.
   - **시나리오 3종**:
     - ① 출발선 5트랙(재빌드 정점 수와 화면 `UnityStats.vertices` 를 구분 표기).
     - ② 주행·이펙트 5트랙(봇 입력 주행 + 스윙·부스터·OnGUI 포함; **드래프트 표본은 상대가 있는 `R/Race/RaceField.cs:215-220,253-273` 에서 실제 드래프트 발동을 확인해 채집**).
     - ③ 봇전 4명(MP1 격리 월드 3개 복사본, `R/Flow/RaceAssembler.cs:259-310`): 로딩 구간(씬 로드 전→`HideAllButTheRunner()` 완료)과 정상 주행 구간(`GO!` 종료 후 60워밍업+600표본)을 분리 계측해 `Physics.Simulate`·`Render`·활성 `Light` 수를 기록.
2. **SKYWAY · PALM 반복 대조**:
   - 동일 빌드·동일 세션에서 해상도(`768×432`, `841×473`, `1600×900`)와 `16 Ground streets` ON/OFF 를 **순서를 바꿔(ABBA)** 반복 측정하고 `statsFrame` 과 `unscaledDeltaTime` 을 함께 기록한다.
   - 과거 11-20 조건을 복원할 수 없거나 PALM p99 `25.83 ms` 스파이크가 재현되지 않으면 원인을 추측하지 않고 **"확인 못 함"** 으로 기록한다(`CLAUDE.md` §4-1).
3. **결과 기록**: `docs/DECISIONS.md` 에 표와 병목 우선순위를 남긴다. (최적화 구현·`Awake` Light 조기 비활성화 비교는 별도 합의.)

### Phase B. 플레이어 빌드 · `D:/PCUBE` PC 교차 측정 (별도 승인)
- **별도 §3-2 승인 항목 명시**: ① 플레이어용 런타임 수집 경로(`UnityStats`·`UNITY_INCLUDE_TESTS` 없이 `ProfilerRecorder` + `Time.unscaledDeltaTime` + 씬/트랙/해상도 CSV 로그, 출력 경로 지정), ② 빌드 종류(Development vs Release), ③ 빌드 직전 `git status` 기준 자동 변경 대상(`ProjectSettings/`, `Assets/Settings/*.asset`) 파일별 복구 기준(`docs/HANDOFF.md:74`), ④ 결과에 **PC와 Unity 버전을 항상 함께 기록**하고, 두 효과를 분리하려면 **동일 Unity 버전으로 두 PC를 측정**하고 **한 PC에서 두 Unity 버전을 대조**하는 2축 비교를 수행한다(`docs/HANDOFF.md:72`).

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**:
  - P1=(a): 기존 `T/ChainRushRaceFieldTests.cs` 에 신규 `[Explicit]` 테스트 메서드만 추가(기존 테스트 단언 무변경, 프로덕션 코드 무변경, `select-tests.ps1` 무변경) → **Tier 4** (Claude 구현 시 메인 세션 체크리스트 대조 + Codex 검토, Codex·Antigravity 구현 시 실제 Claude 대조 + §7-6 독립 검토, `SUBAGENTS.md:74`).
  - P1=(b) 선택 시 `tools/select-tests.ps1` 변경이 따라와 **Tier 1 ⑤** (`unity-reviewer` 1회 + 독립 검토).
- **게이트 검증 (`CLAUDE.md:295`)**: Phase A 에서는 영향받는 테스트(`ChainRushRaceFieldTests`)와 전체 이름으로 지정한 `[Explicit]` 벤치만 실행하고, 기본 PlayMode 게이트 전체에서 `[Explicit]` 이 `skipped` 되는지 확인하는 절차는 마일스톤(③)으로 미룬다.
- **금지선 (§0)**: `ProjectSettings/`·`Assets/Settings/` 영구 변경 금지, 개인 최고 기록·고스트 파일 오염 금지.
- **작업 공간**: Unity PlayMode 실행 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/BRANCHING.md` §9-4).

---

## 4. Phase A 합의 요청서 (§3-2)

```text
목표:        기존 ChainRushRaceFieldTests 에 고정 조건 [Explicit] 프레임 벤치마크 3종을 추가해
             5트랙 출발선·주행/이펙트·봇전 4명(로딩/주행 분리)·PALM 2단계·SKYWAY ABBA 대조를 실측한다.
건드릴 것:
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushRaceFieldTests.cs
    ([Explicit] 프레임 벤치마크 메서드 3종 추가; 기존 테스트 단언 무변경, 기록/고스트 격리)
  - docs/DECISIONS.md (실측 결과 표·해상도·포커스·미확인 항목 기록)
새로 만들 것: 없음 (P1=(a) 기본값; P1=(b) 선택 시 신규 파일 + select-tests.ps1 Tier 1 별도 합의)
검증 방법:
  1) 컴파일 에러 0 + EditMode (!Enemy) 통과
  2) PlayMode: ChainRushRaceFieldTests 기존 테스트 통과 + [Explicit] 3종을 전체 테스트 이름으로 실행
     (tools/test-runs.ps1 -Record + XML 값 보고; 기본 게이트 전체 skipped 확인은 마일스톤 ③)
  3) 수치·해상도·포커스·재빌드 정점 vs 화면 정점 원문 보고 + 독립 검토(§7-6, 구현 모델 확정 후 지정)
안 하는 것:  측정 결과 기반 코드/에셋 최적화, Awake Light 조기 비활성화 비교(별도 승인),
             플레이어 빌드 측정(Phase B), tools/select-tests.ps1 수정, ProjectSettings 변경
```
