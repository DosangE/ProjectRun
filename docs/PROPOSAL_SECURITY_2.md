# 보안(값 변조 · 치트 방지) 구현 요청서 (§3-2) — 2단계 커스텀 트랙 JSON 서명 · 지름길 반영 최소 완주 틱

> 2026-12-21 작성 (Claude 서브, 비-Unity sparse worktree `docs/security-phase2-proposal`). 기준: `dev` `0212b6f` (보안 1단계 병합 직후).
> **Codex 반박 검토 반영 (2026-12-21, Antigravity, 대상 `9949b8e`)**: 6건(high 3·medium 3) 반영 — ① 잠긴 행(`Broken`) 포함 파싱 직후 검증 필드 공통 정리 및 제작기 재저장 세탁 회귀, ② 본선 원호 안쪽 경계 반지름 반영 및 최소 반지름+넓은 도로+지름길 주행 검증, ③ 가중 구간 스케줄링 `O(n log n)` 이진 탐색 + 외부 파일 크기/지름길 수 한계·대량 중복 회귀, ④ `Save` 동일 메모리 `byte[]` 직렬화·서명 및 `.sig` 단일 `FileStream` 최대 33 B 읽기(TOCTOU 제거), ⑤ `FromData` 도달 불가 경계 사례의 산식 단위/통합 테스트 분리, ⑥ `TrackMakerPlayTests` PlayMode 검증 범위 명시 추가(`select-tests.ps1` 동시 수정 시 Tier 1 ⑤).
> **이 문서는 구현 승인이 아니다.** 0절 결정 질문에 답을 받고, 4절 합의 요청서에 명시적 구현 승인("ㄱㄱ" 등)을 받은 뒤 구현을 시작한다.
> 출발점: `docs/HANDOFF.md:72` (보안 1단계 남은 것), `docs/DECISIONS.md:22,34-44` (2026-12-18 "보안 1단계" 범위 밖·안 한 것 9건·남은 것), `docs/DECISIONS.md:126` (2026-12-10 "서킷 제작기 2-A" Q2 — JSON 손 편집 검증 위조는 보안 단계로 넘김).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_SECURITY.md` (1단계, `CLAUDE.md` §2).
> 기존 자산 검색 근거 (§2): `git grep -n "HMAC\|\.sig\|Signature" 0212b6f -- R/Flow/CustomTrackFiles.cs R/Track/` → **0건** (커스텀 트랙 서명은 첫 사례). 재사용 대상: `R/Flow/RecordIntegrity.cs:13-96` (1단계 S5 공용 헬퍼 — 1단계 요청서 `docs/PROPOSAL_SECURITY.md:23` 이 "서킷 제작기 2단계(외부 공유 JSON 검증)" 재사용을 명시). `MinPlausibleTicks` 호출자는 `git grep -n "MinPlausibleTicks" 0212b6f -- Assets/` 로 런타임 3곳(`R/Flow/Lobby/TrackPage.cs:127`, `R/Flow/RaceAssembler.cs:504,571`)과 테스트 2곳(`E/BestRecordsTests.cs:190-200`, `T/ChainRushFlowTests.cs:1441`)뿐임을 확인했다.
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `ED/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`. **줄 번호는 모두 `0212b6f` 기준**(`git show 0212b6f:<경로>` 로 대조).

---

## 0. 착수 전 결정 질문

1단계 확정 사항(S1 "어렵게 만들기"·S3 구형 거부·S4 시끄럽게 무시·S5 `RecordIntegrity` 재사용, `docs/PROPOSAL_SECURITY.md:17-23`)은 그대로 이어받는다. 아래 네 가지를 정해야 착수할 수 있다. 각 질문의 **(권고)** 가 2·4절 설계의 기본값이다.

### P1. 커스텀 트랙 서명을 어디에 두나

| 선택지 | 내용 | 장점 | 단점 |
|---|---|---|---|
| **(a) 권고 — 옆 파일 `<id>.json.sig`** | JSON 파일 **원본 바이트 그대로**를 서명하고, 32 B 태그를 옆 파일에 둔다(1단계 `BestRecords` 의 `.sig` 키와 같은 모양) | JSON v1 형식·`TrackData`·`TrackCodec`·`TrackHash`(`R/Track/`) 불변 → Tier 1 ③ 회피. 바이트 그대로라 정규화(canonicalization) 문제가 없다. 손으로 쓴 JSON·AI 가 만든 JSON(`R/Track/TrackData.cs:13` "for an editor or an AI to build on")은 그대로 읽힌다 | 파일이 둘. `Save`·`Delete`·`DeleteFile` 이 짝을 같이 다뤄야 한다. JSON 만 공유하면 받는 쪽에서 검증 표시가 빠진다(미검증으로 달림) |
| (b) JSON 안 `signature` 필드 | `TrackData` 에 필드 추가, `formatVersion` 2 | 파일 하나, 공유해도 검증 유지 | 서명 필드를 뺀 **정규 바이트**가 필요하다 — `JsonUtility` 출력의 기계 간 바이트 동일성은 확인 못 함, 그래서 `TrackHash` 처럼 필드별 이진 직렬화를 새로 써야 한다(`R/Track/` 새 공개 API → Tier 1 ③). `TrackCodec.ParseJson` 은 버전 ≠ 1 을 거부하므로(`R/Track/TrackCodec.cs:24-25`) v1·v2 둘 다 읽는 분기, `RequiredKeys`(`R/Track/TrackData.cs:42-47`) 변경, 기존 파일 마이그레이션이 따라온다 |
| (c) 64비트 내용 해시만 서명 | `TrackHash.Compute` 값 + 검증 필드만 서명 | 구현이 가장 작다 | **비권고.** `TrackHash` 는 SplitMix64 체인(`R/Track/TrackHash.cs:23,107`)이라 암호 해시가 아니다. SplitMix64 는 전단사라 마지막 필드 값을 골라 같은 해시를 맞추는 2차 원상 공격의 비용을 확인 못 했다 |

### P2. 서명이 없거나 깨진 커스텀 트랙 파일을 어떻게 다루나

| 선택지 | 내용 |
|---|---|
| (a) 잠긴 행으로 거부 | `CustomTrackFiles.Broken` 경로(`R/Flow/CustomTrackFiles.cs:183-187`)로 보낸다. 가장 강하지만 2-A 이후 플레이어 폴더에 내보낸 서명 없는 트랙 전부(DECISIONS 2026-12-10 "2-C 후속" `docs/DECISIONS.md:56` 의 `custom_track`·`my-track`)와 손으로 쓴 JSON 이 타임어택도 못 달리게 된다 |
| **(b) 권고 — 미검증으로 격하** | 행은 열고 **검증 표시만 버린다**(타임어택만, 봇전 잠김 — 2-A Q1-a 의 미검증 동작 그대로, `R/Flow/LobbyMenu.cs:269`). 기록·고스트 키는 내용 해시(`TrackHash.CustomKey`, `R/Track/TrackHash.cs:98-102`)라 손 편집한 트랙은 어차피 새 기록 슬롯이다. 로그 정책: 2-3절 표 |
| (c) 내보내기·저장 때 자동 서명만 하고 읽을 때 검사 안 함 | 의미 없음 — 손 편집 위조가 그대로 통과한다(비권고) |

(b) 를 고르면 **"읽을 때 서명이 없으면 자동 서명"은 하지 않는다**(세탁 경로). 서명은 `CustomTrackFiles.Save` 에서만 만든다 — 에디터 내보내기(`ED/CircuitMakerWindow.cs:686`)와 인게임 제작기 저장(`R/Flow/Maker/InGameTrackMaker.cs:185`)이 둘 다 이 `Save` 를 거치므로 **내보내기 시 자동 서명**은 따로 만들 것 없이 따라온다.

### P3. 지름길이 긴 커스텀 트랙의 `MinPlausibleTicks` 오거부를 어떻게 푸나

지금 하한은 지름길을 보지 않고 `LapLength × LapCount ÷ 120 m/s` 다(`R/Flow/BestRecords.cs:53-58`). `LapLength` 는 본선 조각 길이의 합일 뿐이다(`R/Track/TrackDefinition.cs:412-420`).

| 선택지 | 내용 |
|---|---|
| **(a) 권고 — 본선 안쪽 경계 + 지름길 최단 랩 거리 산식** | 본선 원호도 안쪽 경계(`max(0, Radius − HalfWidth)`) 기준으로 하한을 잡고, 거기서 `서로 겹치지 않는 지름길 조합의 최대 절약 거리` (`O(n log n)` 이진 탐색 DP, 2-2절)를 뺀다. 본선 `Radius 20 m · HalfWidth 15 m` 처럼 안쪽 반지름이 중심선의 1/4 인 원호(`TrackDefinition.cs:18,21-22,88,597,621-629`)에서도 오거부하지 않으며, 하한이 **항상 지금 값 이하**로만 바뀌어 기존 `Valid` 기록이 깨지지 않는다 |
| (b) 단축 상한 | 지름길이 하나라도 있으면 `LapLength × k`(예: 0.5)로 낮춤. 단순하지만 k 근거가 없고, 지름길이 아주 길면 여전히 오거부한다 |
| (c) 적용 대상 축소 | 지름길 있는 커스텀 트랙은 하한을 1틱으로. 오거부는 없지만 그 트랙의 하한 검사가 사라진다(비권고) |

### P4. 자동 테스트 범위와 1단계 리뷰 미반영 9건

**P4-1. `KeepFinish` 하한 미달 분기·HUD "저장하지 않았습니다" 문구** (`R/Flow/RaceAssembler.cs:585-591`, `R/ChainRushHud.cs:1339-1345`) — 실제 완주로는 하한보다 빠를 수 없어 1단계에서 자동 테스트·화면 확인이 없었다(`docs/DECISIONS.md:44`).

| 선택지 | 내용 |
|---|---|
| **(a) 권고 — 판정을 순수 정적 함수로 빼고 EditMode 로 검사** | `KeepFinish` 의 "저장 안 함(시주행) / 저장 안 함(하한 미달) / 제출" 판정과 `FinishMessage` 의 문구 선택을 `public static` 순수 함수로 빼고(동작 불변), EditMode 에서 경우별로 단언한다. 런타임 테스트 훅을 만들지 않는다 |
| (b) 정적 테스트 seam + PlayMode | `RaceAssembler` 에 하한을 바꾸는 정적 훅(`DefaultRecords` 선례, `R/Flow/RaceAssembler.cs:87-94`)을 두고 실제 완주로 분기를 탄다. 하한을 바꾸는 훅이 런타임 코드에 남는다 |
| (c) 이번에도 자동 테스트 없음 | 지금 상태 유지 |

**P4-2. 1단계 리뷰 미반영 9건** (`docs/DECISIONS.md:35-43`) — 권고 포함/제외:

| # | 항목 (DECISIONS 줄) | 권고 | 이유 |
|---|---|---|---|
| 1 | `LobbyMenu.Records` 가 `Awake` 전 null (:35) | 제외 | 런타임 호출자 없음(1단계 판단 그대로) |
| 2 | 튜토리얼에서 `Records` setter 가 `ShowGhost` (:36) | 제외 | 런타임 대입 없음 |
| 3 | `Submit` 이 `TryGet` 대신 `Read` (:37) | 제외 | 이중 LogError 방지용 의도된 설계(`R/Flow/BestRecords.cs:124-125` 주석) |
| 4 | 지름길 긴 커스텀 트랙 `MinPlausibleTicks` 오거부 (:38) | **포함** | P3 |
| 5 | 저장소 대입마다 망가진 고스트 LogError 3회 (:39) | 제외 | 대입은 테스트에서만 |
| 6 | 다른 픽스처 레이스 저장소 SetUp 비우기 (:40) | 제외 | P3 (a) 는 하한을 낮추기만 해 새 `Tampered` 가 생기지 않는다 |
| 7 | traceBroken 인데 HUD 가 "고스트로 저장했습니다" (:41) | **포함 권고 (P4-1 (a) 일 때)** | 같은 `FinishMessage` 를 순수 함수로 빼므로 같이 고치는 비용이 작다. `KeepFinish` 의 traceBroken 분기(`R/Flow/RaceAssembler.cs:594-599`)는 고스트를 지우는데 문구(`R/ChainRushHud.cs:1344`)는 저장했다고 말한다 |
| 8 | 업데이트한 플레이어가 서명 없는 옛 기록에서 LogError (:42) | 제외 | S3·S4 설계, 사용자 확인 끝 |
| 9 | `Flow/` 파일 18개 (§1-2 15개 기준 초과) (:43) | 제외 (별도 합의) | 다만 **이번 단계는 `Flow/` 에 새 런타임 파일을 만들지 않는다**(서명 코드는 `CustomTrackFiles.cs` 안에) — `git ls-tree 0212b6f R/Flow/` `.cs` 18개 확인 |

---

## 1. 지금 코드가 하는 일 (근거)

1. **공용 서명 헬퍼 (`R/Flow/RecordIntegrity.cs`)**
   - `ComputeTag(string domain, byte[] payload)` (`:30-41`)는 앱 키로, `ComputeTag(byte[] key, …)` (`:44-59`)는 호출자 키로 HMAC-SHA256 을 계산한다. 입력은 `WriteString(domain)` + `WriteInt32(payload.Length)` + `payload` (`:53-55`)로 도메인과 페이로드 모두 길이 접두사가 붙는다.
   - `EqualsConstantTime` (`:63-70`)은 32 B 끼리만 같다고 본다. `WriteString`·`WriteInt32` (`:74-88`)가 필드 쓰기 규칙이다. 앱 키는 두 반쪽 XOR (`:18-27,90-95`). 이미 쓰는 도메인: `"PH.BestRecord.v2"` (`R/Flow/BestRecords.cs:50`), `"PH.GhostTrace.v2"` (`R/Flow/GhostTrace.cs:35`).

2. **최소 완주 틱 하한 (`R/Flow/BestRecords.cs`)**
   - `MaxPlausibleSpeed = 120f` (`:48`), `MinPlausibleTicks(track) = max(1, floor(LapLength × LapCount / 120 / Ticks.Seconds))` (`:53-58`, `Ticks.Seconds = 0.02f` — `R/Ticks.cs:10`).
   - `LapLength` 는 본선 조각 `Length` 합뿐이다(`R/Track/TrackDefinition.cs:412-420`). 지름길(`Shortcut`, `:142-165`)은 본선 `[FromS, ToS]` 를 오른쪽 1/4 회전(반지름 `Radius`) + 직선(`Straight`) + 오른쪽 1/4 회전으로 건너뛴다(`:138-140`, `ShortcutLine` `:474-483`). 지름길 중심선 길이는 `π·Radius + Straight` (`:164`).
   - 지름길 검증(`TryValidateShortcut`, `:778-810`)은 `FromS < ToS`(같은 랩 안, `:784`), `Radius ≥ 10`·`Straight > 0`(`:785-786`), `Radius − HalfWidth > 본선 반폭`(`:788-789`)을 본다. **지름길끼리 겹침·중첩 검사는 없다**(`:669-670` 이 지름길마다 따로 부를 뿐, 지름길 간 비교 코드 없음 — `git show 0212b6f:R/Track/TrackDefinition.cs | grep -n "shortcut"` 대조).
   - 내장 트랙 중 지름길이 있는 것: FINGER (`ED/ChainRushCircuitSceneBuilder.cs:174`), SUMMIT (`:196`). 이 두 트랙의 지금 하한 값과 지름길 반영 뒤 값은 **확인 못 함**(에셋 수치를 Unity 에서 읽어야 한다 — 구현 때 실측해 보고).
   - 하한을 쓰는 곳: 로비 기록 표시 `R/Flow/Lobby/TrackPage.cs:127`, 고스트 표시 `R/Flow/RaceAssembler.cs:504-510`, 완주 저장 `:571,586-591`. 세 곳 모두 `BestRecords.MinPlausibleTicks(definition)` 한 함수만 부르므로 **이 함수 하나를 고치면 셋이 같이 바뀐다.**

3. **완주 저장과 HUD 문구 (`R/Flow/RaceAssembler.cs`, `R/ChainRushHud.cs`)**
   - `KeepFinish` (`R/Flow/RaceAssembler.cs:566-603`): 비교용 `TryGet` (`:572`) → `KeepRecord == false` 면 저장 안 함 (`:576-584`) → `ticks < minTicks` 면 `LogError` + `LastFinishWasBest = false` (`:586-591`) → `Submit` (`:592`) → traceBroken·빈 trace 면 `LogError` + 고스트 삭제 (`:594-599`), 아니면 `Ghosts.Save` (`:601`).
   - `FinishMessage` (`R/ChainRushHud.cs:1339-1345`, `private`): 비교 없음/새 기록 아님 → "결승선 도착…", `KeepRecord == false` → "새 기록! (저장하지 않음)", 그 밖은 `LastFinishWasBest ? "새 기록! 고스트로 저장했습니다." : "새 기록이지만 저장하지 않았습니다 (기록 검사 실패)."` (`:1344`). traceBroken 으로 고스트를 지운 경우도 "고스트로 저장했습니다" 가 된다(미반영 7번).
   - 테스트: `KeepRecord == false` 경로는 PlayMode `Race_FinishWithoutKeepRecord_IsComparedButKeepsNoBestOrGhost` 가 HUD 문구까지 단언한다(`T/ChainRushFlowTests.cs:1295-1332`). 하한 미달 **기록**의 고스트 숨김은 `Race_ABestFasterThanTheTrackAllows_RacesWithoutItsGhost_Loudly` (`:1435-1446`)가 덮는다. 하한 미달 **완주**(`:586-591`)와 `:1344` 의 거부 문구를 단언하는 테스트는 없다(`git grep -n "저장하지 않았" 0212b6f -- Assets/_Project/Scripts/Tests/` 0건).

4. **커스텀 트랙 파일 (`R/Flow/CustomTrackFiles.cs`)**
   - `List` (`:63-71`)는 폴더의 `*.json` 을 이름순으로 `Read` (`:148-173`)한다. `Read` 는 `File.ReadAllText` → `TrackCodec.ParseJson` (`:154`), 파일명 ≠ id 면 잠김(`:161-163`), 검증 실패·`IsLaunchReady` 실패면 잠김(`:164-170`), 그 밖은 `verified = data.AuthorVerified && data.VerifiedHash == TrackHash.ToHex(TrackHash.Compute(data))` (`:171`).
   - **위조 경로 (2-A Q2 가 보안 단계로 넘긴 것, `docs/DECISIONS.md:126`)**: `authorVerified` 를 `true` 로, `verifiedHash` 를 `TrackHash` 값으로 손으로 적으면 `:171` 이 그대로 검증됨으로 보고 봇전이 열린다(`R/Flow/LobbyMenu.cs:269` 가 `entry.Verified` 를 넘김). 해시는 공개 알고리즘이라 누구나 계산할 수 있다.
   - `Save` (`:77-101`)는 임시 파일 → `File.Replace`/`File.Move` 로 원자적으로 바꾸고, `Delete(id)` (`:103-107`)·`DeleteFile(fileName)` (`:111-126`)는 JSON 하나만 지운다. 실패 파일은 `Broken` (`:183-187`)이 `LogError` 후 잠긴 행으로 돌려준다(Q3-a 2-A).
   - **세탁 경로 (정상 행 + 잠긴 행 모두)**: 인게임 제작기 `LoadById` 는 목록 항목의 `Data` 를 `Verified`·`Problem` 검사 없이 그대로 복제한다(`R/Flow/Maker/InGameTrackMaker.cs:201-210`, `AuthorVerified`·`VerifiedHash` 포함). 게다가 `CustomTrackFiles.cs:161-169,183-187` 은 파일명 불일치·검증 실패로 잠긴 `Broken` 행에도 파싱된 `Data` 를 돌려주고 `InGameTrackMaker.cs:522-523` 은 `Data != null` 이면 열기를 허용한다. 그대로 `Save` (`:185`)하면 정상 행뿐 아니라 **파일명이 id 와 다른 미서명 잠긴 초안도 제작기를 거쳐 정상 파일명으로 서명 세탁**된다 → 2-3절에서 파싱 직후 모든 반환 경로 공통으로 막는다.

5. **커스텀 트랙 JSON 형식 (`R/Track/`)**
   - `TrackData.FormatVersion = 1` (`R/Track/TrackData.cs:17`), 검증 필드 `authorVerified`·`verifiedHash` (`:24-25`), 필수 키 20개 (`:42-47`). `TrackCodec.ParseJson` 은 필수 키·버전 1·id·16자리 소문자 hex·목록·유한값을 검사한다(`R/Track/TrackCodec.cs:14-43`). 모르는 키를 거부하는 코드는 없다(`JsonUtility.FromJsonOverwrite` 의 모르는 키 처리 동작은 엔진 소스라 확인 못 함).
   - `TrackHash` 는 제목·Look·검증 필드를 빼고 경주에 영향 주는 값만 섞는다(`R/Track/TrackHash.cs:6-10`). 그래서 기록·고스트 키 `Custom_<id>_<hash>` (`:98-102`)는 검증 필드·제목을 손으로 바꿔도 같다.
   - `TrackReport` 의 `verified` 줄(`R/Track/TrackReport.cs:57`)과 `TrackEditorOps` 의 초안 검증 판정(`R/Flow/Maker/TrackEditorOps.cs:133-134`)도 해시만 본다(작성자 측 상태 표시).

6. **제작기의 쓰기 경로**
   - 에디터 창: 게임 목록 내보내기 `ExportToGame` (`ED/CircuitMakerWindow.cs:670-697`)가 `CustomTrackFiles.Player.Save` (`:686`) — 미검증이면 검증 필드를 비우고(`:674-678`) 내보낸다. 리포 초안 저장 `SaveJson` (`:736-750`)은 `File.WriteAllText` 로 `Data/CustomTracks/` 에 직접 쓴다(`:747`, 게임은 읽지 않음 — 2-A Q5). 시주행 완주 표시 `:995-1006`.
   - 인게임 제작기(2-B, 개발 빌드 전용): `SaveCurrent` → `store.Save(draft)` (`R/Flow/Maker/InGameTrackMaker.cs:185`). 완주 검증 표시는 `TrackEditorSession.MarkTestDriveFinished` (`R/Flow/TrackEditorSession.cs:93-104`)가 해시를 맞춰 세운다.

7. **테스트·선택기**
   - `E/CustomTrackFilesTests.cs`: 검증 파일은 모두 `files.Save(...)` 로 만든다(`:78-95`, `:152-185`). 손으로 쓴 파일(`:101`, `:115`, `:199`)은 모두 잠김 사유 단언용이다.
   - PlayMode 에서 검증 트랙을 만드는 헬퍼도 `customTracks.Save(data)` (`T/ChainRushFlowTests.cs:600-614`). `T/TrackMakerPlayTests.cs:122` 는 `copy.json` 을 손으로 써서 바로 `DeleteFile` 로 지운다(잠긴 행 경로).
   - `E/BestRecordsTests.cs:190-200` 은 지름길 없는 기본 `TrackDefinition` 으로 `MinPlausibleTicks` 공식을 단언한다(`TrackDefinition.shortcuts` 기본값 빈 목록 — `R/Track/TrackDefinition.cs:278`). `E/RecordIntegrityTests.cs` 5건(`:25-74`).
   - `tools/select-tests.ps1`: `CustomTrackFiles.cs` 전용 규칙 `:116`(로비 `Lobby_`·`Title_` 테스트만, 지문 없음), `RaceAssembler.cs` `:107`(Lap 전체 포함), `Maker/`·`TrackEditorSession.cs` `:112`, `ChainRushHud.cs` `:123`, 그 밖 `Flow/` 는 `:117`(`ChainRushFlowTests`·`ChainRushProfileTests`).

---

## 2. 2단계 상세 설계 (0절 권고 기준)

### 2-1. 도메인 분리 — `RecordIntegrity` 재사용 (새 헬퍼 없음)

- 새 도메인 `"PH.CustomTrack.v1"` (상수 `private const string SignDomain`, `CustomTrackFiles` 안). 기존 두 도메인과 문자열이 달라 같은 바이트라도 태그가 겹치지 않는다(`RecordIntegrity.cs:53` 도메인 길이 접두사).
- `RecordIntegrity.cs` 는 **고치지 않는다**. `ComputeTag(domain, payload)` 와 `EqualsConstantTime` 만 부른다.

### 2-2. `MinPlausibleTicks` 본선 안쪽 경계 · 지름길 반영 (P3 (a), `R/Flow/BestRecords.cs:53-58` 만 수정)

- **산식**:
  - **본선 구간 안쪽 경계 길이**(`TrackDefinition.cs:18,21-22,88,597,621-629`): 본선 원호는 `Radius = 20 m`, `HalfWidth = 15 m` 일 때 안쪽 반지름이 `5 m`(중심선 길이의 1/4)이므로 중심선 `LapLength` 를 그대로 쓰면 실제 안쪽 주행이 산식보다 짧아져 2.18배 속도 여유만으로 안전성이 증명되지 않는다. 따라서 본선 각 조각의 하한 길이를 직선은 `Length`, 원호는 `ArcAngle · max(0, Radius − HalfWidth)` 비율로 계산하고(지름길이 건너뛰는 구간 `[FromS, ToS]` 에 대응하는 본선 안쪽 길이 `mainInner(FromS, ToS)` 도 같은 비율로 산출), 구현 착수 전 `TrackDefinition` 의 공개 조각 접근자 유무를 확인한다.
  - 지름길 i 의 통과 하한 `pathᵢ = π·max(0, Radiusᵢ − HalfWidthᵢ) + Straightᵢ` (안쪽 가장자리 — 중심선 `π·Radius + Straight`(`TrackDefinition.cs:164`)보다 짧아 보수적).
  - 지름길 i 가 줄이는 거리 `saveᵢ = max(0, mainInner(FromSᵢ, ToSᵢ) − pathᵢ)`. 0 이하면 그 지름길은 무시한다(돌아가는 길).
  - 한 랩에 함께 탈 수 있는 지름길은 구간 `[FromS, ToS]` 가 서로 겹치지 않는 것들이다(지름길 A 를 타면 `ToSᵃ` 로 복귀하므로 그 사이에서 갈라지는 B 는 지나친다). 최대 절약 `maxSave` 는 **가중 구간 스케줄링** — `ToS` 로 정렬 후 정렬된 `ToS` 배열에서 `p(k)`(`ToS ≤ FromSₖ` 인 마지막 인덱스)를 **이진 탐색**해 `best[k] = max(best[k−1], saveₖ + best[p(k)])` 로 **`O(n log n)`** 계산한다(`TrackCodec.cs:130-137`·`TrackDefinition.cs:669-670`·`TrackReport.cs:113-123` 이 지름길 개수·중복을 제한하지 않아 로비 `TrackPage.cs:118-127` 에서 이차 시간 지연이 생기는 것을 방지).
  - `minLap = max(0, mainInnerLap − maxSave)`, `MinPlausibleTicks = max(1, floor(minLap × LapCount / MaxPlausibleSpeed / Ticks.Seconds))`. 모든 랩이 같은 지름길을 탈 수 있으므로 `× LapCount`.
  - 위치: `BestRecords` 안의 순수 계산 헬퍼(단위 테스트 진입점 포함 — 예: `public static double ShortestLapLength(...)` 또는 `ComputeMinPlausibleTicks(...)`) — `TrackDefinition` 공개 속성만 읽는다. **`R/Track/` 는 고치지 않는다**(Tier 1 ③ 회피).
- **경계 사례** (`TrackDefinition.FromData` `:335-338,785-789` 가 무효 정의를 `ArgumentException` 으로 먼저 막으므로, **유효 정의 통합 테스트**와 **산식 순수 헬퍼 단위 테스트**로 나눠 EditMode 로 모두 단언):

  | 사례 | 구분 | 기대 |
  |---|---|---|
  | 지름길 0개 · 직선/원호 안쪽 경계 | 통합 | 직선 트랙은 기존 값과 동일(`E/BestRecordsTests.cs:190-200` 통과), 원호 트랙은 안쪽 반지름 반영으로 ≤ 기존 값 |
  | 돌아가는 지름길 (`save ≤ 0`) | 통합 | 지름길 0개와 같다 |
  | 연속 (`ToSᵃ ≤ FromSᵇ`) | 통합 | 두 절약의 합 |
  | 부분 겹침·중첩 (`B ⊂ A`)·같은 구간 중복 | 통합 | 함께 못 타므로 큰 쪽 하나 |
  | 대량 중복 지름길(예: 2,000개) | 통합 | `O(n log n)` 으로 지연 없이 정확한 값 반환 |
  | 최소 반지름(`20 m`)·넓은 반폭(`15 m`)·지름길 조합 주행 | PlayMode 실측 | 정상 완주가 거부되지 않음 확인 |
  | `Radius − HalfWidth ≤ 0` (`FromData` `:788` 이 사전 차단) | 산식 단위 | `max(0, …)` 로 0 — 하한이 더 낮아지는 쪽(보수적) |
  | `maxSave ≥ mainInnerLap` | 산식 단위 | `minLap = 0` → 결과 1틱 |
  | 비유한값(NaN·∞) 길이 (`FromData` 가 사전 차단) | 산식 단위 | `ArgumentException` 으로 시끄럽게 실패(§5, 기본값 대체 없음) |
  | 오픈 코스 (`LapCount` 1, `LapLength` 에 런아웃 제외 `:287`) | 통합 | 같은 산식 |

- **단조성**: `mainInnerLap ≤ LapLength` 이고 `maxSave ≥ 0` 이므로 새 하한 ≤ 지금 하한. 기존 `Valid` 기록·고스트 짝은 그대로 `Valid` 이고, 서명 페이로드(`BestRecords.cs:149-160`)는 하한을 담지 않아 서명이 바뀌지 않는다. FINGER·SUMMIT 하한은 낮아진다(값은 구현 때 실측 보고).
- **알려진 느슨함 (그대로 둠)**: 체크포인트(지름길이 건너뛴 구간의 체크포인트 요구 여부는 `LapCounter` 를 대조하지 않아 확인 못 함)·그래플 스윙의 공중 경로는 산식에 넣지 않는다. 본선 원호·지름길 안쪽 경계까지 하한에 반영한 뒤 남는 오차는 실제 최단보다 낮거나 같은 방향이며, 120 m/s 가 부스트 최고 55 m/s 의 2.18배인 1단계 여유(`docs/PROPOSAL_SECURITY.md:78`)가 남는다.

### 2-3. 커스텀 트랙 서명 (P1 (a) · P2 (b), `R/Flow/CustomTrackFiles.cs` 만 수정)

- **파일**: `<id>.json` 옆 `<id>.json.sig` — 32 B 원시 바이트(Base64 아님). `List`·`FindFileNameForId` 의 `*.json` 패턴(`:67,134`)에 걸리지 않는다.
- **서명 페이로드·바이트 경계**:
  - `payload = [WriteString(fileName)][JSON 파일 원본 바이트 전부]` (`fileName` = `"<id>.json"`). `ComputeTag` 가 payload 전체 길이를 다시 접두사로 붙인다(`RecordIntegrity.cs:54`).
  - 원본 바이트를 그대로 서명하므로 공백·줄바꿈·필드 순서까지 고정된다 — 정규화가 없다. 파일명을 묶어 다른 이름 옆으로 `.sig` 를 옮겨도 맞지 않는다(어차피 파일명 = id 검사 `:161-163` 가 있지만 이중으로 막는다).
- **읽기 (`Read`, `:148-173`)**:
  1. **단일 열린 `FileStream`** 으로 JSON 바이트를 크기 상한(예: 1 MB, 상한+1바이트까지 읽어 초과 시 잠긴 행 거부 — 초대용량 외부 파일 OOM 방지) 안에서 **한 번**만 읽고, 그 바이트 배열로 서명 검사와 `UTF8` 디코드 → `ParseJson` 을 모두 한다(1단계 `GhostFiles` TOCTOU 지적과 같은 교훈, `docs/DECISIONS.md:19,32`). 지금의 `File.ReadAllText` (`:154`) 는 BOM 을 벗기므로, 바이트 디코드도 BOM 을 같은 방식으로 다루는지 구현 때 테스트로 고정한다(`Save` 는 BOM 없이 쓴다 `:92`).
  2. `.sig` 도 `FileInfo.Length` 분리 검사 대신 **단일 열린 `FileStream` 에서 최대 33바이트만 읽어 정확히 32바이트인지 검사**한다(TOCTOU 제거 — 32바이트가 아니거나 읽기 실패면 "깨진 서명").
  3. **파싱 직후 검증 필드 공통 정리 (정상 행 + `Broken` 잠긴 행 모두)**: 파일명 일치(`:161-163`)·`TryFromData`(`:164-165`)·`IsLaunchReady`(`:166-170`) 검사 **이전**에 서명 검사를 통과하지 못한 모든 `TrackData` 의 `AuthorVerified = false`, `VerifiedHash = ""` 를 메모리에서 지운다. 그래야 정상 행 격하뿐 아니라 **파일명 불일치·검증 실패로 `Broken` 이 된 잠긴 행을 인게임 제작기(`InGameTrackMaker.cs:201-210,522-523`)로 열어 재저장해도 위조된 검증 표시가 서명 세탁되지 않는다**(1-4 세탁 경로). `TrackHash` 는 검증 필드를 보지 않으므로 기록 키(`Definition.name`)는 바뀌지 않는다.
  4. 판정과 로그 (P2 (b), 정상 행 기준):

     | 상태 | 검증 표시 | 로그 |
     |---|---|---|
     | `.sig` 맞음 | 지금 규칙(`:171`) 그대로 | 없음 |
     | `.sig` 없음 + 파일이 검증을 주장하지 않음(`authorVerified == false`) | 미검증 | 없음 — 손으로 쓴 JSON·미검증 내보내기와 같은 정상 상태 |
     | `.sig` 없음 + 검증 주장 | **미검증으로 격하** | `LogError` ("…has no signature; raced as unverified until the maker saves it again.") — 1단계 S3 옛 기록과 같은 성격 |
     | `.sig` 있음 + 불일치·크기 오류·읽기 실패 | **미검증으로 격하** | `LogError` (사유 포함) |
  5. 정상 행은 잠그지 않는다(`Problem` 빈 문자열). 잠긴 행 사유(`Broken`, `:183-187`)는 지금 그대로 읽기·검증·`IsLaunchReady` 실패에만 쓰되, 그 `Broken` 의 `Data` 도 3번에 따라 서명 미통과 시 검증 필드가 지워진 상태다.
- **쓰기 (`Save`, `:77-101`)**: JSON 을 **한 번 직렬화한 동일 메모리 `byte[]`** 로 임시 파일 쓰기(→ 교체)와 HMAC 계산(→ `.sig` 임시 파일 쓰기 → 교체)을 모두 수행한다(교체된 경로를 다시 읽지 않아 저장 대상과 서명 대상이 어긋날 수 없다). 두 교체 사이에서 실패하면 JSON 은 새것·`.sig` 는 옛것이 되어 다음 `List` 가 "불일치 → 미검증 + LogError" 로 시끄럽게 알린다(검증 표시가 몰래 남지 않는 쪽으로 실패). `.sig` 쓰기 예외는 지금 `Save` 와 같이 호출자에게 던진다(에디터 `ED/CircuitMakerWindow.cs:688-694`, 인게임 `InGameTrackMaker.cs:193-198` 이 이미 `IOException`·`UnauthorizedAccessException` 을 받아 표시한다).
- **삭제**: `Delete(id)` (`:103-107`)·`DeleteFile(fileName)` (`:111-126`)는 짝 `.sig` 도 지운다(같은 폴더 경계 검사 안에서). `.sig` 만 남은 고아 파일은 `List` 가 보지 않는다.
- **제작기 경로**:
  - 에디터 1단계 `ExportToGame` (`ED/CircuitMakerWindow.cs:686`)·인게임 2-B `SaveCurrent` (`InGameTrackMaker.cs:185`)는 코드 변경 없이 `Save` 를 통해 서명된다.
  - 에디터 `SaveJson` (`:736-750`, 리포 `Data/CustomTracks/`)은 게임이 읽지 않으므로 서명하지 않는다.
  - **한계**: 에디터 창은 임의 JSON 을 열어(`OpenJson`, `:699-`) 그대로 내보낼 수 있고, 그때 파일의 검증 필드가 서명된다. 에디터·프로젝트를 가진 사람은 앱 키도 가진다(S1 범위) — 이 경로는 막지 않는다.
- **기존 플레이어 파일**: 2-A 이후 내보낸 검증 트랙은 `.sig` 가 없어 첫 로비에서 `LogError` + 미검증이 된다. 제작기에서 다시 내보내면(또는 인게임 제작기에서 열어 다시 시주행·저장) 서명된다. 자동 마이그레이션은 하지 않는다(세탁 경로가 되므로).

### 2-4. `KeepFinish`·HUD 문구 테스트 가능화 (P4-1 (a) · 미반영 7번)

- `R/ChainRushHud.cs:1339-1345` 의 문구 선택을 `public static string FinishMessageFor(bool compared, bool isNewBest, bool keepRecord, bool kept, bool ghostKept)` 로 뺀다(`InternalsVisibleTo` 없음 — 1단계 `docs/PROPOSAL_SECURITY.md:70` 근거 그대로 `public`). 인스턴스 `FinishMessage` 는 이 함수를 부르기만 한다.
- 미반영 7번: `kept && !ghostKept` 이면 "새 기록! (고스트는 저장하지 못했습니다)" 처럼 사실대로 말한다(문구는 구현 때 사용자에게 한 번 보인다). 이를 위해 `RaceAssembler` 에 `public bool LastFinishKeptGhost { get; private set; }` 를 더하고 `KeepFinish` 의 `:594-602` 두 분기에서 세운다.
- `KeepFinish` 의 분기 판정(`:576`, `:586`)을 `public static` 순수 함수(예: `RaceAssembler.KeepDecision(int ticks, int minTicks, bool keepRecord)` → 열거형 `TestDrive`·`BelowMinimum`·`Submit`)로 빼고 `KeepFinish` 가 그 결과로 지금과 같은 일을 한다. 로그 문구·순서는 바꾸지 않는다.
- EditMode 로 단언: 하한 미달 → `BelowMinimum`, 하한과 같음 → `Submit`, 시주행 → `TestDrive`; 문구 함수의 다섯 경우(비교 없음·새 기록 아님·시주행·하한 미달 "기록 검사 실패"·고스트 없이 저장).
- (b) 를 고르면 위 대신 `RaceAssembler` 에 하한 정적 seam 과 PlayMode 1건을 더한다(4절 "건드릴 것" 이 달라진다).

### 2-5. 에러 로그 정책 요약 (§5)

- 빈 `catch` 없음. `.sig` 읽기의 `IOException`·`UnauthorizedAccessException` 은 "깨진 서명" 으로 격하 + `LogError`(예외 메시지 포함) — 파일 하나가 로비를 멈추지 않게 한 2-A 판단(`docs/DECISIONS.md:136`)과 같다. JSON 자체 읽기 실패는 지금처럼 잠긴 행(`:156-160`).
- `CustomTrackFiles` 의 `LogError` 컨텍스트 오브젝트 없음(`docs/HANDOFF.md:77`)은 그대로(MonoBehaviour 아님).
- `MinPlausibleTicks` 비유한값은 예외. 기본값 대체 없음.

---

## 3. 위험 · Tier 판정 · 검증 계획

### 3-1. 위험 · 확인 못 한 것

- **앱 키 한계(S1)**: 키 추출자는 커스텀 트랙 검증도 위조할 수 있다. 막는 것은 손 편집·해시 재계산 수준이다.
- **업데이트 직후 LogError**: 기존 검증 커스텀 트랙마다 로비 로드 때 `LogError` 1회(재저장 전까지 반복). 1단계 S3 와 같은 성격 — 사용자 확인 항목에 넣는다.
- **PlayMode 로그 검사**: `TestLogs.AssertNoUnexpected()` 는 경고도 실패로 본다(`docs/DECISIONS.md:60` Token refresh 사례). 기존 PlayMode 의 검증 트랙은 모두 `Save` 로 만들어 서명되므로 새 로그가 없을 것으로 보지만, 로비를 여는 픽스처 전부의 폴더 내용은 실행으로 확인한다.
- **BOM·디코드**: `ReadAllText` → `ReadAllBytes` + 디코드 전환 때 BOM 처리 차이(2-3 읽기 1). 테스트로 고정.
- **확인 못 함**: FINGER·SUMMIT 하한의 실제 값 변화, `LapCounter` 가 지름길 구간 체크포인트를 요구하는지, `JsonUtility` 의 모르는 키 처리, 플레이어 빌드의 `persistentDataPath`(2-A 남은 것 그대로).

### 3-2. Tier 판정 (`docs/RULES/CROSS-REVIEW.md` §7-5 표 `:36-39`)

- Tier 1 조건 대조: ① asmdef·`Scripts/` 밖 `.cs` 없음 ② `Ticks.cs` 등 핵심 파일 없음 ③ `R/Track/**` 수정 없음(2-2·2-3 모두 `Flow/` 안에서 처리 — **P1 (b) 를 고르면 ③ 해당**) ④ 에디터 빌더 없음 ⑤ 기존 테스트 단언 수정 없음(새 메서드만 추가, `select-tests.ps1` 수정 없음) → **Tier 1 아님**.
- Tier 2: `Flow/**`(`CustomTrackFiles.cs`·`BestRecords.cs`·`RaceAssembler.cs`) + `ChainRushHud.cs` 합산이 100줄을 넘을 것으로 본다 → **Tier 2 예상**. 100줄 이하면 Tier 4. 실제 diff 줄 수로 병합 전에 다시 판정한다.
- 리뷰: `구현: claude` 기준 병합 전 `unity-reviewer` 1회 + 독립 검토 `codex` 1회(`CROSS-REVIEW.md` §7-5·§7-6).

### 3-3. 테스트 범위 (`docs/RULES/VERIFICATION.md` §4-4)

- **EditMode**: 전체(고정 출력, 약 4.5 s — `docs/HANDOFF.md:48`). 새 테스트:
  - `E/CustomTrackFilesTests.cs`: 저장하면 `.sig` 생김·목록 검증 유지 / JSON 1바이트 변조 → 미검증 + `LogError` + `Data.AuthorVerified == false` / `.sig` 삭제·33바이트 초과·크기 오류·다른 파일 `.sig` 복사 / 검증 주장 없는 무서명 → 로그 없이 미검증 / `Delete`·`DeleteFile` 이 `.sig` 도 지움 / 격하된 정상 항목 및 **파일명 불일치·검증 실패로 잠긴(`Broken`) 미서명 항목**의 `Data.AuthorVerified == false` 확인 및 재저장 세탁 차단 / JSON 크기 상한 초과 거부 / BOM 붙은 파일.
  - `E/BestRecordsTests.cs`: 2-2 표의 **유효 정의 통합 테스트**(직선/원호 안쪽 경계·돌아감·연속·겹침·중첩·중복·대량 중복 2,000개·내장 FINGER·SUMMIT 단조성)와 **산식 순수 헬퍼 단위 테스트**(`Radius − HalfWidth ≤ 0`·`maxSave ≥ mainInnerLap`·비유한값 예외)를 분리해 모두 단언.
  - 2-4 판정·문구 함수 (P4-1 (a)).
- **PlayMode**: `tools/select-tests.ps1 -Range dev...HEAD` 출력이 하한이며, `VERIFICATION.md` §4-4 (`:102`) 영향 평가에 따라 선택기가 빠뜨리는 테스트를 명시적으로 더한다.
  - 예상 선택기 규칙: `CustomTrackFiles.cs` `:116`(로비 `Lobby_`·`Title_`), `BestRecords.cs` `:117`(`ChainRushFlowTests`·`ChainRushProfileTests`), `RaceAssembler.cs` `:107`, `ChainRushHud.cs` `:123`.
  - **영향 평가 필수 추가**: **`TrackMakerPlayTests`** (`T/TrackMakerPlayTests.cs:102-118` 이 `SaveCurrent`·`LoadById`·덮어쓰기를 직접 검사하며, `select-tests.ps1:116` 규칙에 빠져 있음 — 잠긴 미서명 초안을 열어 재저장해도 봇전이 열리지 않는 회귀 포함) + 최소 반지름(`20 m`)·넓은 반폭(`15 m`)·지름길 조합 트랙 주행 하한 미거부 검증.
  - **Lap 제외 근거**: `RaceAssembler.cs` 변경은 `KeepFinish` 판정 추출과 `LastFinishKeptGhost` 뿐이고 트랙·속도·프로필 전달과 주행 시뮬은 바뀌지 않는다(1단계와 같은 판단, `docs/DECISIONS.md:28`). `Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt` (`T/ChainRushFlowTests.cs:1168`)·`Race_FinishWithoutKeepRecord_…` (`:1295`)는 완주 저장 계약 테스트라 이름으로 포함한다.
  - 서킷 지문은 선택기가 고르면 돌린다(`0x1E5504DE6FBF58B6` 불변 기대).
  - `[Explicit]` (`ChainRushProbeTests`·`CustomTrackLapTests`·`BotLapBench`)는 컴파일만.
- 실행마다 `tools/test-runs.ps1 -Record`.

### 3-4. `tools/select-tests.ps1` 갱신 필요 여부

- **권고안 기준 수정 안 함 — 대신 3-3절에 `TrackMakerPlayTests` 를 영향 평가 필수 추가로 고정**. `CustomTrackFiles.cs` 규칙(`:116`)에 `TrackMakerPlayTests` 를 넣거나 `BestRecords.cs` 규칙을 좁히려면 `Assets/` 변경과 함께 `tools/select-tests.ps1` 을 고치게 되어 `CROSS-REVIEW.md:36` **Tier 1 ⑤** 가 된다(이번 브랜치에서는 선택기를 고치지 않고, 별도 합의 시 `select-tests.ps1` 단독 브랜치로 보강).

---

## 4. 구현 합의 요청서 (§3-2 초안 — P1 (a) · P2 (b) · P3 (a) · P4-1 (a) · P4-2 권고 기준)

```
목표:        커스텀 트랙 JSON 에 HMAC 서명(.json.sig)을 붙여 손 편집한 검증 표시를 미검증으로 격하하고,
             MinPlausibleTicks 가 지름길을 반영해 긴 지름길 트랙의 정당한 완주를 거부하지 않게 하며,
             KeepFinish 하한 미달 분기와 결과 문구를 자동 테스트로 덮는다.

건드릴 것:
  R/Flow/CustomTrackFiles.cs:77-126,148-187
    — Save 가 동일 메모리 byte[] 로 JSON 원자 쓰기와 .json.sig 계산·원자 쓰기를 모두 수행(도메인 "PH.CustomTrack.v1",
      payload = 파일명 + JSON 원본 바이트), Read 가 JSON(크기 상한)과 .sig(최대 33 B)를 각각 단일 FileStream 으로 읽어
      파싱 직후 Broken 포함 모든 반환 경로에서 서명 미통과 Data 의 검증 필드를 메모리에서 지움(정상 행 검증 주장 시 LogError),
      Delete/DeleteFile 이 .sig 도 지움
  R/Flow/BestRecords.cs:46-58
    — MinPlausibleTicks 에 본선 원호 안쪽 경계 + 겹치지 않는 지름길 O(n log n) 최대 절약 반영, 산식 순수 헬퍼 분리·비유한값 예외
  R/Flow/RaceAssembler.cs:100-106,566-603
    — KeepFinish 분기 판정을 public static 순수 함수로 추출(동작·로그 불변),
      LastFinishKeptGhost 속성 추가(미반영 7번)
  R/ChainRushHud.cs:1339-1345
    — 문구 선택을 public static FinishMessageFor(...) 로 추출, 고스트 없이 저장한 새 기록 문구 수정(미반영 7번)
  E/CustomTrackFilesTests.cs — 새 테스트 메서드만 추가 (3-3절 목록, Broken 재저장 세탁·크기 상한 포함)
  E/BestRecordsTests.cs     — 새 테스트 메서드만 추가 (2-2절 유효 정의 통합 + 산식 순수 헬퍼 단위·대량 중복 2,000개)
  T/TrackMakerPlayTests.cs  — 새 테스트 메서드만 추가 (잠긴 미서명 초안 열기→재저장 시 봇전 미허용 회귀)

새로 만들 것 (§1-1 세 줄):
  1) 목적: KeepFinish 판정과 결과 화면 문구 함수를 EditMode 에서 검사하기 위해
     경로: Assets/_Project/Scripts/Tests/EditMode/FinishKeepTests.cs
     형태: 테스트 (EditMode)
  (런타임 새 파일 없음 — 서명 코드는 CustomTrackFiles.cs 안. 새 .meta 는 Unity 가 발급)

검증 방법 (§4-3, §4-4):
  컴파일: AssetDatabase.Refresh → Editor.log Tundra build success + Console Error 0 원문
  EditMode: 전체 실행 (새 CustomTrackFiles·BestRecords·FinishKeep 테스트 포함)
  PlayMode: tools/select-tests.ps1 -Range dev...HEAD 출력 기준(하한) + 영향 평가 필수 추가(TrackMakerPlayTests,
            최소 반지름·넓은 반폭·지름길 조합 주행 하한 미거부 검증), Lap 은 3-3절 근거로 제외,
            Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt·
            Race_FinishWithoutKeepRecord_IsComparedButKeepsNoBestOrGhost 는 이름으로 포함, 지문은 고르면 실행
  실행 기록: 매 실행 tools/test-runs.ps1 -Record
  실측 보고: FINGER·SUMMIT 의 MinPlausibleTicks 옛 값 → 새 값 (읽기 전용 Unity_RunCommand, 코드 전문 사전 제시)
  리뷰: 실제 diff 로 Tier 재판정(예상 Tier 2) → 병합 전 unity-reviewer 1회 + codex 1회
  사용자 플레이 확인:
    ① 제작기에서 검증 트랙 내보내기 → 로비 봇전 열림
    ② 그 JSON 의 title 이나 authorVerified 를 손으로 고침 → 로비 타임어택만·Console LogError 1건
    ③ 다시 내보내기 → 봇전 다시 열림
    ④ (만들 수 있으면) 긴 지름길 커스텀 트랙 타임어택 완주 → 기록 저장
    ⑤ 업데이트 전 내보낸 검증 트랙이 미검증 + LogError 로 보이는 것 확인

안 하는 것:
  - R/Track/** (TrackData·TrackCodec·TrackHash·TrackReport·TrackDefinition) 변경, JSON formatVersion 변경
  - 서명 없는 기존 커스텀 트랙 자동 서명·마이그레이션 (세탁 경로)
  - 에디터 SaveJson(리포 Data/CustomTracks/) 서명, 에디터 창에서 연 임의 JSON 의 검증 필드 검사
  - RecordIntegrity.cs 변경, 앱 키 교체·난독화 강화
  - 1단계 미반영 1·2·3·5·6·8·9번 (0절 P4-2 표)
  - tools/select-tests.ps1 변경, 기존 테스트 단언 수정
  - Runtime/Net/ 수신 경계 (M7), 씬·프리팹·에셋·ProjectSettings·Packages 변경
배정:      메인 직접 (파견 없음 — 지시가 있으면 §7-0 로 다시 적는다)
```
