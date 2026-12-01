# 봇전 · 드래프트 · 견인 · 조향 후속 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 비-Unity sparse worktree `feature/harness-cost-breakdown`, `dev` `be56b3b` 기준).
> **Codex 반박 검토 반영 (2026-12-01)**: 1차 `NEEDS_FIX` 5건(B1 기본값 **(b)** 전환, 지름길 상한 가드 Phase B/C 이관, `Centerline.Locate` 오버로드 분리·비트 동치 검증 강화, 과거·현행 이상치 지표 구분 및 Phase B/C 누락 항목 보강, 인용 경로/줄 번호 정정)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:20-23`, `docs/BOT_TUNING_LOG.tsv:29-32`, `docs/DECISIONS.md:138,147-149,276,289-299,569,584,1033`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_SECURITY.md`, `docs/PROPOSAL_MP2_REMAINING.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| B1 | `BotTuning.ContactRehookTicks` 정리 여부 | **(a)** 제거하고 `R/Bots/RaceBot.cs` 를 `runner.IsHookCoolingDown` 기반으로 전환(단, 동작 변경임: 25 vs 26틱 경계·복귀 시 리셋·`T/ChainRushContactTests.cs:200-210` 스텝 전환·`T/BotLapBenchTests.cs:25-26,161-169,205` 정합화 필요) · **(b)** Phase A(무동작 정리)에서는 유지하고, Phase B 기준선 측정 후 동작 변경이 필요할 때 별도 합의 | **(b)** Codex 반박 확인: `RaceField.cs:217-218` 에서 `Consume` 이 `Step` 보다 먼저 돌고 `RunnerMotor.Step:306` 이 `HookCooldownTicks` 를 먼저 감소시켜 모터는 25틱째 허용·봇 게이트는 26틱째 허용이며, 복귀 시 모터 타이머만 초기화된다(`R/RunnerMotor.cs:576-577`). 무동작 단계인 Phase A 에서는 유지한다 |
| B2 | Phase C(시뮬 변경 후보) — 부스터 종료 틱 조향 한계 점프(`36.7 → 59.6 °/s`) 완화 여부 | **(a)** Phase B 기준선 재측정 + 사용자 플레이 확인 뒤 거슬릴 때만 별도 브랜치로 변경(Phase A·B 에서는 시뮬 지문·동작 동결) · **(b)** Phase A 에 바로 포함해 `TurnRadiusScale` 을 0.2~0.3초에 걸쳐 보간 | **(a)** 시뮬 변경은 서킷 지문·봇 기준선에 모두 영향을 주므로, 먼저 무동작 정리(A)와 현행 시뮬 기준선 재측정(B)을 분리해 원인과 효과를 가른다 |
| B3 | 견인(Catchup) 화면 표시 추가 여부 | **(a)** Phase B 진단 후 별도 UI 작업으로 분리(IMGUI 속도계 옆 작은 표식 또는 바람 선 색/강도) · **(b)** 표시 없이 유지(숨은 보정) | **(a)** `R/Race/RaceField.cs:75`(`CatchupShare`)가 이미 노출돼 있으나, 표현 추가는 Phase A·B 와 독립이므로 별도 확인 후 진행한다 |

---

## 1. 지금 코드와 기준선 상태 (근거)

1. **기준선 노후 (`docs/BOT_TUNING_LOG.tsv:29-32`)**
   - 마지막 기록(회차 24)은 **2026-11-16** 이며, 그 뒤 시뮬·봇에 4건의 큰 변경이 들어갔다: 드래프트(`feature/race-draft`), 봇 드래프트 추월(`feature/bot-draft-pass`), 견인(`feature/race-catchup`), 가속 조향 상한(`feature/steer-accel-snap`).
   - 현재 `dev` 기준 5트랙 Solo 및 4시드×2트랙 Race 공식 기준선 표가 비어 있다.

2. **테스트 공백 및 중복 헬퍼**
   - **`RaceField.Initialize` 견인 배율 거부 PlayMode 테스트 부재**: `R/Race/RaceField.cs:111-112, 125-126` 에서 `Catchup.Supports(speedClassScale)` 실패 시 `ArgumentException` 을 던지지만, `E/CatchupTests.cs` 에 순수 단위 테스트만 있고 `T/ChainRushRaceFieldTests.cs` 에 PlayMode 검증이 없다.
   - **기존 드래프트 추월 PlayMode 커버리지(`T/RaceBotTests.cs:227-309`) 내 2건 누락**: `R/Bots/RaceBot.cs:149` (`!passing` 으로 코너 훅 연기)와 `R/Bots/RaceBot.cs:241-247` (`road >= 0 ? Shortcuts[road].HalfWidth : HalfWidthAt(own.S)`)이 벤치마크로만 간접 통과했고 `T/RaceBotTests.cs` 에 직접 단언이 없다.
   - **`Place(RaceWorld, Vector3, Vector3)` 3곳 중복**: `T/ChainRushContactTests.cs:650-658`, `T/ChainRushDraftTests.cs:272-280`, `T/RaceBotTests.cs:362-370` 에 본문이 완전히 동일한 9줄 구현(`Grounded` 설정 → `Physics.SyncTransforms()` → `Velocity` 설정 순서까지 일치)이 복사돼 있다.

3. **성능 · 구조 리뷰 잔여 항목**
   - **`FindDrafts` 3회 투영 (`R/Race/RaceField.cs:253-262`)**: 매 틱 러너마다 같은 `at` 에 대해 `track.Project(at)`, `track.BranchAt(at)`, `track.Frame(at)` 을 따로 부른다. `R/Track/Centerline.cs:290-320` 에서 세 메서드 모두 `PieceAt` + `TryBranchAt` 을 반복 실행한다. `R/Bots/RaceBot.cs:212-213, 225-226`(`PassAhead`) 도 `BranchAt` + `Project` 를 2회 호출한다(단 `PassAhead` 는 다른 도로 상대를 건너뛰며 `TrackFrame` 은 쓰지 않는다).
   - **중복 쿨타임 (`R/Bots/RaceBot.cs:109-131`, `R/Bots/BotTuning.cs:38,61,94,127`, `R/RunnerMotor.cs:186,306-328,576-577,609,745`)**: `RunnerMotor.ContactRehookTicks`(25틱)가 모든 러너에 적용되지만, 틱 순서(25 vs 26틱)와 복귀 시 타이머 초기화가 달라 단순 제거는 동작 변경이다(B1 참조).
   - **지름길 두 번째 스윙 상한 없음 (`R/Bots/RaceBot.cs:288-289`, `T/ShortcutBot.cs:72-105`)**: 첫 스윙은 `s < leaveS[i]` 상한이 있으나 두 번째 스윙(`Stage.Straight`)에는 상한이 없다. 단 단순 상한 가드만 넣으면 지연(`delay`) 뒤 정상 진입을 막거나 `Stage.Straight` 에 갇혀 탈출 경로가 없어질 수 있으며, `ShortcutBot` 은 별도 상태 머신을 쓴다. 따라서 Phase B 진단 뒤 복구 경로와 함께 Phase C 로 다룬다.
   - **보류 처분 기록 (이번 단계에서 바꾸지 않음)**:
     - `R/Race/RaceField.cs:171`(상대 입력 바인딩)·`:173`(플레이어 입력 바인딩)의 `RaceBot` 구체 타입 캐스팅 — 구현체가 1종뿐이므로 인터페이스 분리는 추가 옵저버가 생길 때까지 보류한다.
     - 가드 턴아웃 바닥(`R/RunnerMotor.cs:79, 361-366`, `R/Motion/GuardContact.cs:39-43`): `guardTurnRate = 60 °/s` 는 가드에 닿아 속도가 사라졌을 때 탈출을 보장하는 의도된 바닥값이며 `R/Bots/RaceBot.cs:92` 의 `runner.TurnLimit` 과 의도적으로 분리해 유지한다.

4. **미해결 이상치 · 과거 기록과 현행 비교 구분 (`docs/HANDOFF.md:20-23`, `docs/DECISIONS.md:138,147-149,276,289-299,584,1033`)**
   - **과거(드래프트 추월 리뷰 대응 병합 판) 기록 — 원래 리비전·플래그로 재현 확인 (`docs/DECISIONS.md:291,296-297`)**:
     - SUMMIT Normal 시드 4 `90.38 s`(끊김 5, 차순위 시드 대비 **10.52 s** 느림) 및 드래프트 16레이스 끊김 `98`건은 리뷰 대응 후 병합 판 결과다(리뷰 대응 전 1차 판은 `79.58 s`·끊김 `112`). 이후 조향 상한 적용 실행에서 SUMMIT Normal 최악은 `78.86 s` 였다.
   - **현행(`dev` 기준) 진단 대상**:
     - 회전 상한 뒤 스윙 끊김 `86 → 118` (+37%, 견인 적용 직후 `86` 과의 별도 비교) 원인 분리(충전 중 추돌 / 스윙 원 궤도 / 드래프트 무관 접촉).
     - SUMMIT Hard 선두–꼴찌 격차 `233.1 m`(낙하 0), Hard 봇 STADIUM 코너 진입 속도, Normal PALM 감속 규칙 뒤 빨라짐 원인.
     - 부스터 22~24 m/s 구간 64~66 °/s 출처(`SUMMIT s452·s708`, `PALM s1775`) — `hitGuard` 뿐 아니라 이동 전 가드 경로(`R/RunnerMotor.cs:361-366` `TryFindGuardAhead` → `GuardContact.TurnOut`)까지 포함해 턴 전 속도·프로필/속도등급·슬링/드래프트 상태·실제 적용 헤딩 변화를 덤프한다.
     - 부스터 끝 틱 조향 점프(`R/Motion/RunDrive.cs:102-112`, `36.7 → 59.6 °/s`).

---

## 2. 단계별 실행 계획 (시뮬 무동작 → 진단/기준선 → 시뮬/튜닝 분리)

### Phase A. 무동작 정비 · 테스트 공백 메우기 (브랜치 1개, 시뮬·봇 비트 일치 유지)
1. **`Centerline` 투영 통합 (`R/Track/Centerline.cs`)**:
   - `PieceAt` + `TryBranchAt` 1회만 수행하는 두 오버로드를 추가한다:
     - `Locate(Vector3 world, out TrackCoord coord, out TrackFrame frame, out int branch)` — `R/Race/RaceField.cs:262`(`FindDrafts`) 전용.
     - `Locate(Vector3 world, out TrackCoord coord, out int branch)` — `R/Bots/RaceBot.cs:212-213, 225-226`(`PassAhead`) 전용(불필요한 `TrackFrame` 계산 제외, 다른 도로 상대 건너뛰기 유지).
   - 분기에서는 로컬 `S` 합산 뒤 `MapS` → `WrapIfLoop`, 본선에서는 열린 코스 보존·루프 1회 `Wrap` 및 기존 동률 순서를 유지한다. `R/Bots/RaceBot.cs:75-94` 의 all-off 조향 경로는 건드리지 않는다.
   - **비트 동치 검증**: `E/CenterlineTests.cs` 에서 열린 끝단·루프 이음매·분기 합류/동률·실제 트랙에 대해 `Locate` 의 모든 출력 필드를 기존 `Project`/`Frame`/`BranchAt` 와 raw bit(`BitConverter`)로 비교하고, PlayMode 에서 수정 전·후 드래프트 활성 필드 트레이스도 대조한다.
2. **테스트 공백 3건 보강 + `Place` 헬퍼 통합**:
   - `T/RaceBotTests.cs:362` 의 `Place` 를 `internal static` 으로 승격하고 `T/ChainRushContactTests.cs:650-658`, `T/ChainRushDraftTests.cs:272-280` 의 중복을 제거한다.
   - `T/ChainRushRaceFieldTests.cs`: `Catchup.Supports` 를 위반하는 `speedClassScale` 에 대해 `RaceField.Initialize` 가 플레이어·상대 양쪽 모두 `ArgumentException` 을 던지는 PlayMode 테스트 추가.
   - `T/RaceBotTests.cs`: 기존 드래프트 추월 테스트(`:227-309`)에 (a) `passing == true` 일 때 코너 훅 연기, (b) 지름길(`road >= 0`) 위 `Shortcuts[road].HalfWidth` 클램프 단언 추가.

### Phase B. 현행 `dev` 기준선 재측정 + 이상치 진단 (시뮬 변경 없음)
1. `BotLapBenchTests.Solo_FiveTracks(Easy|Normal|Hard)` 및 `Race_FourSeedsTwoTracks(Easy|Normal|Hard)` 를 현행 `dev` 에서 실행해 `docs/BOT_TUNING_LOG.tsv` 에 새 기준선 행(회차 25)을 기록한다(모든 실행 `tools/test-runs.ps1 -Record`).
2. **진단 메서드 추가 (`[Explicit]`, `T/BotLapBenchTests.cs`)**:
   - **과거 vs 현행 대조**: 과거 리뷰 대응 병합 판의 `90.38 s`(SUMMIT Normal 시드 4) 재현 시 **지름길 진입·이탈 여부**와 과거 끊김 `98`건의 **원인별 분류**를 기록하고, 현행 `dev` 의 16레이스 끊김 `118`건도 같은 원인별 집계(충전 중 / 부스트 중 / 스윙 중 / 드래프트 무관)로 분리한다.
   - **지름길 두 번째 스윙 진단**: 지연(`delay`) 뒤 늦은 정상 훅과 분기 이탈(`Stage.Straight` 잔류) 빈도를 로그로 확인한다(`ShortcutBot` 포함).
   - **트랙별 속도·격차 진단**: SUMMIT Hard `233.1 m` 선두–꼴찌 격차는 **4인 레이스 트레이스**로 진단하고, Hard 봇 STADIUM 코너 진입 속도·Normal PALM 감속 뒤 빨라짐은 1인 월드 트레이스(`Trace_Solo` 계열, `T/BotLapBenchTests.cs:315`)로 확인한다.
   - **조향 이상치·부스터 점프 진단**: `SUMMIT s452·s708`, `PALM s1775` 의 64~66 °/s 출처 및 부스터 종료 틱 조향 점프(`36.7 → 59.6 °/s`) 실측을 위해 턴 전 `Velocity`, `Profile`/`SpeedClassScale`, 슬링·드래프트 상태, 이동 전 가드 경로(`TryFindGuardAhead` → `GuardContact.TurnOut`) 및 `hitGuard` 포함 실제 헤딩 변화량을 덤프한다.

### Phase C. 진단 결과 기반 개선 및 플레이 확인 후속 (Phase B 보고 후 별도 합의)
- **봇·난이도·시뮬 개선**: 난이도 폭·트랙별 차이·봇 성향 디벨롭 및 `BotTuning.Normal`/`Hard`·`PassLookAhead`/`PassOffset` 재튜닝, 지름길 두 번째 스윙 상한+`OnLoop` 복구 규칙, B1(`ContactRehookTicks` 25 vs 26틱·복귀 정합화), B2(부스터 끝 틱 조향 보간), 드래프트 수치(12 m·쿨타임 표시·이탈 0), 스윙 쿨타임 전체 시도 확대 재검토 및 사후 리뷰.
- **표시·플레이·시각·음향 확인 후속**: B3(견인 HUD 표시), PALM 틈 점프·SKYWAY 겹침 도로 드래프트 실주행 확인, 밝은 트랙(PALM·SUMMIT) 바람 선 구분·agy 시각 검수, 드래프트 소리 청취, OnGUI 프레임 비용 측정.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: `R/Track/Centerline.cs`, `R/Race/RaceField.cs`, `R/Bots/RaceBot.cs` 수정은 **Tier 1** → 병합 전 `unity-reviewer` 1회 + 독립 검토(`codex`) 필수.
- **결정성 보호**: `T/ChainRushReplayTests.cs:56-76` 의 서킷 지문(`0xEF92FB76BFD1D767`), `T/ChainRushRaceFieldTests.cs:285-286,326-327` 의 필드 해시 일치(드래프트·견인 off), `T/RaceBotTests.cs:64-89` 의 all-off 비트 일치, 수정 전·후 드래프트 활성 필드 트레이스 일치를 모두 확인한다.
- **작업 공간**: 실제 구현은 Unity 에디터 테스트가 필요하므로 메인 작업 트리에서 직렬 진행한다(`docs/RULES/BRANCHING.md` §9-4).

---

## 4. Phase A 합의 요청서 (§3-2)

```text
목표:        봇전·드래프트·견인·조향의 무동작 구조 정비(투영 3→1/2→1, Place 통합)와
             누락된 PlayMode/EditMode 테스트 3건을 추가해 Phase B 기준선 재측정 기반을 만든다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Track/Centerline.cs (Locate 오버로드 2종 추가)
  - Assets/_Project/Scripts/Runtime/ChainRush/Race/RaceField.cs:253-262 (FindDrafts 1회 투영 사용)
  - Assets/_Project/Scripts/Runtime/ChainRush/Bots/RaceBot.cs:212-226 (PassAhead coord+branch 1회 투영 사용)
  - Assets/_Project/Scripts/Tests/EditMode/CenterlineTests.cs (Locate raw bit 동치 테스트)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushRaceFieldTests.cs (Catchup.Supports 거부 PlayMode 테스트)
  - Assets/_Project/Scripts/Tests/PlayMode/RaceBotTests.cs (Place internal static 승격, 추월 훅 연기·지름길 반폭 테스트)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushContactTests.cs:650-658 (Place 중복 제거)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushDraftTests.cs:272-280 (Place 중복 제거)
새로 만들 것: 없음
검증 방법:
  1) EditMode: CenterlineTests, BotTuningTests, CatchupTests, SlipstreamTests, RunDriveTests
  2) PlayMode: ChainRushRaceFieldTests, RaceBotTests, ChainRushContactTests, ChainRushDraftTests,
               ChainRushReplayTests (서킷 지문 0xEF92FB76BFD1D767), ChainRushRollbackTests
     + 수정 전·후 드래프트 활성 필드 트레이스 대조
  3) 모든 실행 tools/test-runs.ps1 -Record 기록 + Tier 1 unity-reviewer 1회 + Codex 설계 리뷰 1회
안 하는 것:  BotTuning.ContactRehookTicks 제거(B1=(b) 유지), 지름길 두 번째 스윙 상한 변경(Phase B/C 이관),
             시뮬 물리 수치/규칙 변경(B2), 견인 HUD 추가(B3), BotTuning 난이도 수치 튜닝,
             씬·프리팹·ProjectSettings 수정
```
