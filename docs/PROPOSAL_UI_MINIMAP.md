# 화면 미니맵 구현 요청서 (§3-2)

> 2026-12-02 작성 (Claude, 브랜치 `docs/ui-minimap-proposal`, 로컬 `dev` `c350b37` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 시작한다.
> **착수 시점**: 메인 작업 트리의 `feature/ui-visual-fixes` 가 `dev` 에 병합된 뒤. 그 브랜치가 `R/ChainRushHud.cs` 를 바꾸고 있어(+45/−25, 2026-12-02 확인) 먼저 하면 충돌한다. `Assets/` 작업이라 메인 작업 트리에서 직렬로 한다(`CLAUDE.md` §9-2).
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
| M1 | 반경·크기 | 반경(m)과 지름(1600×900 기준 px) | **반경 120 m, 지름 260 px, 원형**. 세로 중앙 `320~580` 이면 위 헤더(서킷 진행 막대 y=163, `R/ChainRushHud.cs:469-470`)·오른쪽 아래 속도(y=높이−302=598, `:472`)·왼쪽 아래 봇전 순위(y=높이−236=664, `:467`)와 겹치지 않는다. 값은 `[SerializeField]` 로 두고 플레이로 맞춘다 |
| M2 | 회전 지연 | **(a)** 카메라 yaw 에 지연을 하나 더 얹는다(`Mathf.SmoothDampAngle`, 시간 상수 기본 0.25 s) · **(b)** 카메라 yaw 를 그대로 쓴다 | **(a)**. 카메라 yaw 는 이미 러너 헤딩을 초당 최대 180°로 따라가지만(`R/FollowCamera.cs:19,66`) 사용자가 카메라보다 늦은 회전을 원했다. 시간 상수는 `[SerializeField]`, 0 이면 (b) 와 같다. 복귀(`respawn`) 때는 카메라처럼 즉시 맞춘다(`R/FollowCamera.cs:60-63`) |
| M3 | 대비 | **(a)** 반투명 어두운 원 바탕 + 흰 트랙 선 · **(b)** 바탕 없음(참고 이미지처럼) | **(a)**. PALM 같은 밝은 배경에서 흰 선·작은 표시가 씻긴다(`docs/PROPOSAL_UI_VISUAL_FIXES.md` 1절 2·3). 바탕 알파는 낮게(≈0.35) 두고 플레이로 본다 |
| M4 | 표시 색 | 상대·고스트·멀티 구분 | 나: 민트 삼각형(`NightUi` 강조색) · 봇전 상대: 흰 동그라미 · 고스트: 반투명 흰 동그라미 · 멀티: M7 때 정한다. 범위 밖 상대는 그리지 않는다("주변 유저") |
| M5 | 그리기 방식 | **(a)** IMGUI — 트랙 선 조각마다 `GUI.matrix` 회전 사각형(`DrawArrow` 와 같은 기법, `R/ChainRushHud.cs:701-719`) · **(b)** `OnGUI` Repaint 에서 `GL` 사각형 · **(c)** 별도 카메라 + RenderTexture | **(a)**. 새 셰이더·재질 의존이 없다. (b) 는 재질이 필요하고 플레이어 빌드에 포함되는지 확인 못 했다. (c) 는 미니맵 전용 레이어가 필요해 `ProjectSettings` 변경(§0 금지선)이다. 조각 수(반경 120 m, 2 m 간격 → 본선 ~120 + 지름길)로 프레임을 재 보고 비싸면 (b) 를 별도 합의한다 |
| M6 | 화면 밖 봉·목표 마름모와 겹침 | 그리는 순서 | 미니맵을 먼저, 마름모(`DrawPinnedTarget`, `R/ChainRushHud.cs:600-620`)를 나중에 그려 마름모가 위. 조작에 바로 필요한 정보가 위에 온다 |
| M7 | 튜토리얼 | 띄울지 | **띄우지 않는다**. 튜토리얼은 도로 대신 원형 바닥을 깐다(`R/Flow/RaceAssembler.cs:136`, `UseArena`) |

---

## 1. 지금 코드 (2026-12-02 조사)

1. **HUD**: IMGUI `ChainRushHud.OnGUI` 가 1600×900 기준 좌표로 그린다(`R/ChainRushHud.cs:348-355`). 이미 `viewCamera` 를 가진다(`:22`) → 카메라 yaw 는 `viewCamera.transform` 에서 읽고 `FollowCamera` 는 고치지 않는다. 키 처리는 `Update`(`:233`, `:240-267`). 미니맵 코드 없음.
2. **`Tab`**: 어디서도 읽지 않는다(`tabKey`·`<Keyboard>/tab` grep 0건).
3. **트랙 선**: `CircuitRace.Track`(`R/Race/CircuitRace.cs:55`)의 `Centerline` — `StartS`/`EndS`(`R/Track/Centerline.cs:93-94`), `FrameAt(s)`(`:376`) 로 표본을 뽑는다. 지름길은 `AddBranch`(`:327`)로 붙은 별도 `Centerline` 인데 **꺼낼 공개 접근자가 없다**(`BranchCount` `:312` 만 공개) → 읽기 접근자 하나 추가가 필요하다(공개 API 추가, 합의 대상).
4. **봇전 상대**: `RaceField.Opponents`(`R/Race/RaceField.cs:61`)의 각 `RaceWorld.Player`. 상대 월드는 같은 레이스 씬을 물리만 따로 떼어 겹쳐 올린 복사본이고(`R/Flow/RaceAssembler.cs:18-21`), 드래프트 판정이 상대 위치를 **변환 없이 내 트랙에 바로 투영**한다(`R/Race/RaceField.cs:211,262`) → 같은 좌표계로 읽는다. HUD 는 `assembler.Field` 로 이미 받는다(`R/ChainRushHud.cs:115-120`).
5. **고스트**: `RaceAssembler.Ghost`(`R/Flow/RaceAssembler.cs:76`) → `GhostRunner.Position`·`Visible`(`R/Visuals/GhostRunner.cs:23-24`).
6. **멀티 상대(M7)**: `RemoteGhost.Position`·`HasPosition`·`Visible`(`N/RemoteGhost.cs:19-22`). v1.0 밖이라 이번에는 위치 목록을 받는 자리만 두고 연결은 M7 에서 한다.
7. **자리 저장**: `GameSettings.Player`(`R/Flow/GameSettings.cs:24`)가 `PlayerPrefs` 키로 설정을 저장하고, 범위 밖 값은 키·값과 함께 에러를 남기고 기본값으로 시작한다(`:108-125`). 같은 방식으로 `MinimapSide` 를 더한다.
8. **테스트 작업대**: `ChainRushTestBench` 는 `circuit` 이 비어 있어(`IsCircuit` 거짓, `R/ChainRushGame.cs:63`) 직선 코스로 돈다. PlayMode 테스트의 그릇이라 경로는 그대로 두고 미니맵은 `IsCircuit` 일 때만 그린다.

---

## 2. 실행 계획

1. **커밋 1 — 문구**: `R/ChainRushHud.cs:418` `"SKYLINE TRIAL"` → `"TEST BENCH"`. 미니맵과 섞지 않는다.
2. **순수 계산 `MinimapLook`** (static class, `FeedbackLook` 과 같은 형태 `R/Visuals/FeedbackLook.cs:7`): 월드 XZ → 미니맵 좌표(나 기준 평행이동 + 지연 yaw 만큼 회전 + 반경→px 축척), 반경 판정, 좌/우 자리 사각형, 삼각형 꼭짓점. 할당 없음.
3. **트랙 표본 캐시**: 레이스 시작 때 한 번 본선·지름길을 2 m 간격으로 표본화해 배열에 둔다(`Update`/`OnGUI` 안 `new` 금지, §0). 높이는 버리고 XZ 만 쓴다(높이차 무시 = 0절 결정).
4. **HUD 그리기**: `DrawPlay` 안에서 `IsCircuit` 이고 튜토리얼이 아닐 때 `DrawMinimap` — 바탕 원 → 반경 안 트랙 조각 → 상대·고스트 동그라미 → 가운데 삼각형. 마름모보다 먼저(M6).
5. **`Tab`**: `ChainRushHud.Update` 에서 레이스 중(카운트다운 포함, 일시정지·튜토리얼 제외)에만 읽고 `GameSettings.Player.MinimapSide` 를 바꿔 저장한다. 입력 장치 경로(`KeyboardMouseInputSource`·`ChainRushGame.Update` 메뉴 키)는 건드리지 않는다.
6. **`Centerline` 지름길 읽기 접근자** 추가(3번에 필요).

---

## 3. 위험 및 검증 기준

- **시뮬 무변경**: HUD 가 위치를 읽기만 한다 → 서킷 지문·롤백 테스트 대상 아님. `Centerline` 접근자는 읽기 전용이라 시뮬 경로를 바꾸지 않는다(구현 때 diff 로 확인).
- **프레임**: 조각마다 IMGUI 호출이 늘어난다. 봇전 4명 STADIUM·PALM 에서 켜고 끈 프레임을 잰다(`docs/PROPOSAL_PERF_PROFILE.md` 방식).
- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: 최종 `dev...HEAD` diff 로 정한다. `Assets/` 100줄을 넘을 것으로 보여 Tier 2(`unity-reviewer` 1회) 예상 + §7-6 독립 검토(Claude 구현 → Codex).
- **금지선 (§0)**: 씬·프리팹 수정 없음(HUD 가 이미 가진 참조만 쓴다). `ProjectSettings`(레이어) 변경 없음(M5 (c) 기각 이유).

---

## 4. 합의 요청서 (§3-2)

```text
목표:        서킷 레이스(싱글·봇전) 화면 좌/우 중앙에 카메라 방향이 위인 회전 미니맵을 띄우고 Tab 으로 자리를 바꿔 기억한다.
             테스트 작업대 HUD 문구를 TEST BENCH 로 바꾼다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:418 (문구), :233-267 (Tab), :458-501 (DrawPlay 에 DrawMinimap)
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/GameSettings.cs (MinimapSide 키·읽기·쓰기·초기화)
  - Assets/_Project/Scripts/Runtime/ChainRush/Track/Centerline.cs (지름길 Centerline 읽기 접근자 1개)
  - Assets/_Project/Scripts/Tests/EditMode/GameSettingsTests.cs (MinimapSide 기본값·저장·범위 밖)
새로 만들 것:
  - 목적: 월드 위치를 회전 미니맵 좌표로 옮기는 계산을 HUD 와 떼어 EditMode 로 시험하기 위해
    경로: Assets/_Project/Scripts/Runtime/ChainRush/Visuals/MinimapLook.cs
    형태: static class
  - 목적: 방향(카메라 앞=위, 오른쪽=오른쪽)·반경 밖 제외·좌/우 자리가 16:9·4:3·21:9 에서 다른 HUD 와 안 겹침을 검증하기 위해
    경로: Assets/_Project/Scripts/Tests/EditMode/MinimapLookTests.cs
    형태: 테스트 (EditMode)
검증 방법:
  1) 컴파일 에러 0 (Unity MCP 콘솔 원문)
  2) EditMode: MinimapLookTests, GameSettingsTests, CenterlineTests
  3) PlayMode (select-tests.ps1 참고, 이름으로): HUD 연결 테스트(ChainRushPresentationTests·ChainRushBotRaceTests 중 해당),
     ChainRushTestBench 를 여는 테스트 1건(문구 변경 회귀). 각 실행 tools/test-runs.ps1 -Record + XML 값 보고
  4) 화면 확인: STADIUM 싱글(고스트)·PALM 봇전·SKYWAY 고가 겹침에서 좌/우 자리 스크린샷, Tab 전환 뒤 재시작해 자리 유지
  5) 프레임: 봇전 4명 켜고/끄고 비교
  6) 사용자 플레이 확인: 회전 지연 느낌·반경·크기
안 하는 것:  M7 멀티 상대 연결(자리만), 로비 설정 화면에 미니맵 항목, 튜토리얼 미니맵, 높이 표시, 미니맵 확대/축소,
             FollowCamera 변경, 입력 장치 경로 변경, 시뮬 변경
```
