# 서킷 미사용 코드(공격 · 체력 · `CourseTarget` · `Enemy` 테스트) 정리 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 6건 + 2차 4건(Device 테스트 `ChainRushTests.cs:418,492` 의 Space 공격 구간 제거 승인·조향/그래플/재시작 유지, `NetRemoteTests.cs:214,217` 공격 비트 로그 왕복 수정 및 Phase A `RaceWire` 혼합 빌드 경계 명시, Phase B `ChainRushGame.cs:121`·`RacerState.cs:89`·`RacerStateTests.cs:17`·`SnapshotTests.cs:22`·`SlipstreamTests.cs:19`·`ChainRushHud.cs:975` `HITS` 표시 추가, Phase A 승인서 영향 기반 EditMode 필터 및 Phase B `!Enemy` 보호 파일 범위 확장)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:31-32`, `docs/DECISIONS.md:425,543,963`, `docs/DESIGN.md:13,243-246`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `N/` = `Assets/_Project/Scripts/Runtime/Net/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| C1 | 정리 범위 및 단계 분리 (유지 타입 vs 제거 대상) | **(a)** 2단계 분리: **Phase A**(표면·벤치 폐기: `KeyboardMouseInputSource` Space 읽기 제거, `ChainRushHud` 체력바·피격 플래시 제거, `ChainRushTestBench` 의 공격·접촉 동작 폐기 및 두 씬에서 `CourseTarget`/`attackVisual` 정리 후 `CourseTarget.cs` 삭제, 테스트 6건 삭제) → **Phase B**(코어 필드·포맷·`RunRules` 정리: `RacerState`·`SimSnapshot`·`SimSnapshotCodec`·`TickInput`·`InputLatch`·`TickInputCodec`·`InputLogFile` 은 **타입 유지 + 공격/체력 필드·API 제거**, `RunRules.cs`·`RunRules_Default.asset` 삭제 및 새 지문·포맷 버전 확정) · **(b)** 한 브랜치에서 일괄 정리 | **(a)** `RacerState`·`SimSnapshot`·`TickInput`·`RunRules` 는 Tier 1 ② 고위험 파일이며, 삭제 시 `StateTrace` 해시(`T/StateTrace.cs:19-20,70-72`), `InputLogFile` v3(`R/Control/InputLogFile.cs:15`), `SimSnapshotCodec` 20바이트(`N/SimSnapshotCodec.cs:80-85`), `RaceWire` (`N/RaceWire.cs:27-75`) 및 20곳 이상의 `TickInput` 호출이 동시에 바뀐다. 단계를 나누면 회귀 원인을 격리할 수 있다 |
| C2 | `RaceCue.Attack = 2`, `RaceCue.Damage = 3` (`R/Audio/RaceCue.cs:3-21`) 처리 | **(a)** `Beeps = 4`·`Buzz = 6` 처럼 **값 2·3 의 enum 멤버 이름(`Attack = 2`, `Damage = 3`)을 그대로 유지**(예약 주석만 추가)해 `ChainRushAudio` 배열 크기(`:26,86-92,227-239`)와 정수 인덱싱·`ChainRushGame.cs:389-396` 폴백 계약을 보존 · **(b)** 멤버를 삭제하고 뒤 번호 재정렬 | **(a)** `ChainRushAudio` 배열 크기가 enum 멤버 수에 맞춰져 있고 재생은 정수값으로 인덱싱하므로 멤버 2·3만 지우면 배열 범위와 cue 값이 어긋난다. 이름과 슬롯을 모두 유지한다 |
| C3 | 구형 v3 공격 로그 · `RaceWire` 호환 경계 (Phase A 부터 적용) | **(a)** **Phase A** 에서 `ChainRushGame` 이 `AttackPressed` 소비를 제거할 때, v3 `.phil` 파일(`R/Control/InputLogFile.cs:15,45-55`)에서 공격 비트가 켜진 입력을 읽으면 명시적으로 `InvalidDataException` (또는 경고 로그 + 무시 정책 확정)으로 처리하고, **Phase B** 에서 `InputLogFile.Version` 을 3→4 로 올려 bit 2 를 예약 비트로 둔다. `N/RaceWire.cs:27-75` Input/End·`N/SimSnapshotCodec.cs:34-38,80-85` 는 M7 까지 동결 중(`docs/DECISIONS.md:425`)이므로 Phase B 에서 버전을 올리거나 구형 비호환을 명시한다 · **(b)** 구형 공격 비트를 조용히 무시 | **(a) 명시적 거부(§5 실패는 시끄럽게)** Phase A 에서 공격 소비를 없애면 공격 비트가 든 v3 로그를 재생해도 원래 동작과 달라진다. 첫 단계부터 공격 비트 포함 로그를 조용히 삼키지 않고 명시적으로 거부(또는 별도 합의된 경계)하며, 공격 비트 있음/없음 로그 2건을 각각 테스트로 검증한다 |
| C4 | `RunRules.cs` 및 `RunRules_Default.asset` 처분 (Phase B) | **(a)** 필드 4개(`maxHealth`, `damageInvulnerability`, `attackCooldown`, `attackVisualDuration`)가 전부이므로 `RunRules.cs`·`RunRules_Default.asset`·`E/RunRulesTests.cs` 와 모든 참조(`ChainRushSceneBuilder.cs:19,38-39,174`, 두 씬, `CatchupTests.cs:14-20`, `RunDriveTests.cs:11-17`)를 함께 제거(승인 필수, §0) · **(b)** 빈 SO 껍데기 유지 | **(a)** `RunRules.cs:8-11` 에 다른 규칙이 없으므로 Phase B 에서 의존 파일 전체를 열거해 깨끗이 제거한다 |

---

## 1. 지금 코드와 영향 범위 (근거)

1. **런타임 코어 · 프로토콜 (Tier 1 ②·③)**
   - `R/RunRules.cs:8-28`: `maxHealth`, `damageInvulnerability`, `attackCooldown`, `attackVisualDuration` 및 `OnValidate`.
   - `R/RacerState.cs:27-32,65-70,96-99,178-183,225-230,262-267,306-313`: `health`, `hits`, `damageUntilTick`, `attackUntilTick`, `nextAttackTick` 및 `Snapshot` 1:1 필드(`E/SnapshotTests.cs:78` 에서 필드 대응 단언).
   - `R/ChainRushGame.cs:18-19,23,54-55,61-62,81-103,134,182-184,237,267-268,335,340,351-383`: `targets`, `attackVisual`, `rules` 직렬화 필드, `Awake` 검사(`:81-103`), `Attack()`·`TakeDamage()`, 실패·결승 메서드의 `attackVisual` 접근(`:368-383`).
     - **유지 대상**: `FailRun()` (`:368`)·`HasFailed` (`:52`)는 비서킷 낙하·HUD·`RaceAssembler`·`RaceField`·`RunnerAnimation`·`ClientPredictor`·`RaceServer`·`ServerInputBuffer` 에서 사용 중이므로 유지한다.
   - `R/Control/KeyboardMouseInputSource.cs:8,21,35,43`: 여전히 `keyboard.spaceKey.wasPressedThisFrame` 을 읽어 `attack` 으로 전달(HUD/README 에서는 이미 제거, `docs/DECISIONS.md:543,963`).
   - `R/Control/InputLatch.cs:12,21,30,40,44,55`, `R/Control/TickInput.cs:12,27,37`, `R/Control/TickInputCodec.cs:13,21,28,40-41`, `R/Control/InputLogFile.cs:15,45-55`.
   - `R/SimSnapshot.cs:13`, `N/SimSnapshotCodec.cs:34-38,80-85,117-122` (5 × `int32` = 20바이트), `N/RaceWire.cs:27-75`.

2. **표현 · 에디터 · 씬 · 에셋 (Tier 2 · §0 주의)**
   - `R/CourseTarget.cs:1-66`: 서킷 미사용이나 **`ChainRushTestBench.unity` 에는 실제 `CourseTarget` 이 배치돼 있고 `T/ChainRushInputSourceTests.cs:48-55,204-212` 가 이 씬을 연다** — 따라서 이번 정리는 서킷 정리와 함께 **테스트 벤치의 공격·접촉 동작 폐기**를 포함한다.
   - `R/ChainRushHud.cs:412,419-420,491-497`: 비튜토리얼 레이스 HUD 체력 3칸·`DamageFlash`.
   - `R/Audio/RaceCue.cs:3-21` (`Attack = 2`, `Damage = 3`) · `R/Audio/ChainRushAudio.cs:26,86-92,227-239,256,270-271` · `R/ChainRushGame.cs:389-396`.
   - `Ed/ChainRushSceneBuilder.cs:19,23,32-39,56,102-105,174-175,195,261-264,356-374`: 기존 벤치 생성 메뉴는 파일이 이미 있으면 덮어쓰기를 거부한다(`:32-37`).
   - **씬·에셋 직렬화 참조**:
     - `Assets/_Project/Scenes/ChainRushCircuit.unity:2299-2300,2304` (`targets`, `attackVisual`, `rules`)
     - `Assets/_Project/Scenes/ChainRushTestBench.unity:21649,41819-41821,41825` (`Strike Drone` 의 `CourseTarget`, `targets`, `attackVisual`, `rules`)
     - `Assets/_Project/Data/RunRules_Default.asset:15-18` (4개 필드).

3. **테스트 영향 (Tier 1 ⑤)**
   - **Phase A 삭제 대상 6건** (`Enemy` 5건 + 일반 게이트 피격 테스트 1건):
     - `E/RacerStateTests.cs:72,80,87` (`Enemy` 3건)
     - `T/ChainRushInputSourceTests.cs:204-212` (`Enemy` 1건)
     - `T/ChainRushTests.cs:720` (`Enemy` 1건)
     - `T/ChainRushTests.cs:401-410` (`Damage_RepeatedContact_RespectsInvulnerability`, 일반 게이트 1건)
   - **Phase B 영향 테스트**: `E/RunRulesTests.cs`, `E/CatchupTests.cs:14-20`, `E/RunDriveTests.cs:11-17` (직접 `RunRules` 생성), `E/RacerStateTests.cs:33-66,110-119,268-269`, `E/SnapshotTests.cs:78,127-135`, `E/InputLatchTests.cs`, `E/InputLogTests.cs`, `E/TickInputTests.cs`, `T/ChainRushFlowTests.cs:979,1430,2024`, `T/StateTrace.cs:19-20,70-72`, 및 `TickInput(...)` 위치 인자 호출 10개 파일.

---

## 2. 단계별 실행 계획

### Phase A. 표면 · 테스트 벤치 공격/접촉 폐기 (프로토콜 · `RacerState` · 지문 불변)
1. `R/Control/KeyboardMouseInputSource.cs`: `spaceKey` 공격 읽기 제거(항상 `false` 전달, `TickInput` 시그니처 유지).
2. `R/Control/InputLogFile.cs` (C3=(a)): v3 로그 로드 시 `AttackPressed == true` 인 틱이 있으면 `InvalidDataException` 으로 명시적 거부(구형 공격 로그 조용한 오재생 방지). 공격 비트 있음/없음 로그 2건 테스트 추가, 및 공격 비트를 생성하는 `T/NetRemoteTests.cs:214,217` 파일 왕복 테스트를 비공격 로그 왕복으로 수정(구형 공격 로그 거부는 별도 검증). **Phase A 혼합 빌드 경계**: `N/RaceWire.cs:47,75` 는 Phase A 에서 공격 비트를 계속 읽으므로 구형/신형 혼합 빌드의 공격 비트 비호환을 Phase A 부터 명시한다.
3. `R/ChainRushHud.cs:412,419-420,491-497`: 체력 3칸과 `DamageFlash` 그리기 제거.
4. `R/ChainRushGame.cs`: `targets`·`attackVisual` 직렬화 필드 및 `Awake` 에서 폐기한 참조 검사만 제거(`rules` 검사는 Phase B 까지 유지), `Attack()`·`TakeDamage()` 제거, 실패·결승 메서드(`:368-383`)의 `attackVisual` 접근 제거(`HasFailed`/`FailRun` 유지).
5. **씬 정리 → 스크립트 삭제**: `Ed/ChainRushSceneBuilder.cs` 에서 `CourseTarget`/`attackVisual` 생성 제거. 기존 두 씬(`ChainRushCircuit.unity`, `ChainRushTestBench.unity`)은 덮어쓰기 거부(`:32-37`)를 감안해 Unity 에디터에서 직접 `Strike Drone`/`Hazard Barrier`/`attackVisual` 오브젝트와 `ChainRushGame` 참조를 제거·저장해 Missing Script 0 을 확인한 뒤, 승인된 `R/CourseTarget.cs` (+ `.meta`) 삭제.
6. **테스트 6건 삭제 + Device 테스트 공격 구간 제거**: `Enemy` 5건 + `T/ChainRushTests.cs:401-410` 1건 삭제, 그리고 Device 테스트 `T/ChainRushTests.cs:418,492` 에서 Space 로 표적을 맞혀 `Hits == 1` 을 확인하는 공격 구간만 제거(같은 테스트의 조향·그래플·재시작 검증은 유지). `Ed/ChainRushSceneBuilder.cs:261-264` 의 `"!Enemy"` 메뉴 필터 제거는 Phase B 보호 규칙 정비와 순서를 맞춘다.

### Phase B. 코어 필드 · 포맷 · `RunRules` 정리 (별도 브랜치)
1. `R/RacerState.cs:89` (생성자 변경 포함)·`R/SimSnapshot.cs`·`N/SimSnapshotCodec.cs`: 타입 유지, 5개 필드 제거. `R/ChainRushHud.cs:975` 테스트 벤치 결과 HUD 의 `HITS` 표시 정리. `N/RaceWire.cs`·`SimSnapshotCodec` 의 구형 비호환(M7 까지 동결) 기록.
2. `R/Control/TickInput.cs`·`InputLatch.cs`·`TickInputCodec.cs`·`InputLogFile.cs`: `AttackPressed` 제거, `InputLogFile.Version` 3→4 상향(C3=(a)) 및 호출부 테스트 갱신.
3. `R/RunRules.cs`·`Assets/_Project/Data/RunRules_Default.asset`·`E/RunRulesTests.cs` 삭제(C4=(a)) + 의존부 전수 정리(`R/ChainRushGame.cs:121`, `Ed/ChainRushSceneBuilder.cs:19,38-39,174`, `ChainRushCircuit.unity:2304`, `ChainRushTestBench.unity:41825`, `E/CatchupTests.cs:14-20`, `E/RunDriveTests.cs:11-17`, `E/RacerStateTests.cs:17`, `E/SnapshotTests.cs:22`, `E/SlipstreamTests.cs:19`).
4. `T/StateTrace.cs:19-20,70-72` 에서 `health`·`hits` 제거. **주행 불변 증명**: 먼저 `StateTrace` 를 바꾸기 전 커밋과 바꾼 뒤 커밋에서 위치·속도·틱 트레이스(체력/히트 제외)가 비트 일치함을 확인한 뒤 새 서킷 지문 해시를 확정한다.
5. **보호 파일 및 `!Enemy` 일괄 정비(별도 보호 파일 승인 + 독립 모델 검토)**: `CLAUDE.md:296,305` (병합·마일스톤 `!Enemy` 문구), `docs/RULES/VERIFICATION.md:99`, `tools/select-tests.ps1:423`, `Ed/ChainRushSceneBuilder.cs:261-264` (`!Enemy` 필터) 동시 정리.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: Phase A·B 모두 **Tier 1 ②·③·⑤** → 매 단계 `unity-reviewer` 1회 + §7-6 독립 검토(구현 모델 확정 후 다른 모델 계열 지정) 필수.
- **금지선 (§0)**: 파일·에셋 삭제(`CourseTarget.cs`, `RunRules.cs`, `RunRules_Default.asset`)와 테스트 6건 삭제는 명시적 승인 후 진행. `.unity` YAML 텍스트 직접 수정 금지(에디터 저장).
- **단계별 검증**:
  - Phase A: 영향 기반 EditMode + PlayMode(`ChainRushTests`, `ChainRushInputSourceTests`, `ChainRushFlowTests`, `ChainRushReplayTests` 기존 지문 `0xEF92FB76BFD1D767` 일치, `ChainRushRollbackTests`) + `Run Device Input Tests` 1회(`KeyboardMouseInputSource` 변경, `CLAUDE.md` §9-2).
  - Phase B: 영향 기반 EditMode + PlayMode(`ChainRushReplayTests` 주행 트레이스 동치 확인 후 새 지문, `ChainRushRollbackTests`, `NetReconcileTests`(!`NetEndReplay`), `ChainRushFlowTests`) + `Run Device Input Tests` 1회.
- **작업 공간**: 씬 저장·Unity 테스트 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/BRANCHING.md` §9-4).

---

## 4. Phase A 합의 요청서 (§3-2)

```text
목표:        서킷 미사용 및 테스트 벤치 공격·접촉 동작(Space 공격 입력, HUD 체력바·피격 플래시,
             CourseTarget, 테스트 6건)을 폐기하고 구형 v3 공격 로그의 명시적 거부 경계를 세운다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Control/KeyboardMouseInputSource.cs:8,21,35,43 (Space 공격 제거)
  - Assets/_Project/Scripts/Runtime/ChainRush/Control/InputLogFile.cs:45-55 (v3 공격 비트 포함 로그 명시적 거부)
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:412,419-420,491-497 (체력바·DamageFlash 제거)
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushGame.cs (targets·attackVisual·Attack/TakeDamage 제거; rules·FailRun 유지)
  - Assets/_Project/Scripts/Editor/ChainRush/ChainRushSceneBuilder.cs (CourseTarget·attackVisual 생성 제거)
  - Assets/_Project/Scenes/ChainRushCircuit.unity, ChainRushTestBench.unity (에디터에서 대상 오브젝트·참조 제거 및 저장)
  - Assets/_Project/Scripts/Tests/EditMode/RacerStateTests.cs:72,80,87 (Enemy 3건 삭제) + InputLogTests.cs (공격 로그 거부 2건 추가)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushInputSourceTests.cs:204-212 (Enemy 1건 삭제),
    ChainRushTests.cs:401-410,418,492,720 (일반 게이트 피격 1건 + Enemy 1건 삭제, Device 테스트 공격 구간 제거·조향/그래플/재시작 유지),
    NetRemoteTests.cs:214,217 (비공격 로그 왕복으로 수정)
지울 것 (승인 대상, §0):
  - Assets/_Project/Scripts/Runtime/ChainRush/CourseTarget.cs (+ .meta, 두 씬 저장 뒤 에디터에서 삭제)
  - 기존 테스트 총 6건 (Enemy 5건 + 일반 게이트 Damage_RepeatedContact_RespectsInvulnerability 1건) + Device 테스트 내 Space 공격 구간(:418,492)
새로 만들 것: 없음
검증 방법:
  1) 컴파일 에러 0 + 두 씬 Missing Script 0 확인
  2) EditMode (영향 기반 이름으로 실행, !Enemy 필터 유지): RacerStateTests, InputLogTests (공격 비트 있음/없음 2건 포함), InputLatchTests, TickInputTests
  3) PlayMode (영향 기반 이름으로 실행): ChainRushTests, ChainRushInputSourceTests, NetRemoteTests (비공격 왕복),
     ChainRushFlowTests, ChainRushReplayTests (서킷 지문 0xEF92FB76BFD1D767 불변), ChainRushRollbackTests
  4) Run Device Input Tests 1회 (KeyboardMouseInputSource 변경, CLAUDE.md §9-2) + tools/test-runs.ps1 -Record + XML 값 보고
  5) Tier 1 unity-reviewer 1회 + §7-6 독립 검토(구현 모델 확정 후 지정)
안 하는 것:  Phase B(RacerState·SimSnapshot·TickInput·RunRules 정리 및 지문 갱신),
             RaceCue.Attack/Damage 이름·슬롯 제거(C2=(a) 유지), HasFailed/FailRun 변경,
             CLAUDE.md 수정 및 !Enemy 메뉴 필터 제거(보호 파일 승인과 순서 맞춤)
```
