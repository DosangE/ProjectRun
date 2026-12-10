# 서킷 제작기 2단계 요청서 (§3-2) — 2-B 게임 안 IMGUI 제작 모드

> 1단계: `docs/PROPOSAL_CIRCUIT_MAKER.md`, 2-A: `docs/PROPOSAL_CIRCUIT_MAKER_2.md`.
> 2-B 는 2-A 사용자 확인(2026-12-10) 뒤 이어 여는 **게임 안 IMGUI 제작 모드**(자유 카메라·실시간 재생성·시주행/완주 검증·`CustomTrackFiles` 저장/열기/삭제)다.

## 0. 결정 (2026-12-10 사용자 A1~A4 모두 추천안 + "ㄱㄱ" 승인)

| # | 질문 | 확정 |
|---|---|---|
| A1 | 서킷 제작기 후속 우선순위 | 2-B 인게임 IMGUI 제작 모드 착수 |
| A2 | 진입 경로·씬 구성 | 로비 메인 메뉴 `"트랙 제작"` 추가 → 기존 `ChainRushCircuit` 씬을 제작 모드로 진입 (`.unity`·`ProjectSettings`·`Resources` 변경 0) |
| A3 | 편집 범위 | 1단계 핵심 요소(직선·원호·경사·폭·틈·부스트·킥커·봉·앵커·체크포인트·자동 닫힘·Look) + `persistentDataPath/Tracks/` 저장·열기·삭제 |
| A4 | 시주행·검증 복귀 흐름 | `keepRecord: false` 타임어택으로 리로드 → 완주 시 `authorVerified = true` + `verifiedHash` 자동 갱신 → ESC/결과/일시정지 메뉴에서 편집 상태 그대로 제작 화면 복귀 |
| A5 | 배포 범위 (2026-12-10 추가 결정) | **개발자 도구 전용** — `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD` 로 로비 `"트랙 제작 (DEV)"` 메뉴(`MakerRow = 4`)·`LobbyMenu`·`RaceAssembler`·`ChainRushHud` 진입 경로를 가드해 배포용 릴리즈 빌드에서는 제외한다 |

## 1. 만든 것

- `Runtime/ChainRush/Flow/TrackEditorSession.cs` — 로비↔제작기↔시주행 간 `TrackData`·로비 `TrackLook[]`·러너·`CustomTrackFiles`·시주행 검증 해시·임시 `TrackDefinition` 해제를 관리.
- `Runtime/ChainRush/Flow/Maker/TrackEditorOps.cs` — 기본 오벌/초안 생성, 조각 교체·삽입·삭제·이동, 앞 조각 길이 변경 시 뒤 봉·앵커 `S` 연동 이동(Q2-a), 자동 닫힘 적용, 열린 `Centerline` 생성 등 순수 편집 연산.
- `Runtime/ChainRush/Flow/Maker/TrackEditorCamera.cs` — Input System 기반 자유 카메라(우클릭 회전·중클릭/Shift+우클릭 패닝·휠 줌·WASD/QE 비행·`1`/`2`/`3`/`F` 시점 프리셋).
- `Runtime/ChainRush/Flow/Maker/TrackEditorPreview.cs` — 유효 트랙은 `CircuitScenery` + `TrackLook` 하늘/조명으로 3D 실시간 재생성, 미완성 초안은 열린 `Centerline` 와이어프레임(도로 경계·틈·부스트·킥커·봉·앵커·닫힘 오차·자동 닫힘 미리보기) 렌더링, 종료 시 `RenderSettings` 복구.
- `Runtime/ChainRush/Flow/Maker/InGameTrackMaker.cs` — `NightUi` 기반 IMGUI 제작 패널(상단 바·파일/기본/조각/요소 4탭·우측 `TrackReport` 실시간 상태·시주행 진입·로비 복귀).
- 로비·레이스 연결 — `MainPage`(`MakerRow = 3`), `LobbyPage.Step.Maker`, `LobbyMenu`(로비 Look 수집 후 진입), `CircuitRace`(`RoadMaterial`/`RailMaterial` 읽기 전용 프로퍼티), `RaceAssembler`(`Awake` 제작 모드 분기·`KeepFinish` 완주 검증·`ReturnToLobby` 제작기 복귀), `ChainRushHud`(시주행 시 `"로비로"` → `"제작기로"`).
- 테스트 — EditMode `TrackEditorOpsTests`(7건), PlayMode `TrackMakerPlayTests`(2건: 로비→제작기→저장/불러오기→로비, 시주행 완주 검증→제작기 복귀).
- `tools/select-tests.ps1` — `Flow/TrackEditorSession.cs`·`Flow/Maker/` 전용 규칙 및 `Lobby` 규칙에 `TrackMakerPlayTests.Maker_` 추가.

## 2. 안 한 것 · 남은 것

- `.unity` 씬·프리팹·`ProjectSettings`·`Resources/` 수정 없음.
- 다각형 꼭짓점 마법사 UI, `Shortcut`·`Bay`·`OpenEdge` 편집 UI, 인게임 봇 1랩 검증, JSON 서명(보안 1단계).
- 사용자 직접 플레이 확인(자유 카메라·실시간 미리보기·저장·시주행 완주 후 로비 봇전 잠금 해제).
