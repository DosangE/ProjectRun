# 3D 봉 준비 링 가림 · 튜토리얼 표시 개선 구현 요청서 (§3-2)

> 2026-12-03 작성 (Claude 서브 세션, 브랜치 `docs/proposal-tutorial-visuals`, `dev` `bd81fbb` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 시작한다.
> **착수 시점**: 메인 작업 트리의 Unity 작업(`feature/stadium-decor`)이 끝난 뒤. `Assets/` 작업이라 메인 작업 트리에서 직렬로 한다(`CLAUDE.md` §9-2). 그 브랜치가 아래 파일을 바꿨는지는 확인 못 했다 — 착수 때 `git diff dev...<그 브랜치> --name-only` 로 보고, 병합 뒤 아래 줄 번호를 다시 확인한다.
> 근거 원본: `docs/HANDOFF.md:51`(3D 봉 준비 링), `docs/HANDOFF.md:52-54`(튜토리얼 표시 개선), `docs/DECISIONS.md:79-97`(2026-12-02 "UI 시각 결함 1단계" 남은 것).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_UI_MINIMAP.md`, `docs/PROPOSAL_STADIUM_DECOR.md` (`CLAUDE.md` §2).
> 코드 근거는 모두 `git show bd81fbb:<경로>` 로 읽은 줄이다(메인 작업 트리 파일은 읽지 않았다).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| T1 | 3D 봉 준비 링이 걸림 띠에 묻히는 문제 | **(a)** 링을 띠보다 크게 — 띠 반지름을 상수 하나로 두고 링의 가장 작은 반지름이 그보다 확실히 크게 · **(b)** 링 대신 띠 자체를 맥동 발광 · **(c)** 링을 지우고 HUD 마름모만 | **(a)**. 2026-10-29 결정 "이펙트는 그 자리(봉·앵커·러너)에서 보인다"(`docs/archive/DECISIONS-2026-10.md:221`)를 지키는 가장 작은 변경이다. (b) 는 `ControlFeedback` 이 후보 봉의 띠 렌더러를 찾아야 해(지금은 봉 위치 `Vector3` 만 받는다, `R/Visuals/ControlFeedback.cs:283`) `Race/CircuitScenery` 와 표현 쪽을 새로 엮고, 띠 재질은 트랙 룩의 공유 `railMaterial` 이다(`R/Race/CircuitRace.cs:106`, `R/Race/CircuitScenery.cs:276`). (c) 는 위 결정을 뒤집는다. 크기 제안: 띠 반지름 1.28 m 에 여유를 두어 **맥동 최소 반지름 ≥ 1.6 m**(맥동 1.6~2.08 m, 진입 2.88 m), 선 굵기 0.075 m → 0.15 m. 값은 상수로 두고 렌더 캡처·플레이로 맞춘다 |
| T2 | 튜토리얼 설명 그림의 러너·앞코·정지 표시 | **(a)** 코드로 그린 "위에서 본 러너" 아이콘(머리·몸·앞코) + 그림마다 진행 방향 앞코 + Drive 정지 표시를 빛기둥·원 모양으로 · **(b)** 로비 초상 아틀라스(`NightUi.Portrait`) 사용 · **(c)** 러너 모양은 두고 앞코 방향·정지 표시만 | **(a)**. 그림은 모두 위에서 본 평면이고(회전 그림 캡션 "위에서 본 회전 경로", `R/Tutorial/TutorialFigures.cs:56`) 초상은 앞모습이라(`R/Visuals/NightUi.cs:195` "five front views") 평면 그림과 맞지 않는다. 또 HUD 는 그 텍스처를 갖고 있지 않다 — 아틀라스는 `LobbyView.RunnerArtwork`(`R/Flow/Lobby/LobbyView.cs:104`)에만 있어 HUD 에 넘기려면 직렬화 참조(씬·프리팹 수정)가 든다. (a) 는 기존 `NightUi.Block`·`DrawArrow` 만으로 그려 새 에셋·참조가 없다 |
| T3 | 봉 표시(마름모) 대 목표 표시(꺾쇠) 구분 | **(a)** 목표 색 변경(월드 빛기둥·패널 띠·그림 포함) · **(b)** 색 유지, 목표 꺾쇠에 `GOAL` 글자 등 구분 요소 · **(c)** 둘 다 | **(c)**: 목표 색을 노랑 계열에서 멀리 옮기고, 꺾쇠 안에 고정 문자열 `GOAL` 을 단다. 지금 두 색은 레몬 노랑 (243,223,83)(`R/Visuals/NightUi.cs:78`)과 금색 (255,199,56)(`R/Tutorial/TutorialDirector.cs:18`)으로 거의 같고, 화면 밖 화살표는 표식 색을 그대로 써서(`R/ChainRushHud.cs:634-635`) 같아 보인다. **봉 쪽(`NightUi.Action`)은 바꾸지 않는다** — 타이틀·로비 버튼도 같은 색을 쓴다(`R/Flow/Lobby/LobbyView.cs:121`, `R/Flow/TitleScreen.cs:186`). 목표 새 색 후보: 보라 계열(민트 `NightUi.Accent` (88,229,238)·코랄 (255,92,77)(`R/ChainRushHud.cs:84`)·레몬 노랑과 모두 떨어진 색). 값은 렌더 캡처로 고른다. 거리 글자는 매 프레임 문자열을 만들어 이번에 넣지 않는다 |
| T4 | 튜토리얼 이동 단계(전진·회전·후진)에서 3D 준비 링 | **(a)** HUD 마름모와 같이 숨긴다 · **(b)** 링은 계속 보인다(지금) | **(a)**. 2026-12-02 U2b 가 HUD 마름모·화살표를 이동 단계에서 숨겼고(`R/ChainRushHud.cs:230-231` `OffersPole`, `docs/DECISIONS.md:83`) 링만 남은 것은 "아래 남은 것"으로 미룬 일이다(같은 줄). T1 (a) 로 링이 보이게 되면 이동 단계에서 처음으로 노란 링이 눈에 띄어 배우지 않은 봉을 가리키게 된다. 판정은 이미 있는 `Stage.UsesThePole`(`R/Tutorial/TutorialCourse.cs:99-100,127`)을 그대로 쓴다 |

---

## 1. 지금 코드 상태 (`bd81fbb`, `git show` 로 확인)

### 1-1. 3D 봉 준비 링

1. **링을 켜는 조건**: `ready = grapple.HasPoleCandidate && !grapple.IsAttached && !player.IsSwinging`(`R/Visuals/ControlFeedback.cs:278`) → `rings[ReadyRing].enabled = ready`(`:280`). 튜토리얼 단계는 보지 않는다. 일시정지·주행 아님이면 모두 숨긴다(`:195-200`).
2. **링 위치·크기**: 걸림 높이 `SwingLook.PoleBite(grapple.PoleCandidate)`(`:283`) = 봉 점 + 18 m(`R/Visuals/SwingLook.cs:29,32`)에 수평 원. 반지름 `(PoleThickness * 0.5 + 0.18) * FeedbackLook.PoleScale(since)`(`R/Visuals/ControlFeedback.cs:286-287`) = (0.8 + 0.18) × 배율. 배율은 맥동 `PolePulseMin 1`~`PolePulseMax 1.3`, 진입 때 `PoleEnterScale 1.8` 에서 0.3 s 동안 맥동으로 내려온다(`R/Visuals/FeedbackLook.cs:10-13,186-190`). → **맥동 0.98~1.27 m, 진입 최대 1.76 m**.
3. **링 그리기**: 단위 원 48점(`R/Visuals/ControlFeedback.cs:15,147-157`), `LineRenderer` `useWorldSpace = false`, `widthMultiplier = 0.075`(`:171,174`), 투명 URP Lit·`_ZWrite 0`(`:128-141`). 색은 `NightUi.Action` 에서 진입 때 흰색으로 섞고 알파 0.8(`:289-291`). 주석이 HUD 마름모와 같은 색임을 밝힌다(`:288`). `transform.localScale` 이 선 굵기에도 곱해지는지는 **확인 못 했다**(엔진 동작) — 렌더 캡처로 본다.
4. **걸림 띠**: `CircuitScenery.PlacePoles` 가 봉마다 기본 원기둥(높이 2 m·지름 1 m)을 `PoleThickness * 1.6 = 2.56`(지름)·`0.25 × 2 = 0.5 m`(높이)로 키워 `BiteHeight 18 m` 에 둔다(`R/Race/CircuitScenery.cs:270,276-277`) → **반지름 1.28 m, 높이 17.75~18.25 m, 불투명 `railMaterial`**. 같은 반지름 계산이 스윙 불꽃에도 따로 적혀 있다(`R/Visuals/SwingEffects.cs:41-42`, `PoleThickness * 0.8f`). 기둥은 반지름 0.8 m, 캡은 구 지름 3.2 m 로 20 m 에 있다(`R/Race/CircuitScenery.cs:271-275`) — 캡 아래 끝 18.4 m 는 링 높이(18 m)에 닿지 않는다.
5. **결론**: 링 반지름(맥동 최대 1.274 m)이 띠 반지름(1.28 m)보다 작아 같은 높이의 불투명 띠 속에 들어간다. 진입 번쩍(1.76 m) 0.3 s 동안만 밖으로 나온다. 튜토리얼도 같은 `PlacePoles` 로 봉을 세운다(`R/Race/CircuitRace.cs:241-253`, 아레나여도 `PlacePoles` 를 부른다). 2026-12-02 튜토리얼 캡처에서 링 상태 True 인데 노란색이 안 보였다(`docs/HANDOFF.md:51`). 가림 자체를 렌더로 증명하지는 않았다(같은 줄).
6. **다른 링도 띠 안에서 시작한다**: 스윙 링은 반지름 `PoleThickness * 0.5 = 0.8 m` 에서 2.6 m 로 퍼진다(`R/Visuals/ControlFeedback.cs:295`) — 처음 일부는 띠 안이다. 이번 범위 밖이고(4절 "안 하는 것") 캡처 때 같이 본다.
7. **테스트**: `ControlFeedback_PoleWithinReach_ShowsReadyRingAndHidesWhenPaused`(`T/ChainRushTests.cs:276-308`)는 `feedback.PoleReadyShown`(= 링 `enabled`, `R/Visuals/ControlFeedback.cs:71`)이 켜지고 일시정지에 꺼지는지만 본다. 크기·띠와의 관계를 보는 테스트는 없다. 띠 위치는 `T/ChainRushCircuitTests.cs:368` 이 `PoleBite` 와 1 mm 안인지 본다(크기는 안 본다).

### 1-2. 튜토리얼 이동 단계의 봉 표시

1. HUD 마름모: `OffersPole => grapple.HasPoleCandidate && (Tutorial == null || Tutorial.CurrentStage.UsesThePole)`(`R/ChainRushHud.cs:230-231`), 그리기 조건 `player.IsSwinging || OffersPole`(`:492`).
2. `UsesThePole` 은 목표 종류로 정한다 — Reach·Stop·Reverse 만이면 거짓(`R/Tutorial/TutorialCourse.cs:99-119`). 스테이지 0~2(전진·정지, 회전, 후진)가 거짓, 3~(봉 스윙·부스터·종합)이 참.
3. 테스트 `Hud_PoleMark_ShowsFromTheSwingStageOn`(`T/ChainRushTutorialTests.cs:359-372`)가 스테이지 0~5 에서 `OffersPole == (stage >= 3)` 을 본다. 3D 링은 이 판정을 읽지 않는다(1-1의 1).
4. 순서: HUD 는 `Update`(`R/ChainRushHud.cs:235`)·`LateUpdate`(`:112`)를 갖고 `ControlFeedback` 을 같은 오브젝트에 붙여 초기화한다(`:211-212`). `ControlFeedback` 은 `[DefaultExecutionOrder(200)]`·`LateUpdate`(`R/Visuals/ControlFeedback.cs:11,186`).

### 1-3. 튜토리얼 설명 그림 (`R/Tutorial/TutorialFigures.cs`)

1. **러너**: `Runner(at, heading)` 는 20×30 민트 사각형 + 화살표 하나다(`:141-145`). 화살표 자리는 heading 과 무관하게 **늘 몸 위쪽 `(at.x, at.y - 25)`** 이고 방향만 heading 을 따른다(`:144`). `Runner(at)` 의 기본 heading 은 `Vector2.up` = (0, 1), HUD 좌표(y 아래)에서 **아래쪽**이라 몸 위에 붙은 화살표가 몸을 가리킨다(`:136-138`).
2. **그림별 러너와 진행 방향** (좌표로 읽은 것 — 의도는 화면 캡처로 확인한다):
   - Drive(`:34-43`): 러너 (450,136), 앞 화살표가 오른쪽(`:36`) → 진행은 **오른쪽**인데 앞코는 기본값.
   - Turn(`:44-57`): 앞코 `(0,-1)` 위, 몸 위쪽 화살표 자리와 맞는다 — 2026-12-02 에 고친 유일한 그림(`docs/DECISIONS.md:84`).
   - Reverse(`:58-67`): 러너 (470,70), 경로가 몸 아래로 내려간다(`:61-62`) → **뒤로 감**. 앞코는 기본값(아래).
   - Boost(`:92-102`): 러너 (630,100), 속도 선이 왼쪽 x 540~605(`:98-99`) → 진행 **오른쪽**. 앞코는 기본값.
   - Rope·Gauge 의 `Swing`(`:147-156`): 원 위쪽 화살표가 오른쪽(`:155`) → 화면에서 시계 방향. 러너는 원 오른쪽 끝(`:153`)이라 그 자리 진행은 **아래**. 앞코 방향은 맞지만 화살표가 몸 위에 붙는다.
3. **Drive 의 정지 표시**: 금색 8×64 막대 둘(`:39-40`). Goal 그림은 빛기둥(세로 막대 + 타원, `:26-27`)으로 그리는데 Drive 만 다르다.
4. 그림은 `ChainRushHud.DrawBriefing` 이 `TutorialFigures.Draw(page.Figure, ..., GoalColor)` 로 부른다(`R/ChainRushHud.cs:551`). 그림 테스트는 Kind 가 정의돼 있는지만 본다(`E/TutorialCourseTests.cs:63-72`).

### 1-4. 봉 표시 대 목표 표시

| | 봉 (후보) | 튜토리얼 목표 |
|---|---|---|
| HUD 모양 | 채운 마름모 + `SHIFT`(`R/ChainRushHud.cs:653-672`) | 네 귀 꺾쇠(`DrawTarget`, `:687-710`), 채움 0(`:643`) |
| 색 | `NightUi.Action` (243,223,83)(`R/Visuals/NightUi.cs:78`), 진입 때 흰색 섞음(`R/ChainRushHud.cs:516-517`) | `TutorialDirector.GoalColor` (255,199,56)(`R/Tutorial/TutorialDirector.cs:18` → `R/ChainRushHud.cs:86`) |
| 화면 밖 | 같은 `DrawArrow`, 표식 색(`R/ChainRushHud.cs:634-635`) | 같음 |
| 월드 짝 | 3D 준비 링, 같은 `NightUi.Action`(`R/Visuals/ControlFeedback.cs:288-289`) | 빛기둥(높이 30 m·굵기 0.7 m)·원판 재질 색·발광이 `GoalColor`(`R/Tutorial/TutorialDirector.cs:15-16,186-187`) |
| 그 밖에 쓰는 곳 | 타이틀·로비 버튼(`R/Flow/Lobby/LobbyView.cs:121`, `R/Flow/TitleScreen.cs:186`), 그림 `Pole`·`Swing`(`R/Tutorial/TutorialFigures.cs:71,154`) | 튜토리얼 패널 위 띠(`R/ChainRushHud.cs:578`), 그림(`:551` 인자) |
| 안내 문구 | "노란 마름모 표시"(`R/Tutorial/TutorialCourse.cs:180`) | "금색 빛기둥과 사각형 표시"(`:155`) |

---

## 2. 단계별 구현 계획

1. **커밋 1 — 띠 반지름 한 곳으로 (T1 준비)**: `SwingLook` 에 띠 반지름 상수(예 `BiteBandRadius = PoleThickness * 0.8f`)를 두고 `CircuitScenery.cs:277` 의 `PoleThickness * 1.6f`(지름)와 `SwingEffects.cs:41-42` 의 `PoleThickness * 0.8f` 를 그 상수로 바꾼다. 값은 같아 렌더·시뮬 무변경. `Track/**` 는 `SwingLook` 을 주석에서만 언급한다(`R/Track/Centerline.cs:20`).
2. **커밋 2 — 링 크기 (T1 (a))**: 링 반지름 계산을 `FeedbackLook` 의 순수 함수(예 `PoleReadyRadius(since)`)로 옮기고, 가장 작은 반지름이 `BiteBandRadius` + 여유(제안 0.32 m → 1.6 m)가 되게 바꾼다. `ControlFeedback.cs:286-287` 은 그 함수를 부른다. 링 선 굵기는 `MakeLine` 공용값(`:174`)이라 링 하나만 바꾸려면 준비 링 생성 뒤 따로 준다(다른 링 3개는 그대로). `FeedbackLook.PoleScale` 은 HUD 마름모도 쓰므로(`R/ChainRushHud.cs:515`) 바꾸지 않는다.
3. **커밋 3 — 이동 단계 링 숨김 (T4 (a))**: `ControlFeedback` 에 "봉 표시 허용" 값(공개 속성, 기본 참)을 두고 HUD 가 매 프레임 `Tutorial == null || Tutorial.CurrentStage.UsesThePole` 을 넣는다(`OffersPole` 의 뒤쪽 조건을 private 속성으로 떼어 함께 쓴다). `ready` 에 그 값을 곱해(`:278`) 링과 `poleReady` 엣지가 같이 따른다 — 스테이지 3 에 들어설 때 진입 번쩍이 난다. `Initialize` 시그니처는 바꾸지 않는다. HUD `Update`(순서 0)가 `ControlFeedback.LateUpdate`(순서 200) 앞이라 같은 프레임에 반영된다(1-2의 4).
4. **커밋 4 — 목표 색·`GOAL` (T3 (c))**: `TutorialDirector.GoalColor` 값을 바꾼다 — 빛기둥·원판·HUD 꺾쇠·패널 띠·그림이 모두 이 값을 읽어 한 줄로 따라온다(1-4 표). 안내 문구 "금색 빛기둥과 사각형 표시"(`R/Tutorial/TutorialCourse.cs:155`)를 새 색 이름·"꺾쇠"로 고친다(문구를 단언하는 테스트 없음 — `금색` grep 은 이 한 줄뿐). HUD `DrawMark` 의 `Mark.Goal` 분기(`R/ChainRushHud.cs:643`)에서 꺾쇠 안에 상수 문자열 `GOAL` 을 캐시한 스타일로 그린다(화면 밖 축소 크기에서도 읽히는지 캡처로 본다). 봉 색 `NightUi.Action` 은 그대로.
5. **커밋 5 — 설명 그림 (T2 (a))**: `TutorialFigures.Runner` 를 "위에서 본 러너" 로 — 몸(둥근 사각 근사)·머리 점·앞코 화살표를 heading 쪽 `at + heading × 25` 에 둔다(지금 고정 `at.y - 25`, `:144`). heading 이 가로면 몸도 가로로 눕힌다. 기본값 오버로드 `Runner(at)`(`:138`)를 없애고 그림마다 heading 을 적는다: Drive·Boost (1,0), Reverse (0,-1)(앞을 보고 뒤로 감), Turn (0,-1), Swing (0,1). Drive 정지 막대 둘(`:39-40`)을 Goal 그림과 같은 빛기둥(막대 + 타원) 축소판으로 바꾼다. 그림 8종 전후 캡처를 남긴다.

---

## 3. 위험 및 검증 기준

- **시뮬 무변경**: 바뀌는 것은 표현(`Visuals/**`, `Tutorial/TutorialFigures.cs`, HUD)과 `CircuitScenery` 의 시각 부품 크기 상수 참조뿐이다. `Motion/**`·`Track/**`·`Bots/**`·`Control/**` 는 고치지 않는다(구현 diff 로 확인). 서킷 지문은 필요 없지만 `tools/select-tests.ps1` 이 `Visuals/` 규칙(`tools/select-tests.ps1:100`, `Fingerprint = $false` 없음)으로 지문을 넣으면 그 목록은 참고로만 적는다(`CLAUDE.md` §9-2).
- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5, :109-111)**: 구현 뒤 최종 `dev...HEAD` diff 로 다시 정한다. 계획대로면 Tier 1 경로에 안 닿는다 — `Race/CircuitScenery.cs` 는 ③ 에서 제외되고 Tier 2 경로다. 기존 테스트의 단언은 고치지 않고 새 메서드만 더하므로 ⑤ 아님. `Visuals/**`·`Tutorial/**`·`ChainRushHud.cs`·`CircuitScenery.cs` 합산이 100줄을 넘으면 **Tier 2**(`unity-reviewer` 1회, 지시 없이). 계획과 달리 `Race/**`(CircuitScenery 제외)나 기존 단언을 고치게 되면 Tier 1 이고, 그 전에 멈추고 보고한다(`CLAUDE.md` §3-3). 독립 검토는 §7-6(Claude 구현 → Codex).
- **공개 API**: `SwingLook`·`FeedbackLook` 에 상수·함수 추가, `ControlFeedback` 에 속성 추가 — 기존 시그니처 변경 없음. 추가도 "공개 시그니처 변경"으로 볼지는 리뷰 때 §7-0 High 올림 기준으로 판정한다.
- **위험**:
  - 링을 키우면 다른 표현과 겹칠 수 있다 — 스윙 불꽃(띠 반지름에서 나옴, `R/Visuals/SwingEffects.cs:41-42`), 캡(18.4 m 부터). 캡처로 본다.
  - 선 굵기가 `localScale` 에 곱해지는지 확인 못 했다(1-1의 3) — 곱해지면 0.15 m 가 맥동·진입에서 더 굵어진다. 캡처로 판정하고 필요하면 굵기를 배율로 나눈다.
  - 목표 색이 바뀌면 PALM 같은 밝은 배경·STADIUM 조명에서 대비가 달라진다(튜토리얼은 아레나라 트랙 룩 영향은 확인 못 했다).
- **영향 기반 테스트 후보** (이름으로 실행, `docs/RULES/VERIFICATION.md` §4-4):
  - EditMode 새 단언: `E/FeedbackLookTests.cs` — 모든 `since`(0~2 s, 진입·맥동 포함)에서 `PoleReadyRadius(since) - 선 굵기/2 > SwingLook.BiteBandRadius`, 함수가 유한 입력만 받는다. `E/TutorialCourseTests.cs` — `GoalColor` 와 `NightUi.Action`·`NightUi.Accent` 의 색상(hue) 거리가 정한 값 이상(값은 T3 답 뒤 정한다).
  - PlayMode 새 단언: `T/ChainRushCircuitTests.cs` — 봉의 `Bite band` 실제 반지름(`lossyScale.x / 2`)이 `SwingLook.BiteBandRadius` 와 같다(:368 옆에 새 메서드). `T/ChainRushTutorialTests.cs` — `Hud_PoleMark_ShowsFromTheSwingStageOn` 과 같은 스테이지 0~5 에서 `race.Hud.GetComponent<ControlFeedback>().PoleReadyShown == (stage >= 3)`(선례 `T/ChainRushTests.cs:89`).
  - 다시 돌릴 기존 테스트: `ChainRushTests.ControlFeedback_PoleWithinReach_ShowsReadyRingAndHidesWhenPaused`(`select-tests.ps1` 의 `Visuals/` 규칙은 이 클래스를 고르지 않으니 이름으로 더한다), `ChainRushPresentationTests`·`ChainRushInputSourceTests`(`Visuals/`, `:100`), `ChainRushCircuitTests`·`ChainRushRoadTests`(`CircuitScenery`, `:66`), `ChainRushTutorialTests`(`Tutorial/`, `:91`), `ChainRushBotRaceTests` + Flow HUD 6종(`ChainRushHud`, `:101`), `ChainRushCornerSwingTests` 의 `ControlFeedback` 사용 메서드(`T/ChainRushCornerSwingTests.cs:551-662`).
- **시각·렌더 확인** (Unity MCP 캡처, 전후 비교):
  1. 튜토리얼 봉 스테이지(3번): 봉에서 10·40·100 m 떨어진 곳에서 준비 링이 맥동 중에도 보이는가. 진입 번쩍·스윙 링·불꽃과 겹침.
  2. 튜토리얼 이동 단계(0~2번): 링·마름모 모두 없음. 3번 시작 때 링 진입 번쩍.
  3. 서킷 STADIUM·PALM 코너 봉: 링이 띠 밖에 보이는가, 밝은 배경 대비.
  4. 목표 표시: 화면 안·화면 밖(오른쪽·뒤) 꺾쇠+`GOAL`+화살표 대 봉 마름모+화살표가 한눈에 구분되는가(봉 스테이지에서 둘이 같은 가장자리에 붙는 자리). 월드 빛기둥 색.
  5. 설명 그림 8종 전후 — 앞코가 진행 방향, 러너로 읽힘, Drive 정지 표시가 빛기둥으로 읽힘.
  6. 사용자 플레이 확인: 링 크기·굵기, 목표 색.

---

## 4. 합의 요청서 (§3-2)

```text
목표:        3D 봉 준비 링이 걸림 띠 밖으로 보이게 하고, 튜토리얼 이동 단계에서는 링도 숨긴다.
             튜토리얼 목표 표시를 봉 표시와 색·글자로 구분하고, 설명 그림의 러너·앞코·정지 표시를 고친다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/SwingLook.cs:26-29 (띠 반지름 상수 추가)
  - Assets/_Project/Scripts/Runtime/ChainRush/Race/CircuitScenery.cs:276-277 (띠 크기를 상수로)
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/SwingEffects.cs:41-42 (같은 상수로)
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/FeedbackLook.cs (준비 링 반지름 함수·상수)
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/ControlFeedback.cs:153-157, 278-291 (링 굵기·반지름·봉 표시 허용 값)
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:230-231 (판정 분리·링에 전달), :235 Update, :641-645 (GOAL 글자)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialDirector.cs:18 (GoalColor 값)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialCourse.cs:155 (안내 문구)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialFigures.cs:34-43, 58-67, 92-102, 136-156 (러너·앞코·정지 표시)
  - 테스트 새 메서드: E/FeedbackLookTests.cs, E/TutorialCourseTests.cs, T/ChainRushCircuitTests.cs, T/ChainRushTutorialTests.cs
새로 만들 것: 없음 (기존 파일에 상수·함수·테스트 메서드만 더한다)
검증 방법:
  1) 컴파일 에러 0 (Unity MCP 콘솔 원문)
  2) EditMode: FeedbackLookTests(링 > 띠, 모든 since), TutorialCourseTests(목표 색 대 봉·민트 색 거리)
  3) PlayMode (이름으로): 3절 "다시 돌릴 기존 테스트" + 새 메서드(띠 반지름, 튜토리얼 0~5 링 표시 = stage >= 3)
     각 실행 tools/test-runs.ps1 -Record + 결과 XML 값 보고
  4) 화면 확인: 3절 시각·렌더 1~5 캡처 전후
  5) 사용자 플레이 확인: 링 크기·굵기, 목표 색
안 하는 것:  봉 표시 색(NightUi.Action) 변경, 스윙·앵커·부스터 링 크기, 목표 거리 글자, 초상 아틀라스 사용,
             튜토리얼 코스·목표 위치·판정 변경, 시뮬·Track/**·Motion/** 변경, 기존 테스트 단언 수정, 씬·프리팹 수정
배정:        (착수 때 docs/RULES/SUBAGENTS.md §7-0 으로 정한다 — 계획대로면 Tier 2 표현 작업, unity-implementer medium 또는 메인 직접)
```
