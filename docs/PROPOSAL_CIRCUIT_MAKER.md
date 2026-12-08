# 서킷 제작기 구현 요청서 (§3-2) — 1단계 공용 포맷 · 자동 닫힘 · 에디터 시각 도구

> 2026-11-30 작성 (Antigravity, 비-Unity sparse worktree `docs/circuit-maker-proposal`).
> **2026-12-08 코드 대조·드리프트 반영 (Antigravity, `dev` `77a3e57`, `docs/proposals-sync`)**: `ChainRushCircuit.unity` 앵커 풀 크기(`4`개) 실증 확정, 서킷 지문(`0x1E5504DE6FBF58B6`), `Centerline.cs` (`HeightOn`)·`RaceAssembler.cs`·`ChainRushHud.cs` (`StartCountdown`)·`tools/select-tests.ps1` 줄 번호, `docs/RULES/CROSS-REVIEW.md` 경로를 반영했다.
> **확정 (2026-11-30)**: D1~D6 "전부 추천", Q1~Q3 "ㅇㅇ 추천대로"(모두 **(a)**). **이 문서 병합만으로는 코드 구현 승인이 아니다** — 1단계 코드 구현 착수 시 3절 합의 요청서에 대한 명시적 구현 승인("ㄱㄱ" 등)을 받는다.
> 사전 조사 원본: `docs/HANDOFF.md:115-116` (`circuit-maker-ask1`, 2026-11-30).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_MP2_REMAINING.md` (`CLAUDE.md` §2).
> 기존 자산 검색 근거 (§2): 메인 트리(`6e57767`)에서 `git grep -l "EditorWindow\|CustomEditor\|TrackCodec\|TrackClosureSolver\|TrackHash" 6e57767 -- Assets/_Project/Scripts/` 를 실행해 **0건**임을 확인했다(첫 사례). 기존 직렬화 코덱은 이진 포맷 3종(`R/Control/TickInputCodec.cs`, `R/Control/InputLogFile.cs`, `Assets/_Project/Scripts/Runtime/Net/SimSnapshotCodec.cs`)뿐이며 JSON 텍스트 코덱은 첫 사례다. 런타임 `Track/` 네임스페이스는 `TrackDefinition.cs:5`·`Centerline.cs:5`·`SeedHash.cs:1` 의 `ProtoHarness.ChainRush.Track` 을 대조했다.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`. 줄 번호는 `dev` `77a3e57` 기준이다.

---

## 0. 확정된 방향과 1단계 세부 경계 결정

### 0-1. 확정된 방향 (2026-11-30 사용자 "전부 추천")

| # | 항목 | 확정 내용 |
|---|---|---|
| D1 | 형태 | **2단계 하이브리드** — 1단계: 공용 포맷(JSON + 내용 해시)·자동 닫힘 솔버·에디터 시각 도구. 2단계: 인게임 제작기 확장(1단계 검증 뒤 결정) |
| D2 | 편집 · 닫힘 | **조각 순차 조립 + 자동 닫힘 보조**(직선·원호 해석적 연결, 기존 5트랙 `TrackDefinition` 열기 가능, 필요 시 `PalmCoast` 식 다각형 꼭짓점→세그먼트 마법사) |
| D3 | 장식 · 분위기 | 1차는 장식 씬 없이(`EnvironmentScene = ""`) 기존 5개 `TrackLook` 프리셋(노면·벽·차선·하늘·조명) 중 선택 |
| D4 | 봇전 · 완주 검증 | 타임어택 시주행은 `TryValidate` 통과 후 바로 허용. **확정 저장·봇전 등록**은 작성자 1회 완주 또는 봇 1랩 시뮬 통과를 관문으로 둠 |
| D5 | 기록 · 고스트 | 커스텀 트랙은 **`트랙 ID + 내용 해시`** 를 키로 삼아 트랙 수정 시 새 기록·고스트로 자동 분리 |
| D6 | 1차 기능 범위 | **핵심 요소만** — 직선·원호·경사·폭·틈·부스트존·킥커·봉·앵커·체크포인트·랩 수·편도 토글 (`Shortcut`·`Bay`·`StraightDeck`·`OpenEdge` 는 2차 분리) |

### 0-2. 1단계 세부 경계 결정 (2026-11-30 사용자 "ㅇㅇ 추천대로" — 모두 (a) 확정)

| # | 질문 | 선택지 | 확정 |
|---|---|---|---|
| Q1 | 1단계에 로비 동적 트랙 목록까지 넣나 | **(a)** 1단계는 공용 코어 + 에디터 도구 + 에디터 원클릭 시주행/완주 검증까지만. 로비 동적 목록과 `persistentDataPath/Tracks/` 파일 로드는 2단계에 둔다 · **(b)** 1단계부터 `persistentDataPath/Tracks/` 로드와 로비 `TrackPage` 동적 항목까지 같이 넣는다 | **(a) 확정**. 1단계에서 기존 로비 씬·`LobbyMenu`·`TrackPage`·`persistentDataPath` 파일 저장소를 건드리지 않고 코어와 에디터 도구를 먼저 검증한다 |
| Q2 | 앞 조각 길이를 바꿀 때 뒤 `Anchor`·`Pole` 의 절대 `S` 처리는 | **(a)** `TrackDefinition` 의 절대 `S` 스키마는 그대로 두고, 에디터 도구에 **"앞 조각 길이 변경 시 뒤 요소 `S` 연동 이동"** 토글을 둔다 · **(b)** `TrackDefinition` 자체에 조각-상대 좌표(`segmentIndex + localS`)를 새로 도입한다 | **(a) 확정**. 기존 5트랙 에셋·`TryValidate`·서킷 지문에 손대지 않으면서 편집 불편만 없앤다 |
| Q3 | 내장 5트랙 에셋을 에디터 창에서 열었을 때 저장 보호 | **(a)** `Circuit_(Stadium\|Skyway\|FingerLanes\|PalmCoast\|SummitDrop).asset` 은 내장 트랙 경고를 띄우고, 기본 저장을 **사본(새 에셋 / JSON) 저장**으로 둔다(덮어쓰기는 명시적 확인 시에만) · **(b)** 일반 에셋과 구분 없이 바로 덮어쓴다 | **(a) 확정**. 내장 5트랙을 덮어쓰면 장식 빌더의 하드코딩 `S` 와 서킷 지문 테스트가 깨진다 |

---

## 1. 지금 코드가 하는 일 (근거)

1. **트랙 정의와 검증** (`R/Track/TrackDefinition.cs`)
   - 주요 상수(`:18-30`): `MinRadius = 20`, `MinGapRunway = 15`, `MaxGrade = 0.2`, `MinHalfWidth = 3`, `MaxHalfWidth = 20`, `MaxWidthChange = 0.25`, `MinPoleReach = 2`, `MaxPoleReach = 40`, `MaxLaunch = 0.5`.
   - 폭 상한 구분: 트랙 기본 반폭 `roadHalfWidth` 는 `[3, 12]` m (`:550`) 이고, 개별 조각의 끝 반폭 `EndHalfWidth` 는 `0`(기본 반폭 유지) 또는 `[MinHalfWidth(3), MaxHalfWidth(20)]` m (`:21-22,554`) 이다.
   - `Segment` (`:42-91`): `Straight`, `Gap`, `Arc`, `Kicker`, `BoostStraight` 5종 팩토리. 호 길이는 `radius * Mathf.Abs(degrees) * Mathf.Deg2Rad` (`:84`).
   - 1차 대상 부가 요소: `Anchor(s, offset, height)` (`:95-111`), `Pole(s, offset, reach)` (`:116-132`), `checkpointFractions` (`:278`), `startSlots` (`:280`), `lapCount` (`:281`), `openCourse` (`:282`), `finishRunout` (`:284`), `startRunway` (`:286`), `roadHalfWidth` (`:287`), `roadThickness` (`:288`).
   - 2차 분리 요소: `Shortcut` (`:138-161`), `OpenEdge` (`:165-181`), `Bay` (`:188-254`).
   - 런타임 생성 팩토리는 현재 `Ring` (`:293-305`) 과 `OpenCourse` (`:309-326`) 둘뿐이며, 전체 필드를 받는 범용 팩토리가 없다.
   - `TryValidate` (`:503-609`): 조각 ≥ 2, 랩 ≥ 100 m, `lapCount` ∈ [1, 20], `roadHalfWidth` ∈ [3, 12] m, 틈 전후 평탄 직선 각 15 m, 앵커는 틈 위·높이 ≥ 1 m·도로 폭 내, 봉은 도로 폭 내·reach ∈ [2, 40], 닫힌 루프는 `Centerline.TryClose` 통과.

2. **중심선 닫힘과 종단 곡선** (`R/Track/Centerline.cs`)
   - `S` 와 조각 축·길이(`piece.Length`)는 **수평 투영 길이**이고, `y` 높이만 종단 곡선으로 적분된다(`:14,175,182`).
   - `TryClose` (`:208-245`): 수평 오차 ≤ 0.5 m, 높이 오차 ≤ 0.1 m, 방위 오차 ≤ 1°, 끝 경사 `|endGrade| <= 0.001`.
   - 높이 적분(`HeightOn` `:670-676`): 각 조각의 높이 변화량은
     $$\Delta y = g_{\text{start}} L + \frac{g_{\text{end}} - g_{\text{start}}}{2} L = \frac{g_{\text{start}} + g_{\text{end}}}{2} L$$
     이다.

3. **해시 · 출발 격자 · 앵커 풀**
   - `R/Track/SeedHash.cs:13-22`: `SplitMix64(ulong)` 64비트 결정적 해시가 이미 `ProtoHarness.Runtime` 에 있다.
   - `R/Race/StartGrid.cs:15-50`: 4인 출발 격자는 `S ∈ [-12, 4]` 구간의 최소 반폭에서 `(width - 0.38 - 0.6) * 2 / 3 >= 1.2` (`width >= 2.78 m`) 를 요구한다. `TryValidate` 의 최소 반폭 `3.0 m` 를 통과하면 4인은 들어가지만, 8인 및 상수 변경 대비 제작기 검증에서도 `StartGrid.Slot(def, 4, 0)` 호출 가능 여부를 직접 확인한다.
   - `R/Race/CircuitRace.cs:22,64,230-234`: 씬의 고정 `anchors` 풀보다 `definition.Anchors.Count` 가 크면 `LogError` 후 비활성화된다. `ChainRushCircuit.unity` 의 실제 풀 크기는 **`4`개**임을 YAML grep 으로 확인했다(`ChainRushCircuit.unity:1680-1684` `GrappleController`, `:1840-1844` `CircuitRace`) — 제작기 경고 상한을 `4` 로 둔다.

4. **기록 · 고스트 키 계약 및 시주행 저장 차단** (`R/Flow/BestRecords.cs`, `R/Flow/GhostFiles.cs`, `R/Flow/RaceSetup.cs`, `R/Flow/RaceAssembler.cs`, `R/Flow/Lobby/TrackPage.cs`)
   - 기록 키와 고스트 파일명 모두 `setup.Track.name` 을 쓴다(`RaceAssembler.cs:470,520`, `TrackPage.cs:80`, `BestRecords.cs:65-70`, `GhostFiles.cs:55-61`).
   - `GhostFiles.PathOf` (`:58`) 는 `Path.GetInvalidFileNameChars()` 가 들어 있으면 `ArgumentException` 을 던진다.
   - 일반 `RaceLaunch.Request(new RaceSetup(...))` 경로는 `RaceMode.TimeAttack` 완주 시 무조건 `BestRecords.Player` 와 `GhostFiles.Player` (`persistentDataPath/Ghosts`) 에 저장한다(`RaceAssembler.cs:38-39,158,233,507,517-536`). 에디터 시주행이 이 경로를 그대로 타면 개발 PC 의 `PlayerPrefs` 와 `persistentDataPath/Ghosts` 에 임시 커스텀 기록·고스트가 계속 쌓이고 Q1(a) 경계와 충돌하므로, `RaceSetup` 에 `keepRecord = true` (기본값 `true`) 옵션을 두어 시주행 시 기록·고스트 로드와 저장을 끈다.

5. **에디터 저장 헬퍼 · 네임스페이스 · 테스트 선택기**
   - `Ed/ChainRush/ChainRushCircuitSceneBuilder.cs:8`: 에디터 스크립트 네임스페이스는 `ProtoHarness.Editor.ChainRush` 다.
   - `Ed/ChainRush/ChainRushCircuitSceneBuilder.cs:208-314`: `SaveTrack` 이 임시 인스턴스 생성 → `TryValidate` → 기존 GUID 보존 덮어쓰기를 수행한다. 단 `:234` 에서 `anchors.arraySize = 0` 으로 고정해 그래플 앵커를 저장하지 못한다.
   - `tools/select-tests.ps1:52,63-69,83-84`: `Editor/` 기본 규칙은 `All` (`:69`) 이고, `Track/` 는 `TrackDefinition.cs` (`:83`) 및 일반 `Track/` (`:84`, 2026-12-06 `LapCounter.cs` `:82` 추가로 +1 이동) 이다. 새 파일 규칙은 각각 `:69` 와 `:84` 보다 위에 배치해야 한다.

---

## 2. 1단계 상세 설계

### 2-1. 공용 데이터 모델 · JSON 코덱 · 내용 해시 (`R/Track/`, namespace `ProtoHarness.ChainRush.Track`)

1. **`TrackData.cs`** (`[Serializable]` class, `FormatVersion = 1`)
   - 메타데이터: `formatVersion`, `id` (`[a-zA-Z0-9_-]{1,40}`), `title`, `lookPreset` (기존 `TrackLook` 에셋 이름 또는 `""`), `authorVerified` (bool), `verifiedHash` (16자리 소문자 16진수 또는 `""`).
   - 시뮬 본문(D6 1차 범위): `openCourse`, `lapCount`, `roadHalfWidth`, `roadThickness`, `finishRunout`, `startRunway`, `checkpointFractions[]`, `startSlots[]`, `segments[]`, `anchors[]`, `poles[]`.
   - 2차 호환 보존 필드: `shortcuts[]`, `bays[]`, `openEdges[]` 는 스키마 v1 에 포함해 기존 5트랙을 JSON 으로 내보냈다 다시 읽을 때 손실이 없게 하되, 1차 에디터 UI 에서는 편집하지 않는다(읽기 전용 개수만 표시).
   - **`JsonUtility` 누락 필드 감시값 초기화 (§5)**: JSON 에서 필드가 빠져도 조용히 유효 기본값으로 통과하지 않도록 `TrackData` 생성자 기본값을 모두 유효 범위 밖 감시값(`formatVersion = 0`, `lapCount = 0`, `roadHalfWidth = 0f`, `roadThickness = 0f`, `finishRunout = -1f`, `startRunway = -1f`, 배열은 `null`)으로 둔다. `-1f`·`0` 같은 감시값과 누락 필드는 `TryValidate` 에만 기대지 않고 `ParseJson` 에서 직접 거부한다(초안 경로에서도 누락 필드 거부). `JsonUtility` 가 누락 배열을 `null` 대신 빈 배열로 채우는지는 **확인 못 함** — EditMode 감시값 테스트에 배열 누락 JSON 사례를 넣어 실측하고, 빈 배열로 채워지면 별도 버전/필수 키 검사로 보완한다. 조각 필드는 enum 정수 대신 기존 `TrackDefinition.Segment` 와 같은 원시 필드(`length`, `radius`, `degrees`, `endGrade`, `endHalfWidth`, `gap`, `launch`, `boostZone`, `boostAt`)를 그대로 직렬화해 enum 정수 호환 문제를 피한다.

2. **`TrackHash.cs`** (`static class`)
   - `SeedHash.SplitMix64` (`R/Track/SeedHash.cs:13`) 기반 64비트 내용 해시(`Compute(TrackData)` / `Compute(TrackDefinition)`).
   - 해시 대상은 **시뮬에 영향을 주는 필드만**(조각·앵커·봉·지름길·베이·열린 가장자리·체크포인트·출발 슬롯·랩 수·편도·런아웃·런웨이·도로 폭/두께). 표시용 `title`·`lookPreset`·`authorVerified`·`verifiedHash` 는 제외한다.
   - float 는 `-0f → +0f` 정규화 뒤 `BitConverter.SingleToInt32Bits` 로 넣어 플랫폼·로케일 차이를 배제한다.
   - **영구 키 계약 고정**: `CustomKey(string id, ulong hash)` → `"Custom_" + id + "_" + hash.ToString("x16")` (**64비트 전체 16자리 소문자 16진수 고정**). `id` 허용 형식 `[a-zA-Z0-9_-]{1,40}` 기준 키 최대 길이 **64자**(`7 + 40 + 1 + 16`). 형식 위반 시 `ArgumentException`.

3. **`TrackCodec.cs`** (`static class`)
   - Unity 내장 `JsonUtility` 사용(`Packages/manifest.json:28` `com.unity.modules.jsonserialize`, 패키지 추가 0).
   - **파싱 검증과 트랙 검증의 API 분리**:
     - `ParseJson(string json)` → `TrackData`: **형식·구조 검증만** 수행한다(빈 문자열, `formatVersion != 1`, `id` 형식 위반, null 배열, 모든 float 의 NaN/Infinity 거부 — 실패 시 `InvalidDataException` 또는 `ArgumentException`). `TryValidate` 는 호출하지 않는다. **사용처**: 에디터 `SessionState` 임시 복원, 미완성 초안(draft) JSON 열기.
     - `FromJson(string json, string runtimeName = null)` → `TrackDefinition`: `ParseJson` 뒤 `TrackDefinition.FromData` (`TryValidate` 통과 필수)를 호출한다. **사용처**: 확정 JSON 검증·시주행·2단계 런타임 로드.
     - `ToJson(TrackData data, bool prettyPrint = true)` / `FromDefinition(TrackDefinition def, string id, string title, string lookPreset = "")`.
   - **결정성 왕복 조건**: 기존 5트랙과 경계 float 값을 `FromDefinition → ToJson → ParseJson → TrackDefinition.FromData` 로 왕복했을 때 `TrackHash` 비트 일치를 EditMode 테스트로 실증한다. `JsonUtility` 가 float 말단 1 ULP 를 바꾸는 사례가 실측되면 구현을 멈추고 대응(소수 양자화 또는 정수 비트 필드)을 보고한다(`CLAUDE.md` §3-3).

4. **`TrackDefinition.FromData(TrackData data, string runtimeName = null)`** (`R/Track/TrackDefinition.cs` 에 추가)
   - 기존 `Ring`·`OpenCourse` (`:293-326`) 와 같은 규약: `CreateInstance<TrackDefinition>()`, 필드 복사, `name = runtimeName ?? TrackHash.CustomKey(data.Id, TrackHash.Compute(data))`, `TryValidate` 실패 시 `Destroy`/`DestroyImmediate` 후 `ArgumentException`.

### 2-2. 루프 자동 닫힘 솔버 (`R/Track/TrackClosureSolver.cs`, namespace `ProtoHarness.ChainRush.Track`)

- **입력**: 현재 열린 세그먼트 목록의 끝 상태(끝점 `end`, 끝 방위 `endYaw`, 끝 경사 `endGrade`, 끝 반폭 `endHalfWidth`) → 출발선(`Vector3.zero`, yaw `0`, grade `0`, `roadHalfWidth`), 최소 반지름 `minRadius >= TrackDefinition.MinRadius (20 m)`.
- **수평 닫힘**:
  - `Centerline` 의 `piece.Length` 가 곧 수평 투영 길이(`Centerline.cs:14,175,182`)이므로, 2D 평면에서 Dubins 6종(CSC: `LSL`·`RSR`·`LSR`·`RSL`, CCC: `RLR`·`LRL`)을 해석적으로 계산한다.
  - 각 원호의 회전각이 `180°` 를 넘으면 `TrackDefinition.cs:530` 제한에 맞춰 같은 반지름 원호 2개로 분할한다.
  - 길이 `<= 1e-3 m` 또는 각도 `<= 1e-3°` 인 퇴화 조각은 제거하고, `Centerline.TryClose` 를 실제로 통과하는 후보 중 총 길이가 가장 짧은 해를 고른다.
- **수직 닫힘(높이 + 경사)**:
  - 닫힘 조각 $n$ 개(총 수평 길이 $L_1, \dots, L_n$) 위에서 시작 경사 $g_0 = \text{endGrade}$, 끝 경사 $g_n = 0$, 필요한 높이 변화 $\Delta y = -\text{end.y}$ 를 맞춘다.
  - $n = 1$ 이면 $\Delta y = \frac{g_0}{2} L_1$ 이 맞을 때만 통과(안 맞으면 2분할).
  - $n \ge 2$ 이면 **모든 내부 경계 경사를 단일 스칼라 $g_m$ 으로 같게 둔다.** 그러면 `Centerline.HeightOn` 적분식은 미지수 $g_m$ 하나짜리 선형 방정식이 된다:
    $$\Delta y = \frac{g_0 + g_m}{2} L_1 + \sum_{k=2}^{n-1} g_m L_k + \frac{g_m + 0}{2} L_n = \frac{g_0}{2} L_1 + g_m \left(\frac{L_1}{2} + \sum_{k=2}^{n-1} L_k + \frac{L_n}{2}\right)$$
    여기서 유일해 $g_m$ 을 구하고, $|g_m| > \text{TrackDefinition.MaxGrade} (0.2)$ 이면 억지 보정하지 않고 `false` + 사유("높이 차이를 20% 경사 안에 메울 수 없습니다")를 반환한다(§5).
- **폭 닫힘**: 끝 반폭과 `roadHalfWidth` 차이를 닫힘 총 길이로 나누어 `MaxWidthChange (0.25/m)` 를 넘으면 실패 사유를 반환하고, 범위 안이면 닫힘 조각들에 길이 비례로 선형 배분한다.
- **검증 경고 (차단하지 않고 보고)**:
  - 닫힘 경로가 기존 조각과 같은 높이(`|Δy| < 4 m`)에서 수평 교차하는지 샘플링해 경고한다.
  - 출발선 직전 12 m(`S ∈ [-12, 0]`, `StartGrid` 격자 영역)에 급경사나 원호가 걸리면 경고한다.
- **다각형 꼭짓점 마법사(D2 보조)**: `TryFromPolygon(IReadOnlyList<Vector2> vertices, IReadOnlyList<float> radii, out Segment[] segments, out string error)` — `PalmCoastSegments` (`ChainRushCircuitSceneBuilder.cs:481-501`) 의 꼭짓점+탄젠트 필렛 변환을 일반화해, 닫힌 다각형에서 오차 0 인 초기 루프를 생성한다.

### 2-3. 에디터 시각 도구 (`Ed/ChainRush/CircuitMakerWindow.cs`, `Ed/ChainRush/CircuitScenePreview.cs`, namespace `ProtoHarness.Editor.ChainRush`)

- **첫 사례 선언 (§2)**: 프로젝트 최초의 `EditorWindow` + `SceneView.duringSceneGui` `Handles` 프리뷰 도구다. 메뉴 위치는 기존 `ProtoHarness/Chain Rush/...` (`ChainRushCircuitSceneBuilder.cs:144`) 아래 `ProtoHarness/Chain Rush/Circuit Maker` 로 맞춘다.
- **편집 · 저장 구분 (D4 · Q3)**:
  - **초안(Draft) JSON 저장·열기**: 미완성/미닫힘 상태에서도 `ToJson`/`ParseJson` 으로 저장하고 다시 열 수 있다(`authorVerified = false`).
  - **`.asset` 저장**: `TryValidate` 통과 필수(`ChainRushCircuitSceneBuilder.SaveTrack` 공용화, `anchors` 저장 포함). 내장 5트랙은 경고 + 기본 사본 저장(Q3-a). 단 `TrackDefinition` SO 에는 검증 메타 필드가 없으므로 `.asset` 저장 시 `authorVerified` 는 남지 않는다(JSON 에만 보존).
  - **확정(Verified) JSON 내보내기**: `TryValidate` 통과 + 현재 `TrackHash` 와 일치하는 완주 검증(`authorVerified && verifiedHash == currentHash`)을 만족할 때 활성화된다.
  - **조각 목록 (D6)**: Straight · Arc · Gap · Kicker · BoostStraight 추가·삽입·삭제·이동.
  - **부가 요소 (D6)**: `Anchor`·`Pole`·`Checkpoint`·`LapCount`·`OpenCourse`·`FinishRunout`·`StartRunway`·`RoadHalfWidth`. Q2(a) 의 **"조각 길이 변경 시 뒤 `S` 연동 이동"** 토글 제공.
  - **자동 닫힘 보조 (D2)**: 버튼 클릭 시 `TrackClosureSolver.TrySolve` 결과를 SceneView 에 점선 미리보기로 띄우고, 경고(교차·출발 구간)를 함께 표시한 뒤 "적용" 으로 조각 추가.
  - **실시간 검증 패널**: `TryValidate` 오류 원문, `Centerline.TryClose` 잔여 오차, `StartGrid.Slot(def, 4, 0)` 확인, 앵커 개수 vs 씬 풀 크기 경고, `TrackHash` 및 검증 상태(`미검증` / `완주 검증됨`).
  - **Look 프리셋 (D3)**: `Assets/_Project/Data/TrackLook_*.asset` 5종 중 선택(`EnvironmentScene = ""`).
- **SceneView 프리뷰 (`CircuitScenePreview.cs`)**:
  - `SceneView.duringSceneGui` 로만 그리며 씬에 임시 `GameObject` 를 만들지 않는다(`.unity` 수정 0, §0).
  - 표시 요소: 중심선, 도로 양쪽 경계선, 틈(빨강), 부스트존(초록), 킥커(주황), 코너 봉·추가 봉(노랑), 그래플 앵커(청록), 체크포인트, 닫힘 오차 벡터(흰 점선), 자동 닫힘 미리보기, 선택된 조각 하이라이트.
- **시주행 & 완주 검증 (D4) — 기록·고스트 비오염**:
  - 편집 중 상태는 `SessionState` 문자열(JSON)에 저장하고 복원 시 `TrackCodec.ParseJson` 을 써 미완성 트랙도 도메인 리로드 뒤 손실 없이 복원한다.
  - **타임어택 시주행**: `TryValidate` 통과 시 `RaceLaunch.Request(new RaceSetup(tempDef, title, "", RaceMode.TimeAttack, SpeedClass.Fast, defaultRunner, selectedLook, keepRecord: false))` 로 Play 진입한다(`keepRecord: false` 로 `PlayerPrefs`·`persistentDataPath/Ghosts` 접근 0). 작성자가 완주(`ChainRushGame.HasFinished`)하면 `authorVerified = true`, `verifiedHash = currentHash` 를 `SessionState` 에 기록하고 Play 종료 후 창이 복원한다.
  - **봇 1랩 검증(D4 보조)**: 에디터 PlayMode 시주행에서 `lapCount = 1` 임시 복사본(`keepRecord: false`)을 띄운 뒤, 씬 로드 직후 에디터 훅이 `ChainRushGame.SetInputSource(new CircuitBot(game, player, grapple, circuit))` (`R/ChainRushGame.cs:138`, `R/Bots/CircuitBot.cs:26` — 기존 `public` API 그대로 사용, 런타임 수정 0)을 연결해 1랩 완주 여부를 판정한다. 완주 시 `verifiedHash` 에는 `lapCount = 1` 복사본 해시가 아니라 **원본 `TrackData` 의 `TrackHash`** 를 기록한다. 트랙 시뮬 본문이 바뀌어 원본 `TrackHash` 가 달라지면 `authorVerified` 는 즉시 무효로 표시된다.

---

## 3. 합의 요청 (§3-2)

```
목표:        서킷 제작기 1단계 구현 — 런타임 공용 트랙 포맷(JSON + 내용 해시)·루프 자동 닫힘 솔버와
             에디터 시각 제작 도구(SceneView 프리뷰·실시간 검증·비오염 시주행/완주 검증)를 도입한다.

건드릴 것 (Q1·Q2·Q3 모두 (a) 확정 기준):
  R/Track/TrackDefinition.cs:293-326
    — TrackDefinition.FromData(TrackData, string) 정적 팩토리 추가 (기존 Ring·OpenCourse 옆)
  R/Flow/RaceSetup.cs:12-104
    — KeepRecord 프로퍼티와 생성자 선택 인자 bool keepRecord = true 추가 (기존 호출자 100% 호환)
  R/Flow/RaceAssembler.cs:158,233,507
    — !setup.KeepRecord 일 때 RecordTick 등록·ShowGhost·KeepFinish 건너뛰기 (시주행 기록/고스트 비오염)
  Ed/ChainRush/ChainRushCircuitSceneBuilder.cs:208-314
    — SaveTrack 의 anchors.arraySize = 0 고정(:234)을 선택적 Anchor[] 저장으로 보완하고,
      에디터 도구에서도 호출할 수 있도록 internal static 헬퍼로 공용화 (기존 5트랙 메뉴 동작 불변)
  tools/select-tests.ps1:63-69,83-84
    — :69(Editor/ 전체) 위에 CircuitMakerWindow·CircuitScenePreview 규칙 추가
    — :84(Track/ 일반) 위에 TrackData·TrackCodec·TrackHash·TrackClosureSolver 규칙 추가
      (지문 제외·경로 분할 시 VERIFICATION.md §4-4 대로 시뮬 미참조 grep 근거를 DECISIONS.md 에 기록)

새로 만들 것 (§1-1 세 줄, 첫 사례: EditorWindow·SceneView Handles·JSON 트랙 코덱):
  1) 목적: TrackDefinition 의 직렬화·역직렬화용 버전 포함 공용 데이터 구조를 정의하기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackData.cs
     형태: class (ProtoHarness.ChainRush.Track)

  2) 목적: 트랙 시뮬 본문의 결정적 64비트 내용 해시와 16 hex 고정 기록·고스트 안전 키를 계산하기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackHash.cs
     형태: static class (ProtoHarness.ChainRush.Track)

  3) 목적: TrackData 파싱 검증(ParseJson)과 트랙 검증 포함 변환(FromJson/ToJson/FromDefinition)을 제공하기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackCodec.cs
     형태: static class (ProtoHarness.ChainRush.Track)

  4) 목적: 열린 조각 목록의 끝점에서 출발선까지 직선·원호로 수평·높이·경사·폭을 자동 닫기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackClosureSolver.cs
     형태: static class (ProtoHarness.ChainRush.Track)

  5) 목적: Unity 에디터에서 서킷 조각·부가 요소를 시각적으로 편집·검증·시주행·저장하기 위해
     경로: Assets/_Project/Scripts/Editor/ChainRush/CircuitMakerWindow.cs
     형태: EditorWindow (ProtoHarness.Editor.ChainRush)

  6) 목적: 편집 중인 서킷의 중심선·도로 폭·틈·봉·앵커·닫힘 오차를 SceneView 에 그리기 위해
     경로: Assets/_Project/Scripts/Editor/ChainRush/CircuitScenePreview.cs
     형태: static class (ProtoHarness.Editor.ChainRush)

  7) 목적: TrackCodec 파싱/왕복·TrackHash 결정성·TrackClosureSolver 닫힘·TrackDefinition.FromData 를 검증하기 위해
     경로: Assets/_Project/Scripts/Tests/EditMode/TrackMakerTests.cs
     형태: 테스트 (EditMode)

검증 방법 (§4-3, §4-4):
  컴파일: Unity MCP AssetDatabase.Refresh → Editor.log Tundra build success + Console Error 0 원문
  EditMode: TrackMakerTests + TrackDefinitionTests + CenterlineTests + StartGridTests 전체 통과
            (기존 5트랙 왕복 TrackHash 일치, 누락 필드 감시값 거부, 미완성 초안 ParseJson 허용 vs FromJson 거부,
            Dubins 수평/수직/폭 닫힘, CustomKey 16 hex 계약 검증 포함)
  PlayMode: tools/select-tests.ps1 -Range dev...HEAD 출력 기준 일반 선택 실행
            — TrackDefinition·RaceSetup·RaceAssembler 수정 포함:
              ChainRushCircuitTests·ChainRushFlowTests·ChainRushProfileTests·
              ChainRushRaceFieldTests·ChainRushBotRaceTests·Net
            — keepRecord: false 일 때 첫 완주 및 일시정지 Restart/"다시 달리기"(ChainRushHud.cs:630,1389
              StartCountdown 재시작) 후 완주에서도 BestRecords·GhostFiles 무변경 단언 테스트 추가(ChainRushFlowTests)
            — 서킷 지문(ChainRushReplayTests.Replay_CircuitBotRun_RepeatsEveryTickBitForBit)
              변경 없음 확인 (0x1E5504DE6FBF58B6)
            — Lap 카테고리 제외 근거(VERIFICATION.md §4-4): 기존 5트랙 Circuit_*.asset·주행 시뮬 규칙을
              바꾸지 않았고, TrackDefinition.FromData·RaceSetup.KeepRecord 추가 및 SaveTrack 공용화(기존 5트랙
              메뉴는 anchors 기본값 null → 기존 0개 동작과 동일)만 수행하므로 Lap 칸은 돌리지 않는다
  도구 검증: tools/select-tests.ps1 에 새 파일 경로 대입 확인
  실행 기록: 매 실행 tools/test-runs.ps1 -Record
  리뷰: Tier 1 (docs/RULES/CROSS-REVIEW.md §7-5: ③ Track/** 새 파일·공개 시그니처 추가, ④ Editor/ChainRush/** 새 .cs,
        ⑤ tools/select-tests.ps1 변경)
        → 병합 전 unity-reviewer 1회 + 독립 검토 codex 1회 (docs/RULES/CROSS-REVIEW.md §7-5, §7-6)
  사용자 플레이 확인: 에디터 Circuit Maker 창으로 샘플 트랙 1개 조립 → 자동 닫힘 → 시주행 완주(기록/고스트 미생성 확인) → 저장 확인

안 하는 것:
  - 2단계 인게임 제작기 UI, 로비 동적 커스텀 트랙 목록, persistentDataPath/Tracks/ 파일 저장소 (Q1-a)
  - Shortcut·Bay·StraightDeck·OpenEdge 편집 UI (D6, 2차 분리; JSON 보존 필드만 둠)
  - 장식 프리팹·Additive 장식 씬 생성, RoadCorridor 자동 소품 배치기 (D3)
  - 기존 5트랙 Circuit_*.asset·씬(.unity)·프리팹(.prefab)·ProjectSettings·Packages 변경
  - com.unity.splines 또는 외부 JSON 패키지 추가
```

---

## 4. 예상 위험 · 확인 못 한 것 · 구현 주체

- **`JsonUtility` float 왕복 정밀도 (확인 못 함)**: `JsonUtility.ToJson` 이 특정 float 을 텍스트로 내보냈다 읽을 때 말단 1 ULP 가 달라질 수 있다. EditMode 테스트(`TrackMakerTests`)에서 5트랙 전체와 경계 float 값 왕복의 비트 일치(`TrackHash`)를 먼저 실증하고, 어긋나면 멈추고 양자화/이진 표현 대안을 보고한다.
- **`ChainRushCircuit.unity` 앵커 풀 크기 (`2026-12-08 실증 확정`)**: YAML grep 으로 `GrappleController` (`:1680-1684`)·`CircuitRace` (`:1840-1844`) 모두 **`4`개**임을 확인했다. 제작기 앵커 수 상한 경고에 `4` 를 반영한다.
- **자동 닫힘 솔버의 한계**: Dubins(CSC+CCC)로 수평 연결은 항상 존재하지만, 끝점이 출발선에 너무 가까우면 최소 반지름 `20 m` 제약 때문에 큰 회전을 돌아 기존 도로와 같은 높이에서 겹칠 수 있고, 높이 차가 크거나 폭 차가 크면 경사(`MaxGrade 0.2`)·폭 변화(`MaxWidthChange 0.25/m`) 한도 초과로 실패할 수 있다. 솔버는 억지 보정 없이 실패 사유·교차 경고를 반환한다.
- **JSON `authorVerified` 위조 한계 (2단계 주의)**: `authorVerified`·`verifiedHash` 는 시뮬 해시 밖 메타데이터라 JSON 을 손으로 고치면 위조할 수 있다. 1단계 에디터 제작 도구에서는 문제없으나, 2단계에서 외부 공유 트랙에 봇전 관문을 걸 때는 수신 측에서 로컬 1회 완주/봇 검증을 다시 돌리거나 보안 작업(`HANDOFF.md` 2절 8번 보안 후보)의 무결성 태그를 적용해야 한다.
- **구현 주체 및 검토자 (`docs/RULES/CROSS-REVIEW.md` §7-6)**: 1단계는 `Assets/` 런타임(`Track/`·`Flow/`) + 에디터 도구 + Unity MCP 검증을 포함하므로 **Claude Code 세션(메인 작업 트리)** 에서 구현한다. `구현: claude` 의 비시각 작업이므로 병합 전 독립 검토자(`검토:`)는 **`codex`** 이며(`docs/RULES/CROSS-REVIEW.md` §7-6), Antigravity 는 필요 시 보조 검토로만 참여한다.

---

## 5. 2단계(인게임 제작기) 확장 메모 (이번 범위 밖)

1단계가 검증된 뒤 사용자가 2단계를 열면, 1단계 코어(`TrackData`·`TrackCodec`·`TrackHash`·`TrackClosureSolver`·`TrackDefinition.FromData`)를 수정 없이 재사용하고 아래만 추가한다(단, 외부 공유 JSON 의 `authorVerified` 신뢰 정책은 4절의 한계를 고려해 2단계 요청서에서 확정).

1. `R/Flow/CustomTrackFiles.cs` — `GhostFiles.cs:17` 와 같은 패턴으로 `Application.persistentDataPath/Tracks/*.json` 저장·열거·삭제.
2. 인게임 IMGUI 제작 모드(자유 카메라 + `CircuitScenery` 실시간 재생성 + 자동 닫힘 버튼 + 비오염 시주행/완주 검증).
3. `MainPage`·`LobbyMenu`·`TrackPage` 확장 — 제작기 메뉴 진입, `CustomTrackFiles` 동적 목록(`TrackPage.DescriptionOf` 예외 처리), `TrackHash.CustomKey`(16 hex 고정) 기반 `BestRecords`·`GhostFiles` 자동 분리.
