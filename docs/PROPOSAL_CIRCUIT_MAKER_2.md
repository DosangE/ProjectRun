# 서킷 제작기 2단계 요청서 (§3-2) — 2-A 게임이 커스텀 트랙 파일을 읽는다

> 1단계: `docs/PROPOSAL_CIRCUIT_MAKER.md` (5절 "2단계 확장 메모"가 이 문서의 출발점).
> 2단계는 둘로 나눈다. **2-A**(이 문서): 게임이 `persistentDataPath/Tracks/*.json` 을 읽어 로비에 띄우고 레이스·기록·고스트가 돈다. **2-B**(별도 요청서): 게임 안 IMGUI 제작 모드(자유 카메라·실시간 재생성·시주행/검증). 2-A 를 사용자 확인한 뒤 연다.

## 0. 결정 (2026-12-10 사용자 "진행하라" — Q1~Q5 모두 (a))

| # | 질문 | 확정 |
|---|---|---|
| Q1 | 봇전에 커스텀 트랙 | `authorVerified` 이고 `verifiedHash` 가 지금 내용 해시와 같은 트랙만. 나머지는 타임어택만, 봇전에서는 잠김 + 사유 |
| Q2 | JSON 손 편집으로 검증 표시 위조 | 이번엔 받아들인다(내 PC 싱글). 막는 일은 보안 1단계(HMAC, `docs/PROPOSAL_SECURITY.md`) |
| Q3 | 읽히지 않는 파일·없는 Look | 목록에 잠긴 행 + 사유 + `LogError`. 조용히 빼지 않는다 |
| Q4 | 런타임 Look 찾기 | 로비 씬 트랙들(`LobbyMenu.tracks[].Look`)의 에셋 이름으로. 씬·`Resources` 변경 없음 |
| Q5 | 리포 `Data/CustomTracks/*.json` | 게임에 넣지 않는다. 제작기 "게임 트랙 목록으로 내보내기" 로만 게임 목록에 들어간다 |

구현 중 추가 합의 (2026-12-10 사용자 "진행"): 트랙 페이지가 행마다 다른 잠김 사유를 보여야 하고(`LobbyPage.LockedNotice` 는 페이지 하나), 6행을 넘으면 안내 줄(y=760)과 겹친다 → `LobbyPage` 에 `LockedNoticeAt(row)`·`LockedTagAt(row)`·`RowShown(row)` 가상 멤버(기본값은 지금 동작), `LobbyView.DrawList` 가 숨은 행을 건너뜀, `TrackPage` 6행 창 스크롤.

## 1. 근거

- 커스텀 트랙 → 런타임 정의: `TrackDefinition.TryFromData(data, null, …)` 가 이름을 `TrackHash.CustomKey(id, hash)` 로 붙인다(`Track/TrackDefinition.cs:344-352`). 제작기 시주행이 같은 경로(`Editor/ChainRush/CircuitMakerWindow.cs:823`).
- 기록·고스트 키는 정의 이름(`Flow/RaceAssembler.cs:470,520-532`), 로비 기록 표시도 같다(`Flow/Lobby/TrackPage.cs` `RefreshRecords`) → `RaceAssembler` 무수정으로 트랙별·내용별 분리(D5).
- 파일 저장소 형식은 `Flow/GhostFiles.cs`(폴더 인자, `Player` 는 `persistentDataPath`, 테스트는 자기 폴더).

## 2. 만든 것

- `Runtime/ChainRush/Flow/CustomTrackFiles.cs` — `<id>.json` 저장·열거(파일 이름 순)·삭제. 읽지 못함·파일 이름≠id·`TryValidate` 실패는 `Entry.Problem` + `LogError`.
- `LobbyMenu` — `TrackChoice.Custom/Broken` 런타임 생성, Awake 에서 씬 트랙 뒤에 커스텀 트랙을 붙인 목록(`listed`), 테스트 seam `DefaultCustomTracks`, `Compose` 가 읽지 못한 트랙·미검증 봇전을 예외로 거부(트랙 페이지가 잠그므로 도달하면 버그).
- `TrackPage` — 목록 "씬 트랙 → 커스텀 → NEON HARBOR", 커스텀 설명(바퀴·한 바퀴 길이·검증 여부), 행별 잠김 사유, 6행 창 스크롤(목록 오른쪽 스크롤 바 — 사용자 2026-12-10 "더" 문구 대신 바).
- `CircuitMakerWindow` — "게임 트랙 목록으로 내보내기"(검증 통과(`LaunchReady`) 초안, 지금 내용으로 완주했을 때만 검증 표시 유지, 같은 id 덮어쓰기 확인).
- 테스트 — EditMode `CustomTrackFilesTests`(8건), PlayMode `ChainRushFlowTests.Lobby_CustomTrack_*`·`Lobby_TrackPage_ScrollsALongListWithTheHighlight`(5건). `ChainRushFlowTests` SetUp 이 커스텀 폴더를 격리한다.
- `tools/select-tests.ps1` — `Flow/CustomTrackFiles.cs` 규칙(로비를 여는 테스트).

## 3. 안 한 것 · 남은 위험

- 2-B 게임 안 제작 UI, `Shortcut`·`Bay`·`OpenEdge` 편집, 서명(보안 1단계), 씬·프리팹.
- 로비가 열릴 때마다 커스텀 정의(`ScriptableObject`)를 새로 만든다. 로비 `OnDestroy` 가 레이스로 넘긴 것 말고는 해제한다(리뷰 반영). 레이스로 넘긴 하나는 해제하지 않는다(에디터 시주행과 같은 방식, 레이스마다 최대 1개).
- 로비를 여는 PlayMode fixture 4개는 커스텀 폴더를 격리한다(리뷰 반영). `[Explicit]` 벤치·프로브(`ChainRushRaceFieldTests`·`ChainRushProbeTests`)는 플레이어 폴더를 읽는다.
- 에디터와 플레이어 빌드의 `persistentDataPath` 가 같은 폴더인지 확인 못 함(내보내기 경로 안내는 에디터 값).
- 리뷰 지적과 반영은 `docs/DECISIONS.md` 2026-12-10 "서킷 제작기 2-A".
