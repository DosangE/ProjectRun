# 타이틀 오른쪽 러너 그림 · 색 전환 구현 요청서 (§3-2) — UI Phase B (U4)

> 2026-12-08 작성 (Antigravity, 비-Unity sparse worktree `docs/title-runner-proposal`, `dev` `031defd` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(T1~T3)에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:58-59`, `docs/PROPOSAL_UI_VISUAL_FIXES.md:20,62-63`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_UI_VISUAL_FIXES.md`, `docs/PROPOSAL_RUNNER_FOLLOWUP.md` (`CLAUDE.md` §2).
> 기존 자산 검색 근거 (§2): `TitleScreen.cs:21` 이 이미 `RunnerProfile[] runners` 를 직렬화하고 있고, `RunnerPage.MakePreview` (`RunnerPage.cs:52-53`)와 `RunnerPreview` (`RunnerPreview.cs:12-154`)가 3D 러너 투명 `RenderTexture` 프리뷰를 제공한다.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| T1 | 타이틀 오른쪽 러너 그림 소스 | **(a)** 기존 `RunnerPreview` (`RunnerPage.MakePreview` 패턴, `runners[i].Look` 기반 투명 `RenderTexture`, 960² MSAA 4x) 재사용 — `.unity` 씬·에셋 추가 0 · **(b)** 기존 `T_RunnerNightAtlas.png` (셀당 320×400) 확대 출력 — 별도 직렬화 필드 추가(`ChainRushTitle.unity` 수정 필요) | **(a)** `TitleScreen.cs:21` 이 이미 5인 `RunnerProfile` 을 갖고 있어 씬 수정 없이 고해상도 3D 프리뷰를 바로 띄울 수 있고, 로비 러너 선택 화면과 화질·외형이 완전히 일치한다. `T_RunnerNightAtlas` 는 셀이 320×400 이라 타이틀 우측 대형 배치 시 흐려진다 |
| T2 | 러너·색 전환 방식 | **(a)** **자동 쇼케이스 순환** — 진입 시 마지막 플레이 러너(없으면 0번)로 시작해 일정 시간(예: 5초) 유지 후 다음 러너로 부드럽게 전환(배경 3색 `Color.Lerp` + 러너 페이드 0.35초), `←`/`→` 키로 즉시 넘기기 허용 · **(b)** **정적 표시** — 마지막 플레이 러너만 고정 표시(전환 없음) · **(c)** **진입 1회 연출** — 첫 러너에서 마지막 플레이 러너로 1회 전환 후 고정 | **(a)** 진입 첫 프레임은 마지막 플레이 러너와 그 3색으로 시작해 기존 타이틀 테스트 2건(`ChainRushFlowTests.cs:133,152`) 계약을 그대로 지키면서, 타이틀에서 5인 러너와 팔레트를 자연스럽게 보여 줄 수 있다 |
| T3 | 타이틀에서 순환/전환한 러너를 로비 선택에 반영하나 | **(a)** **반영 안 함 (표시 전용)** — 타이틀 전환은 시각 쇼케이스만 하고, 로비 진입 시 기존처럼 저장된 마지막 플레이 러너를 연다 · **(b)** **반영함** — 타이틀에서 보고 있던 러너로 로비를 연다 | **(a)** `Title_NothingStored_ListsTheLobbysRunnersAndShowsItsFirst` (`ChainRushFlowTests.cs:152-165`)가 타이틀과 로비의 초기 선택 일치를 검증하고 있고, 사용자가 의도치 않게 자동 순환 타이밍에 Enter 를 눌러 러너가 바뀌는 혼란을 막는다 |

---

## 1. 지금 코드가 하는 일 (근거)

1. **타이틀 화면 (`R/Flow/TitleScreen.cs`)**
   - `:12-14`: 오른쪽 중앙은 러너 아트가 정해질 때까지 비워 두었고, 배경 3색은 마지막 실행 러너(미저장 시 0번)의 로비 색을 쓴다.
   - `:21`: `[SerializeField] private RunnerProfile[] runners;` 로 로비와 동일한 5인 `RunnerProfile` 목록을 이미 보유한다.
   - `:40-45,84-88`: `Awake()` 에서 `LobbyMenu.LastRunnerIndex(runners, LobbyMenu.DefaultSettings ?? GameSettings.Player, this)` 로 초기 `runner` 를 고르고 `stripe`·`innerStripe`·`accent`·`palette` 를 1회 설정한다.
   - `:51-56`: 공개 읽기 프로퍼티 `Runner`, `BackdropStripe`, `BackdropInnerStripe`, `Accent` 를 테스트가 직접 단언한다.
   - `:119-120`: `accentTitle` (`"RUSH"`) 스타일 색이 `InitializeStyles()` 에서 초기 `accent` 로 1회 고정된다 — 색 전환 시 매 프레임 `accentTitle.normal.textColor` 와 `palette` 갱신이 필요하다.
   - `:150-191`: 1600×900 캔버스 기준 왼쪽(`x = 64..947`)에 로고·체커·시작 버튼을 배치하고, 오른쪽(`x ≈ 960..1540, y ≈ 120..820`)은 우측 상단 버전 태그(`width - 324, 40, 260, 44`, `:165`) 아래가 비어 있다.
   - `:193-197`: `OnDestroy()` 에서 동적 폰트 2개를 해제한다. `RunnerPreview` 를 도입하면 여기서 `preview?.Release()` (`RunnerPreview.cs:154`)를 함께 호출해야 `RenderTexture` 와 임시 스테이지 오브젝트 누수를 막는다.

2. **러너 프리뷰 (`R/Flow/RunnerPreview.cs`, `R/Flow/Lobby/RunnerPage.cs`)**
   - `RunnerPage.MakePreview(GameObject[] looks)` (`RunnerPage.cs:52-53`): `RunnerPreview` 를 생성하는 공용 팩토리.
   - `RunnerPreview` (`RunnerPreview.cs:36,122,129,134,144,154`): 생성자 `(looks, width, height, background)`, `Texture`, `HasModel(int)`, `Show(int)`, `Hide()`, `Release()` 를 이미 제공한다. 로비와 동일하게 투명 배경(`Color.clear`)으로 생성해 `GUI.DrawTexture(..., ScaleMode.StretchToFill, true)` (`RunnerPage.cs:125`)로 그릴 수 있다.

3. **기존 회귀 테스트 (`T/ChainRushFlowTests.cs:133-169`, `tools/select-tests.ps1:95`)**
   - `Title_AfterOmegaWasLaunched_DrawsInOmegasThreeLobbyColors` (`:133-147`): `OMEGA` 저장 후 로드 직후 `title.Runner`, `BackdropStripe`, `BackdropInnerStripe`, `Accent` 가 `OMEGA` 의 3색과 정확히 같음을 단언.
   - `Title_NothingStored_ListsTheLobbysRunnersAndShowsItsFirst` (`:152-170`): 저장 없을 때 타이틀과 로비의 `runners` 배열과 초기 선택(`0`) 일치를 단언.
   - `tools/select-tests.ps1:95`: `TitleScreen.cs` 변경 시 `ChainRushBotRaceTests` + `ChainRushFlowTests.Title_*`·`Lobby_*`·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn` 을 선택(`Fingerprint = $false`).

---

## 2. 상세 설계 (T1=(a), T2=(a), T3=(a) 권고안 기준)

1. **우측 러너 프리뷰 배치 (`R/Flow/TitleScreen.cs`)**
   - `Awake()` 에서 `runners[i].Look` 배열을 모아 `RunnerPage.MakePreview(looks)` (실패 시 `LobbyMenu.cs:147-157` 과 동일하게 `Debug.LogException` 후 `enabled = false`)를 생성하고, 초기 러너 인덱스로 `preview.Show(currentIndex)` 를 호출한다.
   - `OnGUI()` 에서 우측 중앙 빈 영역(예: 1600×900 캔버스 기준 `width - 660, 120, 580, 700` 범위 — 16:9 및 와이드 비율에서 버전 태그 `:165` 및 좌측 로고와 겹치지 않게 `Mathf.Max` 로 좌측 경계 보호)에 `preview.HasModel(currentIndex)` 확인 후 정사각형 텍스처(960²) 비율을 유지하도록 **`ScaleMode.ScaleToFit`**(또는 영역 중앙의 정사각형 사각형 `580×580`)으로 `GUI.DrawTexture` 를 호출한다(`StretchToFill` 을 비정사각형에 쓰면 종횡비가 왜곡된다).
   - `OnDestroy()` 에서 `preview?.Release()` 호출을 보장한다.

2. **러너·색 부드러운 전환 (`R/Flow/TitleScreen.cs`)**
   - 상태: `currentIndex` (초기값 = 마지막 플레이 러너 인덱스), `dwellTimer`, `transition` (0~1), `fromStripe`/`fromInner`/`fromAccent` → 목표 러너 3색.
   - **초기 상태 불변**: `Awake()` 직후에는 전환이 진행 중이 아니며(`transition = 1`), `Runner`·`BackdropStripe`·`BackdropInnerStripe`·`Accent` 가 초기 러너의 정확한 3색을 반환한다(기존 테스트 2건 100% 호환).
   - **순환 규칙**: `Update()` 에서 `Time.unscaledDeltaTime` 으로 `dwellTimer` 를 누적해 `DwellSeconds` (예: `5f`) 도달 시 또는 `←`/`→` 키 입력 시 다음/이전 러너로 전환을 시작한다(`runners.Length <= 1` 이면 순환 안 함).
   - **색·알파 보간 (할당 0)**: `TransitionSeconds` (예: `0.35f`) 동안 `Color.Lerp` 로 `stripe`·`innerStripe`·`accent` 를 보간하고, `Awake()` 에서 1회 만든 `palette` 에 **`palette.SetAccent(accent)`** (`LobbyView.cs:179`, `CreateBrightPalette` 재할당 금지 — `CLAUDE.md:53`)와 `accentTitle.normal.textColor = accent` 를 갱신한다. 러너 텍스처는 전환 전반부에 페이드 아웃 → 중점에서 `preview.Show(nextIndex)` → 후반부에 페이드 인(또는 알파 조절)으로 교체해 단일 `RenderTexture` 로도 끊김 없이 전환한다.
   - **테스트 가능한 공개/내부 진입점**: 전환 진행을 PlayMode 테스트에서 기다림 없이 검증할 수 있도록 `SelectRunner(int index)` 또는 `AdvanceShowcase(float dt)` 메서드를 제공한다.

3. **시각 확인 항목**
   - 1600×900 및 16:9 / 16:10 비율에서 우측 러너가 `"RUSH"` 로고, 체커 밴드, 우측 상단 버전 태그와 겹치지 않는지 확인.
   - 5인 러너 전환 시 `ALPHA`~`OMEGA` 의 3색(특히 `OMEGA` 의 붉은 `innerStripe`)과 러너 실루엣 대비 확인.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/CROSS-REVIEW.md:34-39,92`)**: 최종 `dev...HEAD` diff 에 **Tier 1 부터 위에서 아래로 처음 맞는 행 하나**를 적용하고, 구현 계열별 독립 검토자를 따른다.
  - **Tier 1**: 기존 테스트 단언 수정·삭제(⑤) 등 고위험 조건에 해당 → `unity-reviewer` 1회 + 독립 검토(`구현: claude` → `codex`, `구현: antigravity` → `codex` + `claude` 필수).
  - **Tier 2**: `Flow/**` 합산 **> 100줄** → `구현: claude` 면 `unity-reviewer` 1회 + `codex`, `구현: antigravity` 면 체크리스트 초점 `codex` 1회.
  - **Tier 3**: Tier 1·2 밖이고 타 계열(`antigravity`·`codex`) 비소규모(> 30줄·새 파일·공개 시그니처 변경) → `구현: antigravity` 면 체크리스트 초점 `codex` 1회, `구현: codex` 면 `claude`.
  - **Tier 4**: 그 밖 → `구현: claude` 면 메인 체크리스트 대조 + `codex`, `구현: antigravity` 면 체크리스트 초점 `codex` 1회.
- **리소스 누수 위험**: `RunnerPreview` 는 `RenderTexture` 와 임시 씬 스테이지를 생성한다(`RunnerPreview.cs:36-100`). `OnDestroy()` 에서 `preview?.Release()` 를 누락하면 씬 전환(타이틀 → 로비) 및 PlayMode 반복 실행 시 `RenderTexture` 가 누수된다.
- **시뮬 무변경**: `TitleScreen.cs` 는 시뮬이 읽지 않는다(`tools/select-tests.ps1:95`, 서킷 지문 `0x1E5504DE6FBF58B6` 무영향).
- **금지선 (§0)**: `ChainRushTitle.unity` YAML 텍스트 직접 수정 금지(T1=(a) 기준 씬 수정 자체가 필요 없음).
- **작업 공간**: Unity PlayMode 테스트·시각 캡처 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/WORKTREE.md` §9-4).

---

## 4. 합의 요청 (§3-2)

```text
목표:        타이틀 화면 오른쪽 중앙에 3D 러너 프리뷰(RunnerPreview)를 표시하고,
             마지막 플레이 러너로 시작해 5인 러너와 로비 3색을 부드럽게 순환·전환한다(T1~T3=(a) 기준).
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/TitleScreen.cs:12-199
      (RunnerPreview 생성·우측 배치·OnDestroy Release, 자동 쇼케이스·←/→ 전환·3색 Color.Lerp 및
       accentTitle/palette 동적 갱신, 테스트용 전환 진입점 추가)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushFlowTests.cs:133-170
      (기존 Title_ 테스트 2건 유지 + AdvanceShowcase 시간 진행으로 입력 없는 자동 순환 시작·중간 보간 색/페이드 알파 검증·전환 완료 3색·←/→ 수동 전환·로비 진입 시 저장 러너 유지 검증 추가)
새로 만들 것: 없음
검증 방법 (§4-3, §4-4):
  1) 컴파일: Unity MCP AssetDatabase.Refresh → Editor.log Tundra build success + Console Error 0 원문
  2) EditMode: RunnerPreviewTests 통과
  3) PlayMode (tools/select-tests.ps1:95 기준):
     ChainRushFlowTests.Title_* · Lobby_* · Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn,
     ChainRushBotRaceTests (매 실행 tools/test-runs.ps1 -Record + XML 값 보고)
  4) 시각 확인: 타이틀 진입(초기 러너)·전환 중간 프레임(색 보간/페이드)·전환 완료 러너별(ALPHA·OMEGA 등) 스크린샷 캡처로
     로고/버전 태그 겹침 없음·종횡비 유지·색 대비·페이드 전환 확인
  5) 리뷰: 최종 diff 기준 Tier 1~4 첫 일치 행 판정 + CROSS-REVIEW.md §7-6 독립 검토
안 하는 것:  ChainRushTitle.unity 씬 수정, T_RunnerNightAtlas 변경, 로비 선택 러너 자동 덮어쓰기(T3-a),
             시뮬·에셋 변경
```
