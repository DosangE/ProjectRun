# 작은 후속 묶음 (`fix/`) 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 비-Unity sparse worktree `feature/harness-cost-breakdown`, `dev` `be56b3b` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 3절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:33-39`, `docs/DECISIONS.md` 2026-11-09·18·20.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| F1 | `TestCallbacks` XML 경로(`Ed/ChainRushSceneBuilder.cs:283`) 변경 방식 | **(a)** 기존 고정 경로(`ChainRush-PlayMode-results.xml`)를 유지하고 `tools/test-runs.ps1 -Record` 사본 보관을 계속 사용 · **(b)** 고정 경로 외에 타임스탬프 사본(`ChainRush-PlayMode-results-<UTC>.xml`)도 함께 저장(기존 도구의 단일 경로 호환 유지) | **(b)** `tools/test-runs.ps1` 및 `HANDOFF.md:77` 의 단일 경로 관례를 깨지 않으면서 연속 실행 덮어쓰기를 방지한다 |
| F2 | 튜토리얼 6번 스테이지(`R/Tutorial/TutorialCourse.cs:177-179`) Release 목표 처리 | **(a)** `R/Tutorial/TutorialDirector.cs` 목표 진행 로직에서 `GoalKind.Release` 진입 시 `!player.IsSwinging` 이면 자동 통과(또는 안내 분기) 처리하고 `T/ChainRushTutorialTests.cs` 에 회귀 테스트 추가 · **(b)** 현행 유지 | **(a)** `Gauge` 달성 시 이미 스윙을 끝낸 초보자가 `Release` 에서 막히는 현상을 제거한다 |
| F3 | `ChainRushAudio` 스윙 원본 `UnloadAudioData` (약 5 MB) 적용 여부 | **(a)** `Awake` 에서 `GetData` 로 PCM 복사 완료 뒤 `recording.UnloadAudioData()` 호출(단, 에디터 재시작/도메인 리로드 영향 확인 테스트 포함) · **(b)** 현행 유지 | **(a)** 사본 클립을 만든 뒤 원본 압축 해제 버퍼를 유지할 이유가 없다(단, PlayMode 테스트에서 재시작·다회 로드 이상 없음 확인 필수) |
| F4 | 튜토리얼 4번 스테이지 줄 5 m 감기(`R/Tutorial/TutorialCourse.cs:161`) 안내·거리 조정 여부 | **(a)** 안내 문구에 "봉에서 조금 떨어져 걸거나 먼저 늘린 뒤 감기" 를 보강(목표 5 m 유지) · **(b)** 목표 거리를 줄임(`4f` 등) · **(c)** 현행 유지 | **(a)** `R/Flow/RaceAssembler.cs:151`(`ReachPolesFrom(TutorialCourse.FloorRadius)`)으로 바닥 어디서나 걸 수 있으나, 봉 가까이(7 m 안)에서 바로 걸면 `minRopeLength = 2f`(`R/RunnerMotor.cs:129`) 때문에 한 번에 5 m 감기가 안 되므로 안내만 명확히 한다 |

---

## 1. 2026-12-01 기준 줄 번호 재대조 및 현황 (근거)

1. **튜토리얼 리뷰 후속 (`docs/HANDOFF.md:35`)**
   - ① **6번 종합 스테이지 Release 막힘** (`R/Tutorial/TutorialCourse.cs:177-180`): 첫 목표(`Reach`) 동안 스윙으로 게이지를 1칸 채우고 놓으면 `Gauge` 가 즉시 통과된 뒤 `Release` 에서 끝낼 스윙이 없어 다시 걸었다 놓아야 한다.
   - ② **줄 5 m 감기 거리 조건** (`R/Tutorial/TutorialCourse.cs:161`): `R/Flow/RaceAssembler.cs:151` 이 `ReachPolesFrom(TutorialCourse.FloorRadius)` 를 적용해 바닥 어디서나 걸 수 있지만, 봉 가까이(7 m 안)에서 바로 걸면 `minRopeLength = 2f`(`R/RunnerMotor.cs:129`) 때문에 늘리지 않고는 5 m 감기가 안 된다(F4).
   - ③ **`TryDress` 실패 시 튜토리얼 링 누수** (`R/Flow/RaceAssembler.cs:143, 152, 166`): `TryDress` 가 `:143` 에서 실패해 `return` 하면 `:152` 의 `tutorial` 이 생성되지 않아 `OnDestroy` (`:166` `if (tutorial != null) Destroy(setup.Track);`)가 런타임 생성된 `setup.Track` 링을 해제하지 않는다. `setup != null && setup.Mode == RaceMode.Tutorial && setup.Track != null` 기준으로 해제해야 한다.
   - ④ **색상 상수 중복**: `R/ChainRushHud.cs:86` (`GoalColor = new Color(1f, 0.78f, 0.22f)`) 와 `R/Tutorial/TutorialDirector.cs:18` (`BeaconColor = new Color(1f, 0.78f, 0.22f)`) 이 동일 값을 중복 정의한다.
   - ⑤ **튜토리얼 EditMode 테스트 이름 2단** (`E/TutorialCourseTests.cs:31-215`): `Stages_EachHaveANameASummaryAndGoalsWithText` 등 다수가 2단(`대상_결과`)이며 §1-3 3단(`대상_조건_결과`)과 다르다(동작 무변경 리네임, `docs/RULES/CONVENTIONS.md` §1-3).
   - ⑥ **확인 못 한 항목**: 2026-11-06 리뷰 목록의 `Part`/`VisualPart` 중복 및 `ChainRushHud.cs:595` 상수 복사는 2026-12-01 현재 `git grep` 에서 확인되지 않았다(이후 리팩터로 정리된 것으로 보이며, 착수 시 `TutorialFigures.cs` 를 함께 대조한다).

2. **녹음 오디오 리뷰 제안 4건 (`docs/HANDOFF.md:36`, `R/Audio/ChainRushAudio.cs`)**
   - `loadType != AudioClipLoadType.DecompressOnLoad` 에러 메시지 중복: `R/Audio/ChainRushAudio.cs:154-155` 와 `:402-403` 이 같은 문구를 중복 작성한다 → 공용 포맷 헬퍼 1곳으로 통합.
   - `Update()` 의 `initialized` 가드 누락: `R/Audio/ChainRushAudio.cs:170` 에 `if (!initialized) return;` 이 없어 `Awake` 실패 후 재활성화 시 `music.volume` 에서 `NullReferenceException` 발생 가능.
   - `UnloadAudioData()`: `R/Audio/ChainRushAudio.cs:409` (`GetData`) 이후 원본 `recording` 의 압축 해제 메모리(스윙 원본 약 5 MB) 해제 검토(F3).
   - WebGL `GetData`: v1.0 은 PC 전용(`docs/DESIGN.md:13`)이므로 보류 표시 유지.

3. **출발 전 화면 옛 직선 코스 안내 (`docs/HANDOFF.md:39`, `R/ChainRushHud.cs:435-456`)**
   - `R/ChainRushHud.cs:439` `"공중의 앵커를 이어 타고 496m 결승선에 도달하세요."` 와 `:455` `"약 50초  ·  체력 3칸"` 에 삭제된 직선/무한 코스 문구가 남아 있다.

4. **SUMMIT 틈 건너편 낙하 복귀 테스트 (`docs/HANDOFF.md:34`, `R/RunnerMotor.cs:547-557`)**
   - `RespawnOnTrack` 의 틈→부스트패드 순서 변경 뒤, SUMMIT 에서 틈 바로 건너편에 착지 후 떨어졌을 때 패드 앞으로 돌아오는 PlayMode 회귀 테스트가 없다.

5. **`TestCallbacks` XML 경로 (`docs/HANDOFF.md:37`, `Ed/ChainRushSceneBuilder.cs:281-286`)**
   - 실행마다 `ChainRush-PlayMode-results.xml` 단일 파일을 덮어쓴다(F1 참조).

---

## 2. 범위 밖 (별도 작업으로 분리)

- FBX 복사→임포트→확인→렌더 도구, `ShortcutSign.fbx` 트랙 배치(`docs/HANDOFF.md:38`) — 아트 파이프라인 작업이라 이 `fix/` 묶음에서 제외한다.
- 튜토리얼 그림 2건(2번 회전 호 시작점, 이동 스테이지 봉 표시, `docs/HANDOFF.md:13`) — 사용자 방향 확인 후 별도 진행.

---

## 3. 합의 요청서 (§3-2)

```text
목표:        HANDOFF 2절 6번의 작은 코드·테스트·문구 결함(튜토리얼 링 누수·Release 막힘, Audio 가드/중복,
             DrawReady 옛 안내, SUMMIT 틈 건너편 복귀 테스트, TestCallbacks XML 사본)을 한 번에 정리한다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/RaceAssembler.cs:166 (TryDress 실패 시 튜토리얼 링 해제)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialCourse.cs:161 (F4 승인 시 줄 감기 안내/거리)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialDirector.cs:18 (GoalColor 공용화, F2=(a) 시 Release 목표 자동 통과 진행 로직)
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:86,435-456 (GoalColor 공용화, DrawReady 옛 문구 정리)
  - Assets/_Project/Scripts/Runtime/ChainRush/Audio/ChainRushAudio.cs:154-155,170,402-409 (중복 문구, initialized 가드, F3 시 UnloadAudioData)
  - Assets/_Project/Scripts/Editor/ChainRush/ChainRushSceneBuilder.cs:281-286 (F1=(b) 시 타임스탬프 사본 병행 저장)
  - Assets/_Project/Scripts/Tests/EditMode/TutorialCourseTests.cs (3단 이름 정리 및 F4 테스트)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushTutorialTests.cs (F2=(a) 시 Release 자동 통과 회귀 테스트)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushCircuitTests.cs (SUMMIT 틈 건너편 낙하 복귀 테스트 추가)
새로 만들 것: 없음
검증 방법:
  1) EditMode: TutorialCourseTests
  2) PlayMode: ChainRushTutorialTests, ChainRushPresentationTests, ChainRushFlowTests, ChainRushCircuitTests
  3) 테스트 중 자동 변경되는 M_PalmTower*.mat 7개는 커밋하지 않는다(HANDOFF.md:34).
  4) Tier 판정 확인 후 unity-reviewer / Codex 리뷰 수행
안 하는 것:  FBX 렌더 도구·ShortcutSign 배치, 튜토리얼 그림 2건 수정, WebGL Audio 대응, 시뮬 물리 변경
```
