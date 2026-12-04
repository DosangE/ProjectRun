# 화면 미니맵 구현 요청서 (§3-2)

> 2026-12-02 작성 (Claude, 브랜치 `docs/ui-minimap-proposal`, 로컬 `dev` `c350b37` 기준).
> **Codex 반박 검토 반영 (2026-12-02, 1차 `adversarial-review --base dev`, needs-attention P2 6건·P3 2건)**: 5절에 지적과 답을 붙였다. 근거 줄은 Claude 가 모두 다시 읽어 확인했다.
> **이 문서는 구현 승인이 아니다** — 0-1절 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 시작한다.
> **2026-12-04 승인·착수** (사용자 "ㄱㄱ", 브랜치 `feature/ui-minimap`): M1~M3·M5~M9 권고값, M4 는 사용자 변경(아래 표). 착수 때 다시 센 줄 번호(`ui-visual-fixes`·`tutorial-visuals` 병합 뒤 약 +14): 문구 `:432`, `Update` `:238`, `OnGUI` `:358-386`(카운트다운 `:373`), `DrawPlay` `:472-513`, 마름모 `:500`, 부스터 섬광 `:504`, `DrawArrow` `:731`. 위치 값(진행 막대 y=163·속도 높이−302·순위 높이−236)은 그대로. 구현이 계획과 달라진 곳은 6절.
> **착수 시점**: 메인 작업 트리의 `feature/ui-visual-fixes` 가 `dev` 에 병합된 뒤. 그 브랜치가 `R/ChainRushHud.cs` 를 바꾸고 있어(+45/−25, 2026-12-02 확인) 먼저 하면 충돌한다. `Assets/` 작업이라 메인 작업 트리에서 직렬로 한다(`CLAUDE.md` §9-2). 그 병합 뒤 아래 줄 번호를 다시 확인한다.
> 근거 원본: `docs/HANDOFF.md` 2절 8번 "화면 미니맵", 이 요청서를 쓴 대화의 사용자 답(2026-12-02).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_UI_VISUAL_FIXES.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `N/` = `Assets/_Project/Scripts/Runtime/Net/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 사용자가 정한 것 (2026-12-02)

| 항목 | 결정 |
|---|---|
| 자리 | 우측 중앙·좌측 중앙 두 곳, `Tab` 으로 전환, **고른 자리를 기억**한다 |
| 그림 | 트랙 선 + 레이서는 동그라미 + 나는 가운데 고정 이등변삼각형 |
| 범위 | 전체 맵이 아니라 나를 중심으로 일정 반경만 |
| 방향 | **카메라가 보는 방향이 항상 화면 위**(나침반처럼 지도가 돈다). **위치는 즉시, 회전은 카메라를 따라가되 지연을 둔다** |
| 표시 대상 | 봇전 상대·고스트·M7 멀티 상대 모두. **싱글 레이스에도 띄운다**(트랙·나·고스트) |
| 높이차 | 고가·지름길처럼 높이가 다른 길도 미니맵에서는 이어진 길이라 그대로 그린다 |
| 테스트 작업대 | 미니맵 없음. HUD 문구 `SKYLINE TRIAL` → `TEST BENCH` (`R/ChainRushHud.cs:418`, 참조 테스트 0건) |
| 참고 | 사용자가 준 다른 레이싱 게임 화면(대화에만 있음): 우측 중앙, 배경 없는 흰 굵은 트랙 선 + 내 표시. 배치·느낌 참고용이고 그 게임의 그림을 옮기지 않는다 |

## 0-1. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| M1 | 반경·크기 | 반경(m)과 지름(1600×900 기준 px) | **반경 120 m, 지름 260 px, 원형, 가로 여백 64 px**. 세로 중앙 `320~580` 이면 진행 막대(y=163, `R/ChainRushHud.cs:469-470`)·속도(y=높이−302=598, `:472`)·봇전 순위(y=높이−236=664, `:467`)와 겹치지 않는다. 값은 `[SerializeField]` 로 두고 플레이로 맞춘다 |
| M2 | 회전 지연 | **(a)** 카메라 yaw 위에 지연을 하나 더 얹는다(`Mathf.SmoothDampAngle`, 시간 상수 기본 0.25 s) · **(b)** 카메라 yaw 를 그대로 쓴다 | **(a)**. 카메라 yaw 는 이미 러너 헤딩을 초당 최대 180°로 따라가지만(`R/FollowCamera.cs:19,66`) 사용자가 카메라보다 늦은 회전을 원했다. 시간 상수 0 이면 `SmoothDampAngle` 을 부르지 않고 카메라 yaw 를 그대로 쓴다(그 함수는 0 을 양의 최솟값으로 바꾼다). 읽는 때·초기화는 2절 4번 |
| M3 | 대비 | **(a)** 반투명 어두운 원 바탕 + 흰 트랙 선 · **(b)** 바탕 없음(참고 이미지처럼) | **(a)**. PALM 같은 밝은 배경에서 흰 선·작은 표시가 씻긴다(`docs/PROPOSAL_UI_VISUAL_FIXES.md` 1절 2·3). 바탕 알파는 낮게(≈0.35) 두고 플레이로 본다 |
| M4 | 표시 색 | 상대·고스트·멀티 구분 | ~~나: 민트 삼각형(`NightUi` 강조색) · 봇전 상대: 흰 동그라미 · 고스트: 반투명 흰 동그라미 · 멀티: M7 때 정한다~~ → **사용자 2026-12-04 결정: 나 흰 삼각형 · 고스트 회색 · 봇전·멀티 상대는 서로 구별되는 색**. 러너 `lobbyColor` 는 OMEGA 가 거의 검정·THETA 가 회청색이라 쓰지 않고 **자리별 고정 색**(사용자 선택, `MinimapLook` 상수 6색: 코랄·노랑·하늘·보라·초록·청록)으로 한다. 흰 삼각형이 흰 트랙 선과 섞이지 않게 모든 표시에 잉크 테두리 2 px. 범위 밖 상대는 그리지 않는다("주변 유저") |
| M5 | 그리기 방식 | **(a)** IMGUI — 트랙 선 조각마다 `GUI.matrix` 회전 사각형(`DrawArrow` 와 같은 기법, `R/ChainRushHud.cs:701-719`) · **(b)** `OnGUI` Repaint 에서 `GL` 사각형 · **(c)** 별도 카메라 + RenderTexture | **(a) 로 시작하고 3절 합격 기준으로 판정**. 새 셰이더·재질 의존이 없다. (b) 는 재질이 필요하고 플레이어 빌드 포함 여부를 확인 못 했다. (c) 는 미니맵 전용 레이어가 필요해 `ProjectSettings` 변경(§0 금지선)이다. 조각 수는 트랙 모양에 달렸다 — FINGER LANES 는 반경 120 m 안에 헤어핀이 겹쳐 2 m 간격이면 본선만 ~439 조각(Codex 기하 추정, 실측 아님). 그래서 그리기는 `EventType.Repaint` 에서만 하고, 합격 기준을 넘으면 표본 간격(2→4 m)·직선 구간 합치기를 먼저, 그래도 넘으면 (b) 를 별도 합의한다 |
| M6 | 그리는 순서·가로 겹침 | 미니맵·화면 밖 마름모·부스터 섬광 | **미니맵 → 마름모(`DrawPoleCandidate`, `R/ChainRushHud.cs:485`) → 부스터 섬광(`DrawBoostFlash`, `:489`, 정의 `:777-803`)** — `DrawPlay` 안 기존 순서 앞에 미니맵만 끼운다. 마름모는 조작에 바로 필요해 위, 부스터 섬광은 양쪽 112 px 반투명 띠라 위에 와도 지도가 비친다(가로 여백 64 px 이면 띠와 겹친다 — PALM 에서 부스터 중 가독성을 본다) |
| M7 | 튜토리얼 | 띄울지 | **띄우지 않는다**. 판정은 `CircuitRace.IsArena`(`R/Race/CircuitRace.cs:54`) — 튜토리얼이 `UseArena` 로 원형 바닥을 깐다(`R/Flow/RaceAssembler.cs:134-136`) |
| M8 | 점프 갭 | 노면이 없는 갭 구간(PALM 등, `R/Race/CircuitScenery.cs:225-233` 은 그 구간에 도로를 깔지 않는다) | **점선으로 잇는다**. 사용자 결정("이어진 길이라 보여야 한다")을 따르되 노면이 없다는 것은 구분한다. 끊는 쪽이 낫다면 바꾼다 |
| M9 | 보이는 때·`Tab` 받는 때 | **(a)** 카운트다운부터 주행 끝까지 · **(b)** 주행 중(`DrawPlay`)만 | **(a)**. 출발 전에 앞 코스 모양을 본다. 지금 카운트다운은 `DrawCue` 로 가고 `DrawPlay` 에 들어가지 않으므로(`R/ChainRushHud.cs:363,367-369`) 카운트다운 분기에서도 미니맵을 그린다. `Tab` 은 미니맵이 보이는 상태에서만 받는다 — 안 보일 때 자리가 몰래 바뀌지 않는다. 결과·일시정지·준비 화면에서는 그리지도 받지도 않는다 |

---

## 1. 지금 코드 (2026-12-02 조사, Codex 지적 반영)

1. **HUD**: IMGUI `ChainRushHud.OnGUI` 가 1600×900 기준 좌표로 그리고(`R/ChainRushHud.cs:348-355`), Repaint 가드가 없다(`:348-369`). 이미 `viewCamera` 를 가진다(`:22`) → 카메라 yaw 는 `viewCamera.transform` 에서 읽고 `FollowCamera` 는 고치지 않는다. 키 처리는 `Update`(`:233`, `:240-267`). 미니맵 코드 없음. 테스트가 읽는 공개 값의 선례: `DraftWind`(`:229`).
2. **`Tab`**: 어디서도 읽지 않는다(`tabKey`·`<Keyboard>/tab` grep 0건).
3. **트랙 선 — 세 종류를 모두 그린다**:
   - 본선: `CircuitRace.Track`(`R/Race/CircuitRace.cs:55`)의 `Centerline` — `StartS`/`EndS`(`R/Track/Centerline.cs:93-94`), `FrameAt(s)`(`:376`). 갭은 정의의 구간이 `IsGap` 이다(`R/Race/CircuitScenery.cs:225-233`).
   - 지름길: `CircuitRace.Definition`(`R/Race/CircuitRace.cs:52`)의 `TrackDefinition.Shortcuts`(`R/Track/TrackDefinition.cs:331`) + `TrackDefinition.ShortcutLine(main, shortcut)`(`:406`). 장식이 이미 이 API 를 쓴다(`R/Race/CircuitScenery.cs:721-726`). `Centerline` 은 지름길 원본을 보관하지 않고 조각을 복사하므로(`R/Track/Centerline.cs:327-338`) 그쪽에서 꺼내지 않는다 → **`Centerline` 공개 API 추가 없음**.
   - 고가(bay): `TrackDefinition.Bays`(`R/Track/TrackDefinition.cs:332`) + `Bay.DeckLine(main)`(`:227`). SKYWAY 고가는 지름길이 아니라 bay 다(`Assets/_Project/Data/Circuit_Skyway.asset:327-342` 의 `shortcuts` 는 비어 있다). 장식이 같은 선으로 고가를 깐다(`R/Race/CircuitScenery.cs:115-132`).
4. **봇전 상대**: `RaceField.Opponents`(`R/Race/RaceField.cs:61`)의 각 `RaceWorld.Player`. 같은 좌표계로 읽는 근거: 상대 월드도 같은 트랙 정의를 받고(`R/Flow/RaceSetup.cs:59-69`), 모든 서킷이 같은 원점·방향으로 본선을 만들며(`R/Race/CircuitRace.cs:235`, `BuildCenterline(Vector3.zero, 0f)`), 접촉 계산이 상대 위치를 변환 없이 맞댄다(`R/Race/RaceField.cs:299-311`). 지금 로컬 봇전 구성에 기대는 사실이라 M7 멀티에서 다시 확인한다. HUD 는 `assembler.Field` 로 이미 받는다(`R/ChainRushHud.cs:115-120`).
5. **고스트**: `RaceAssembler.Ghost`(`R/Flow/RaceAssembler.cs:76`) → `GhostRunner.Position`·`Visible`(`R/Visuals/GhostRunner.cs:23-24`).
6. **멀티 상대(M7)**: `RemoteGhost.Position`·`HasPosition`·`Visible`(`N/RemoteGhost.cs:19-22`). v1.0 밖이라 이번에는 위치 목록을 받는 자리만 두고 연결은 M7 에서 한다.
7. **자리 저장**: `GameSettings.Player`(`R/Flow/GameSettings.cs:24`, 프로세스 안 싱글턴)가 `PlayerPrefs` 키로 설정을 저장하고, 쓰기마다 `PlayerPrefs.Save()` 를 부르며(`:108-114`), 범위 밖 값은 키·값과 함께 에러를 남기고 기본값으로 시작한다(`:119-126`).
8. **카메라 스냅**: `FollowCamera` 가 `LateUpdate` 에서 복귀 스냅과 최종 회전을 적용하고(`R/FollowCamera.cs:57-77`), 재시작 때도 스냅한다(`R/ChainRushGame.cs:327-334`).
9. **테스트 작업대**: `ChainRushTestBench` 는 `circuit` 이 비어 있어(`IsCircuit` 거짓, `R/ChainRushGame.cs:63`) 직선 코스로 돈다. PlayMode 테스트의 그릇이고 HUD 도 연다(`T/ChainRushTests.cs:72-82`). 기존 HUD 테스트는 속도만 본다(`:668-673`).

---

## 2. 실행 계획

1. **커밋 1 — 문구**: `R/ChainRushHud.cs:418` `"SKYLINE TRIAL"` → `"TEST BENCH"`. 미니맵과 섞지 않는다.
2. **순수 계산 `MinimapLook`** (static class, `FeedbackLook` 과 같은 형태 `R/Visuals/FeedbackLook.cs:7`): 월드 XZ → 미니맵 좌표(나 기준 평행이동 + yaw 회전 + 반경→px 축척), 반경 판정, 좌/우 자리 사각형, 삼각형 꼭짓점, 각도 감쇠(시간 상수 0 이면 그대로). 할당 없음.
3. **트랙 표본 캐시**: 레이스 조립이 끝난 뒤 한 번, 본선·지름길·bay 를 2 m 간격으로 표본화해 배열에 둔다. 각 점에 "갭 구간" 표시를 함께 둔다(M8). 높이는 버리고 XZ 만 쓴다(0절 높이차 결정). `Update`/`OnGUI` 안에서 `new`·LINQ·문자열 결합을 하지 않는다(§0).
4. **방향 읽기·초기화**: `OnGUI` 의 그 프레임 첫 `EventType.Repaint` 에서 한 번 카메라 yaw 를 읽는다 — 모든 `LateUpdate`(카메라 스냅·회전 포함) 뒤다. 미니맵이 처음 보이는 프레임, 재시작(준비 상태를 지나 다시 보일 때), 복귀(기존 `respawn` 엣지 `R/ChainRushHud.cs:67`)에는 지도 각도를 카메라 yaw 로 맞추고 감쇠 속도를 0 으로 되돌린다.
5. **HUD 그리기**: `IsCircuit` 이고 `!IsArena` 이며 M9 의 보이는 때일 때, `EventType.Repaint` 에서만 `DrawMinimap` — 바탕 원 → 반경 안 트랙 조각(갭은 점선) → 상대·고스트 동그라미 → 가운데 삼각형. `DrawPlay` 안에서는 `:485` 앞(M6), 카운트다운 분기에서도 같은 함수를 부른다(M9). 테스트용으로 마지막 그린 상태(`MinimapShown`, 그린 점 수 등)를 `DraftWind` 처럼 읽기 전용으로 연다. 대조용 `[SerializeField] private bool showMinimap = true` 를 둔다(씬 값을 바꾸지 않아도 기본 켜짐, 프레임 비교 때 인스펙터에서 끈다).
6. **`Tab`·저장**: `ChainRushHud.Update` 에서 미니맵이 보이는 상태일 때만 읽는다. 자리는 메모리에서 즉시 바뀌고 `PlayerPrefs.SetInt` 까지만 한다. 디스크 저장(`PlayerPrefs.Save`)은 주행 프레임이 아닌 때 — 레이스가 끝나거나 로비로 나갈 때 — 한 번 한다. 키 이름·기본값(우측)·범위 검사는 `GameSettings` 의 기존 방식(`:40-52,108-126`)을 따르고 `Reset` 에도 넣는다. 입력 장치 경로(`KeyboardMouseInputSource`·`ChainRushGame.Update` 메뉴 키)는 건드리지 않는다.

---

## 3. 위험 및 검증 기준

- **시뮬 무변경**: HUD 가 위치·정의를 읽기만 한다 → 서킷 지문·롤백 테스트 대상 아님. `Track/**`·`Race/**` 를 고치지 않는다(구현 diff 로 확인).
- **프레임 합격 기준**: 같은 조건(같은 트랙·같은 지점·봇전 4명)에서 `showMinimap` 켬/끔을 비교한다. 장소는 **FINGER LANES 헤어핀 밀집 구간**, STADIUM, PALM. 합격: 미니맵으로 늘어난 프레임 시간 p99 ≤ 0.5 ms, 미니맵 때문에 생기는 GC 할당 0 B/프레임. 넘으면 M5 의 다음 단계로 간다. 측정 방식은 `docs/PROPOSAL_PERF_PROFILE.md` 를 따른다.
- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: 구현 뒤 최종 `dev...HEAD` diff 로 다시 정한다. 계획대로면 `Track/**`·`Race/**` 변경이 없어 Tier 1 ③ 에 안 걸리고, `ChainRushHud.cs`·`Visuals/**`·`Flow/**` 합산이 100줄을 넘으면 Tier 2(`unity-reviewer` 1회). 계획과 달리 `Track/**`·`Race/**` 를 고치게 되면 Tier 1 이고 그 전에 멈추고 보고한다(§3-3). 독립 검토는 §7-6(Claude 구현 → Codex).
- **금지선 (§0)**: 씬·프리팹 수정 없음(HUD 가 이미 가진 참조만 쓰고 새 직렬화 필드는 기본값으로 동작). `ProjectSettings`(레이어) 변경 없음(M5 (c) 기각 이유).

---

## 4. 합의 요청서 (§3-2)

```text
목표:        서킷 레이스(싱글·봇전) 화면 좌/우 중앙에 카메라 방향이 위인 회전 미니맵을 띄우고 Tab 으로 자리를 바꿔 기억한다.
             테스트 작업대 HUD 문구를 TEST BENCH 로 바꾼다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:418 (문구), :233-267 (Tab), :348-369 (카운트다운 분기),
    :458-501 (DrawPlay 에 DrawMinimap, :485 앞), 테스트용 읽기 전용 값
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/GameSettings.cs (MinimapSide 키·읽기·쓰기(Save 없이)·저장 시점·Reset)
  - 저장 시점을 부를 곳 1곳(레이스 끝/로비 복귀 — 구현 때 경로:줄로 확정해 보고)
  - Assets/_Project/Scripts/Tests/EditMode/GameSettingsTests.cs
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushTests.cs (작업대 HUD 테스트 추가)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushFlowTests.cs·ChainRushBotRaceTests.cs (미니맵 표시 테스트 추가)
새로 만들 것:
  - 목적: 월드 위치를 회전 미니맵 좌표로 옮기는 계산을 HUD 와 떼어 EditMode 로 시험하기 위해
    경로: Assets/_Project/Scripts/Runtime/ChainRush/Visuals/MinimapLook.cs
    형태: static class
  - 목적: MinimapLook 의 방향·반경·자리·감쇠를 검증하기 위해
    경로: Assets/_Project/Scripts/Tests/EditMode/MinimapLookTests.cs
    형태: 테스트 (EditMode)
검증 방법:
  1) 컴파일 에러 0 (Unity MCP 콘솔 원문)
  2) EditMode 단언:
     - MinimapLookTests: 카메라 앞 점 → 위, 오른쪽 점 → 오른쪽, yaw 359°→1° 래핑에서 가까운 쪽으로 돈다,
       반경 밖 제외, 시간 상수 0 → 카메라 yaw 그대로, 초기화 뒤 첫 값 = 카메라 yaw,
       좌/우 자리가 16:9·4:3·21:9 에서 진행 막대·속도·봇전 순위 사각형과 안 겹침
     - GameSettingsTests: MinimapSide 기본 우측, 쓰기 뒤 새 GameSettings 인스턴스가 같은 값을 읽음, 범위 밖 값 에러+기본값, Reset
  3) PlayMode 단언 (select-tests.ps1:101 의 ChainRushHud 후보 + 아래 추가분, 이름으로 실행):
     - ChainRushTests: 작업대 HUD 문구 = "TEST BENCH", 미니맵 안 그림
     - ChainRushFlowTests: 로비→싱글 레이스 카운트다운·주행 중 미니맵 그림(고스트 있으면 고스트 점 1),
       결과 화면에서 안 그림, 튜토리얼(IsArena)에서 안 그림, Tab → 자리 바뀜(HUD 메서드 직접 호출, Device 아님)
     - ChainRushBotRaceTests: 반경 안 상대 수 = 그린 상대 점 수
     각 실행 tools/test-runs.ps1 -Record + XML 값 보고
  4) 화면 확인: STADIUM 싱글(고스트)·PALM 봇전(부스터 중, 갭 점선)·SKYWAY 고가 위 레이서·FINGER 헤어핀,
     좌/우 자리 스크린샷. 앱을 다시 켜서 자리 유지 확인
  5) 프레임: 3절 합격 기준(showMinimap 켬/끔, FINGER·STADIUM·PALM)
  6) 사용자 플레이 확인: 회전 지연 느낌·반경·크기
안 하는 것:  M7 멀티 상대 연결(자리만), 로비 설정 화면에 미니맵 항목, 튜토리얼 미니맵, 높이 표시, 미니맵 확대/축소,
             FollowCamera·Track/**·Race/** 변경, 입력 장치 경로 변경, 시뮬 변경, 씬·프리팹 수정
```

---

## 5. Codex 반박과 답 (2026-12-02, 1차)

| # | 지적 (Codex) | 답 |
|---|---|---|
| 1 | [P2] 본선·지름길만 표본화하면 SKYWAY 고가(bay)가 빠지고, 본선을 일괄로 이으면 PALM 갭도 실선이 된다 | 수용. 1절 3번·2절 3번에 bay(`Bays`·`DeckLine`) 추가, 갭 표기는 M8(점선 권고)로 사용자 결정 |
| 2 | [P2] IMGUI 비용 추정이 트랙 모양을 반영하지 않음(FINGER ~439 조각), Repaint 가드 없음, 대조 방법·합격 기준 없음 | 수용. M5 를 "합격 기준으로 판정" 으로 고치고 Repaint 한정·`showMinimap` 대조·p99/GC 기준을 3절에 적었다 |
| 3 | [P2] 카메라 스냅 프레임에 지도 방향을 맞출 경로 없음, 0 초를 `SmoothDampAngle` 에 넘기면 보정됨 | 수용. 2절 4번(첫 Repaint 에서 읽기, 처음·재시작·복귀 초기화), M2 의 0 초 처리 |
| 4 | [P2] Tab 마다 `PlayerPrefs.Save()` 가 주행 프레임에 돈다, 카운트다운에서 보이지 않는 자리 전환, 싱글턴이라 저장 입증 안 됨 | 수용. M9(보이는 때만 Tab), 2절 6번(Save 는 레이스 끝/로비), 새 인스턴스 테스트와 앱 재실행 확인 |
| 5 | [P2] `Centerline` 공개 접근자는 불필요(`TrackDefinition.ShortcutLine` 이 이미 공개)하고, 추가하면 Tier 1 | 수용. 접근자 추가를 빼고 기존 API 를 쓴다. Tier 는 구현 diff 로 다시 판정(3절) |
| 6 | [P2] 테스트가 미니맵 연결·작업대 문구를 검증하지 않음 | 수용. 4절 검증 방법에 파일·단언을 적었다(메서드 이름은 구현 때 정해 보고) |
| 7 | [P3] 부스터 인용 오류(`:491-496` 은 피격 섬광, 부스터는 `:777-803` 112 px 띠) | 수용. M6 에 실제 순서(`:485`→`:489`)와 가로 겹침, HANDOFF 인용 수정 |
| 8 | [P3] 상대 월드 좌표계 근거 인용이 부정확(`:260-262` 는 각자 트랙에 투영) | 수용. 1절 4번 근거를 `RaceSetup.cs:59-69`·`CircuitRace.cs:235`·`RaceField.cs:299-311` 로 바꿨다 |

---

## 6. 구현에서 계획과 달라진 곳 (2026-12-04, `feature/ui-minimap`)

| 계획 | 구현 | 이유 |
|---|---|---|
| 트랙을 선 조각(회전 사각형)으로 그린다(M5 (a)) | 2 m 간격 **둥근 점**(7 px, 원 텍스처 한 장)을 겹쳐 굵은 선으로 그린다 | 조각마다 `GUI.matrix` 를 바꾸지 않아도 되고, 지도 회전은 점 좌표 계산(`MinimapLook.ToMap`)만으로 끝난다. 반경 120 m·지름 260 px 에서 점 간격 ≈2.2 px 라 끊기지 않는다. 갭 점선도 점을 빼는 것으로 된다(M8) |
| 미니맵을 마름모(`:485`) 바로 앞에 | `DrawBoost` 뒤, 앵커 꺾쇠(`DrawWorldBracket`) 앞 | M6 의 뜻(월드 표시는 지도 위)을 꺾쇠까지 지키려고 한 칸 앞에 둔다 |
| `MinimapLook` 에 삼각형 꼭짓점 | 삼각형은 `DrawArrow` 처럼 단을 쌓아 HUD 에서 그리고 크기 상수만 `MinimapLook` 에 둔다 | 꼭짓점을 쓰는 곳이 없다 |
| 디스크 저장을 부를 곳 1곳(레이스 끝/로비 복귀, 다른 파일) | `ChainRushHud` 안에서: 미니맵이 내려간 `Update`(일시정지·결과·준비) 와 `OnDestroy`(로비 복귀·종료) 때 바뀐 자리가 있으면 `GameSettings.Save()` | 다른 파일을 건드리지 않고 "주행 프레임이 아닐 때" 를 모두 덮는다 |
| `GameSettings` 의 `Reset` | 실제 이름은 `Clear` — 거기에 넣었다 | — |
| 튜토리얼 미니맵 없음 테스트 위치 | `ChainRushFlowTests` 에서 `TutorialCourse.Setup` 으로 띄운다 | 승인 범위의 파일 안에서 |
| 작업대 문구 단언 | `ChainRushHud.RaceCaption`(읽기 전용) 을 꺼내 단언 | 문구가 `DrawHeader` 안 리터럴이라 테스트가 읽을 곳이 없었다 |
