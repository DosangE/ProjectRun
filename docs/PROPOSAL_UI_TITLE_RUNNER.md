# 타이틀 오른쪽 러너 그림 · 색 전환 구현 요청서 (§3-2)

> 2026-12-08 작성 (Antigravity, 브랜치 `docs/proposal-title-runner`, `dev` `f4c466d` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(T1~T3)에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 분리 출처: `docs/PROPOSAL_UI_VISUAL_FIXES.md` Phase B (U4 — 타이틀 오른쪽 러너 그림·색 전환).
> 근거 원본: `docs/HANDOFF.md:58-59`, `docs/PROPOSAL_UI_VISUAL_FIXES.md:20,62-63`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_UI_VISUAL_FIXES.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| **T1** | 오른쪽 러너 그림 소스 (`R/Flow/TitleScreen.cs:21`, `R/Flow/RunnerPreview.cs:12,36`, `R/Visuals/NightUi.cs:196-200`, `Ed/RunnerVisualBuilder.cs:150-152`, `Assets/_Project/Scenes/ChainRushTitle.unity:151-156`) | **(a)** 3D 실시간 `RunnerPreview` (`RenderTexture`, 2배 해상도 + 투명 배경, `RunnerProfile.Look` 사용) · **(b)** 2D `T_RunnerNightAtlas` (`NightUi.Portrait`, 셀 `320×400` 투명 PNG) · **(c)** 별도 타이틀 전용 2D 일러스트/고해상도 렌더 에셋 제작 | **(a)** `ChainRushTitle.unity:151-156` 에 5인 `runners` 가 이미 배선돼 있고 5개 `RunnerProfile_*.asset:20` 모두 `look` 프리팹을 가져 **`ChainRushTitle.unity` 씬 수정이 0건**이다(§0·§3-1, `tools/select-tests.ps1:68` 회피). 2배 `RenderTexture`(`antiAliasing = 4`) + 투명 배경(`Color(0,0,0,0)`)으로 대각선 띠 위에 선명하게 합성되며, `RunnerPreview.Release()`(`:154-160`)가 `OnDestroy` 해제를 이미 제공한다. (b)는 `320×400` 셀을 500 px 이상으로 확대해야 해 화질이 떨어지고 `TitleScreen` 에 `Texture2D` 직렬화 필드 추가 + 씬 수정이 필요하다. (c)는 새 에셋 관리·씬 수정 비용이 크다 |
| **T2** | 러너 · 색 전환 규칙 (`R/Flow/TitleScreen.cs:50-56,84-91`, `R/Flow/Lobby/LobbyView.cs:20,131-177`, `T/ChainRushFlowTests.cs:133-170`) | **(a)** 진입 시 마지막 러너 고정(전환 없음) · **(b)** 진입 시 마지막 러너로 시작 → 일정 간격(예: 5초) 자동 순환 + `←`/`→` 키·좌우 버튼 수동 전환(전환 시 `0.35 s` 3색 보간 + 대각선 띠 바운스) · **(c)** 사용자 조작(`←`/`→` 키·좌우 버튼)으로만 전환(자동 순환 없음) | **(b)** 진입 직후에는 `LastRunnerIndex` 러너와 그 3색(`BackdropStripe`, `BackdropInnerStripe`, `Accent`)을 그대로 유지해 기존 `ChainRushFlowTests.Title_*` 2건(`:133,152`) 계약을 깨지 않으면서, 대기 화면에서 5인의 색·모습 전환을 자연스럽게 보여준다. 수동 조작 시 자동 타이머를 리셋하고 `UiSound.Cue.Move` 를 재생하며, 타이틀 전환은 `GameSettings.SetLastRunner` 를 덮어쓰지 않는다(로비 진입 시 마지막 실행 러너 계약 유지). 자동 움직임이 산만하면 (c) |
| **T3** | 오른쪽 영역 레이아웃 · 표현 범위 (`R/Flow/TitleScreen.cs:155-189`, `R/Flow/Lobby/LobbyView.cs:185-190`) | **(a)** 우측 대각선 띠 중심(`x = width - 610`, `520×520`, 세로 중앙 클램프 `y >= 120`)에 러너 그림 + 하단 이름 배지·좌우 전환 버튼(`◀  ALPHA  ▶` + 악센트 띠) · **(b)** 같은 좌표에 러너 그림만 단독 배치(이름표·버튼 없음, 전환은 키보드/자동만) | **(a)** `1600×900` 기준 `x = 990..1510` 에 두어 왼쪽 `"RUSH"` 박스(`x = 167..947`)와 43 px 이상, 우상단 버전 카드(`y = 40..84`)와 36 px 이상, 하단 힌트(`y = height - 60`)와 겹치지 않으며, 21:9(`width > 1600`)·4:3(`height > 900`)에서도 우측 기준 정렬 + 세로 중앙으로 유지된다. 이름 배지와 좌우 버튼이 있으면 마우스만으로도 전환을 발견할 수 있다 |

### T1 그림 소스 상세 비교 (코드 근거)

| 항목 | (a) 3D `RunnerPreview` | (b) 2D `T_RunnerNightAtlas` | (c) 타이틀 전용 2D 렌더/일러스트 |
|---|---|---|---|
| **화질** | 표시 크기 2배 `RenderTexture`(`antiAliasing = 4`, `RunnerPreview.cs:91`, `RunnerPage.cs:14-15,52-53`). 예: `520×520` 표시 → `1040×1040` RT | 셀 `320×400`(`RunnerVisualBuilder.cs:152`). `84×105` 타일용(`RunnerPage.cs:96`)이라 500 px+ 확대 시 업스케일 열화 | 제작 해상도에 따름(별도 관리 필요) |
| **배경 합성** | `backgroundColor = new Color(0,0,0,0)` + `GUI.DrawTexture(..., ScaleMode.StretchToFill, true)` (`RunnerPage.cs:17,125`) — 대각선 띠 위 투명 합성 | 투명 배경 PNG(`RunnerVisualBuilder.cs:164`) + `NightUi.Portrait` (`NightUi.cs:199`) | 투명 PNG 제작 시 가능 |
| **씬 수정 여부 (§0)** | **없음** — `ChainRushTitle.unity:151-156` 에 5인 `runners` 이미 배선, 각 `RunnerProfile_*.asset:20` 에 `look` 연결, `ChainRushTitle.unity` 에 `Light` 없음(`RunnerPreview` 가 자체 스테이지·조명 생성, `RunnerPreview.cs:9,112-116`) | **필요** — `TitleScreen` 에 `[SerializeField] private Texture2D runnerArtwork` 추가 후 에디터에서 `ChainRushTitle.unity` 배선·저장 | **필요** — 새 에셋 + 직렬화 필드 추가 후 에디터에서 `ChainRushTitle.unity` 배선·저장 |
| **`OnDestroy` 해제** | `preview?.Release()` 호출 필수(`RunnerPreview.cs:154-160`: `targetTexture = null`, `texture.Release()`, `DestroyNow(texture)`, `DestroyNow(stage)`) — `LobbyMenu.cs:359-363` 와 동일 패턴 | 별도 해제 없음(에셋 참조) | 별도 해제 없음(에셋 참조) |
| **부가 장점/제약** | 5인 모델 변경 시 자동 반영, 원하면 드래그/느린 회전 확장 가능. `Awake` 에서 5인 인스턴스화·`Idle` 0초 샘플(`RunnerPreview.cs:53-58,172-187`) 비용 1회 | 런타임 인스턴스화 없음. `NightUi.Portrait` 가 `runner / 5f` 고정 UV(`NightUi.cs:199`)라 5인 순서 고정 | 모델 변경마다 수동 재제작 필요 |

---

## 1. 현재 코드 근거 (`dev` `f4c466da4fa4828bf99efcb57d2ccec7bd9a4f0c`)

1. **타이틀 화면 (`R/Flow/TitleScreen.cs`)**
   - 주석(`:12-14`): 오른쪽 가운데는 러너 아트가 정해질 때까지 비워 두고, 우상단에 버전·빌드, 색은 마지막 실행 러너(없으면 첫 러너)의 로비 3색을 쓴다.
   - 직렬화 필드(`:21`): `[SerializeField] private RunnerProfile[] runners;` 1개뿐(`Texture2D` 참조 없음).
   - 공개 프로퍼티(`:51,54-56`): `Runner`, `BackdropStripe`, `BackdropInnerStripe`, `Accent` — `Awake()`(`:84-91`)에서 `LobbyMenu.LastRunnerIndex(runners, LobbyMenu.DefaultSettings ?? GameSettings.Player, this)` 로 1회 설정되고 이후 바뀌지 않는다.
   - 입력(`:91-95`): `Update()` 에서 `enterKey`·`spaceKey` 만 처리(`←`/`→` 없음).
   - 캔버스·레이아웃(`:155-189`):
     - `scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f)`, `width = Screen.width / scale` (`>= 1600`), `height = Screen.height / scale` (`>= 900`).
     - 배경(`:160-161`): `Repaint` 에서 `LobbyView.DrawBackdrop(width, height, stripe, innerStripe)` 호출(`stripeScale` 기본값 `1f`).
     - 좌상단 브랜드(`:162`): `(64, 38, 500, 52)`.
     - 우상단 버전·빌드 카드(`:165-169`): `Rect(width - 324, 40, 260, 44)` (`y = 40..84`).
     - 속도 띠 4줄(`:172-176`): `pivot = (480, 420)`, `StripeAngle = -9f`, 최장 `Rect(-300, 352, 1380, 18)`.
     - 로고(`:178-180`): `"CHAIN"` `Rect(87, 235, 780, 190)` (`x = 87..867`), `"RUSH"` `Rect(167, 387, 780, 190)` (`x = 167..947`), `Checker(100, 590)` (`34 × 14 = 476`, `x = 100..576, y = 590..618`).
     - 시작 버튼·힌트(`:183-188`): `Rect(100, height - 190, 450, 84)`, 하단 힌트 `Rect(64, height - 60, 700, 24)`.
   - 정리(`:193-197`): `OnDestroy()` 에서 `font`, `displayFont` 만 `Destroy`.

2. **타이틀 씬 (`Assets/_Project/Scenes/ChainRushTitle.unity`, grep 확인)**
   - 실제 씬 경로는 `Assets/_Project/Scenes/ChainRushTitle.unity` 다(`T/ChainRushFlowTests.cs:34`, `R/Flow/RaceLaunch.cs:11`).
   - 씬 오브젝트는 `Title`(`:133`, `TitleScreen` GUID `0c73c6e473e944143bdae9cdb2ec5acf` `:148`)과 `Main Camera`(`:183,190`)뿐이며 씬 `Light` 가 없다.
   - `TitleScreen.runners`(`:151-156`)에 5개 `RunnerProfile` 에셋이 이미 배선돼 있다.

3. **러너 프로필 (`R/RunnerProfile.cs`, `Assets/_Project/Data/RunnerProfile_*.asset`)**
   - `RunnerProfile.cs:23-39`: `Look`(`GameObject`), `LobbyColor`, `LobbyStripeColor`, `LobbyAccentColor`, `DisplayName` 공개 프로퍼티와 `TryValidateLobbyColors`(`:51-58`, 알파=1 검사) 제공.
   - 5개 에셋(`RunnerProfile_Alpha`·`Beta`·`Delta`·`Omega`·`Theta.asset:20`) 모두 `look` 프리팹 GUID 가 연결돼 있다.

4. **3D 프리뷰 및 로비 색 보간 (`R/Flow/RunnerPreview.cs`, `R/Flow/Lobby/RunnerPage.cs`, `R/Flow/LobbyMenu.cs`, `R/Flow/Lobby/LobbyView.cs`)**
   - `RunnerPreview.cs:18,36-160`: `StagePosition = (0, -1000, 0)` 에 자체 `Turntable`·`Preview camera`(`SolidColor`, `FOV = 30f`)·`Preview light`(`Directional`, intensity `1.2f`)와 `RenderTexture(width, height, 24) { antiAliasing = 4 }` 를 생성한다. 생성 시 5인 모델을 1회 인스턴스화·`Runner_Idle` 0초 포즈(`Stand`, `:172-187`)·바운드 측정 후 `Show(index)`(`:137-141`)로 활성 모델만 전환한다. `Release()`(`:154-160`)는 중복 호출 안전.
   - `RunnerPage.cs:14-17,52-53,122-127`: `PreviewWidth = 480, PreviewHeight = 480, PreviewTextureScale = 2`, `PreviewBackground = new Color(0, 0, 0, 0)`. `GUI.DrawTexture(rect, Context.Preview.Texture, ScaleMode.StretchToFill, true)` 로 투명 배경 합성.
   - `LobbyMenu.cs:148-160,359-363`: `Awake()` 에서 `RunnerPage.MakePreview(looks)` 를 `try/catch (ArgumentException)` 으로 감싸 실패 시 `Debug.LogException(e, this); enabled = false; return;`, `OnDestroy()` 에서 `preview?.Release()`.
   - `LobbyView.cs:20,35-38,131-180,185-201`: `TransitionDuration = 0.35f`, `BounceRise = 0.12f`, `BouncePeak = 1.08f`. `UpdateRunnerColors` 가 `Repaint` 에서 `Color.Lerp` + `EvaluateStripeScale` 로 3색과 대각선 띠 바운스를 보간하고 `Palette.SetAccent(...)` 를 갱신한다. `DrawBackdrop(width, height, stripe, innerStripe, stripeScale)` 는 `width - 525` (`w = 375`, 중심 `width - 337.5`)와 `width - 312` (`w = 65`)에 22도 기울어진 대각선 띠를 그린다.

5. **2D 초상 아틀라스 (`R/Visuals/NightUi.cs`, `Ed/RunnerVisualBuilder.cs`, `T_RunnerNightAtlas.png.meta`)**
   - `NightUi.cs:196-200`: `Portrait(Texture atlas, int runner, Rect rect)` 는 `new Rect(runner / 5f, 0, 0.2f, 1)` 고정 UV 로 그린다.
   - `RunnerVisualBuilder.cs:150-168`: `T_RunnerNightAtlas.png` 는 셀 `320×400` × 5칸(`1600×400`, `RGBA32`, 투명 배경).
   - `T_RunnerNightAtlas.png.meta:9,34,37,43`: `enableMipMap: 1`, `maxTextureSize: 2048`, `filterMode: 1`, `nPOTScale: 1` (Phase A 에서 MipMap 반영 완료).

6. **기존 테스트 및 테스트 선택기 (`T/ChainRushFlowTests.cs`, `E/RunnerPreviewTests.cs`, `tools/select-tests.ps1`)**
   - `ChainRushFlowTests.cs:133-147` (`Title_AfterOmegaWasLaunched_DrawsInOmegasThreeLobbyColors`): `OMEGA` 저장 후 `ChainRushTitle.unity` 로드 → `title.enabled == true`, `title.Runner.DisplayName == "OMEGA"`, `BackdropStripe == omega.LobbyColor`, `BackdropInnerStripe == omega.LobbyStripeColor`, `Accent == omega.LobbyAccentColor` 단언 + `yield return null`.
   - `ChainRushFlowTests.cs:152-170` (`Title_NothingStored_ListsTheLobbysRunnersAndShowsItsFirst`): 저장 없음 → `title.Runner` 가 로비 `runners[0]` 과 동일 인스턴스(`SameAs`), 두 씬의 `runners` 배열 순서 일치 단언.
   - `RunnerPreviewTests.cs:31-169`: `Show`, `Turn`, 중심 정렬, 비활성 렌더러 제외, `null` look, 잘못된 인자 예외+정리, `Release` 7건의 EditMode 단위 테스트 보유.
   - `tools/select-tests.ps1:95`: `Flow/(Lobby(/|$)|LobbyMenu.cs$|RunnerPreview.cs$|TitleScreen.cs$)` 변경 시 PlayMode `ChainRushBotRaceTests`, `ChainRushFlowTests.Title_*`, `ChainRushFlowTests.Lobby_*`, `ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn` 선택, `Fingerprint = $false`(지문 없음). 단 `Assets/_Project/Scenes/` 변경 시 `:68` 에 걸려 `All = $true`.

7. **확인 못 한 것 (§4-1)**
   - 이 문서는 비-Unity sparse 트리에서 작성해 Unity 에디터 화면을 열지 않았다. `ChainRushTitle.unity` 실제 실행 화면에서의 `RunnerPreview` 조명·배경 대비, `T_RunnerNightAtlas.png` 확대 시 실제 화질, `RenderTexture` 1040×1040 + `OnGUI` 의 실제 프레임/GC 비용은 확인 못 했다(메인 트리 구현 단계에서 실측·캡처로 확인).

---

## 2. 구현 설계 및 단계별 계획 (권고안 `T1=(a), T2=(b), T3=(a)` 기준)

### 2-1. 선택지별 변경 지점

| 변경 파일 | T1=(a) `RunnerPreview` | T1=(b) `T_RunnerNightAtlas` | 비고 |
|---|---|---|---|
| `R/Flow/TitleScreen.cs` | `RunnerPreview` 생성·표시·`OnDestroy` 해제, T2 전환 상태·보간, T3 우측 레이아웃·버튼 | `Texture2D runnerArtwork` 필드 추가 + `520×520` 정사각 슬롯은 유지하되 `320×400`(4:5) 셀이 가로로 늘어나지 않도록 슬롯 중앙의 `416×520` 사각형에 `NightUi.Portrait` 호출, T2·T3 동일 | 핵심 변경 |
| `R/Flow/Lobby/LobbyView.cs` | `RunnerColors` 보간 로직을 `TitleScreen` 과 공유할 `internal` 정적/헬퍼로 추출(선택, 중복 방지) | 동일 | `DrawBackdrop`·`EvaluateStripeScale` 이미 `internal`/`public` |
| `Assets/_Project/Scenes/ChainRushTitle.unity` | **무변경** | 에디터에서 `runnerArtwork = T_RunnerNightAtlas` 배선·저장 (§0·§3-1) | T1=(a) 의 핵심 이점 |
| `T/ChainRushFlowTests.cs` | 기존 `Title_*` 2건 유지 + 전환/래핑/보간/저장 비오염 검증 테스트 추가 | 동일 | 기존 단언 무변경 |

### 2-2. 상세 설계 (`T1=(a), T2=(b), T3=(a)`)

1. **초기화 및 `RunnerPreview` 생명주기 (`TitleScreen.Awake` · `OnDestroy`)**
   - `Awake()` 에서 기존 `runners`·`TryValidateLobbyColors` 검증 뒤 `runnerIndex = LobbyMenu.LastRunnerIndex(...)` 로 시작 인덱스를 결정한다.
   - `looks` 배열(`runners[i].Look`)로 `new RunnerPreview(looks, PreviewSize * PreviewTextureScale, PreviewSize * PreviewTextureScale, PreviewBackground)` (`PreviewSize = 520`, `PreviewTextureScale = 2` → `1040×1040`, `PreviewBackground = new Color(0, 0, 0, 0)`)를 생성하고 `preview.Show(runnerIndex)` 를 호출한다.
   - `LobbyMenu.cs:150-160` 과 같이 `ArgumentException` 발생 시 `Debug.LogException(e, this); enabled = false; return;` 으로 실패를 시끄럽게 처리한다(§5).
   - `OnDestroy()` 에서 기존 `font`/`displayFont` 해제에 더해 `preview?.Release(); preview = null;` 을 반드시 호출한다.

2. **러너 · 색 전환 및 `ChainRushFlowTests` 계약 유지**
   - 진입 시(`runnerIndex` 초기값)에는 보간 없이 즉시 `stripe = runner.LobbyColor`, `innerStripe = runner.LobbyStripeColor`, `accent = runner.LobbyAccentColor`, `stripeScale = 1f` 로 시작한다. 따라서 `Load(TitlePath)` 직후와 첫 프레임(`yield return null`)에서 `TitleScreen.Runner`, `BackdropStripe`, `BackdropInnerStripe`, `Accent` 는 기존 계약(`ChainRushFlowTests.cs:133-170`)과 100% 일치한다.
   - **전환 트리거 (T2=(b))**:
     - 자동 순환: `AutoCycleInterval = 5.0f` (unscaledTime 기준, `runners.Length > 1` 일 때만 동작).
     - 수동 조작: `Update()` 에서 `leftArrowKey.wasPressedThisFrame` → `StepRunner(-1)`, `rightArrowKey.wasPressedThisFrame` → `StepRunner(1)` + 우측 하단 `◀`/`▶` 버튼 클릭. 수동 전환 시 자동 타이머를 리셋하고 `UiSound.Play(UiSound.Cue.Move)` 를 호출한다.
     - 결정론적 테스트 시임: `public void StepRunner(int delta)` (또는 `SelectRunner(int index)`) 를 두어 PlayMode 테스트가 키 입력·시간 대기 없이 전환과 래핑을 검증할 수 있게 한다.
     - `GameSettings.SetLastRunner` 는 **호출하지 않는다** — 타이틀 구경이 로비의 마지막 실행 러너 저장값을 오염시키지 않도록 한다.
   - **색 보간**: `LobbyView.cs:20,35-38,131-177` 과 같은 `0.35 s` `Color.Lerp` + `LobbyView.EvaluateStripeScale` 바운스를 적용한다. `BackdropStripe`, `BackdropInnerStripe`, `Accent` 는 현재 그려지는 보간 색을 반환하고, 보간 완료(`elapsed >= 0.35f`) 시 목표 러너의 3색과 정확히 같아진다.

3. **`OnGUI` 매 프레임 할당 방지 및 레이아웃 (T3=(a))**
   - **할당 방지**:
     - 모든 `GUIStyle`(러너 이름 라벨, `◀`/`▶` 버튼)과 러너 이름 문자열(`runners[i].DisplayName` 캐시, 또는 `GUIContent` 배열)을 `InitializeStyles()` 에서 1회만 생성한다.
     - 색 전환 시 `new GUIStyle` 이나 `new NightUi.Palette` 를 만들지 않고 `palette.SetAccent(accent, Color.Lerp(Color.white, accent, .16f))` (`NightUi.cs:60-66`)와 `accentTitle.normal.textColor = accentTitle.hover.textColor = accent` 로 기존 인스턴스 필드만 갱신한다.
     - 하단 키 힌트 문자열(`"ENTER 시작      ← / → 러너 전환"`)은 상수 문자열로 유지해 매 프레임 문자열 결합을 없앤다(§0).
   - **좌표 배치 (`width >= 1600`, `height >= 900`)**:
     - 러너 프리뷰 사각형: `float previewSize = 520f; float previewX = width - 610f; float previewY = Mathf.Max(120f, (height - previewSize) * 0.5f - 20f);`
       - `1600×900` 기준: `x = 990..1510` (대각선 띠 중심 `1262.5` 와 거의 일치, `"RUSH"` `xMax = 947` 과 43 px 여유), `y = 170..690` (버전 카드 `yMax = 84` 와 86 px 여유).
       - `2560×1080` (21:9, `width = 2133, height = 900`): `x = 1523..2043`, 대각선 띠와 함께 우측 정렬 유지.
       - `1200×900` (4:3, `width = 1600, height = 1200`): `x = 990..1510`, `y = 320..840` 세로 중앙 정렬.
     - 그리기 순서: `LobbyView.DrawBackdrop(..., stripeScale)` → 속도 띠 4줄 → 로고 `"CHAIN"`/`"RUSH"`·체커 → **오른쪽 러너 프리뷰(`GUI.DrawTexture(..., ScaleMode.StretchToFill, true)`)** → 이름 배지 + `◀`/`▶` 버튼(`y = previewY + previewSize + 12`, 폭 `360`, 중앙 `previewX + previewSize * 0.5f`) → 버전 카드·시작 버튼·하단 힌트.
     - 러너의 `Look` 이 `null` 인 경우(`!preview.HasModel(runnerIndex)`)는 `RunnerPage.cs:125-126` 처럼 빈 사각형 대신 안내 문구 또는 생략 처리(예외 없이 안전).

### 2-3. 단계별 실행 순서 (승인 후 메인 트리)
1. **1단계 — 색 전환 · 선택 로직 + 테스트**: `TitleScreen.cs` (및 필요 시 `LobbyView.cs` 공용 보간 헬퍼)에 `StepRunner`/`RunnerPreview` 연결·색 보간·`OnDestroy` 해제 구현. `ChainRushFlowTests.cs` 에 전환·래핑·`LastRunner` 비오염 테스트 추가(고치기 전 실패 확인, `VERIFICATION.md` §4-4).
2. **2단계 — 오른쪽 레이아웃 · UI 완성**: 프리뷰 사각형·이름 배지·`◀`/`▶` 버튼·키 힌트 배치 및 `OnGUI` 무할당 점검.
3. **3단계 — 테스트 및 전후 시각 검수**: 컴파일 → EditMode → `select-tests.ps1` 기반 PlayMode → `1600×900`·비16:9·5인 전환 캡처 검수 → Tier 판정·교차 검토.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/CROSS-REVIEW.md` §7-5)**:
  - 최종 `dev...HEAD` diff 의 `CODE` 합계로 판정한다.
  - `R/Flow/TitleScreen.cs`·`R/Flow/Lobby/LobbyView.cs` 합산 **> 100줄** 이면 **Tier 2** (Claude 구현 시 `unity-reviewer` 1회 + Codex 독립 검토; `구현: antigravity` 면 체크리스트 초점 포함 Codex 리뷰 1회).
  - 합산 **≤ 100줄** 이면(`docs/RULES/CROSS-REVIEW.md:38-39`): `구현: claude` 는 **Tier 4**(메인 체크리스트 대조 + Codex 독립 검토), `구현: antigravity`·`codex` 로 공개 메서드(`StepRunner`) 추가 또는 > 30줄이면 **Tier 3**(체크리스트 리뷰 1회), `구현: antigravity`·`codex` 의 소규모 변경(`M` 뿐, 공개 시그니처 불변, 합 ≤ 30줄)은 **Tier 4**(`antigravity` 단독이면 체크리스트 초점을 넣은 Codex 리뷰, `codex` 는 Claude 체크리스트 대조 필요).
  - `RunnerProfile.cs`·코어 시뮬·기존 테스트 단언을 바꾸지 않으므로 **Tier 1 에 해당하지 않는다** (단 T1=(b)/(c) 로 에셋/씬을 건드리더라도 씬 YAML 텍스트 직접 수정은 금지, §0).
- **시뮬 무변경**: `tools/select-tests.ps1:95` 기준 `TitleScreen.cs`·`LobbyView.cs` 는 `Fingerprint = $false` (시뮬이 읽지 않는다). 서킷 지문(`0x1E5504DE6FBF58B6`) 영향 없음.
- **영향 기반 테스트 (`tools/select-tests.ps1:95`, `VERIFICATION.md` §4-4)**:
  - EditMode: 전체 (특히 `RunnerPreviewTests` 7건).
  - PlayMode (T1=(a) 씬 무변경 기준): `ChainRushBotRaceTests`, `ChainRushFlowTests.Title_*` (기존 2건 + 신규 전환 테스트), `ChainRushFlowTests.Lobby_*`, `ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn` (모든 실행 `tools/test-runs.ps1 -Record` + XML 값 보고).
  - T1=(b)/(c) 로 `ChainRushTitle.unity` 를 수정하면 `select-tests.ps1:68` (`All = $true`)에 걸리므로 영향 평가로 씬 관련 테스트 범위를 명시한다.
- **전후 시각 검수 체크리스트**:
  1. `1600×900` (16:9) 기준 5인(ALPHA·BETA·DELTA·THETA·OMEGA) 각각에서 러너 모델·대각선 3색·`"RUSH"` 악센트·버전 카드 왼쪽 띠 색이 일치하는가.
  2. 우상단 버전 카드(`width - 324, 40`), 좌측 `"CHAIN"`/`"RUSH"` 로고·체커, 좌하단 시작 버튼·힌트와 겹침이 없는가.
  3. 비16:9 해상도(21:9 울트라와이드·4:3)에서 잘림·겹침이 없는가.
  4. `←`/`→` 키·좌우 버튼 전환 및 자동 순환 시 색 보간(`0.35 s`)과 대각선 띠 바운스가 끊김 없이 동작하고, `Title → Lobby → Title` 왕복 후 `Runner preview` 오브젝트·`RenderTexture` 누수가 없는가.
- **작업 공간**: Unity PlayMode 테스트·화면 캡처 검수 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/WORKTREE.md` §9-4).

---

## 4. §3-2 구현 합의 요청서 초안 (권고안 `T1=(a), T2=(b), T3=(a)` 기준)

```text
목표:        타이틀 화면 오른쪽 빈 공간에 3D RunnerPreview 로 러너를 표시하고,
             자동 순환 및 ←/→ 키·좌우 버튼으로 러너와 3색 배경·악센트를 부드럽게 전환한다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/TitleScreen.cs:15-198
    (RunnerPreview 생성·표시·OnDestroy 해제, 자동/수동 러너 전환·0.35s 3색 보간·띠 바운스,
     오른쪽 520x520 프리뷰 + 이름 배지 + 좌우 전환 버튼, OnGUI 무할당)
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/Lobby/LobbyView.cs:20-48,131-180
    (선택: 3색 보간·띠 바운스 상태/함수를 TitleScreen 과 공용화할 때만)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushFlowTests.cs:127-184
    (기존 Title_* 2건 유지 + StepRunner 전환·순환 래핑·LastRunner 저장 비오염 테스트 추가)
새로 만들 것: 없음
검증 방법:
  1) 컴파일 에러 0 (Editor.log Tundra build + Console Error 0)
  2) EditMode 전체 (RunnerPreviewTests 포함, tools/test-runs.ps1 -Record)
  3) PlayMode (select-tests.ps1:95 목록: ChainRushBotRaceTests, ChainRushFlowTests.Title_*,
     ChainRushFlowTests.Lobby_*, ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn;
     신규 테스트는 구현 전 실패 먼저 확인, tools/test-runs.ps1 -Record)
  4) 전후 시각 검수 (16:9 / 21:9 / 4:3, 5인 전환·OMEGA 3색·겹침 없음·Title↔Lobby 왕복 누수 없음)
  5) 최종 diff 기준 Tier 판정(Tier 2~4 예상) + §7-6 독립 교차 검토
안 하는 것:  ChainRushTitle.unity 씬 수정(T1=(a) 기준), T_RunnerNightAtlas 수정,
             타이틀에서 마우스 드래그 3D 회전, GameSettings.LastRunner 덮어쓰기,
             시뮬/러너 프로필/로비 동작 변경
```
