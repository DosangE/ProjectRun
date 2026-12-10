# Look 적용 미리보기 렌더 캡처 + Track Tour 2단계 구현 요청서 (§3-2)

> 2026-12-10 작성 (Antigravity, 비-Unity sparse worktree `docs/proposal-look-capture`, 기준 `dev` `15d2d01`).
> 2026-12-10 Codex 반박 반영 (2건: `EditorSceneManager.sceneSaving` 저장 직전 원복·UI 동기화, `BeginScope`/`Apply` 예외 시 부분 적용 즉시 원복 + 오타 수정).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(L1~L5)에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:31-34,45-46,79-83,98`, `docs/PROPOSAL_TRACK_TOUR.md:1-50`, `docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md:54-58,68-73`, `docs/DECISIONS.md:13-76,457-466,497-506,1151-1180`.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| L1 | `TrackLook` 임시 적용/원복의 에디터 생명주기·씬 오염 방지 방식 | **(a)** `RenderSettings` 스냅샷 + `HideFlags.HideAndDontSave` 임시 방향광(씬 기존 활성 방향광은 임시 비활성화 후 원복) + 씬이 원래 깨끗했다면 dirty 플래그 복구 시도, 수명은 `IDisposable` 과 정적 가드(`EditorSceneManager.sceneSaving`·`AssemblyReloadEvents.beforeAssemblyReload`·`playModeStateChanged`·`sceneClosing`/`activeSceneChangedInEditMode`·`EditorApplication.quitting`·창 `OnDisable`)로 자동 원복(씬 저장 직전 원복으로 임시 조명·안개·기존 방향광 비활성화 직렬화 방지) · **(b)** 활성 씬은 건드리지 않고 격리된 `NewPreviewScene` 에서만 Look 을 적용(Track Tour 2단계 SceneView 직접 미리보기는 포기) | **(a)** Track Tour 2단계는 열려 있는 `ChainRushTrack*.unity` 장식 씬 위에서 바로 Look 을 켜고 끄는 것이 목적이다(`docs/PROPOSAL_TRACK_TOUR.md:14`). 단, `RenderSettings` 변경이 활성 씬을 dirty 로 만드는지 여부는 에디터 실측이 필요하므로(3절), dirty 방지와 씬 저장 직전·모든 종료 이벤트 원복을 1순위로 둔다. |
| L2 | `TrackTourWindow` 2단계 UI 토글 범위 | **(a)** `BuiltInTracks` 에 `TrackLook_*.asset` 자동 매핑 + 수동 `TrackLook` 슬롯 교체 허용 + "Look 미리보기 켜기/끄기" 토글 1개 + 임시 방향광 각도(기본 `(42, -32, 0)` 또는 레이스 씬 기준) 초기화 버튼 · **(b)** 내장 5트랙 `TrackLook` 만 고정 토글(수동 슬롯·각도 없음) | **(a)** 커스텀 트랙이나 다른 트랙 Look 비교(`FINGER` vs `PALM` 등)에도 바로 쓸 수 있고, 수동 슬롯을 비우면 내장 매핑으로 돌아가는 구조가 단순하다. `TrackLook` 에셋 자체는 절대 수정하지 않는다. |
| L3 | 다각도 PNG 캡처 도구의 카메라·해상도·출력 경로·프리셋 | **(a)** 기본 해상도 `1280×720` (프리셋 `768×432`, `1280×720`, `1920×1080` 선택), 출력 기본 경로 `Path.GetTempPath()/ProtoHarness-LookCapture/<타임스탬프>/` (프로젝트 `Assets/` 밖, 지정 변경 가능), 촬영 모드 2종: ① **트랙 중심선 모드**(`S` 간격 또는 지정 `S` 목록 × `TrackTourMath.ViewPreset` 4종) ② **오브젝트/프리팹 다각도 모드**(바운딩 중심 턴테이블 4/8방위 + 상단/정면/측면) · **(b)** 트랙 중심선 모드만 먼저 만들고 오브젝트/프리팹 다각도는 아트 후속 Phase 2 로 미룸 | **(a)** `docs/HANDOFF.md:82` 와 `docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md:57` 의 공용 요구를 한 번에 만족한다. 두 모드 모두 카메라 포즈 계산은 순수 `Runtime` 수학으로 두고, 캡처 엔진(`NewPreviewScene` 또는 현재 씬 + `RenderTexture` + `EncodeToPNG`) 하나를 공유한다. |
| L4 | 아트 후속 Phase 2 FBX 도구(`PROPOSAL_ART_LIGHTING_FOLLOWUP.md:57`)와의 공용 API 경계 | **(a)** 창 없는 정적 API 2종(`TrackLookPreviewScope` · `LookPreviewCapture`)을 `ProtoHarness.Editor.ChainRush` 에 `public static` 으로 열고, `TrackTourWindow`·`LookCaptureWindow`·향후 FBX 도구가 모두 이 API 만 호출(메타 출력: 렌더러·정점 수, 메모리 메시 사본 옵션 포함) · **(b)** 캡처 창 안에 로직을 두고 나중에 FBX 도구 때 추출 | **(a)** `docs/HANDOFF.md:45-46,82` 에서 이미 FBX 도구 렌더 단계 공용을 전제했고, `Unity_RunCommand` 기반 agy 시각 검수도 창 없이 정적 API 를 직접 호출하는 편이 결정론적이다. |
| L5 | 테스트 전략 및 Phase 분할 | **(a)** 기존 `ProtoHarness.Tests.EditMode.asmdef` 는 건드리지 않고(런타임 참조 유지), 카메라 포즈·턴테이블·파일명·S 샘플링 순수 로직은 `R/Track/` 에 두어 EditMode 단위 테스트로 검증하고, Editor 렌더·원복은 에디터 실측 + 검증 절차로 확인. 구현은 **Phase A**(공용 Look 스코프 + Track Tour 2단계)와 **Phase B**(다각도 PNG 캡처 유틸 + 창)로 2브랜치 분할(또는 원하면 일괄) · **(b)** 새 Editor 테스트 asmdef 를 만들어 `TrackLookPreviewScope` 원복까지 자동 테스트(Tier 1 ① 추가, `PROPOSAL_ART_LIGHTING_FOLLOWUP.md` A5 와 같은 결정) | **(a) 권장** (`TrackTourMath` 선례, `docs/PROPOSAL_TRACK_TOUR.md:35-43`). 단 Phase A·B 를 한 브랜치로 묶을지 두 브랜치로 나눌지는 승인 시 선택한다(분할 권장: Track Tour 2단계를 먼저 확인한 뒤 캡처 도구를 얹는다). |

---

## 1. 배경과 현재 코드 근거 (`15d2d01` 기준)

### 1-1. 왜 필요한가
- `docs/HANDOFF.md:98` 과 `docs/DECISIONS.md:1172` (2026-12-01 "PALM 물가")에 기록된 대로, 장식 씬(`ChainRushTrack*.unity`)이나 미리보기 씬에서 레이스 모습으로 시각 검수를 하려면 매번 `TrackLook` 의 하늘(`Skybox`)·해(`Directional Light`)·트라이라이트 앰비언트·선형 안개를 입히고 `RenderSettings` 를 `try/finally` 로 되돌리는 일회성 코드를 작성해 왔다.
- `Track Tour` 1단계(`docs/PROPOSAL_TRACK_TOUR.md:14`, `docs/HANDOFF.md:80`)는 읽기 전용 오버레이와 S좌표 투어만 구현했고, 2단계 `TrackLook` 임시 적용/원복 토글은 이 Look 렌더 캡처 도구와 공용화하기로 분리해 두었다.
- 아트 후속 Phase 2(`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md:57`, `docs/HANDOFF.md:45-46,82`)의 FBX 복사→임포트→확인→렌더 도구도 다각도 PNG 렌더 단계(렌더러·정점 수 표시 포함)를 필요로 한다.

### 1-2. 현재 코드 근거 (`git show` / `git grep` @ `15d2d019ac418dd149edd21ee9434d52e5c37caa`)
1. **`TrackLook` 스키마와 검증 (`R/Race/TrackLook.cs:14-86,108-119`)**
   - 하늘·안개 프로퍼티(`:75-78`): `Sky` (`Material`), `Horizon` (`Color`), `FogStart` (`float`), `FogEnd` (`float`).
   - 조명 프로퍼티(`:79-84`): `OwnLight` (`bool`), `SunColor` (`Color`), `SunIntensity` (`float`), `AmbientSky` / `AmbientEquator` / `AmbientGround` (`Color`). 해 방향(회전)은 보유하지 않는다(`:48-51`, `docs/DECISIONS.md:505` 보류).
   - 유효성 검사(`:108-119`): `TryValidate(out string error)` 가 `sky != null` 일 때 `fogStart >= 0 && fogEnd > fogStart`, `ownLight` 일 때 `sunIntensity > 0` 을 검사한다.
   - 실제 에셋 5종(`Assets/_Project/Data/`): `TrackLook_Stadium.asset`, `TrackLook_SummitDrop.asset`, `TrackLook_FingerLanes.asset`, `TrackLook_Skyway.asset`, `TrackLook_PalmCoast.asset`.
2. **실제 레이스의 `TrackLook` 적용 방식 (`R/Flow/RaceAssembler.cs:231-232,421-452`)**
   - 호출 조건(`:231-232`): `setup.Look != null && setup.Look.Sky != null` 이면 `UseSky(setup.Look)`, `setup.Look.OwnLight` 이면 `UseLight(setup.Look)`.
   - `UseSky` (`:421-431`): `RenderSettings.skybox`, `fog = true`, `fogMode = FogMode.Linear`, `fogColor = look.Horizon`, `fogStartDistance = look.FogStart`, `fogEndDistance = look.FogEnd`, `viewCamera.clearFlags = CameraClearFlags.Skybox`, `viewCamera.farClipPlane = look.FogEnd`.
   - `UseLight` (`:437-452`): `RenderSettings.sun` 이 null 이면 `LogError` 후 유지. 있으면 `sun.color = look.SunColor`, `sun.intensity = look.SunIntensity`, `RenderSettings.ambientMode = AmbientMode.Trilight`, `ambientSkyColor`/`ambientEquatorColor`/`ambientGroundColor` 설정 후 `DynamicGI.UpdateEnvironment()` 호출.
3. **장식 씬과 기본 방향광 (`Assets/_Project/Scenes/ChainRushTrack*.unity`, `Ed/ChainRushSceneBuilder.cs:162-174`)**
   - 5개 장식 씬(`ChainRushTrack*.unity`)에는 `Light:` 컴포넌트가 **0건**이다(`git grep "Light:"` 0건). 레이스에서는 `ChainRushCircuit.unity` 의 방향광을 쓰므로, 장식 씬 단독 편집/투어 상태에서는 `RenderSettings.sun` 이 비어 있어 임시 방향광 생성이 필수다.
   - `Ed/ChainRushSceneBuilder.cs:162-174` (TestBench 생성 코드)의 기본 방향광은 `LightType.Directional`, `LightShadows.Soft`, 회전 `Quaternion.Euler(42f, -32f, 0f)` 이다. (`ChainRushCircuit.unity` 에 저장된 실제 방향광 회전값은 YAML 통독 금지 규칙 §6-4 에 따라 미확인 — 3절에 명시.)
4. **Track Tour 1단계 구조 (`Ed/TrackTourWindow.cs`, `R/Track/TrackTourMath.cs`)**
   - `Ed/TrackTourWindow.cs:15-38`: `BuiltInTracks` 5개 트랙에 `Label`, `AssetPath`, `SceneName` 만 매핑돼 있으며 `LookPath` 는 아직 없다.
   - 생명주기(`:77-144`): `OnEnable`/`OnDisable` 에서 `SceneView.duringSceneGui`, `EditorApplication.update`, `EditorApplication.playModeStateChanged`, `EditorSceneManager.sceneOpened`, `EditorSceneManager.activeSceneChangedInEditMode`, `Undo.undoRedoPerformed`, `Selection.selectionChanged` 를 구독/해제한다.
   - UI 구조(`:210-242,384-412`): `DrawTrackSelector` → `DrawSceneMismatchWarning` → `DrawTourControls` → `DrawOverlayToggles` → `DrawReadout`. 2단계 Look 토글은 `DrawOverlayToggles` 위 또는 별도 `DrawLookPreview()` 섹션에 자연스럽게 배치된다.
   - `R/Track/TrackTourMath.cs:11-35,67-112`: `ViewPreset` 4종(`Driver`, `BirdsEye`, `SideLeft`, `SideRight`)과 `CameraPoseAt`/`CameraPoseFromFrame` 이 이미 순수 런타임 수학으로 구현되어 있어 다각도 캡처의 트랙 중심선 모드에서 그대로 재사용할 수 있다.
5. **기존 에디터 프리뷰·렌더·복구 패턴 (`Ed/RunnerVisualBuilder.cs`, `Ed/ExteriorAssets.cs`, `Ed/EditorRaceLaunch.cs`)**
   - **오프스크린 PNG 렌더 선례** (`Ed/RunnerVisualBuilder.cs:159-234`):
     - `EditorApplication.isPlayingOrWillChangePlaymode` 가드(`:161`).
     - `EditorSceneManager.NewPreviewScene()` + `RenderTexture(w, h, 24) { antiAliasing = 8 }` + `camera.scene = preview` + `camera.targetTexture = target`(`:167-181`).
     - 프리뷰 씬 첫 렌더에서 그림자가 빠지는 현상 대응으로 `camera.Render()` 를 2회 호출(`:207-209`).
     - `RenderTexture.active` 저장/복원 후 `Texture2D.ReadPixels` → `EncodeToPNG()` → `File.WriteAllBytes`(`:210-221`).
     - `finally` 에서 `camera.targetTexture = null` → `target.Release()` → `DestroyImmediate(target/atlas)` → `EditorSceneManager.ClosePreviewScene(preview)`(`:223-231`).
   - **프리뷰 씬 정리 선례** (`Ed/ExteriorAssets.cs:745-779`): `NewPreviewScene()` → `try/finally` → `ClosePreviewScene(preview)`.
   - **에디터 전역 상태 복구 선례** (`Ed/EditorRaceLaunch.cs:16-40,118-176`): `[InitializeOnLoadMethod]` + `SessionState` + `EditorApplication.playModeStateChanged` 로 창 수명과 무관하게 상태를 복구한다.
6. **테스트 어셈블리와 `select-tests.ps1` 규칙 (`ProtoHarness.Tests.EditMode.asmdef`, `tools/select-tests.ps1`)**
   - `Assets/_Project/Scripts/Tests/EditMode/ProtoHarness.Tests.EditMode.asmdef`: `references` 가 `["ProtoHarness.Runtime"]` 뿐이며 `ProtoHarness.Editor` 를 참조하지 않는다.
   - `tools/select-tests.ps1:72-77`: `Editor/ChainRush/` 에디터 전용 창(`QuickLaunchWindow`, `EditorRaceLaunch`, `CircuitMakerWindow`, `CircuitScenePreview`, `CircuitMakerBatch`, `TrackTourWindow`)은 `:77` 기본 규칙(`Editor/` → `All`) 위에 전용 `Classes = @(); Fingerprint = $false` 규칙을 두고 있다.
   - `tools/select-tests.ps1:95-97`: `R/Track/` 순수 계산 파일(`TrackTourMath.cs` 등)도 `:97` 기본 규칙(`Track/` → course + presentation + replay + Lap) 위에 전용 `Classes = @(); Fingerprint = $false` 규칙을 둔다.

---

## 2. 설계안

### ① 공용 `TrackLook` 임시 적용/원복 유틸 (`Ed/TrackLookPreview.cs`)

**목적**: `RaceAssembler.UseSky` / `UseLight` (`R/Flow/RaceAssembler.cs:421-452`)와 동일한 시각 규칙을 에디터(열린 씬 또는 `NewPreviewScene`)에 임시 적용하고, 어떤 종료 경로에서도 원래 `RenderSettings` 와 씬 상태를 정확히 되돌린다.

1. **스냅샷 구조 (`RenderSettingsSnapshot`)**
   - 저장 대상 12개 필드: `skybox`, `fog`, `fogMode`, `fogColor`, `fogStartDistance`, `fogEndDistance`, `ambientMode`, `ambientLight`, `ambientSkyColor`, `ambientEquatorColor`, `ambientGroundColor`, `sun` (총 12개).
   - 추가 저장: 임시 적용 전 활성 씬이 이미 dirty 였는지(`bool sceneWasDirty`), 임시 비활성화한 기존 방향광 목록(열린 씬에 이미 방향광이 있는 경우 대비).
2. **적용 규칙 (`Apply`)**
   - `EditorApplication.isPlayingOrWillChangePlaymode` 가 참이면 즉시 거부(예외 또는 경고 + false 반환) — Play 진입과 경합하지 않는다.
   - `look == null` 이면 `ArgumentNullException`, `!look.TryValidate(out string err)` 이면 경고 로그 또는 예외(§5 시끄러운 실패).
   - **부분 적용 방지(예외 안전성)**: `using`/`Dispose` 는 `BeginScope` 가 정상 반환된 뒤에만 실행되므로, 공용 적용 코드(`Apply` / `BeginScope` 내부)는 **첫 상태 변경 전에** `RenderSettingsSnapshot` 과 기존 방향광 상태를 먼저 확보하고, 임시 방향광 등 생성한 임시 리소스는 생성 즉시 추적 슬롯에 등록한다. 설정 도중 어느 단계에서든 예외가 발생하면 `catch` 에서 즉시 원복(`RenderSettings` 복원·임시 리소스 파괴·기존 방향광 재활성화·활성 상태 해제)을 수행한 뒤 원래 예외를 재전파(`throw;`)해 부분 적용 잔류와 재시도 불능을 막는다.
   - 하늘·안개(`look.Sky != null`): `RaceAssembler.UseSky` 와 동일하게 `skybox`, `fog = true`, `fogMode = FogMode.Linear`, `fogColor = look.Horizon`, `fogStartDistance`, `fogEndDistance` 적용.
   - 조명(`look.OwnLight`):
     - 임시 방향광 `GameObject` (`"[Temp] TrackLookPreviewSun"`) 생성, `hideFlags = HideFlags.HideAndDontSave` 부여(씬 저장 대상 제외·Hierarchy 오염 방지).
     - `Light`: `type = LightType.Directional`, `shadows = LightShadows.Soft`, `color = look.SunColor`, `intensity = look.SunIntensity`, 회전 = 지정 `Quaternion` (기본 `Quaternion.Euler(42f, -32f, 0f)`).
     - `NewPreviewScene` 대상이면 `SceneManager.MoveGameObjectToScene(sunGo, targetScene)` 로 격리한다.
     - 활성 씬 대상이면 기존 활성 방향광을 임시 `enabled = false` 로 꺼 두고 원복 목록에 기록한 뒤 `RenderSettings.sun = tempSun`.
     - `ambientMode = AmbientMode.Trilight`, `ambientSkyColor`/`ambientEquatorColor`/`ambientGroundColor` 적용 후 `DynamicGI.UpdateEnvironment()`.
   - `SceneView` 에서도 안개·하늘이 보이도록 `SceneView.RepaintAll()` 호출(SceneView 의 `sceneViewState.fogEnabled`·`skyboxEnabled` 를 임시로 바꿀지는 구현 전 확인 — 기본적으로는 SceneView 토글을 덮어쓰지 않고 꺼져 있으면 창에 안내 문구만 표시해 사용자 SceneView 설정 오염을 막는다).
3. **두 가지 사용 모드 (공용 경계)**
   - **단기 스코프 (`TrackLookPreview.BeginScope(TrackLook look, Scene targetScene, Quaternion sunRotation)` → `IDisposable`)**:
     - 다각도 PNG 캡처(`LookPreviewCapture`)와 향후 FBX 도구가 `using (TrackLookPreview.BeginScope(...))` 로 호출한다.
     - `BeginScope` 반환 뒤 스코프 본문에서 예외가 나면 `Dispose()` (`finally`)에서, `BeginScope`/`Apply` 내부에서 예외가 나면 위 `catch` 경로에서 반환 전에 즉시 임시 방향광 `DestroyImmediate` + `RenderSettings` 스냅샷 복원 + 기존 방향광 재활성화 + `DynamicGI.UpdateEnvironment()` 를 실행한다(내부 예외는 원복 후 `throw;` 재전파).
     - 중첩 호출은 허용하지 않고 예외로 막아(`InvalidOperationException`) 스냅샷 덮어쓰기를 원천 차단한다(§5).
   - **장기 에디터 토글 (`TrackLookPreview.ActivateForActiveScene(...)` / `Restore()`)**:
     - `TrackTourWindow` 2단계가 사용한다.
     - `[InitializeOnLoadMethod]` 로 정적 가드를 등록해 아래 6개 이벤트에서 자동으로 `Restore()` 를 호출한다:
       1. `EditorSceneManager.sceneSaving` (씬 저장 직전 — 미리보기 중 사용자가 씬을 저장할 때 임시 `RenderSettings`·안개·기존 방향광 비활성화 상태가 직렬화되지 않도록 저장 직전에 원복하고, 상태 변경 알림을 통해 `TrackTourWindow` 토글 UI 를 즉시 동기화한다)
       2. `AssemblyReloadEvents.beforeAssemblyReload` (도메인 리로드·스크립트 재컴파일 직전)
       3. `EditorApplication.playModeStateChanged` (`ExitingEditMode`)
       4. `EditorSceneManager.sceneClosing` / `EditorSceneManager.activeSceneChangedInEditMode`
       5. `EditorApplication.quitting`
       6. 소유 창(`TrackTourWindow`)의 `OnDisable`
     - 복구 시: `RenderSettings` 원복 → 임시 방향광 파괴 → 기존 방향광 재활성화 → `DynamicGI.UpdateEnvironment()` → 적용 전 씬이 clean 이었고 다른 수정이 없다면 dirty 정리(3절 미확인 항목 참조).

---

### ② `TrackTourWindow` 2단계: 열린 장식 씬 `TrackLook` 임시 적용/원복 토글

**변경 파일**: `Ed/TrackTourWindow.cs`

1. **`BuiltInTrack` 매핑 확장 (`:17-38`)**
   - 5개 내장 트랙에 `LookPath` (`Assets/_Project/Data/TrackLook_*.asset`) 필드를 추가한다.
   - 씬 자동 선택(`TrySelectForScene`) 및 내장 트랙 버튼 클릭 시 해당 `TrackLook` 에셋도 자동 로드해 `previewLook` 에 채운다(L2=(a)).
2. **UI 섹션 추가 (`DrawLookPreview()`, `OnGUI` 의 `DrawOverlayToggles()` 아래)**
   - `TrackLook` 에셋 슬롯(`ObjectField`, 읽기 전용 — 에셋 미수정).
   - **"Look 미리보기 적용 (임시 · 씬 미저장)"** 토글 버튼.
   - 적용 중일 때 눈에 띄는 `HelpBox(MessageType.Warning)` 표시: `"임시 Look 적용 중 (하늘·조명·안개). 씬 저장·창 닫기·씬 전환·Play 진입·컴파일 시 자동 원복됩니다."`
   - 선택(L2=(a)): 해 방향 프리셋/초기화(기본 `(42, -32, 0)`, Pitch/Yaw 슬라이더 — `TrackLook` 에셋에는 저장하지 않는 임시 값).
   - SceneView 의 안개/스카이박스 표시(`SceneView.lastActiveSceneView.sceneViewState`)가 꺼져 있으면 안내 줄 표시(강제 변경 안 함).
3. **안전 원복 연결**
   - `OnDisable()`, `OnPlayModeStateChanged(ExitingEditMode)`, `OnSceneOpened()`, `OnActiveSceneChanged()` 에서 반드시 `TrackLookPreview.Restore()` 를 호출하고 토글 상태를 `false` 로 동기화한다. `EditorSceneManager.sceneSaving` 등 정적 가드로 원복된 경우에도 `TrackTourWindow` 토글 UI 상태를 즉시 `false` 로 동기화하고 `Repaint()` 한다.
   - `TrackLook` 슬롯을 적용 중에 바꾸면 즉시 `Restore()` → 새 `TrackLook` 으로 재적용한다.

---

### ③ 다각도 PNG 렌더 캡처 도구 (`R/Track/LookCaptureMath.cs` + `Ed/LookPreviewCapture.cs` + `Ed/LookCaptureWindow.cs`)

**목적**: `TrackLook` 을 적용한 상태에서 다각도 PNG 세트를 결정론적으로 뽑아 agy 시각 검수(`docs/RULES/CROSS-REVIEW.md` §7-6)와 아트 후속 Phase 2 FBX 도구(`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md:57`)가 공용으로 쓴다.

1. **순수 계산 (`R/Track/LookCaptureMath.cs`, EditMode 테스트 대상)**
   - 시뮬 미참조 순수 `static class` (`TrackTourMath` 와 동일 패턴).
   - **트랙 샘플링**: `BuildTrackSamplePositions(double lapLength, double stepMeters, bool isOpenCourse)` — 일정 간격 `S` 목록 생성(유효성 검증 포함).
   - **바운딩 다각도 포즈**: `ComputeTurntablePoses(Bounds bounds, float fovDegrees, float aspect, TurntableSpec spec)` — 프리팹/FBX 바운딩 박스를 프레임에 꽉 차게 담는 거리(`radius / sin(halfFov)` + 여유 배수)와 4/8방위 + 상단(45°)/정면/측면 카메라 포즈 계산.
   - **출력 파일명 포맷**: `FormatTrackShotName(string trackName, double s, TrackTourMath.ViewPreset preset)`, `FormatTurntableShotName(string targetName, string angleLabel)` — 파일시스템 안전 문자 정규화 및 결정론적 정렬.
2. **창 없는 공용 캡처 엔진 (`Ed/LookPreviewCapture.cs`, `public static`)**
   - **트랙 장식 다각도 캡처** (`CaptureTrackShots(TrackCaptureRequest request)` → `CaptureReport`):
     - 대상: 열려 있는 장식 씬(또는 지정 장식 프리팹을 `NewPreviewScene` 에 인스턴스화 + 선택적 메모리 메시 사본 옵션 `instantiateMeshes` — `docs/HANDOFF.md:98` `CopySerialized` 캐시 우회용).
     - `using (TrackLookPreview.BeginScope(request.Look, targetScene, request.SunRotation))` 안에서 임시 카메라(`HideFlags.HideAndDontSave`, `clearFlags = Skybox`, `farClipPlane = look.FogEnd`, `fieldOfView = 60f`)와 `RenderTexture(width, height, 24) { antiAliasing = 8 }` 를 생성.
     - 각 `(S, ViewPreset)` 포즈마다 `camera.Render()` 2회(`Ed/RunnerVisualBuilder.cs:207-209` 그림자 누락 방지 선례) → `ReadPixels` → `EncodeToPNG` → PNG 저장.
     - `finally` 에서 `camera.targetTexture = null`, `target.Release()`, `DestroyImmediate`, `ClosePreviewScene`(프리뷰 씬을 열었을 때만) 보장.
   - **프리팹/FBX 다각도 캡처** (`CaptureAssetTurntable(AssetCaptureRequest request)` → `CaptureReport`):
     - 아트 후속 Phase 2 FBX 도구 공용 진입점.
     - `NewPreviewScene` 에 대상 프리팹/FBX 를 인스턴스화 → `Renderer` 수·총 정점 수·바운딩 크기 집계(`CaptureReport` 에 포함) → `TrackLookPreview.BeginScope` (선택 `TrackLook` 또는 중립 키/필 라이트) → `LookCaptureMath.ComputeTurntablePoses` 대로 다각도 PNG 저장 → `finally` 완전 정리.
   - **반환 보고 (`CaptureReport`)**: 저장 폴더 경로, 생성된 PNG 파일 경로 목록, 렌더러 수, 총 정점 수, 바운딩 크기 — `Unity_RunCommand` 및 agy 시각 검수 입력으로 바로 활용 가능.
3. **에디터 창 (`Ed/LookCaptureWindow.cs`)**
   - 메뉴 경로: `ProtoHarness/Chain Rush/Look 렌더 캡처 (Look Capture)`.
   - 모드 탭 2개: **트랙 다각도** (내장 5트랙/커스텀 `TrackDefinition` + `TrackLook` + `S` 구간/간격 + `ViewPreset` 체크박스 + 해상도 + 출력 폴더) / **오브젝트·프리팹 다각도** (FBX·프리팹 `ObjectField` + 선택 `TrackLook` + 4/8방위 프리셋 + 렌더러/정점 요약).
   - 기본 출력 경로: `Path.GetTempPath()/ProtoHarness-LookCapture/<대상>_<yyyyMMdd_HHmmss>/` (프로젝트 리포 오염 방지, "폴더 열기" 버튼 제공).

---

## 3. 위험 · 제약과 확인 못 한 것

### 3-1. 규칙·구조 제약
- **`CLAUDE.md` §0 금지선**:
  - `.unity`(씬), `.prefab`, `.asset` 을 수정하거나 저장하지 않는다. 임시 방향광·임시 카메라는 반드시 `HideFlags.HideAndDontSave` 로 만들고, 캡처 출력은 프로젝트 밖(`%TEMP%` 등)으로 보낸다. 또한 사용자가 미리보기 ON 상태에서 다른 편집을 마치고 씬을 저장할 때 임시 조명·안개·기존 방향광 비활성화가 씬에 직렬화되지 않도록 `EditorSceneManager.sceneSaving` 에서 저장 직전 원복과 UI 동기화를 강제한다.
  - 빈 `catch {}`·로그 없는 `catch` 금지(§0/§5): 원복 중 예외가 나면 `Debug.LogException` 으로 남기고 남은 원복 단계를 계속 수행한 뒤 원래 예외를 전파한다(`Ed/ExteriorAssets.cs:784-790` 선례).
- **EditMode 테스트 asmdef 제약**:
  - `Assets/_Project/Scripts/Tests/EditMode/ProtoHarness.Tests.EditMode.asmdef` 는 `ProtoHarness.Runtime` 만 참조한다. `ProtoHarness.Editor` 를 참조하지 않으므로, 순수 계산(`LookCaptureMath`)은 `R/Track/` 에 두고 Editor 코드(`TrackLookPreview`·`LookPreviewCapture`)의 동작은 Unity 에디터 실측으로 검증한다(L5=(a)).
- **`tools/select-tests.ps1` 규칙 추가 필수**:
  - 새 에디터 파일(`TrackLookPreview.cs`, `LookPreviewCapture.cs`, `LookCaptureWindow.cs`)은 `tools/select-tests.ps1:77` 기본 `Editor/` (`All`) 위에 전용 규칙을, `R/Track/LookCaptureMath.cs` 는 `:97` 기본 `Track/` 위에 전용 규칙을 추가해야 불필요한 PlayMode 전체 실행을 막는다(`docs/HANDOFF.md:83`).
- **리뷰 규모 (`docs/RULES/CROSS-REVIEW.md` §7-5)**:
  - `Editor/ChainRush/**` 에 새 `.cs` 파일 추가 → **Tier 1 ④** (`unity-reviewer` 1회 + 독립 검토).
  - `Assets/` 변경과 함께 `tools/select-tests.ps1` 수정 → **Tier 1 ⑤** 동시 해당.
- **작업 공간 (`docs/RULES/WORKTREE.md` §9-4)**:
  - `Assets/` 코드 작성·컴파일·에디터 실측·EditMode 테스트 실행이 필요하므로 **메인 작업 트리에서 직렬 진행**한다.

### 3-2. 확인 못 한 것 (메인 트리 구현·에디터 실측 시 반드시 확인, `CLAUDE.md` §4-1)
1. **`RenderSettings` 변경이 활성 장식 씬을 dirty 로 표시하는지 여부 및 `sceneSaving` 원복 타이밍**: Unity 6 (`6000.3.25f1`)에서 `RenderSettings.skybox` / `fog` / `ambient*` / `sun` 대입 시 `Scene.isDirty` 가 `true` 로 바뀌는지, 원복 후 `EditorSceneManager.ClearSceneDirty` 가 필요한지(`sceneWasDirty == false` 일 때만 호출), 그리고 `EditorSceneManager.sceneSaving` 콜백 안에서 원복한 `RenderSettings` 와 기존 방향광 상태가 실제 직렬화 전에 완전히 반영되는지 실제 에디터에서 확인 못 했다.
2. **프리뷰 씬(`NewPreviewScene`)의 `RenderSettings` 범위**: Unity 에서 `RenderSettings` 는 전역(활성 씬 기준)이므로 `NewPreviewScene` 에 카메라를 두어도 `RenderSettings` 변경이 에디터 전역에 영향을 줄 수 있다(`docs/DECISIONS.md:1172` 에서도 `try/finally` 로 되돌렸다). URP 6000.3.25f1 에서 `camera.scene = preview` 일 때 `RenderSettings.sun` 과 `skybox`/`fog` 가 어떻게 적용되는지 실제 에디터에서 확인 못 했다.
3. **`HideFlags.HideAndDontSave` 방향광의 URP 그림자·조명 반영**: 임시 방향광에 `HideFlags.HideAndDontSave` 를 부여했을 때 URP `MainLight` 선정(`RenderSettings.sun` 지정 포함)과 그림자 렌더링이 정상 동작하는지 확인 못 했다.
4. **`ChainRushCircuit.unity` 의 실제 Sun 회전값**: §6-4(씬 YAML 통독 금지)에 따라 `ChainRushCircuit.unity` 의 방향광 회전은 확인 못 했다(`ChainRushSceneBuilder.cs:166` 의 TestBench 값 `(42, -32, 0)` 만 확인). 구현 전 메인 트리에서 `Unity_RunCommand` 읽기로 `ChainRushCircuit.unity` 의 실제 Sun 방향을 확인해 기본값으로 맞춘다.
5. **도메인 리로드 직전 원복 타이밍**: `AssemblyReloadEvents.beforeAssemblyReload` 안에서 `RenderSettings` 원복과 `DestroyImmediate` 가 도메인 리로드 뒤에도 깨끗이 유지되는지(또는 `SessionState` 보조 복구가 필요한지) 실제 에디터에서 확인 못 했다.
6. **이중 `camera.Render()` 필요성**: `Ed/RunnerVisualBuilder.cs:207-209` 의 이중 렌더가 `TrackLook` 스카이박스+안개+방향광 조합(URP 6000.3.25f1)에서도 필요한지 실측 확인 못 했다.

---

## 4. §3-2 합의 요청서 초안 (구현 착수 시 사용)

> 0절(L1~L5) 확정 후 아래 초안의 Phase 범위와 경로를 확정해 승인받는다. 기본안은 **L1~L5 전부 (a)** 기준이며, Phase A·B 분할을 권장한다.

### Phase A 초안 — 공용 `TrackLook` 미리보기 유틸 + `TrackTourWindow` 2단계

```text
목표:        TrackLook(하늘·해·앰비언트·안개)을 씬 비파괴로 임시 적용/원복하는 공용 에디터 유틸을 만들고, TrackTourWindow 2단계 토글에 연결한다.
건드릴 것:
  - Assets/_Project/Scripts/Editor/ChainRush/TrackTourWindow.cs:17-38,77-176,210-242 (BuiltInTracks LookPath 매핑, Look 미리보기 토글 UI, 씬 저장·종료·씬전환·Play 진입 자동 원복 및 토글 UI 동기화)
  - tools/select-tests.ps1:72-77 (TrackLookPreview.cs 전용 규칙 1줄 추가)
  - docs/HANDOFF.md (Track Tour 2단계 완료 반영)
새로 만들 것:
  1. 목적: TrackLook 하늘·방향광·앰비언트·안개를 임시 적용하고 예외·씬 저장·리로드·Play 진입·씬 전환 시 원복하기 위해
     경로: Assets/_Project/Scripts/Editor/ChainRush/TrackLookPreview.cs
     형태: static class + IDisposable 스코프 (namespace ProtoHarness.Editor.ChainRush)
검증 방법:
  1) Unity 에디터 컴파일(Tundra build success) + Console 에러 0 확인
  2) EditMode 전체 실행 + tools/test-runs.ps1 -Record (기존 테스트 회귀 0)
  3) tools/select-tests.ps1 실행 확인(TrackLookPreview.cs·TrackTourWindow.cs 가 PlayMode 0건·지문 없음으로 판정되는지)
  4) 에디터 실측:
     - ChainRushTrackPalmCoast.unity·ChainRushTrackStadium.unity 에서 Track Tour 로 Look 켜기/끄기 →
       원복 후 RenderSettings·임시 방향광 잔존 0·씬 dirty 미오염 확인, 창 닫기·씬 전환·Play 진입·컴파일 리로드 시 자동 원복 확인
     - 일회용 씬에서 무관한 편집 후 미리보기 ON 상태로 저장·재오픈했을 때 원래 조명·안개·방향광 상태가 보존되고 무관한 편집만 유지되며 TrackTourWindow 토글 UI 가 OFF 로 동기화되는지 확인
     - BeginScope/Apply 에서 첫 씬 상태 변경 뒤 실패를 주입했을 때 원래 상태로 즉시 원복되고 임시 오브젝트 잔존 0·재시도가 가능한지 확인
  5) 최종 diff 기준 Tier 1 ④·⑤ 리뷰(unity-reviewer 1회 + Codex adversarial-review)
안 하는 것:  다각도 PNG 캡처 창/유틸(Phase B), TrackLook.cs 스키마 변경, 씬·프리팹·TrackLook_*.asset 수정 및 저장, Editor 테스트 asmdef 신설
```

### Phase B 초안 — 다각도 PNG 렌더 캡처 도구 (agy 시각 검수 · 아트 후속 Phase 2 공용)

```text
목표:        TrackLook 적용 상태에서 트랙 중심선·오브젝트/프리팹을 다각도 PNG 로 저장하는 창 없는 공용 API 와 에디터 창을 추가한다.
건드릴 것:
  - tools/select-tests.ps1:72-77,95-97 (LookPreviewCapture.cs·LookCaptureWindow.cs·LookCaptureMath.cs 전용 규칙 추가)
  - docs/HANDOFF.md (Look 렌더 캡처 완료 반영)
새로 만들 것:
  1. 목적: 트랙 S 샘플링·바운딩 턴테이블 카메라 포즈·출력 파일명 순수 계산을 시뮬과 분리하고 EditMode 로 검증하기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/LookCaptureMath.cs
     형태: static class (namespace ProtoHarness.ChainRush.Track, 시뮬 미참조)
  2. 목적: LookCaptureMath 순수 계산 단위 테스트
     경로: Assets/_Project/Scripts/Tests/EditMode/LookCaptureMathTests.cs
     형태: NUnit EditMode TestFixture
  3. 목적: 창 없이 트랙·프리팹/FBX 를 TrackLook 적용 상태로 다각도 PNG 캡처하고 렌더러·정점 집계를 반환하기 위해 (agy 검수·FBX 도구 공용)
     경로: Assets/_Project/Scripts/Editor/ChainRush/LookPreviewCapture.cs
     형태: static class (namespace ProtoHarness.Editor.ChainRush)
  4. 목적: 다각도 PNG 렌더 캡처 UI 창 제공을 위해
     경로: Assets/_Project/Scripts/Editor/ChainRush/LookCaptureWindow.cs
     형태: EditorWindow (namespace ProtoHarness.Editor.ChainRush, 메뉴 ProtoHarness/Chain Rush/Look 렌더 캡처 (Look Capture))
검증 방법:
  1) Unity 에디터 컴파일 + Console 에러 0 확인
  2) EditMode 전체 실행(LookCaptureMathTests 포함) + tools/test-runs.ps1 -Record
  3) tools/select-tests.ps1 실행 확인(PlayMode 0건·지문 없음)
  4) 에디터 실측:
     - 트랙 모드(PALM 또는 STADIUM 2~3지점 × 4프리셋) PNG 출력·육안/이미지 확인 + RenderSettings·임시 오브젝트 원복 확인
     - 프리팹/FBX 모드(ShortcutSign.fbx 또는 기존 킷) 턴테이블 PNG 출력 + 렌더러/정점 집계 확인 + PreviewScene 잔존 0 확인
  5) 최종 diff 기준 Tier 1 ④·⑤ 리뷰(unity-reviewer 1회 + Codex adversarial-review)
안 하는 것:  FBX 복사·임포트·배치 도구 본체(PROPOSAL_ART_LIGHTING_FOLLOWUP.md Phase 2 범위), 씬·프리팹·에셋 수정 및 저장, 프로젝트 Assets/ 내부 PNG 쓰기
```
