# 보안(값 변조 · 치트 방지) 구현 요청서 (§3-2) — 1단계 싱글 기록 · 고스트 무결성 및 타당성

> 2026-11-30 작성 (Antigravity, 비-Unity sparse worktree `docs/security-proposal`).
> **2026-12-08 코드 대조·드리프트 반영 (Antigravity, `dev` `77a3e57`, `docs/proposals-sync`)**: `LobbyMenu.Awake` → `TrackPage.RefreshRecords()` 구형 기록 `LogError` 함정 실증 확정 및 `DefaultRecords` 테스트 seam 보강, 서킷 지문(`0x1E5504DE6FBF58B6`), `RaceAssembler.cs`·`RunnerMotor.cs`·`ChainRushFlowTests.cs`(고아 고스트 테스트 3건·`Submit`)·`tools/select-tests.ps1` 줄 번호, `docs/RULES/CROSS-REVIEW.md` 참조를 반영했다.
> **확정 (2026-11-30)**: S1~S5 "전부 추천", Q1 "추천대로"(**(a)**). **이 문서 병합만으로는 코드 구현 승인이 아니다** — 3절 합의 요청서에 대한 명시적 구현 승인("ㄱㄱ" 등)을 받은 뒤 구현을 시작한다.
> 사전 조사 원본: `docs/HANDOFF.md:111-114` (2026-11-21 코드 확인, 2026-11-30 agy 대조).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_CIRCUIT_MAKER.md`, `docs/PROPOSAL_MP2_REMAINING.md` (`CLAUDE.md` §2).
> 기존 자산 검색 근거 (§2): 메인 트리(`42a54b6`)에서 `git grep -l "HMACSHA256\|IntegrityTag\|RecordIntegrity\|FixedTimeEquals" 42a54b6 -- Assets/_Project/Scripts/` 및 `git grep -n "InternalsVisibleTo" Assets/_Project/Scripts/` 를 실행해 모두 **0건**임을 확인했다(무결성 태그 첫 사례, 테스트 접근용 `InternalsVisibleTo` 없음). 기존 이진 직렬화 형식은 `R/Flow/GhostTrace.cs`·`R/Control/InputLogFile.cs` 를 참고했고, 네임스페이스는 `BestRecords.cs:4`·`GhostFiles.cs:5`·`GhostTrace.cs:6`·`RaceAssembler.cs:10` 의 `ProtoHarness.ChainRush.Flow` 를 따른다.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`. 줄 번호는 `dev` `77a3e57` 기준이다(HANDOFF 의 `ServerInputBuffer.cs:60` 은 주석 줄이고 실제 메서드는 `:61` 임을 직접 대조함).

---

## 0. 확정된 방향과 구현 전 남은 확인 질문

### 0-1. 확정된 방향 (2026-11-30 사용자 "전부 추천")

| # | 항목 | 확정 내용 |
|---|---|---|
| S1 | v1.0 목표 · 범위 | **싱글 "어렵게 만들기" (A1 + A2)** — `BestRecords`(PlayerPrefs)와 `GhostTrace`/`GhostFiles` 에 HMAC-SHA256 무결성 태그 + 구조적 타당성 검사. 메모리 난독화(B2)·입력 로그 재시뮬(A3/B1)은 1단계 제외 |
| S2 | 멀티 (`Runtime/Net/`) | **M7(멀티 재개)으로 분리** — `docs/DESIGN.md:13` 대로 v1.0 에서 `Runtime/Net/` 동결 유지. 5절에 M7 착수 체크리스트만 정리 |
| S3 | 구형 저장물 처리 | **서명 없는 구형(평문 기록 · v1 고스트) 거부** — 다운그레이드 우회 구멍을 남기지 않음 (도입 시 기존 로컬 기록·고스트는 초기화됨) |
| S4 | 변조 감지 동작 | **`Debug.LogError` 로 시끄럽게 남기고 해당 기록·고스트만 무시**(기록 없음 / 고스트 없음으로 격리). 파일·키는 자동 삭제하지 않고 다음 정상 완주 시 덮어씀 |
| S5 | 공용 헬퍼 분리 | HMAC 계산·상수시간 비교를 공용 유틸(`R/Flow/RecordIntegrity.cs`)로 분리해 추후 서킷 제작기 2단계(외부 공유 JSON 검증) 등에서도 재사용 가능하게 설계(1단계 적용 대상은 `BestRecords`·`GhostTrace`/`GhostFiles` 만) |

### 0-2. 1단계 세부 경계 결정 (2026-11-30 사용자 "추천대로" — (a) 확정)

| # | 질문 | 선택지 | 확정 |
|---|---|---|---|
| Q1 | 기록이 없는 상태에서 고스트 파일만 존재할 때("고아 고스트") 처리 | **(a)** `BestRecords` 상태가 `Valid` 일 때만 `best.Ticks == ghost.Count` 를 검사하고, `Tampered` 일 때 고스트도 거부한다. 기록이 아예 `Missing` 이면 컨텍스트 바인딩 HMAC + `1 <= count <= MaxTicks` 를 통과한 고스트는 재생을 허용한다 · **(b)** 기록이 `Missing` 인 고아 고스트도 모두 거부하고, 기존 PlayMode 테스트 3건(`T/ChainRushFlowTests.cs:1025,1092,1168`)에 `BestRecords.Submit` 1줄씩을 추가한다 | **(a) 확정**. 기존 PlayMode 고스트 단독 재생 테스트 3건의 계약을 깨지 않으면서도, 고스트 파일 변조·타 트랙 복사·기록 변조·기록↔고스트 불일치를 모두 차단한다 |

---

## 1. 지금 코드가 하는 일 (근거)

1. **최고기록 저장 (`R/Flow/BestRecords.cs`, `R/Flow/Lobby/TrackPage.cs`)**
   - `PlayerPrefs` 에 `prefix + track + "." + speed + ".ticks"`(평문 int) 와 `".runner"`(평문 string) 만 저장한다(`BestRecords.cs:34-70`). 무결성 태그가 없어 레지스트리/plist 편집으로 임의의 1틱 기록을 넣을 수 있다.
   - `Clear()` (`:57-62`)는 `.ticks`·`.runner` 두 키를 삭제한다.
   - `TrackPage.RefreshRecords()` (`R/Flow/Lobby/TrackPage.cs:75-83`)는 `Context.Tracks[i].Definition` 을 갖고 있으며 `Context.Records.TryGet(Context.Tracks[i].Definition.name, speed, out best)` (`:80`)를 부른다.
   - `E/BestRecordsTests.cs:28-73`: 공개 API(`TryGet`·`Submit`·`Clear`)만 검증하며 `PlayerPrefs` 내부 키 형식을 직접 읽지 않는다.

2. **고스트 직렬화 · 파일 저장 (`R/Flow/GhostTrace.cs`, `R/Flow/GhostFiles.cs`, `R/Visuals/GhostRunner.cs`)**
   - `GhostTrace` (`:27-30,55-98`): 이진 포맷 v1 (`"PHGT"` 4B + `int version(1)` 4B + `int count` 4B + `count × 16B`). `Decode` (`:75-98`) 는 헤더·버전·길이·표본 유한값을 검사하지만 무결성 태그가 없고, `count == 0` 도 통과시킨다(`:86` `count < 0`, 뒤늦게 `GhostRunner.cs:34` 에서 `ArgumentException`). `count` 상한과 파일 크기 사전 검사도 없어 악성 파일로 대용량 할당을 유도할 수 있다.
   - `GhostFiles` (`:29-61`): `Path.Combine(folder, track + "." + speed + ".ghost")` 로 저장·로드한다. 파일 내용에 트랙·속도 바인딩이 없어 다른 트랙/속도의 정상 고스트 파일을 파일명만 바꿔 복사해도 그대로 통과한다.
   - `E/GhostTraceTests.cs:54-58`: v1 바이트 길이(`12 + 3 * 16`)와 0틱 `Decode` 허용을 직접 단언하고 있다. v2 포맷(S3 + 0틱 거부) 도입 시 이 테스트의 기대값 갱신이 필요하다(`CLAUDE.md` §0·`docs/RULES/CROSS-REVIEW.md:36` §7-5 Tier 1 ⑤).

3. **레이스 조립과 고스트 · 기록 연결 (`R/Flow/RaceAssembler.cs`, `T/ChainRushFlowTests.cs`)**
   - `RaceAssembler.RecordTick` (`:173-188`): `game.TickCompleted` (`R/ChainRushGame.cs:255`)마다 1회 표본을 추가하며, 이상이 생기면 `traceBroken = true` + `Debug.LogError` 로 기록을 중단한다.
   - `RaceAssembler.ShowGhost()` (`:457-487`): `Ghosts.TryLoad(setup.Track.name, setup.Speed, out best)` 를 읽어 `InvalidDataException`·`IOException` 이면 `LogError` 후 고스트 없이 달린다. 현재 `BestRecords` 와의 틱 수 일치 여부나 기록 변조 여부는 보지 않는다.
   - `RaceAssembler.KeepFinish()` (`:517-536`): `circuit.Laps.TotalTicks` 로 `records.Submit(...)` 후 신기록이면 `traceBroken || trace.Count == 0` 일 때 `LogError` + `Ghosts.Delete` 로 고스트를 생략하고, 정상일 때만 `Ghosts.Save(...)` 를 호출한다.
   - `T/ChainRushFlowTests.cs:1014-1028,1070-1093,1157-1168`: 세 테스트(`Race_TheBestsGhost_FollowsItsTraceTickByTick_AndHidesAtItsEnd` `:1025`, 미니맵 테스트 `Race_Minimap_UpFromTheCountdownWithTheGhost_TabMovesIt_DownWhenPaused` `:1092`, `Race_TheBestsGhost_HoldsItsCopiedPoseAndWearsTheRunnersFace` `:1168`)는 `BestRecords` 를 비워 둔 채(`TestRecords()`) 40틱·40틱·10틱 고스트만 저장해 `assembler.HasGhost == true` 를 단언한다(Q1 근거).

4. **순간이동 검사 시 복귀 텔레포트 오탐 위험 (`R/RunnerMotor.cs`)**
   - `RespawnOnTrack()` (`R/RunnerMotor.cs:557-575`): 낙하 복귀 시 러너를 `LastGroundedS - respawnBackoff(4 m)` 또는 `TryBoostZoneBehind(s, respawnPadReach)` 로 **한 틱에 수십 미터 이상 즉시 이동**시킨다.
   - 따라서 `GhostTrace.Decode` 에 단순 틱당 유클리드 거리 상한을 두면 정상 복귀가 포함된 플레이어 고스트를 오탐 거부하게 되며, `E/GhostTraceTests.cs:34-36`(1,485 m 합성 점프)과도 충돌한다.

5. **멀티 수신 경계 (`Runtime/Net/` — M7 분리 대상)**
   - `ServerInputBuffer.cs:47-61`: 지나간 틱(`tick <= consumedTick`)만 버리고 앞선 틱 상한이 없으며, `HasBuffered(ticks)` (`:61`) 는 틱 1 존재와 전체 개수만 검사해 먼 미래 틱으로 채울 수 있다. 중복 틱(`:56`)·남는 바이트(`RaceWire.cs:46`) 시 예외를 던진다. v1.0 에서 `Runtime/Net/` 은 동결(`docs/DESIGN.md:13`)이므로 M7 에서 다룬다(5절).

---

## 2. 1단계 상세 설계

### 2-1. 공용 무결성 헬퍼 (`R/Flow/RecordIntegrity.cs`, namespace `ProtoHarness.ChainRush.Flow`)

- **알고리즘**: `System.Security.Cryptography.HMACSHA256` (32바이트 태그).
- **도메인 분리 및 길이 접두사**: `ComputeTag(string domain, byte[] payload)` 는 `WriteString(domain)`(UTF-8 바이트 길이 4B little-endian + 바이트) + `payload` 를 HMAC 입력으로 묶는다. 공용 헬퍼 `WriteString(BinaryWriter, string)`·`WriteInt32(BinaryWriter, int)` 를 제공해 `BestRecords` 와 `GhostFiles` 모두 동일한 길이 접두사 규칙을 따르며 필드 경계 충돌(`"a.b"+"c"` vs `"a"+"b.c"`)을 막는다.
- **상수시간 비교**: `EqualsConstantTime(byte[] expected, byte[] actual)` — 32바이트 길이 일치 확인 후 `int diff = 0; for (int i = 0; i < 32; i++) diff |= expected[i] ^ actual[i]; return diff == 0;` 로 구현한다(`CryptographicOperations.FixedTimeEquals` 의 Unity .NET 프로파일 지원 여부는 확인 못 했으므로 의존성 없는 고정 루프를 쓴다).
- **키 관리 · 테스트 접근 · 한계**:
  - 로컬 PC 싱글 앱이므로 앱 키(32바이트)는 `RecordIntegrity` 내부 `private` 파편화 바이트 조립으로 둔다(평문 문자열 리터럴 노출만 피함).
  - 테스트 접근(`InternalsVisibleTo` 부재 실증): `public static byte[] ComputeTag(byte[] key, string domain, byte[] payload)` 를 일반 `public` 오버로드로 제공한다(앱 키를 노출하지 않고 호출자가 전달한 키로만 HMAC 을 계산하므로 보안 위험이 없으며, 별도 `AssemblyInfo.cs`·`.asmdef` 변경을 만들지 않는다).
  - **명시된 한계**: 역공학·메모리 덤프로 바이너리에서 앱 키를 추출하는 공격자는 막지 못한다(S1 "어렵게 만들기" 범위).

### 2-2. 최고기록 무결성 · 최소 완주 틱 하한 (`R/Flow/BestRecords.cs`, `R/Flow/Lobby/TrackPage.cs`, `R/Flow/LobbyMenu.cs`)

- **저장 키**: 기존 `".ticks"`·`".runner"` 옆에 **`".sig"`**(32바이트 HMAC 의 Base64 44자)를 저장한다. `Clear()` 는 세 키(`.ticks`, `.runner`, `.sig`)를 모두 삭제한다.
- **서명 도메인 & 페이로드**: 도메인 `"PH.BestRecord.v2"`, 페이로드 = `[WriteString(track)][WriteInt32((int)speed)][WriteInt32(ticks)][WriteString(runner)]` — `track` 과 `speed` 를 서명에 묶어 다른 트랙/속도 슬롯으로 복사 붙여넣기(키 스왑)를 차단한다.
- **물리적 최소 완주 틱 하한 (`MinPlausibleTicks`)**:
  - `public const float MaxPlausibleSpeed = 120f;` (m/s — 부스트존 55 m/s + 드래프트 + 견인 + 충분한 여유 배수. 정상 주행으로는 절대 도달 불가).
  - `public static int MinPlausibleTicks(TrackDefinition track)` = `Mathf.Max(1, Mathf.FloorToInt((float)(track.LapLength * track.LapCount / MaxPlausibleSpeed) * Ticks.PerSecond))` (예: STADIUM 3랩 1,614 m → 672틱 ≈ 13.4초 미만 차단).
- **상태 구분 API (`minTicks = 1` 선택 인자 — 기존 호출자 100% 호환)**:
  - `public enum ReadStatus { Missing, Valid, Tampered }`
  - `public ReadStatus Read(string track, SpeedClass speed, out Record record, out string error, int minTicks = 1)` (로그 없는 순수 판정, `minTicks < 1` 이면 `ArgumentOutOfRangeException`):
    - `.ticks`·`.runner`·`.sig` 세 키 모두 없으면 `Missing`.
    - 하나라도 있는데 `ticks < minTicks` · `string.IsNullOrEmpty(runner)` · `.sig` 누락(구형 평문 기록, S3) · Base64 파싱 실패 · 길이 ≠ 32 · HMAC 불일치면 **`Tampered`** 와 구체적 `error` 사유 반환.
    - 모두 통과하면 `Valid` 와 `record` 반환.
  - `TryGet(string track, SpeedClass speed, out Record record, int minTicks = 1)` 는 `Read` 를 호출하고 `Tampered` 면 `Debug.LogError($"BestRecords: {error}")` 를 1회 남긴 뒤 `false` 를 반환한다(S4, 키 자동 삭제 없음).
  - `Submit(string track, SpeedClass speed, int ticks, string runner, int minTicks = 1)` 는 내부에서 `TryGet(..., minTicks)` 를 부르므로, 변조된 기록(`ticks = 1` 등 — 심지어 키 추출 후 재서명된 1틱 기록까지!)이 `Tampered` → `false` 로 판정되어 **다음 정상 완주가 안전하게 덮어쓴다(S4 충족).** 또한 새 `ticks < minTicks` 자체도 `ArgumentOutOfRangeException` 으로 거부한다.
  - **`TrackPage.RefreshRecords()` (`R/Flow/Lobby/TrackPage.cs:80`)**: `Context.Tracks[i].Definition` 을 이미 갖고 있으므로 `BestRecords.MinPlausibleTicks(Context.Tracks[i].Definition)` 을 `TryGet` 에 넘겨 로비에서도 물리적 불가 기록을 `Tampered`("기록 없음" + `LogError`)로 격리한다. (참고: `git grep -n "\.TryGet(" Assets/_Project/Scripts/Runtime/` 결과 런타임 `BestRecords.TryGet` 호출자는 `TrackPage.cs:80` 과 `RaceAssembler.cs:522` 두 곳뿐이며 둘 다 `minTicks` 를 전달한다.)
  - **로비 테스트 격리 seam (`R/Flow/LobbyMenu.cs:45,83-87,105,158-160`)**: `LobbyMenu.Awake()` 가 `new TrackPage(context)` → `TrackPage.cs:45` `RefreshRecords()` 를 호출하므로, 테스트가 씬 로드 뒤 `lobby.Records = TestRecords()` 를 대입하기 **전에** `BestRecords.Player.TryGet` 이 실행된다. 기존 `LobbyMenu.DefaultSettings` (`:83-87,105`) 와 동일한 패턴으로 `public static BestRecords DefaultRecords { get; set; }` 와 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 초기화(`ResetDefaultRecords`)를 추가하고 `Awake()` 에서 `DefaultRecords ?? BestRecords.Player` 를 사용한다. `LobbyMenu.DefaultSettings` 를 주입하는 모든 로비 로드 PlayMode 픽스처 6곳 — `T/ChainRushFlowTests.cs:60,82`, `T/ChainRushBotRaceTests.cs:45,74`, `T/ChainRushTutorialTests.cs:39,59`, `T/ChainRushRaceFieldTests.cs:807,810,839`(`benchPriorSettings` 패턴과 동일하게 이전 값 복원), `T/RaceBotTests.cs:36,58`, `T/ChainRushProbeTests.cs:49,85`(`[Explicit]`) — 에서 `LobbyMenu.DefaultRecords` 를 격리·복원한다.

### 2-3. 고스트 포맷 v2 · 컨텍스트 바인딩 · 파일 크기 가드 (`R/Flow/GhostTrace.cs`, `R/Flow/GhostFiles.cs`)

- **포맷 v2 (`Version = 2`, S3: v1 거부)**:
  - `Header` (12B): `"PHGT"` (4B) + `int Version = 2` (4B) + `int Count` (4B).
  - `Samples` (`16 * Count` B): 각 틱 `x, y, z, heading` (4 floats, 모두 유한값).
  - `Tag` (32B): `RecordIntegrity.ComputeTag("PH.GhostTrace.v2", contextAndBodyBytes)` — 길이 접두사가 붙은 컨텍스트 바이트 + `Header` + `Samples` 전체 바이트에 대한 HMAC-SHA256.
  - 총 길이: `44 + 16 * Count` 바이트 (`Header 12 + Tag 32 = 44`).
- **틱 수 및 파일 크기 상한 (A2)**:
  - `public const int MaxTicks = 360000;` (50 Hz 기준 2시간), `public const long MaxFileBytes = 44L + 16L * MaxTicks;` (약 5.76 MB).
  - `Encode` 와 `Decode` 모두 **`count < 1 || count > MaxTicks`** 를 거부한다(0틱 고스트 차단 — `GhostRunner.cs:34` 에서 뒤늦게 터지던 구멍을 직렬화 경계에서 차단).
  - `GhostFiles.TryLoad` (`:29-36`)는 `File.ReadAllBytes` 호출 **전에** `new FileInfo(path).Length` 를 검사해 `length < 44 || length > GhostTrace.MaxFileBytes` 면 읽지 않고 `InvalidDataException` 을 던진다(초대용량 악성 파일의 메모리 전체 읽기 OOM 차단).
  - `Decode` 시 길이·매직·버전(v1 포함)·`count` 범위·**HMAC 불일치**·표본 비유한값 모두 `InvalidDataException` 으로 시끄럽게 실패한다(§5). (HMAC 검증을 표본 파싱 전에 수행해 변조 파일의 불필요한 리스트 할당을 피한다.)
- **컨텍스트 바인딩 (`GhostFiles.cs`)**:
  - `GhostTrace.Encode(GhostTrace trace, byte[] context = null)` / `GhostTrace.Decode(byte[] bytes, byte[] context = null)`.
  - `GhostFiles.Save` (`:39-46`) 와 `GhostFiles.TryLoad` (`:29-36`) 는 `RecordIntegrity` 의 길이 접두사 헬퍼(`WriteString(track)` + `WriteInt32((int)speed)`)로 만든 `byte[] context` 를 전달한다(2-1절 길이 접두사 규칙 통일). 다른 트랙이나 다른 속도의 정상 `.ghost` 파일을 이름만 바꿔 복사하면 HMAC 불일치로 즉시 거부된다.

### 2-4. 레이스 조립 교차 검증 및 `MaxTicks` 초과 처리 (`R/Flow/RaceAssembler.cs`)

- **`RecordTick` 의 `MaxTicks` 상한 처리 (`:173-188`, §5)**:
  - `tick > GhostTrace.MaxTicks` (2시간 초과 주행)에 도달하면 `trace.Add` 를 부르지 않고 기존 `traceBroken` 패턴 그대로 `Debug.LogError($"RaceAssembler: run exceeded {GhostTrace.MaxTicks} ticks; this run will keep no ghost.", this); traceBroken = true; return;` 으로 고스트 녹화를 중단한다.
  - 완주 시 `KeepFinish()` (`:517-536`)는 `BestRecords.Submit(..., minTicks)` 로 최고기록을 저장한 뒤, 이미 존재하는 `if (traceBroken || trace.Count == 0)` 분기(`:527-533`)를 타서 `Ghosts.Save` 예외 없이 `LogError` + `Ghosts.Delete` 로 안전하게 마무리한다.
- **`ShowGhost()` (`:457-487`) 교차 검사 (Q1-a 기준)**:
  1. `int minTicks = BestRecords.MinPlausibleTicks(setup.Track);`
  2. `records.Read(setup.Track.name, setup.Speed, out BestRecords.Record best, out string recordError, minTicks)` 로 기록 상태를 확인한다(`Read` 는 중복 로그 없음).
  3. `ReadStatus.Tampered` → `Debug.LogError($"RaceAssembler: the best record on {setup.Track.name} at {setup.Speed} failed integrity check; skipping its ghost. {recordError}", this)` 후 `return`.
  4. `Ghosts.TryLoad(setup.Track.name, setup.Speed, out GhostTrace loaded)` (실패 시 기존과 같이 `InvalidDataException`/`IOException` 을 `LogError` 후 `return`).
  5. `ReadStatus.Valid` 일 때 `loaded.Count != best.Ticks` 이면 `Debug.LogError($"RaceAssembler: ghost length ({loaded.Count}) does not match best record ({best.Ticks}) on {setup.Track.name} at {setup.Speed}; skipping ghost.", this)` 후 `return`.
  6. `ReadStatus.Missing` 일 때(Q1-a): 고스트 파일 자체의 v2 컨텍스트 바인딩 HMAC + `1 <= count <= MaxTicks` 가 이미 통과했으므로 재생을 허용한다(기존 PlayMode 고스트 단독 테스트 3건 호환).
- **`KeepFinish()` (`:517-536`)**: `int minTicks = BestRecords.MinPlausibleTicks(setup.Track);` 를 먼저 검사해 만약 `ticks < minTicks` 면 `Submit` 에서 예외로 결승 화면을 깨뜨리지 않고 `Debug.LogError($"RaceAssembler: finish {ticks} ticks is below minimum plausible {minTicks} on {track}; record and ghost skipped.", this)` 를 남기고 `LastFinishWasBest = false` 로 저장을 건너뛴다(`HasLastFinish` 와 결과 화면 표시 흐름 유지). 정상 완주면 `records.TryGet`·`records.Submit` 에 `minTicks` 를 넘겨 변조된 저틱 기록을 덮어쓴다.
- **`Records` setter (`:59-63`)**: `Ghosts` setter (`:66-74`) 와 동일하게 `if (started) ShowGhost();` 를 반영해 테스트에서 대입 순서와 무관하게 일관되게 동작한다.
- **순간이동 검사 보류 사유 (실증)**: `RunnerMotor.RespawnOnTrack` (`:557-575`) 의 정상 복귀 텔레포트 때문에 단순 틱당 유클리드 거리 상한은 오탐 위험이 크다. 1단계에서는 넣지 않고, 추후 필요 시 트랙 투영 기반 "전진 방향 비정상 점프(`ΔS` 상한)" 로 별도 설계한다.

---

## 3. 합의 요청 (§3-2)

```
목표:        싱글 최고기록(BestRecords)과 고스트(GhostTrace·GhostFiles)에 공용 HMAC-SHA256 무결성 태그와
             구조적 타당성 검사(구형 거부·0틱/상한 거부·파일 크기 가드·트랙/속도 바인딩·최소 완주 틱 하한·
             기록↔고스트 교차 검증)를 도입한다.

건드릴 것 (Q1 (a) 기준):
  R/Flow/BestRecords.cs:34-70
    — ReadStatus/Read/MinPlausibleTicks 추가, .sig 키 HMAC-SHA256 서명·검증(트랙·속도 바인딩),
      minTicks 선택 인자(기본 1), 구형 평문 거부, Clear 에서 .sig 함께 삭제, TryGet 변조 시 LogError + false
  R/Flow/Lobby/TrackPage.cs:80
    — RefreshRecords 에서 TryGet 호출 시 BestRecords.MinPlausibleTicks(Context.Tracks[i].Definition) 전달
  R/Flow/GhostTrace.cs:27-98
    — Version = 2, MaxTicks = 360000, MaxFileBytes, count < 1 또는 > MaxTicks 거부,
      Encode/Decode 에 byte[] context 바인딩 HMAC 32B 추가
  R/Flow/GhostFiles.cs:29-46
    — ReadAllBytes 전 파일 크기 상한 검사, Save/TryLoad 에서 길이 접두사 (track, speed) context 전달
  R/Flow/RaceAssembler.cs:59-63,173-188,220-233,457-487,517-536
    — RecordTick 의 MaxTicks 초과 시 traceBroken 처리, ShowGhost 의 records.Read(minTicks) 및
      best.Ticks == ghost.Count 교차 검증, KeepFinish 에 minTicks 전달, Records setter 의 started 시 ShowGhost,
      Start() 이전 로드 시 개발 PC 구형 기록·v1 고스트 격리를 위한 DefaultRecords·DefaultGhosts 테스트 seam 추가
  R/Flow/LobbyMenu.cs:45,83-87,105,158-160 (2026-12-08 실증 추가)
    — 기존 DefaultSettings(:83-87,105) 와 동일한 패턴으로 public static BestRecords DefaultRecords { get; set; }
      및 SubsystemRegistration 초기화 추가(Awake() 에서 DefaultRecords ?? BestRecords.Player 사용),
      개발 PC 구형 평문 PlayerPrefs 가 PlayMode 로비 테스트 Awake → TrackPage.cs:45 RefreshRecords() 에서 LogError 를 내는 경로 차단
  E/BestRecordsTests.cs:1-75
    — 기존 5개 테스트 유지 + 구형 평문 거부·.ticks/.runner/.sig 변조 거부·트랙/속도 키 스왑 거부·
      minTicks 미달 기록 Tampered 판정 및 정상 Submit 덮어쓰기 테스트 추가
  E/GhostTraceTests.cs:54-82,110-127
    — v2 포맷 계약에 맞춰 Encode_IsTwelveBytesThenSixteenPerTick(:54-58) 의 길이(12 → 44 + 16*n)와
      0틱 거부 단언 갱신 + v1 거부·서명 바이트 변조 거부·MaxTicks/MaxFileBytes 초과 거부·
      트랙/속도 파일 스왑 거부 테스트 추가
  T/ChainRushFlowTests.cs:55-85(60,82),1025,1092,1168,2076-2080,2944-2954
    — SetUp/TearDown(:60,82) 에 LobbyMenu.DefaultRecords 격리·복원 및 레이스 직접 로드 픽스처에
      RaceAssembler.DefaultRecords·DefaultGhosts 사전 주입 연결(조명 테스트 등 :2076-2080,2944-2954 포함),
      기존 고아 고스트 테스트 3건 유지(Q1-a) + 변조된 기록·기록/고스트 틱 수 불일치·최소 완주 틱 미달 시
      LogError 및 HasGhost == false 단언 테스트 추가
  T/ChainRushBotRaceTests.cs:45,74
    — SetUp/TearDown 에 LobbyMenu.DefaultRecords 격리·복원 추가 (DefaultSettings 패턴 동일)
  T/ChainRushTutorialTests.cs:39,59
    — SetUp/TearDown 에 LobbyMenu.DefaultRecords 격리·복원 추가 (DefaultSettings 패턴 동일)
  T/ChainRushRaceFieldTests.cs:807,810,839
    — BenchUseOwnSettings/BenchCleanUp 에 LobbyMenu.DefaultRecords 격리·복원 추가
      (benchPriorSettings 패턴과 동일하게 이전 값 저장·복원)
  T/RaceBotTests.cs:36,58
    — SetUp/TearDown 에 LobbyMenu.DefaultRecords 격리·복원 추가 (DefaultSettings 패턴 동일)
  T/ChainRushProbeTests.cs:49,85
    — [Explicit] 픽스처 SetUp/TearDown 에 LobbyMenu.DefaultRecords 격리·복원 추가 (DefaultSettings 패턴 동일)

새로 만들 것 (§1-1 세 줄, 첫 사례: HMAC-SHA256 무결성 유틸):
  1) 목적: 기록·고스트 및 향후 커스텀 트랙 저장물의 도메인 분리·길이 접두사 HMAC-SHA256 서명과 상수시간 검증을 제공하기 위해
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Flow/RecordIntegrity.cs
     형태: static class (ProtoHarness.ChainRush.Flow)

  2) 목적: RecordIntegrity 의 도메인 분리·길이 접두사 경계 안전·상수시간 비교·키 불일치를 검증하기 위해
     경로: Assets/_Project/Scripts/Tests/EditMode/RecordIntegrityTests.cs
     형태: 테스트 (EditMode)

검증 방법 (§4-3, §4-4):
  컴파일: Unity MCP AssetDatabase.Refresh → Editor.log Tundra build success + Console Error 0 원문
  EditMode: RecordIntegrityTests + BestRecordsTests + GhostTraceTests 전체 통과
            (변조/구형 거부 테스트에서 LogAssert.Expect 로 예상 에러 로그 검증)
  PlayMode: tools/select-tests.ps1 -Range dev...HEAD 출력 기준 일반 선택 실행
            — RaceAssembler.cs(:94) + TrackPage.cs(:95) + Flow/(:96) + 수정된 로비 픽스처:
              ChainRushFlowTests·ChainRushProfileTests·ChainRushRaceFieldTests·ChainRushBotRaceTests·
              ChainRushTutorialTests·RaceBotTests
              (ChainRushProbeTests 는 [Explicit] 픽스처이므로 필요 시 이름으로 별도 실행)
            — 서킷 지문(ChainRushReplayTests.Replay_CircuitBotRun_RepeatsEveryTickBitForBit)
              변경 없음 확인 (0x1E5504DE6FBF58B6)
            — Lap 카테고리 제외 근거(VERIFICATION.md §4-4): RaceAssembler.cs 는 기록·고스트 검증과
              RecordTick 상한만 바뀌고 트랙·속도·프로필 전달과 주행 시뮬은 바뀌지 않으므로 Lap 칸은 돌리지 않는다.
              단 Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt 은 기록·결승 계약
              테스트이므로(VERIFICATION.md §4-4) 명시적으로 포함해 실행한다.
  실행 기록: 매 실행 tools/test-runs.ps1 -Record
  리뷰: Tier 1 (docs/RULES/CROSS-REVIEW.md §7-5: ⑤ 기존 테스트 E/GhostTraceTests.cs 단언 수정)
        → 병합 전 unity-reviewer 1회 + 독립 검토 codex 1회 (docs/RULES/CROSS-REVIEW.md §7-5, §7-6)
  사용자 플레이 확인: 타임어택 1회 완주 후 로비 최고기록·고스트 정상 표시 확인 + PlayerPrefs .ticks 값
                      수동 변경 후 로비/레이스 진입 시 Console LogError 및 기록 없음·고스트 없음 격리 확인 +
                      재완주 시 정상 기록 덮어쓰기 확인

안 하는 것:
  - Runtime/Net/ 변경 (S2, M7 분리 — 아래 5절 체크리스트만 기록)
  - 메모리 값 난독화 래퍼(B2), 입력 로그 기반 결승 재시뮬 검증(A3/B1) (S1)
  - 구형 평문 기록 · v1 고스트 자동 마이그레이션 (S3)
  - 틱당 유클리드 거리 상한 순간이동 검사 (RespawnOnTrack 정상 복귀 오탐 위험)
  - 서킷 제작기 커스텀 트랙 JSON 서명 적용 (2단계에서 RecordIntegrity 재사용)
  - 씬(.unity)·프리팹(.prefab)·에셋(.asset)·ProjectSettings·Packages 변경
```

---

## 4. 예상 위험 · 확인 못 한 것 · 구현 주체

- **바이너리 역공학 한계**: PC 단독 실행 앱이므로 키 추출 공격자는 막지 못한다(S1 "어렵게 만들기"). 단, 최소 완주 틱 하한(`MinPlausibleTicks`)은 `BestRecords.Read`/`Submit` 단계에서 적용되므로 키가 추출되더라도 물리적 불가능 기록(`ticks = 1` 등)은 로비·기록 갱신·기록과 짝지어진 고스트에서 차단된다. (예외: Q1-a 에 따라 기록이 아예 `Missing` 인 고아 고스트 단독 상태에서는 기존 고아 고스트 테스트 3건(40·40·10틱, `ChainRushFlowTests.cs:1025,1092,1168`) 호환을 위해 `MinPlausibleTicks` 를 강제하지 않는다.)
- **기존 테스트의 `Submit` 틱 수 확인 완료**: `git grep -n "\.Submit(" Assets/_Project/Scripts/Tests/` 결과 PlayMode 테스트의 `Submit` 호출은 `ChainRushFlowTests.cs:896,912` 두 곳뿐이며 둘 다 `3970`틱(STADIUM 최소 하한 672틱 이상)이라 충돌이 없다.
- **기존 로컬 기록 · 고스트 초기화 (S3)**: v2 도입 후 기존에 쌓아 둔 평문 기록·v1 고스트는 첫 조회 시 `LogError` 와 함께 "기록 없음 / 고스트 없음"으로 무시된다. 플레이 중 처음 한 번 Console 에 에러가 찍힐 수 있음을 사용자에게 미리 알린다.
- **개발자 머신 잔재 기록과 PlayMode 테스트 (`2026-12-08 실증 확정`)**: `LobbyMenu.Awake()` (`LobbyMenu.cs:45,105,158-160`) → `new TrackPage(context)` → `TrackPage.cs:45` `RefreshRecords()` 가 테스트의 `lobby.Records = TestRecords()` 대입 **전에** `BestRecords.Player.TryGet` 을 호출한다. 레이스 씬(`RaceAssembler.Start()` `:220-233` → `ShowGhost()`, 예: `ChainRushFlowTests.cs:2076-2080,2944-2954`)도 마찬가지로 테스트가 `Records`/`Ghosts` 를 교체하기 전에 개발 PC 의 구형 평문 기록·v1 고스트를 읽어 `LogError` 로 `TestLogs.AssertNoUnexpected()` 를 실패시킬 수 있다. 2-2절·3절의 `LobbyMenu.DefaultRecords`(`DefaultSettings` `:83-87` 패턴 + `SubsystemRegistration` 초기화 + 로비 로드 픽스처 6곳 격리: `ChainRushFlowTests.cs:60,82`·`ChainRushBotRaceTests.cs:45,74`·`ChainRushTutorialTests.cs:39,59`·`ChainRushRaceFieldTests.cs:807,810,839`(`benchPriorSettings` 패턴 이전 값 복원)·`RaceBotTests.cs:36,58`·`ChainRushProbeTests.cs:49,85`(`[Explicit]`))와 `RaceAssembler.DefaultRecords`·`DefaultGhosts` 사전 주입 seam 을 구현과 영향 픽스처에 반드시 포함한다.
- **`SpeedClass` enum · 트랙 에셋 이름 변경 영향**: `(int)speed` 와 `track` 이름(`TrackDefinition.name`)을 서명 페이로드에 포함하므로, 추후 `SpeedClass` enum 정수값을 재배치하거나 트랙 에셋 이름을 바꾸면 기존 서명 기록·고스트가 모두 무효화된다.
- **`TestLogs.AssertNoUnexpected()` 와 변조 테스트**: `BestRecords.TryGet` 과 `RaceAssembler.ShowGhost` 가 변조 감지 시 `Debug.LogError` 를 남기므로, PlayMode 변조 테스트에서는 반드시 `LogAssert.Expect(LogType.Error, ...)` 로 예상 에러를 명시해야 TearDown 로그 검사를 통과한다.
- **`KeepFinish` 의 `RecordTick` 틱 수 정확성 (`확인 못 함`)**: `RaceAssembler.cs:173-188,517-519` 에서 결승 틱의 `trace.Count` 가 항상 `circuit.Laps.TotalTicks` 와 정확히 같은지는 `Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt` 실행으로 실증한다. 만약 1틱 차이가 발견되면 멈추고 보고한다(`CLAUDE.md` §3-3).
- **`TrackPage.RefreshRecords` 반복 로그**: 변조된 PlayerPrefs 키를 자동 삭제하지 않으므로(S4), 사용자가 새 기록을 세우기 전까지는 로비 트랙 페이지를 열 때마다 해당 슬롯에서 `LogError` 가 1회씩 출력된다. 실제 플레이에서 거슬리면 1회성 알림 캐시 또는 명시적 "손상 기록 초기화" 버튼으로 후속 보완한다.
- **구현 주체 및 검토자 (`docs/RULES/CROSS-REVIEW.md` §7-6)**: 1단계는 `Assets/` 런타임(`Flow/`) + EditMode/PlayMode 테스트 + Unity MCP 검증을 포함하므로 **Claude Code 세션(메인 작업 트리)** 에서 구현한다. `구현: claude` 의 비시각 작업이며 Tier 1 이므로 병합 전 `unity-reviewer` 1회 + 독립 검토 **`codex`** 1회를 수행한다(`docs/RULES/CROSS-REVIEW.md` §7-5, §7-6).

---

## 5. M7 멀티 수신 경계 체크리스트 (S2, 이번 범위 밖)

`docs/DESIGN.md:13` 에 따라 v1.0 에서는 `Runtime/Net/` 을 동결한다. M7(멀티 재개) 착수 시 `Runtime/Net/` 에서 확인할 보안 경계 5건:

1. **수신 처리기 예외 격리**: `ServerInputBuffer.cs:56`(중복 틱 `InvalidOperationException`)·`RaceWire.cs:46`(남는 바이트 `InvalidDataException`)·`TickInput.cs:31-33`(잘못된 steer) 예외가 `RaceServer` 의 메시지 루프를 깨뜨리거나 다른 클라이언트 세션을 중단시키지 않도록 예외 경계·강제 연결 종료 정책 추가.
2. **앞선 틱 상한 (`ServerInputBuffer.cs:47-57`)**: `tick > consumedTick + MaxFutureTicks` 인 먼 미래 틱 입력 거부(메모리 무한 누적 차단).
3. **수신 빈도 상한**: 클라이언트별 단위 시간/틱당 최대 패킷 수 제한(플러딩 차단).
4. **출발 조건 연속 틱 검사 (`ServerInputBuffer.cs:61`)**: `HasBuffered(ticks)` 가 단순히 `pending.ContainsKey(1) && pending.Count >= ticks` 대신 `1..ticks` 연속 틱 존재를 확인하도록 보강(먼 미래 틱으로 출발 조건 조기 충족 차단).
5. **전송 · 연결 계층**: M7 호스팅/전송 방식 확정 후 연결 승인(`ConnectionApproval`), 프로토콜 버전 검증, 암호화(DTLS) 별도 설계.
