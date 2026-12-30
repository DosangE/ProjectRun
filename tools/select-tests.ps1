<#
  ① 빠른 확인·② 병합용 PlayMode 테스트 선택기 — ProtoHarness

  실행:  powershell -ExecutionPolicy Bypass -File tools/select-tests.ps1
         powershell -ExecutionPolicy Bypass -File tools/select-tests.ps1 -Range 75b998d^..75b998d

  -Range 를 주지 않으면 `dev...HEAD` + 커밋하지 않은 변경 + 추적하지 않는 파일을 본다.
  바뀐 파일마다 아래 표의 위에서부터 처음 맞는 줄을 쓰고, 고른 테스트 클래스·메서드의 합집합을
  Unity_RunCommand 에 넣을 TestRunnerApi 호출을 출력한다. 범위를 못 정하면 영향 평가로 이름을 고른다.

  ① 은 기본 범위로, ② 병합은 -Range dev...HEAD(커밋한 것만)로 돌린다 (CLAUDE.md §9-2, docs/RULES/VERIFICATION.md §4-4,
  docs/DECISIONS.md 2026-10-18 "병합은 바뀐 부분만").
  읽기만 하며 아무 파일도 쓰지 않는다. Assets/ 바깥에 있어야 한다(안으로 옮기면 Unity 가 컴파일한다).

  표는 2026-10-14 런타임 타입별 참조 grep 으로 정했다(docs/DECISIONS.md 2026-10-14 "테스트 3단").
  2026-10-26 부터 한 줄이 클래스 일부(테스트 이름 접두사, Tests)만 고를 수 있고, 시뮬이 읽지 않는 경로는
  지문을 넣지 않는다(Fingerprint = $false). 바뀐 것을 읽는 쪽만 고른다 (docs/DECISIONS.md 2026-10-26 "영향 범위 테스트").
  표에 없는 Assets/ 경로나 표와 어긋나는 테스트 클래스는 경고/범위 미확정으로 보고한다.

  주의: 이 파일은 UTF-8 with BOM 으로 저장해야 한다.
        Windows PowerShell 5.1 은 BOM 이 없으면 .ps1 을 ANSI(cp949)로 읽어 한글이 깨진다.
#>

param(
    [string]$Range = ''
)

$ErrorActionPreference = 'Stop'

$root      = Split-Path -Parent $PSScriptRoot
$scripts   = 'Assets/_Project/Scripts/'
$runtime   = $scripts + 'Runtime/ChainRush/'
$playDir   = Join-Path $root 'Assets/_Project/Scripts/Tests/PlayMode'
$namespace = 'ProtoHarness.Tests.PlayMode'

# 지문: 서킷 리플레이 해시 (docs/PROPOSAL_TEST_TIERS.md 3-1). 테스트·Net 밖의 Assets/ 가 바뀌면 넣는다
# (Net 은 시뮬 어셈블리가 참조하지 않아 지문을 바꿀 수 없다). 표에서 Fingerprint = $false 인 줄(시뮬 코드가
# 참조하지 않는 타입, 2026-10-26 grep)은 넣지 않는다.
$fingerprint = 'ChainRushReplayTests.Replay_CircuitBotRun_RepeatsEveryTickBitForBit'

$net     = @('NetReconcileTests', 'NetFieldPredictionTests', 'NetRemoteTests', 'RaceOrderTests', 'RaceStandingsTests', 'RaceStandingsTextTests')
$course  = @('ChainRushCurveTests', 'ChainRushSlopeTests', 'ChainRushRoadTests', 'ChainRushSteeringTests', 'ChainRushDriftTests', 'ChainRushCornerSwingTests')

# 전체 실행에서만 도는 클래스, 이름으로 따로 돌리는 클래스. 표가 모든 클래스를 아는지 확인할 때 쓴다.
$allOnly      = @('ChainRushTests')
$explicitOnly = @('NetworkRaceTests', 'ChainRushProbeTests', 'BotLapBenchTests', 'CustomTrackLapTests')

# 위에서부터 처음 맞는 줄을 쓴다. All = 전체, Classes = 돌릴 클래스, Tests = 클래스 일부('클래스.이름접두사정규식'),
# Fingerprint = $false 면 지문을 넣지 않는다, Note = 보고에 붙일 말.
$rules = @(
    # Lap eligibility is separate from the ordinary test table; see VERIFICATION §4-4 (one rule source).
    @{ Pattern = '^Assets/_Project/Data/Circuit_(Stadium|Skyway|FingerLanes|PalmCoast|SummitDrop)\.asset$'; Classes = @('ChainRushCircuitTests'); LapAsset = $true; Why = '트랙 정의: 해당 트랙의 Lap 칸' }
    @{ Pattern = '^Assets/_Project/Data/TrackLook_'; Tests = @('ChainRushFlowTests.Race_WithATrackLook', 'ChainRushFlowTests.Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight(\(|$)', 'ChainRushFlowTests.Race_FingerLanesLook_', 'ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards(\(|$)'); Fingerprint = $false; Why = '트랙 표현 SO (주행 시뮬 참조 없음)' }
    # The runner's model, clips' controller, looks, materials and portraits (docs/PROPOSAL_RUNNER_UNITY.md, DECISIONS
    # 2026-11-16 "러너 캐릭터 Unity 반영 1·2단계"). Before the decoration line, which would take the runner's materials
    # and textures. No colliders in them; the fingerprint stays in, as the user asked when the model was swapped.
    @{ Pattern = '^Assets/_Project/(Art/(Models/Runner\w*\.(fbx|prefab|asset)|Animations/Runner\.controller|Materials/M_Runner\w*\.mat|Textures/T_Runner\w*\.png)|Prefabs/ArmoredRunner\.prefab)$'; Classes = @('ChainRushPresentationTests'); Tests = @('ChainRushProfileTests.Profiles_TheFiveRunners_EachHaveALookThatFitsTheRunnerModel', 'ChainRushFlowTests.Race_FromTheLobby_WearsTheChosenRunnersLook', 'ChainRushFlowTests.Lobby_RunnerPage_', 'ChainRushFlowTests.Race_TheBestsGhost_', 'ChainRushRaceFieldTests.Race_WithThreeOpponents_LoadsAnIsolatedWorldForEach_ShowingOnlyItsRunner', 'ChainRushContactTests.Contact_BumpSequence_'); Why = '러너 모델·Animator·겉모습·초상 (표현, 콜라이더 없음)' }
    @{ Pattern = '^Assets/_Project/(Art/(Materials/|Textures/|Models/(\w+Exterior_|StadiumSports_))|Prefabs/.*Exterior\.prefab$|Scenes/ChainRushTrack)';Classes = @(); Fingerprint = $false; Why = '장식·머티리얼 (빌더 침범 검사·해당 구조/표현 테스트는 영향 평가로 더한다)' }
    # Revisit when a prefab or builder starts using this model (docs/DECISIONS.md 2026-11-09 "Blender 시험 제작").
    # ChainRushRaceFieldTests loads it as a look without the runner hierarchy (WrongLookPath, since 68ded91 MP1).
    @{ Pattern = '^Assets/_Project/Art/Models/ShortcutSign\.fbx(\.meta)?$'; Tests = @('ChainRushRaceFieldTests.Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies(\(|$)'); Fingerprint = $false; Why = '지름길 표지판 FBX (러너 계층이 없는 잘못된 룩으로 RaceField 테스트 1건이 읽는다, 트랙 배치 없음)' }
    # Decoration kit FBX read only by the exterior builders (docs/ART_REQUEST_PROPS.md).
    @{ Pattern = '^Assets/_Project/Art/Models/(CabinKit|CityTowerKit|CoastKit|RoadsideKit|RoadsideNatureKit|RockKit|SkylineTowerKit|StadiumKit|TownHouseKit|TreeKit)\.fbx(\.meta)?$'; Classes = @(); Fingerprint = $false; Why = '장식 킷 FBX (장식 빌더만 읽는다, 시뮬 참조 없음)' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/(.*EnvironmentBuilder|CityTowerAssembly|ExteriorAssets|ExteriorKit|RoadCorridor|TownHouseAssembly)\.cs$'; Classes = @(); Fingerprint = $false; Why = '장식 빌더 (침범 검사와 구조 테스트로 확인)' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/ChainRushCircuitSceneBuilder\.cs$'; Classes = @('ChainRushCircuitTests'); LapTracks = @('*'); Why = '트랙 생성: 개별 Create...Track만 바뀌었으면 영향 평가로 그 트랙만 좁힌다' }
    @{ Pattern = '^' + $runtime + 'Race/TrackLook\.cs$'; Tests = @('ChainRushFlowTests.Race_WithATrackLook', 'ChainRushFlowTests.Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight(\(|$)', 'ChainRushFlowTests.Race_FingerLanesLook_', 'ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards(\(|$)'); Fingerprint = $false; Why = '도로·벽·차선 표현 (시뮬 참조 없음)' }
    @{ Pattern = '^' + $runtime + 'Race/CircuitScenery\.cs$'; Classes = @('ChainRushCircuitTests', 'ChainRushRoadTests'); CheckPaint = $true; Why = '도로 깔기·가드 틈과 차선 칠을 diff로 구분' }
    @{ Pattern = '^(Packages|ProjectSettings)/';                    All = $true;  Why = '패키지·프로젝트 설정' }
    # Custom track JSON (docs/PROPOSAL_CIRCUIT_MAKER.md Q5): read only by CircuitMakerBatch and the Explicit
    # CustomTrackLapTests (TrackReport.CustomTracksFolder), never by the built-in tracks, lobby or race scenes.
    @{ Pattern = '^Assets/_Project/Data/CustomTracks(/|$)'; Classes = @(); Fingerprint = $false; Why = '커스텀 트랙 JSON (제작기 폴더 검증·Explicit 봇 1랩만 읽는다, 내장 트랙·씬 무관)'; Note = '바뀐 트랙은 CustomTrackLapTests 를 이름으로 돌려 봇 1랩을 본다' }
    @{ Pattern = '^Assets/_Project/(Data|Scenes)/';                 All = $true;  Why = 'SO 값·씬은 시뮬에 들어간다' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/QuickLaunchWindow\.cs$'; Classes = @(); Fingerprint = $false; Why = 'Quick Start 에디터 창 (LobbyMenu.LaunchDirect 만 부른다, 시뮬 참조 없음)' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/EditorRaceLaunch\.cs$'; Classes = @(); Fingerprint = $false; Why = 'Quick Start·제작기 공용 Play 진입·시작 씬 되돌림 (에디터 SessionState 만, 시뮬 참조 없음)'; Note = '바뀌면 사용자 Quick Start 1회와 제작기 시주행 1회로 확인한다' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/(CircuitMakerWindow|CircuitScenePreview)\.cs$'; Classes = @(); Fingerprint = $false; Why = '서킷 제작기 창·씬 뷰 미리보기 (TrackReport·솔버·EditorRaceLaunch·CustomTrackFiles.Save(내보내기) 만 부른다, 시뮬 참조 없음 — 내보내기를 읽는 PlayMode 테스트는 없다)'; Note = '바뀌면 사용자 제작기 시주행 1회로 확인한다' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/CircuitMakerBatch\.cs$'; Classes = @(); Fingerprint = $false; Why = '커스텀 트랙 폴더 읽기 전용 검증 (TrackReport 만 부른다, 시뮬 참조 없음)' }
    @{ Pattern = '^' + $scripts + 'Editor/ChainRush/TrackTourWindow\.cs$'; Classes = @(); Fingerprint = $false; Why = '읽기 전용 트랙 장식 둘러보기 에디터 창 (시뮬 참조 없음)' }
    @{ Pattern = '^' + $scripts + 'Editor/';                        All = $true;  Why = '씬 빌더·테스트 메뉴' }
    @{ Pattern = '\.asmdef$';                                       All = $true;  Why = '어셈블리 정의' }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/(ShortcutBot|TestRoad|StateTrace|TestLogs)\.cs$'; All = $true; Why = '테스트 보조 파일' }
    @{ Pattern = '^' + $scripts + 'Tests/EditMode/';                Classes = @(); Why = 'EditMode 만 (EditMode 전체는 늘 돈다)' }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/NetworkRaceTests\.cs$'; Classes = @(); Why = '네트워크 레이스'; Note = 'NetworkRaceTests 는 [Explicit] 이라 여기서 고르지 않는다. 플레이어 빌드 뒤 이름으로 따로 돌린다 (HANDOFF 1절)' }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/BotLapBenchTests\.cs$'; Classes = @(); Why = '봇 측정은 Explicit, 이름으로만 실행'; Fingerprint = $false }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/CustomTrackLapTests\.cs$'; Classes = @(); Why = '커스텀 트랙 봇 1랩은 Explicit, 이름으로만 실행'; Fingerprint = $false }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/TestLogsTests\.cs$'; Classes = @('TestLogsTests'); Why = 'TearDown 로그 검사 도우미 테스트'; Fingerprint = $false }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/TestKeyboard\.cs$'; Classes = @('LobbyMultiTests'); Tests = @('ChainRushTests.TestKeyboard_', 'ChainRushFlowTests.Lobby_RunnerPage_LeftAndRightArrows'); Why = '시험용 키보드 (LobbyMultiTests 와 ChainRushTests·ChainRushFlowTests 의 키 시험만 쓴다)'; Fingerprint = $false; Note = 'Run Device Input Tests 도 1회 돌린다 (키 시험 4개는 Device 라 여기서 고르지 않는다)' }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/LossyRelay\.cs$'; Classes = @('LobbyMultiTests', 'NetReconcileTests'); Why = '유실 회선 흉내 (이 둘만 쓴다)'; Fingerprint = $false }
    @{ Pattern = '^' + $scripts + 'Tests/PlayMode/(\w+)\.cs$';      Own = $true;  Why = '테스트 클래스 파일' }
    @{ Pattern = '^' + $scripts + 'Runtime/Net/';                   Classes = $net + @('LobbyMultiTests'); Why = 'ProtoHarness.Net (다른 런타임·에디터 어셈블리가 참조하지 않는다)' }
    @{ Pattern = '^' + $runtime + '(RunnerMotor|GrappleController|ChainRushGame|RacerState|Ticks|SimSnapshot)\.cs$'; All = $true; LapTracks = @('*'); Why = '코어 시뮬' }
    @{ Pattern = '^' + $runtime + 'Motion/';                        All = $true; LapTracks = @('*'); Why = '코어 시뮬 (RunnerMotor 가 부르는 이동 규칙)' }
    @{ Pattern = '^' + $runtime + 'Track/Centerline\.cs$';          All = $true; LapTracks = @('*'); Why = 'RunnerMotor·GrappleController 가 쓰는 트랙 좌표계' }
    @{ Pattern = '^' + $runtime + 'Track/(TrackFrame|TrackCoord)\.cs$'; All = $true; LapTracks = @('*'); Why = 'RunnerMotor·GrappleController 가 쓰는 트랙 좌표계' }
    @{ Pattern = '^' + $runtime + 'Track/LapCounter\.cs$'; Classes = @('ChainRushCircuitTests', 'ChainRushFlowTests', 'ChainRushBotRaceTests') + $net; LapTracks = @('*'); Why = '서킷 랩 카운터 (RaceOrder·SimSnapshotCodec·ChainRushFlowTests·ChainRushBotRaceTests 가 쓴다)' }
    @{ Pattern = '^' + $runtime + 'Track/TrackDefinition\.cs$'; Classes = @('ChainRushCircuitTests', 'ChainRushFlowTests') + $net; LapTracks = @('*'); Why = '서킷 정의 (RaceOrder·SimSnapshotCodec·ChainRushFlowTests 가 쓴다)' }
    # Circuit Maker core (docs/PROPOSAL_CIRCUIT_MAKER.md 2-1/2-2/2-4). Only TrackDefinition.FromData/TryFromData/ToData and
    # the maker's own files and tests use them; no race or sim code does (grep 2026-12-10). EditMode TrackMakerTests only.
    @{ Pattern = '^' + $runtime + 'Track/TrackHash\.cs$'; Classes = $net; Fingerprint = $false; Why = 'RaceServer·RaceClient 의 트랙 지문 비교' }
    @{ Pattern = '^' + $runtime + 'Track/(TrackData|TrackCodec|TrackClosureSolver|TrackReport)\.cs$'; Classes = @(); Fingerprint = $false; Why = '서킷 제작기 코어 (TrackDefinition.FromData·ToData 와 제작기만 쓴다, 시뮬 참조 없음, EditMode 만)' }
    @{ Pattern = '^' + $runtime + 'Track/TrackTourMath\.cs$';        Classes = @(); Fingerprint = $false; Why = 'Track Tour 에디터 전용 순수 계산 (시뮬 참조 없음, EditMode 만)' }
    @{ Pattern = '^' + $runtime + 'Track/';                         Classes = $course + @('ChainRushPresentationTests', 'ChainRushReplayTests'); LapTracks = @('*'); Why = '노면·트랙 조각' }
    @{ Pattern = '^' + $runtime + 'Race/CircuitRace\.cs$'; Classes = @('ChainRushCircuitTests', 'ChainRushWorldTests', 'ChainRushControllerCostTests', 'ChainRushReplayTests', 'ChainRushRollbackTests', 'ChainRushFlowTests') + $net; LapTracks = @('*'); Why = '서킷 구성·랩·앵커' }
    @{ Pattern = '^' + $runtime + 'Control/(IInputSource|TickInput)\.cs$'; All = $true; LapTracks = @('*'); Why = '시뮬이 소비하는 컨트롤러 입력' }
    @{ Pattern = '^' + $runtime + 'Bots/(CircuitBot|TrackFollower)\.cs$'; All = $true; Why = '시험 봇(옮기기 전 테스트 보조 파일): CircuitBot·TrackFollower 를 테스트 14파일이 직접 생성한다' }
    @{ Pattern = '^' + $runtime + 'Bots/(BotDifficulty|BotTuning|RaceBot)\.cs$'; Classes = @('RaceBotTests', 'ChainRushBotRaceTests', 'ChainRushRaceFieldTests', 'ChainRushContactTests', 'ChainRushDraftTests', 'NetFieldPredictionTests'); Tests = @('ChainRushReplayTests.Replay_BotRace'); Why = '난이도 선택·입력 동등성·관측 결정성, 봇전 전원 입력 재생 (MP3)' }
    @{ Pattern = '^' + $runtime + 'Bots(/|$)'; Classes = @('ChainRushBotRaceTests', 'ChainRushRaceFieldTests'); Tests = @('ChainRushReplayTests.Replay_BotRace'); Why = '봇전 구성(BotLineup 등)과 봇전 전원 입력 재생 (MP3). 폴더 메타 Bots.meta 는 .meta 를 뗀 뒤(아래 $p) Bots 로 비교된다' }
    @{ Pattern = '^' + $runtime + 'Race/RaceOrder\.cs$'; Classes = @('ChainRushBotRaceTests', 'ChainRushRaceFieldTests') + $net; Tests = @('ChainRushReplayTests.Replay_BotRace'); Why = '로컬·Net 공용 주행 순위 (봇전 재생이 매 틱 순위를 비교한다, MP3)' }
    @{ Pattern = '^' + $runtime + 'Race/';                          Classes = @('ChainRushCircuitTests', 'ChainRushWorldTests', 'ChainRushControllerCostTests', 'ChainRushReplayTests', 'ChainRushRollbackTests', 'ChainRushFlowTests', 'ChainRushRaceFieldTests', 'ChainRushBotRaceTests', 'ChainRushContactTests', 'ChainRushDraftTests') + $net; Why = '서킷 레이스·격리 월드·상대 월드를 같은 틱으로, 봇전 접촉·출발 격자 (RaceAssembler 가 정의를 바꿔 끼운다)' }
    @{ Pattern = '^' + $runtime + 'Tutorial(/|$)'; Classes = @('ChainRushTutorialTests'); Fingerprint = $false; Why = '튜토리얼 스테이지·진행 판정 (레이스 시뮬은 읽지 않는다)' }
    @{ Pattern = '^' + $runtime + 'Flow/(GameSettings|ScreenOptions)\.cs$'; Classes = @('ChainRushPresentationTests', 'LobbyMultiTests'); Tests = @('ChainRushFlowTests.Lobby_'); Fingerprint = $false; Why = '설정 값 (로비 설정 페이지가 바꾸고 레이스에서는 ChainRushAudio·FollowCamera 가 읽는다. 시뮬은 읽지 않는다)' }
    # The in-game maker goes through all three: RaceAssembler enters the maker (TryTakeEditorEntry → EnterTrackMaker)
    # and returns from a test drive, the test drive builds a RaceSetup (TrackEditorSession) and every race, test drive
    # included, gets SpeedScale.Of. TrackMakerPlayTests has only Maker_ tests; one rule keeps one list (2026-12-21).
    @{ Pattern = '^' + $runtime + 'Flow/(RaceWorldLoader|RaceCatalog)\.cs$'; Classes = @('ChainRushRaceFieldTests', 'ChainRushBotRaceTests', 'ChainRushFlowTests', 'LobbyMultiTests') + $net; Why = 'RaceAssembler 의 상대 월드와 서버·클라의 목록 및 월드 조립' }
    @{ Pattern = '^' + $runtime + 'Flow/(RaceAssembler|RaceSetup|SpeedScale)\.cs$'; Classes = @('ChainRushFlowTests', 'ChainRushProfileTests', 'ChainRushRaceFieldTests', 'ChainRushBotRaceTests', 'LobbyMultiTests'); Tests = @('TrackMakerPlayTests.Maker_'); LapTracks = @('*'); Why = '트랙 정의·속도·프로필을 러너에 전달, 상대 월드 조립, 제작기 진입·시주행 복귀 (표현만 바뀌면 영향 평가로 Lap 제외)' }
    # TitleScreen is read only by ChainRushFlowTests.Title_* (2026-12-09 grep). The lobby scene is opened by the Lobby_*
    # tests of four classes; Title_* opens it with Enter (docs/DECISIONS.md 2026-12-09 "테스트 범위 다시 좁히기").
    @{ Pattern = '^' + $runtime + 'Flow/TitleScreen\.cs$'; Tests = @('ChainRushFlowTests.Title_', 'ChainRushFlowTests.Fonts_'); Fingerprint = $false; Why = '타이틀 화면 (TitleScreen 을 읽는 테스트는 Title_*·Fonts_* 와 RaceCatalog_*, 시뮬은 읽지 않는다)' }
    # In-game circuit maker (2-B, docs/PROPOSAL_CIRCUIT_MAKER_2B.md): entered from the lobby, never read by race sim.
    @{ Pattern = '^' + $runtime + 'Flow/(TrackEditorSession\.cs$|Maker(/|$))'; Classes = @('TrackMakerPlayTests'); Tests = @('ChainRushFlowTests.Lobby_', 'ChainRushFlowTests.Fonts_'); Fingerprint = $false; Why = '인게임 서킷 제작기 2-B (로비 진입·제작 모드, 주행 시뮬 참조 없음)' }
    # The waiting room is also what the protocol carries (RaceWire, RaceServer, RaceClient; M7 6-b, 8-20).
    @{ Pattern = '^' + $runtime + 'Flow/Multi/RaceRoom\.cs$'; Classes = @('LobbyMultiTests') + $net; Fingerprint = $false; Why = '대기실 상태 (로비의 RoomPage 와 Net 의 race.room 이 같이 쓴다, 시뮬은 읽지 않는다)' }
    # Joining a race from the lobby (M7 6-a, docs/PROPOSAL_M7_MULTIPLAYER.md 8-19). RaceAddress has EditMode tests of its own.
    @{ Pattern = '^' + $runtime + 'Flow/(Multi(/|$)|Lobby/MultiPage\.cs$)'; Classes = @('LobbyMultiTests'); Fingerprint = $false; Why = '로비 접속 (LobbyMenu·MultiPage·ChainRushHud 와 Net 의 LobbyRaceConnection 만 쓴다, 시뮬은 읽지 않는다)' }
    @{ Pattern = '^' + $runtime + 'Flow/(Lobby(/|$)|LobbyMenu\.cs$|RunnerPreview\.cs$)'; Classes = @('LobbyMultiTests'); Tests = @('ChainRushFlowTests.Title_', 'ChainRushFlowTests.Lobby_', 'ChainRushFlowTests.Fonts_', 'ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn', 'ChainRushBotRaceTests.Lobby_', 'ChainRushTutorialTests.Lobby_', 'RaceBotTests.Lobby_', 'TrackMakerPlayTests.Maker_'); Fingerprint = $false; Why = '로비 화면 (로비 씬을 여는 Lobby_*·Title_*·Maker_*, Lobby_TrackChoices가 실제 메뉴와 저장 원본을 비교, 시뮬은 읽지 않는다)' }
    # CustomTrackFiles is read by LobbyMenu.Awake (every lobby load lists its folder) and the Circuit Maker's export;
    # no race or sim code reads it (grep 2026-12-21). The in-game maker saves and loads through it (TrackMakerPlayTests).
    # Its own EditMode CustomTrackFilesTests run with the EditMode set.
    @{ Pattern = '^' + $runtime + 'Flow/CustomTrackFiles\.cs$'; Tests = @('ChainRushFlowTests.Title_', 'ChainRushFlowTests.Lobby_', 'ChainRushBotRaceTests.Lobby_', 'ChainRushTutorialTests.Lobby_', 'RaceBotTests.Lobby_', 'TrackMakerPlayTests.Maker_'); Fingerprint = $false; Why = '커스텀 트랙 파일 (로비가 열릴 때마다 읽고 제작기 내보내기·제작기 저장/불러오기가 쓴다, 시뮬은 읽지 않는다)' }
    # RaceLaunch is also what a joined race's own world is loaded through (RaceWorldLoader).
    @{ Pattern = '^' + $runtime + 'Flow/RaceLaunch\.cs$';           Classes = @('ChainRushFlowTests', 'ChainRushProfileTests', 'LobbyMultiTests'); Why = '레이스 요청 전달 자리 (로비 출발·접속한 레이스의 월드 읽기)' }
    @{ Pattern = '^' + $runtime + 'Flow/';                          Classes = @('ChainRushFlowTests', 'ChainRushProfileTests'); Why = '타이틀·로비·레이스 조립 (DECISIONS 2026-10-19 "M2 씬 구성")' }
    @{ Pattern = '^' + $runtime + 'RunnerProfile\.cs$';             Classes = @('ChainRushProfileTests', 'ChainRushFlowTests', 'ChainRushReplayTests', 'ChainRushTutorialTests') + $net; Tests = @('ChainRushCornerSwingTests.Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed(\(|$)'); LapTracks = @('*'); Why = '러너 프로필·Net StatsHash (DECISIONS 2026-10-19 "M2-b 러너 프로필", CreateInstance<RunnerProfile> 테스트 포함)' }
    @{ Pattern = '^' + $runtime + 'Control/(KeyboardMouseInputSource|InputLatch)\.cs$'; Classes = @('ChainRushInputSourceTests'); LapTracks = @('*'); Why = '장치 입력 경로'; Note = '②에서 Run Device Input Tests 도 1회 (§9-2)' }
    @{ Pattern = '^' + $runtime + 'Control/(InputLog|InputLogFile|InputRecorder|InputReplay|TickInputCodec)\.cs$'; Classes = @('ChainRushReplayTests', 'ChainRushRollbackTests', 'ChainRushWorldTests') + $net; Why = '입력 기록·재생' }
    @{ Pattern = '^' + $runtime + 'Visuals/(NightUi|RunnerTilt|RunnerLook)\.cs$'; Classes = @('ChainRushPresentationTests', 'ChainRushInputSourceTests'); Tests = @('ChainRushFlowTests.Fonts_'); Fingerprint = $false; Why = '표현·화면들이 함께 쓰는 글꼴 (시뮬 참조는 RunnerProfile 의 RunnerLook 주석뿐)' }
    @{ Pattern = '^' + $runtime + 'Visuals/';                       Classes = @('ChainRushPresentationTests', 'ChainRushInputSourceTests'); Why = '표현 (RunnerTilt 를 쓰는 테스트 포함)' }
    @{ Pattern = '^' + $runtime + 'ChainRushHud\.cs$'; Classes = @('ChainRushBotRaceTests', 'LobbyMultiTests'); Tests = @('ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn(\(|$)', 'ChainRushFlowTests.Race_PauseMenuFromTheLobby_ContinuesRestartsAndGoesBackToTheLobby(\(|$)', 'ChainRushFlowTests.Race_PauseMenuOpenedDirectly_OffersOnlyWhatTheRaceCanDo(\(|$)', 'ChainRushFlowTests.Race_OpenedDirectly_RunsAsSavedAndWaitsForEnter(\(|$)', 'ChainRushFlowTests.Lobby_TrackChoices_', 'ChainRushFlowTests.Lobby_TrackPage_', 'ChainRushFlowTests.Fonts_', 'NetReconcileTests.Connected_TheHud_', 'ChainRushFlowTests.Race_Finish', 'ChainRushDraftTests.Hud_', 'ChainRushCircuitTests.Gap_FallAndComeBack_'); Fingerprint = $false; Why = 'HUD 레이스 4건·싱글 완주 화면 2건·드래프트 바람·낙하 화면·로비 트랙 설정/페이지·멀티 HUD (TrackPage.FormatTime, 시뮬 참조는 주석뿐)' }
    @{ Pattern = '^' + $runtime + 'Audio/UiSound\.cs$';              Classes = @('ChainRushPresentationTests'); Fingerprint = $false; Why = 'UI 효과음 (시뮬 참조 없음)' }
    @{ Pattern = '^' + $runtime + '(Audio/|FollowCamera\.cs$)';     Classes = @('ChainRushPresentationTests'); Why = '표현' }
    @{ Pattern = '^Assets/';                                        All = $true;  Why = '표에 없는 경로' }
)

# 읽기 전용 git 호출. core.safecrlf=false 로 CRLF 경고(stderr)가 $ErrorActionPreference='Stop' 에 걸려 중단되는 것을 막는다.
function Invoke-GitLines([string[]]$gitArgs) {
    # git writes the files' own UTF-8. Read through the console code page (cp949 here), a Korean comment can swallow its
    # newline and shift every line number after it, so the wrong tests are picked (2026-12-22). The encoding is set on
    # this process only: [Console]::OutputEncoding would change the console other processes share.
    $info = New-Object System.Diagnostics.ProcessStartInfo 'git'
    $full = @('-C', $root, '-c', 'core.safecrlf=false') + $gitArgs
    $info.Arguments = @($full | ForEach-Object {
        if ($_.Contains('"') -or $_.EndsWith('\')) { throw "git 인수에 쓸 수 없는 문자: $_" }
        '"' + $_ + '"'
    }) -join ' '
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.StandardOutputEncoding = New-Object System.Text.UTF8Encoding $false
    $process = [System.Diagnostics.Process]::Start($info)
    try {
        $text = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "git $($gitArgs -join ' ') 실패 (exit $($process.ExitCode))" }
    } finally { $process.Dispose() }
    if ($text -eq '') { return }
    $out = $text -split "\r?\n"
    # The newline that ends the last line starts no line of its own.
    if ($text.EndsWith("`n")) { $out = $out[0..($out.Count - 2)] }
    return $out
}

function Invoke-Git([string[]]$gitArgs) {
    $out = Invoke-GitLines $gitArgs
    return @($out | Where-Object { $_ -ne '' })
}

# PaintMarkings and its helpers end immediately before Destroy; they make no colliders (2026-11-02 reference grep).
# Check both sides of every hunk, so deleting road code cannot masquerade as a paint-only change.
function Test-OnlyPaintChange([string]$path) {
    $base = @(Invoke-Git @('merge-base', 'dev', 'HEAD'))[0]
    $tip = $null
    if ($Range -ne '') {
        if ($Range -notmatch '^([^\s]+?)(\.{2,3})([^\s]+)$') {
            Write-Warning '차선 변경 범위를 해석하지 못했다. CircuitScenery의 구조 영향을 직접 확인한다.'
            return $false
        }
        $left = $Matches[1]; $dots = $Matches[2]; $tip = $Matches[3]
        $base = if ($dots -eq '...') { @(Invoke-Git @('merge-base', $left, $tip))[0] } else { $left }
    }
    $oldLines = @(Invoke-GitLines @('show', "$base`:$path"))
    $newLines = if ($tip) { @(Invoke-GitLines @('show', "$tip`:$path")) }
                else { @(Get-Content -LiteralPath (Join-Path $root $path) -Encoding UTF8) }
    $bounds = @()
    foreach ($lines in @($oldLines, $newLines)) {
        $start = -1; $end = -1
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match '^        public void PaintMarkings\(') { $start = $i + 1 }
            if ($lines[$i] -match '^        public void Destroy\(') { $end = $i }
        }
        if ($start -lt 0 -or $end -le $start) {
            Write-Warning 'PaintMarkings/Destroy 경계를 확인하지 못했다. CircuitScenery의 구조 영향을 직접 확인한다.'
            return $false
        }
        $bounds += [pscustomobject]@{ Start = $start; End = $end }
    }
    $diffArgs = @('diff', '--no-ext-diff', '--no-textconv', '--no-renames', '-U0', $base)
    if ($tip) { $diffArgs += $tip }
    $diff = @(Invoke-GitLines ($diffArgs + @('--', $path)))
    $hunks = 0
    foreach ($line in $diff) {
        if ($line -notmatch '^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@') { continue }
        $hunks++
        $oldStart = [int]$Matches[1]; $newStart = [int]$Matches[3]
        $oldCount = if ($Matches[2] -eq '') { 1 } else { [int]$Matches[2] }
        $newCount = if ($Matches[4] -eq '') { 1 } else { [int]$Matches[4] }
        if ($oldStart -lt $bounds[0].Start -or $oldStart + [Math]::Max(1, $oldCount) - 1 -gt $bounds[0].End -or
            $newStart -lt $bounds[1].Start -or $newStart + [Math]::Max(1, $newCount) - 1 -gt $bounds[1].End) { return $false }
    }
    return $hunks -gt 0
}

# A // line or a blank line inside a multi-line verbatim or raw string is part of a value, and a zero-context diff
# cannot tell it from a comment (Codex review 2026-12-09). Files that have such strings get none of the shortcuts.
function Test-HasMultiLineString([string[]]$lines) {
    return @($lines | Where-Object { $_ -match '@"|"""' }).Count -gt 0
}

# A .cs change whose every added and removed line is blank or starts with // runs no test: the compile still checks
# it (user 2026-12-09). Code with a trailing comment and /* */ blocks are not recognised and go through the table.
function Test-CommentOnlyChange([string]$path) {
    if ($path -notmatch '\.cs$') { return $false }
    try {
        if ($Range -ne '') {
            if ($Range -notmatch '^([^\s]+?)(\.{2,3})([^\s]+)$') { return $false }
            $left = $Matches[1]; $dots = $Matches[2]; $right = $Matches[3]
            $base = if ($dots -eq '...') { @(Invoke-Git @('merge-base', $left, $right))[0] } else { $left }
            $diffArgs = @('diff', '--no-ext-diff', '--no-textconv', '--no-renames', '-U0', $base, $right, '--', $path)
        } else {
            $base = @(Invoke-Git @('merge-base', 'dev', 'HEAD'))[0]
            $diffArgs = @('diff', '--no-ext-diff', '--no-textconv', '--no-renames', '-U0', $base, '--', $path)
        }
        $diff = @(Invoke-GitLines $diffArgs)
        if ($diff.Count -eq 0 -or $diff -match '^(new file mode|deleted file mode|Binary files)') { return $false }
        $newLines = if ($Range -ne '') { @(Invoke-GitLines @('show', "$right`:$path")) }
                    else { @(Get-Content -LiteralPath (Join-Path $root $path) -Encoding UTF8) }
        if ((Test-HasMultiLineString $newLines) -or (Test-HasMultiLineString @(Invoke-GitLines @('show', "$base`:$path")))) { return $false }
        $changedLines = 0
        foreach ($line in $diff) {
            if ($line -match '^(\+\+\+|---) ') { continue }
            if ($line -notmatch '^[+-]') { continue }
            $changedLines++
            $text = $line.Substring(1).Trim()
            if ($text -ne '' -and -not $text.StartsWith('//')) { return $false }
        }
        return $changedLines -gt 0
    } catch {
        Write-Warning "주석 변경 판정 실패: $path — $($_.Exception.Message) (표대로 고른다)"
        return $false
    }
}

# Only top-level attribute names count: strings and arguments are dropped first, so [Description("…, TestCase(1)")]
# is not a test (Codex review 2026-12-09). A quote that is left over (char literal, odd escape) makes it no test,
# which leaves the change to the whole class.
function Test-TestAttribute([string]$line) {
    $a = $line -replace '"(?:[^"\\]|\\.)*"', ''
    if ($a.Contains('"') -or $a.Contains("'")) { return $false }
    while ($a -match '\([^()]*\)') { $a = $a -replace '\([^()]*\)', '' }
    return $a -match '(?:\[|,)\s*(?:NUnit\.Framework\.)?(?:Test|UnityTest|TestCase|TestCaseSource)(?:Attribute)?\s*(?:,|\])'
}

# Find the closing ")" of a method parameter list starting at the "(" on $startIdx:$openCol.
# Fails safe ($null -> whole class) on block comments, verbatim/interpolated/raw strings, braces, or semicolons.
function Find-MethodSignatureEnd([string[]]$lines, [int]$startIdx, [int]$openCol) {
    $paren = 0; $bracket = 0
    for ($l = $startIdx; $l -lt $lines.Count; $l++) {
        $line = $lines[$l]
        if ($l -gt $startIdx -and $line -notmatch '^            \S') { return $null }
        $inString = $false; $inChar = $false; $escape = $false
        $c0 = if ($l -eq $startIdx) { $openCol } else { 0 }
        for ($c = $c0; $c -lt $line.Length; $c++) {
            $ch = $line[$c]
            $next = if ($c + 1 -lt $line.Length) { $line[$c + 1] } else { [char]0 }
            if ($inString) {
                if ($escape) { $escape = $false }
                elseif ($ch -eq '\') { $escape = $true }
                elseif ($ch -eq '"') { $inString = $false }
                continue
            }
            if ($inChar) {
                if ($escape) { $escape = $false }
                elseif ($ch -eq '\') { $escape = $true }
                elseif ($ch -eq "'") { $inChar = $false }
                continue
            }
            if ($ch -eq '/' -and $next -eq '/') { break }
            if ($ch -eq '/' -and $next -eq '*') { return $null }
            if (($ch -eq '@' -or $ch -eq '$') -and ($next -eq '"' -or $next -eq '@' -or $next -eq '$')) { return $null }
            if ($ch -eq '"') {
                if ($c + 2 -lt $line.Length -and $line.Substring($c, 3) -eq '"""') { return $null }
                $inString = $true; continue
            }
            if ($ch -eq "'") { $inChar = $true; continue }
            if ($ch -eq '{' -or $ch -eq '}' -or $ch -eq ';') { return $null }
            if ($ch -eq '[') { $bracket++ }
            elseif ($ch -eq ']') { $bracket--; if ($bracket -lt 0) { return $null } }
            elseif ($ch -eq '(') { $paren++ }
            elseif ($ch -eq ')') {
                $paren--
                if ($paren -lt 0) { return $null }
                if ($paren -eq 0 -and $bracket -eq 0) { return @{ Line = $l; Col = $c } }
            }
        }
        if ($inString -or $inChar) { return $null }
    }
    return $null
}

# Find the line index of the terminating ";" of an expression-bodied method starting right after "=>".
# Fails safe (-1 -> whole class) on block comments, verbatim/interpolated/raw strings, trailing code after ";",
# or continuation lines not indented deeper than 8 spaces.
function Find-ExpressionBodyEnd([string[]]$lines, [int]$startIdx, [int]$startCol) {
    $paren = 0; $brace = 0; $bracket = 0; $hasExpr = $false
    for ($l = $startIdx; $l -lt $lines.Count; $l++) {
        $line = $lines[$l]
        if ($l -gt $startIdx -and $line -notmatch '^\s*$' -and $line -notmatch '^        \s+') { return -1 }
        $inString = $false; $inChar = $false; $escape = $false
        $c0 = if ($l -eq $startIdx) { $startCol } else { 0 }
        for ($c = $c0; $c -lt $line.Length; $c++) {
            $ch = $line[$c]
            $next = if ($c + 1 -lt $line.Length) { $line[$c + 1] } else { [char]0 }
            if ($inString) {
                if ($escape) { $escape = $false }
                elseif ($ch -eq '\') { $escape = $true }
                elseif ($ch -eq '"') { $inString = $false }
                continue
            }
            if ($inChar) {
                if ($escape) { $escape = $false }
                elseif ($ch -eq '\') { $escape = $true }
                elseif ($ch -eq "'") { $inChar = $false }
                continue
            }
            if ($ch -eq '/' -and $next -eq '/') { break }
            if ($ch -eq '/' -and $next -eq '*') { return -1 }
            if (($ch -eq '@' -or $ch -eq '$') -and ($next -eq '"' -or $next -eq '@' -or $next -eq '$')) { return -1 }
            if ($ch -eq '"') {
                if ($c + 2 -lt $line.Length -and $line.Substring($c, 3) -eq '"""') { return -1 }
                $inString = $true; $hasExpr = $true; continue
            }
            if ($ch -eq "'") { $inChar = $true; $hasExpr = $true; continue }
            if ($ch -eq ';' -and $paren -eq 0 -and $brace -eq 0 -and $bracket -eq 0) {
                if (-not $hasExpr) { return -1 }
                $tail = $line.Substring($c + 1)
                if ($tail -notmatch '^\s*(?://.*)?$') { return -1 }
                return $l
            }
            if (-not [char]::IsWhiteSpace($ch)) { $hasExpr = $true }
            if ($ch -eq '(') { $paren++ }
            elseif ($ch -eq ')') { $paren--; if ($paren -lt 0) { return -1 } }
            elseif ($ch -eq '{') { $brace++ }
            elseif ($ch -eq '}') { $brace--; if ($brace -lt 0) { return -1 } }
            elseif ($ch -eq '[') { $bracket++ }
            elseif ($ch -eq ']') { $bracket--; if ($bracket -lt 0) { return -1 } }
        }
        if ($inString -or $inChar) { return -1 }
    }
    return -1
}

# 프로젝트의 8칸 멤버 들여쓰기를 따른다. 해석 못 한 형태는 범위를 만들지 않는다.
# Also read (user 2026-12-09, Antigravity review): [TestCase] attributes, // lines between the attributes and the
# signature, a signature whose parameters run on over 12-space lines up to the closing ")" (22b5395 missed a new
# test that way and widened to the whole class), and expression-bodied (=>) test methods (same-line or next-line).
function Get-TestMethods([string[]]$lines) {
    $head = '^        (?:public|private|protected|internal)\s+(?:(?:static|async|virtual|override|sealed|new)\s+)*[\w.<>,\[\]?]+\s+(\w+)\s*\('
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '^        \[.+\]\s*$') { continue }
        $start = $i
        $isTest = $false
        while ($i -lt $lines.Count -and ($lines[$i] -match '^        \[.+\]\s*$' -or $lines[$i] -match '^        //')) {
            if ($lines[$i] -match '^        \[' -and (Test-TestAttribute $lines[$i])) { $isTest = $true }
            $i++
        }
        if (-not $isTest -or $i -ge $lines.Count) { continue }
        if ($lines[$i] -notmatch $head) { continue }
        $name = $Matches[1]
        $openCol = $Matches[0].Length - 1
        $sig = Find-MethodSignatureEnd $lines $i $openCol
        if ($null -eq $sig) { continue }
        $sigEnd = $sig.Line
        $after = $lines[$sigEnd].Substring($sig.Col + 1)
        $end = -1
        if ($after -match '^\s*$') {
            if ($sigEnd + 1 -lt $lines.Count -and $lines[$sigEnd + 1] -match '^        \{\s*$') {
                $scan = $sigEnd + 2
                while ($scan -lt $lines.Count -and $lines[$scan] -notmatch '^        \}\s*$') {
                    # 다른 멤버/특성이 나오면 닫는 괄호를 확정할 수 없다.
                    if ($lines[$scan] -match '^        \S') { break }
                    $scan++
                }
                if ($scan -lt $lines.Count -and $lines[$scan] -match '^        \}\s*$') { $end = $scan }
            } elseif ($sigEnd + 1 -lt $lines.Count -and $lines[$sigEnd + 1] -match '^        \s+=>') {
                $end = Find-ExpressionBodyEnd $lines ($sigEnd + 1) ($lines[$sigEnd + 1].IndexOf('=>') + 2)
            }
        } elseif ($after -match '^\s*=>') {
            $end = Find-ExpressionBodyEnd $lines $sigEnd ($sig.Col + 1 + $after.IndexOf('=>') + 2)
        }
        if ($end -lt 0) { $i = $sigEnd; continue }
        while ($start -gt 0 -and $lines[$start - 1] -match '^        //') { $start-- }
        [pscustomobject]@{ Name = $name; Start = $start + 1; End = $end + 1 }
        $i = $end
    }
}

# A pure deletion of whole class members (8-space members, braces balanced) changes nothing that still compiles:
# whatever used them would no longer build (user 2026-12-09). Not recognised (Codex review 2026-12-09): anything
# naming SetUp/TearDown in any spelling, constructors and finalizers (they run without being called), and a hunk right
# under an attribute that stays (it would now sit on the next member).
function Test-WholeMemberDeletion([string[]]$oldLines, [int]$from, [int]$to) {
    for ($n = $from - 1; $n -ge 1; $n--) {
        if ([string]::IsNullOrWhiteSpace($oldLines[$n - 1])) { continue }
        if ($oldLines[$n - 1] -match '^\s*\[') { return $false }
        break
    }
    $depth = 0; $firstCode = $null; $lastCode = $null
    for ($n = $from; $n -le $to; $n++) {
        $line = $oldLines[$n - 1]
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        if ($line -notmatch '^        ') { return $false }
        if ($line -match 'SetUp|TearDown') { return $false }
        if ($line -match '^        (?:(?:public|private|protected|internal|static|extern)\s+)*~?\w+\s*\(') { return $false }
        if ($null -eq $firstCode -and $line -notmatch '^        //') { $firstCode = $line }
        $lastCode = $line
        $depth += ([regex]::Matches($line, '\{')).Count - ([regex]::Matches($line, '\}')).Count
        if ($depth -lt 0) { return $false }
    }
    if ($null -eq $firstCode -or $depth -ne 0) { return $false }
    if ($firstCode -notmatch '^        [\[\w]') { return $false }
    return ($lastCode -match '^        \}\s*$' -or $lastCode -match '^        \S.*;\s*$')
}

# Class members at the project's 8-space level (docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-1, 2-2). Each member is
# { Name (or $null), Kind = Test|Helper|Const|Opaque, Access = private|exposed, Start, End } with 1-based lines that
# include the attribute and // lines right above. Methods reuse the test-method parsers; anything else is Opaque and
# runs to the line before the next 8-space line that is not a brace. A member with no access word is private (C#
# default); a nested type counts as exposed whatever it says, since its own public members follow the type.
# Unresolved counts 8-space lines read as no member (attributes with nothing after, stray braces, #directives).
function Get-Members([string[]]$lines) {
    $mods = '(?:(?:public|private|protected|internal|static|async|unsafe|readonly|virtual|override|sealed|new|abstract|extern|partial|volatile)\s+)*'
    $members = New-Object System.Collections.Generic.List[object]
    $unresolved = 0
    $i = 0
    while ($i -lt $lines.Count) {
        if ($lines[$i] -notmatch '^        \S') { $i++; continue }
        $start = $i
        $isTest = $false
        $onlyComments = $true
        while ($i -lt $lines.Count -and ($lines[$i] -match '^        \[.+\]\s*$' -or $lines[$i] -match '^        //')) {
            if ($lines[$i] -match '^        \[') {
                $onlyComments = $false
                if (Test-TestAttribute $lines[$i]) { $isTest = $true }
            }
            $i++
        }
        if ($i -ge $lines.Count -or $lines[$i] -notmatch '^        [^\s{}\[/#]') {
            # A // block standing alone between members is not a member; anything else here is unread.
            if (-not ($onlyComments -and $i -gt $start)) { $unresolved++; if ($i -eq $start) { $i++ } }
            continue
        }
        $decl = $lines[$i]
        $prefix = if ($decl -match ('^        (' + $mods + ')')) { $Matches[1] } else { '' }
        $access = if ($prefix -match '\b(public|protected|internal)\b') { 'exposed' } else { 'private' }
        $name = $null; $kind = 'Opaque'; $end = -1
        if ($decl -match ('^        ' + $mods + '(?:class|struct|enum|interface|record)\s+(\w+)')) {
            $name = $Matches[1]; $access = 'exposed'
        } elseif ($decl -match '^        (?:private\s+)?(?:static\s+)?const\s+[\w.<>\[\]?]+\s+(\w+)\s*=[^,;]*;\s*(?://.*)?$') {
            $name = $Matches[1]; $kind = 'Const'; $end = $i
        } elseif ($decl -match ('^        ' + $mods + '[\w.<>,\[\]?]+\s+(\w+)\s*\(')) {
            $name = $Matches[1]
            $sig = Find-MethodSignatureEnd $lines $i ($Matches[0].Length - 1)
            if ($null -ne $sig) {
                $sigEnd = $sig.Line
                $after = $lines[$sigEnd].Substring($sig.Col + 1)
                if ($after -match '^\s*$') {
                    if ($sigEnd + 1 -lt $lines.Count -and $lines[$sigEnd + 1] -match '^        \{\s*$') {
                        $scan = $sigEnd + 2
                        while ($scan -lt $lines.Count -and $lines[$scan] -notmatch '^        \}\s*$') {
                            if ($lines[$scan] -match '^        \S') { break }
                            $scan++
                        }
                        if ($scan -lt $lines.Count -and $lines[$scan] -match '^        \}\s*$') { $end = $scan }
                    } elseif ($sigEnd + 1 -lt $lines.Count -and $lines[$sigEnd + 1] -match '^        \s+=>') {
                        $end = Find-ExpressionBodyEnd $lines ($sigEnd + 1) ($lines[$sigEnd + 1].IndexOf('=>') + 2)
                    }
                } elseif ($after -match '^\s*=>') {
                    $end = Find-ExpressionBodyEnd $lines $sigEnd ($sig.Col + 1 + $after.IndexOf('=>') + 2)
                }
            }
            if ($end -ge 0) {
                $kind = if ($isTest) { 'Test' } elseif ($prefix -match '\b(virtual|override|partial|abstract|extern|new)\b') { 'Opaque' } else { 'Helper' }
            }
        }
        if ($end -lt 0) {
            $end = $i
            for ($j = $i + 1; $j -lt $lines.Count; $j++) {
                if ($lines[$j] -match '^        [^\s{}]' -or $lines[$j] -match '^ {0,7}\S') { break }
                $end = $j
            }
            while ($end -gt $i -and [string]::IsNullOrWhiteSpace($lines[$end])) { $end-- }
            if ($null -eq $name) {
                # One declarator only (no 8-space-level comma once generic arguments are dropped).
                $flat = $decl
                while ($flat -match '<[^<>]*>') { $flat = $flat -replace '<[^<>]*>', '' }
                $head = ($flat -split '=', 2)[0]
                if (-not $head.Contains(',') -and $flat -match '(\w+)\s*(=>|=|;|\{)') { $name = $Matches[1] }
            }
        }
        $members.Add([pscustomobject]@{ Name = $name; Kind = $kind; Access = $access; Start = $start + 1; End = $end + 1 })
        $i = $end + 1
    }
    return @{ Members = $members; Unresolved = $unresolved }
}

# Can a change outside the test methods reach other files? Yes when either side of the file has a member that is not
# private and not a test (SetUp included), or a line Get-Members could not read: a private helper may be called by
# such a member, which other classes call as <Class>.<name> (docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-1 1 (나)).
function Test-FileExposed([string[]]$oldLines, [string[]]$newLines) {
    foreach ($side in @(, $oldLines) + @(, $newLines)) {
        $m = Get-Members $side
        if ($m.Unresolved -gt 0) { return $true }
        if (@($m.Members | Where-Object { $_.Kind -ne 'Test' -and $_.Access -ne 'private' }).Count -gt 0) { return $true }
    }
    return $false
}

# A whole-member deletion is skipped only when every removed member is a test method, or is private, has a name we can
# read, and that name appears nowhere in the new file (strings and comments included). Otherwise an unchanged call
# H(3) could still compile against a remaining overload H(float), or another file's <Class>.H could (Codex review
# 2026-12-21, docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-1 4).
function Test-DeletedMembersGone([string[]]$oldLines, [string[]]$newLines, [int]$from, [int]$to) {
    $members = @((Get-Members $oldLines).Members | Where-Object { $_.Start -le $to -and $_.End -ge $from })
    if ($members.Count -eq 0) { return $false }
    for ($n = $from; $n -le $to; $n++) {
        $text = $oldLines[$n - 1].Trim()
        if ($text -eq '' -or $text.StartsWith('//')) { continue }
        if (@($members | Where-Object { $n -ge $_.Start -and $n -le $_.End }).Count -eq 0) { return $false }
    }
    $newText = $newLines -join "`n"
    foreach ($m in $members) {
        if ($m.Kind -eq 'Test') { continue }
        if ($null -eq $m.Name -or $m.Access -ne 'private') { return $false }
        if ($newText -match ('\b' + [regex]::Escape($m.Name) + '\b')) { return $false }
    }
    return $true
}

# Single-hop tracking (user 2026-12-22, docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-2): a changed private helper or const
# that only recognised test methods name can only change those tests. Anything else stays class-wide.

# Files whose layout the line rules cannot vouch for: multi-line strings, block comments, partial or derived classes
# (members may be reached from code that is not in this file).
function Test-HopReadable([string[]]$lines) {
    if (Test-HasMultiLineString $lines) { return $false }
    $types = 0
    for ($n = 0; $n -lt $lines.Count; $n++) {
        if ($lines[$n] -match '/\*') { return $false }
        # Anywhere in the file: the modifier may stand on a line above the class keyword (Codex review 2026-12-22).
        if ($lines[$n] -cmatch '\bpartial\b') { return $false }
        if ($lines[$n] -cnotmatch '^ {0,4}[^\s/].*' -or $lines[$n] -cnotmatch '\b(?:class|struct|record|interface)\s+\w+') { continue }
        $types++
        $decl = $lines[$n]
        for ($k = $n + 1; $k -lt $lines.Count -and $lines[$k] -notmatch '^\s*\{'; $k++) { $decl += ' ' + $lines[$k] }
        $decl = $decl -replace '//.*$', ''
        if ($decl.Contains(':')) { return $false }
    }
    return $types -gt 0
}

# The changed line's helper or const, or $null when the change must stay class-wide: outside any such member, a member
# with an attribute (an unrecognised test, SetUp, ...) or one that holds a #directive.
function Get-HopMember([object[]]$members, [string[]]$lines, [int]$line) {
    $m = @($members | Where-Object { $line -ge $_.Start -and $line -le $_.End })
    if ($m.Count -ne 1 -or $m[0].Kind -notin @('Helper', 'Const') -or $m[0].Access -ne 'private') { return $null }
    for ($n = $m[0].Start; $n -le $m[0].End; $n++) {
        if ($lines[$n - 1] -match '^        \[' -or $lines[$n - 1] -match '^\s*#') { return $null }
    }
    for ($n = $m[0].Start - 1; $n -ge 1; $n--) {
        if ([string]::IsNullOrWhiteSpace($lines[$n - 1])) { continue }
        if ($lines[$n - 1] -match '^\s*\[') { return $null }
        break
    }
    return $m[0]
}

# Who names $name in this version of the file, strings and comments included (H2 (a)). The helper's own ranges do not
# count, nor do its private overloads: whoever calls those names it too. An overload that is not private, or has an
# attribute (SetUp), is reached without the name showing up here, so it counts as outside (Codex review 2026-12-22). Outside is the first line naming it outside the test methods, 0 when there is none.
function Get-NameCallers([string]$name, [string[]]$lines, [object[]]$methods, [object[]]$members) {
    $token = '\b' + [regex]::Escape($name) + '\b'
    $self = @($members | Where-Object { $_.Name -ceq $name -and $null -ne (Get-HopMember $members $lines $_.End) })
    $tests = New-Object System.Collections.Generic.List[string]
    $outside = 0
    for ($n = 1; $n -le $lines.Count; $n++) {
        if ($lines[$n - 1] -cnotmatch $token) { continue }
        if (@($self | Where-Object { $n -ge $_.Start -and $n -le $_.End }).Count -gt 0) { continue }
        $in = @($methods | Where-Object { $n -ge $_.Start -and $n -le $_.End })
        if ($in.Count -eq 1) { $tests.Add($in[0].Name) } elseif ($outside -eq 0) { $outside = $n }
    }
    return @{ Tests = @($tests | Select-Object -Unique); Outside = $outside }
}

function Get-OwnTestSelection([string]$path) {
    # Exposed: the class-wide fallback may also reach other test classes (see Test-FileExposed). Unknown means yes.
    $fallback = @{ Tests = @(); Why = '범위를 확정하지 못해 클래스 전체'; Exposed = $true }
    try {
        if ($Range -ne '') {
            if ($Range -notmatch '^([^\s]+?)(\.{2,3})([^\s]+)$') {
                $fallback.Why = '범위 형식이 a...b/a..b 가 아니어서 클래스 전체'
                return $fallback
            }
            $left = $Matches[1]; $dots = $Matches[2]; $right = $Matches[3]
            if ($left.Contains('..') -or $right.Contains('..') -or $left.StartsWith('-') -or $right.StartsWith('-')) { return $fallback }
            $left = @(Invoke-Git @('rev-parse', '--verify', "$left^{commit}"))[0]
            $right = @(Invoke-Git @('rev-parse', '--verify', "$right^{commit}"))[0]
            $base = if ($dots -eq '...') { @(Invoke-Git @('merge-base', $left, $right))[0] } else { $left }
            $diffArgs = @('diff', '--no-ext-diff', '--no-textconv', '--no-renames', '-U0', $base, $right, '--', $path)
        } else {
            $base = @(Invoke-Git @('merge-base', 'dev', 'HEAD'))[0]
            $diffArgs = @('diff', '--no-ext-diff', '--no-textconv', '--no-renames', '-U0', $base, '--', $path)
        }
        $diff = @(Invoke-GitLines $diffArgs)
        if ($diff -match '^(new file mode|deleted file mode|Binary files)') {
            $fallback.Why = '파일 추가·삭제 또는 바이너리 diff 로 클래스 전체'
            return $fallback
        }
        $hunks = @($diff | ForEach-Object {
            if ($_ -match '^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@') {
                [pscustomobject]@{
                    OldStart = [int]$Matches[1]
                    OldCount = $(if ([string]::IsNullOrEmpty($Matches[2])) { 1 } else { [int]$Matches[2] })
                    Start = [int]$Matches[3]
                    Count = $(if ([string]::IsNullOrEmpty($Matches[4])) { 1 } else { [int]$Matches[4] })
                }
            }
        })
        if ($hunks.Count -eq 0) { return $fallback }
        $lines = if ($Range -ne '') { @(Invoke-GitLines @('show', "$right`:$path")) }
                 else { @(Get-Content -LiteralPath (Join-Path $root $path) -Encoding UTF8) }
        $oldLines = @(Invoke-GitLines @('show', "$base`:$path"))
        $fallback.Exposed = Test-FileExposed $oldLines $lines
        $methods = @(Get-TestMethods $lines)
        $oldMethods = @(Get-TestMethods $oldLines)
        if ($methods.Count -eq 0 -or $oldMethods.Count -eq 0) { return $fallback }
        $picked = New-Object System.Collections.Generic.List[string]
        $removedCount = 0
        $shortcuts = -not ((Test-HasMultiLineString $lines) -or (Test-HasMultiLineString $oldLines))
        $hop = (Test-HopReadable $lines) -and (Test-HopReadable $oldLines)
        $members = (Get-Members $lines).Members.ToArray()
        $oldMembers = (Get-Members $oldLines).Members.ToArray()
        # Names of the changed private helpers and consts, from both sides: after a rename or a deletion an unchanged
        # call by the old name may bind to a remaining overload.
        $names = New-Object System.Collections.Generic.List[string]
        foreach ($hunk in $hunks) {
            $first = [Math]::Max(1, $hunk.Start)
            $last = $first + [Math]::Max(1, $hunk.Count) - 1
            if ($last -gt $lines.Count) { return $fallback }
            # A test method that no longer exists has nothing left to run; the compile proves nothing still calls it
            # (user 2026-12-09). Removed blank and // lines between members change nothing either.
            $hunkOldEnd = $hunk.OldStart + $hunk.OldCount - 1
            $removedCount += @($oldMethods | Where-Object {
                $methods.Name -notcontains $_.Name -and $_.Start -ge $hunk.OldStart -and $_.Start -le $hunkOldEnd
            }).Count
            if ($shortcuts -and $hunk.Count -eq 0 -and (Test-WholeMemberDeletion $oldLines $hunk.OldStart $hunkOldEnd) -and
                (Test-DeletedMembersGone $oldLines $lines $hunk.OldStart $hunkOldEnd)) {
                $removedCount++
                continue
            }
            # 삭제 위치가 직전 테스트의 닫는 괄호에 걸려도, 보조 함수/필드 삭제를 놓치지 않는다.
            for ($oldLine = $hunk.OldStart; $oldLine -le $hunkOldEnd; $oldLine++) {
                $oldInside = @($oldMethods | Where-Object { $oldLine -ge $_.Start -and $oldLine -le $_.End })
                if ($oldInside.Count -eq 1) {
                    # A method that is gone (deleted, or renamed: the new name is picked from the new lines) adds nothing.
                    if ($methods.Name -contains $oldInside[0].Name) { $picked.Add($oldInside[0].Name) }
                    continue
                }
                $oldText = $oldLines[$oldLine - 1].Trim()
                if ($shortcuts -and ($oldText -eq '' -or $oldText.StartsWith('//'))) { continue }
                $changedMember = if ($hop) { Get-HopMember $oldMembers $oldLines $oldLine } else { $null }
                if ($null -ne $changedMember) { $names.Add($changedMember.Name); continue }
                $fallback.Why = "메서드 밖이 바뀌어 클래스 전체: $first (삭제 전 $oldLine)"
                return $fallback
            }
            # A pure deletion has no new lines; git points at the line before it, which is not part of the change.
            if ($hunk.Count -eq 0) { continue }
            # 새 메서드 전체를 추가한 hunk 앞뒤의 빈 줄만 함께 인정한다(사용자 승인 2026-10-26).
            $added = @($methods | Where-Object {
                $hunk.OldCount -eq 0 -and $_.Start -ge $first -and $_.End -le $last -and $oldMethods.Name -notcontains $_.Name
            })
            if ($hop) {
                $added += @($members | Where-Object {
                    $hunk.OldCount -eq 0 -and $_.Kind -in @('Helper', 'Const') -and $_.Start -ge $first -and
                    $_.End -le $last -and $oldMembers.Name -cnotcontains $_.Name
                })
            }
            for ($line = $first; $line -le $last; $line++) {
                $inside = @($methods | Where-Object { $line -ge $_.Start -and $line -le $_.End })
                if ($inside.Count -eq 1) { $picked.Add($inside[0].Name); continue }
                $changedMember = if ($hop) { Get-HopMember $members $lines $line } else { $null }
                if ($null -ne $changedMember) { $names.Add($changedMember.Name); continue }
                $separator = $false
                if ($hunk.Count -gt 0 -and [string]::IsNullOrWhiteSpace($lines[$line - 1])) {
                    foreach ($method in $added) {
                        $from = [Math]::Min($line, $method.Start)
                        $to = [Math]::Max($line, $method.End)
                        $onlyBlank = $true
                        for ($n = $from; $n -le $to; $n++) {
                            if ($n -ge $method.Start -and $n -le $method.End) { continue }
                            if (-not [string]::IsNullOrWhiteSpace($lines[$n - 1])) { $onlyBlank = $false; break }
                        }
                        if ($onlyBlank) { $separator = $true; break }
                    }
                }
                if (-not $separator) {
                    $fallback.Why = "메서드 밖이 바뀌어 클래스 전체: $line"
                    return $fallback
                }
            }
        }
        $names = @($names | Select-Object -Unique)
        foreach ($name in $names) {
            $now = Get-NameCallers $name $lines $methods $members
            $before = Get-NameCallers $name $oldLines $oldMethods $oldMembers
            if ($now.Outside -gt 0 -or $before.Outside -gt 0) {
                $where = if ($now.Outside -gt 0) { "$($now.Outside) 줄" } else { "삭제 전 $($before.Outside) 줄" }
                $fallback.Why = "헬퍼 $name 를 테스트 밖 $where 에서 써서 클래스 전체"
                return $fallback
            }
            $callers = @(@($now.Tests) + @($before.Tests) | Where-Object { $methods.Name -ccontains $_ } | Select-Object -Unique)
            if ($callers.Count -eq 0) {
                # Never narrow to nothing: a helper nobody seems to call may be a member this tool misread.
                $fallback.Why = "헬퍼 $name 를 쓰는 테스트를 찾지 못해 클래스 전체"
                return $fallback
            }
            foreach ($c in $callers) { $picked.Add($c) }
        }
        if ($picked.Count -eq 0) {
            if ($removedCount -gt 0) { return @{ Tests = @(); None = $true; Why = '테스트 메서드를 지우기만 함 (남은 테스트 없음, 컴파일로 확인)' } }
            return $fallback
        }
        $why = if ($removedCount -gt 0) { "테스트 메서드만 바뀜 (지운 멤버 $removedCount 개는 고를 것 없음)" } else { '테스트 메서드만 바뀜' }
        if ($names.Count -gt 0) { $why += "; 헬퍼 $($names -join ', ') 는 부르는 테스트만 (단일 전이)" }
        return @{ Tests = @($picked | Sort-Object -Unique); Why = $why }
    } catch {
        Write-Warning "테스트 메서드 선택 실패: $path — $($_.Exception.Message) (클래스 전체로 실행)"
        return $fallback
    }
}

# PlayMode test sources as the change leaves them: the -Range tip, or the working tree. Keyed by file name (= class).
$script:playFiles = $null
function Get-PlayFiles {
    if ($null -ne $script:playFiles) { return $script:playFiles }
    $map = @{}
    $rel = 'Assets/_Project/Scripts/Tests/PlayMode/'
    $tip = $null
    if ($Range -ne '' -and $Range -match '^([^\s]+?)(\.{2,3})([^\s]+)$') {
        $right = $Matches[3]
        if (-not $right.Contains('..') -and -not $right.StartsWith('-')) {
            $tip = @(Invoke-Git @('rev-parse', '--verify', "$right^{commit}"))[0]
        }
    }
    if ($tip) {
        foreach ($f in @(Invoke-Git @('ls-tree', '-r', '--name-only', $tip, '--', $rel))) {
            if ($f -notmatch '^Assets/_Project/Scripts/Tests/PlayMode/(\w+)\.cs$') { continue }
            $map[$Matches[1]] = @(Invoke-GitLines @('show', "$tip`:$f"))
        }
    } else {
        foreach ($f in @(Get-ChildItem -Path $playDir -Filter *.cs -File)) {
            $map[$f.BaseName] = @(Get-Content -LiteralPath $f.FullName -Encoding UTF8)
        }
    }
    $script:playFiles = $map
    return $map
}

# Other PlayMode files that name <Class>. or alias <Class> via `using Alias = ...<Class>;` (strings and comments
# included, docs/PROPOSAL_SELECT_TESTS_HELPER.md H2 (a); alias detection from Codex review 2026-12-21), and the
# files with any `using static`, which could call the class's members without the class name (H3 (a)).
function Get-CrossFileReferences([string]$own) {
    $files = Get-PlayFiles
    $escaped = [regex]::Escape($own)
    $pattern = '\b' + $escaped + '\s*\.'
    $aliasPattern = '(?m)^\s*(?:global\s+)?using\s+\w+\s*=\s*(?:[\w.]+\.)?' + $escaped + '\s*;'
    $refs = New-Object System.Collections.Generic.List[string]
    $usingStatic = New-Object System.Collections.Generic.List[string]
    foreach ($k in @($files.Keys | Sort-Object)) {
        $text = $files[$k] -join "`n"
        if ($text -match '(?m)^\s*(?:global\s+)?using\s+static\b') { $usingStatic.Add($k) }
        if ($k -ne $own -and ($text -match $pattern -or $text -match $aliasPattern)) { $refs.Add($k) }
    }
    return @{ Refs = @($refs); UsingStatic = @($usingStatic) }
}

# D4 (docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-4): a changed Assets/ file whose name appears in a PlayMode test the
# path's own rule did not pick is table drift. Judged against that path's rule, not the final union, so another path's
# partial pick cannot hide it. Inside a recognised test method the rule must pick that method; elsewhere in the class
# (fields, SetUp, helpers) any pick from the class will do, except a private helper or const that only tests name: then
# those tests are required (one hop, 2-2 rule 5). Warns only (one summary line per changed path): a name
# clash must not widen the run.
function Get-ReferenceDrift([hashtable]$byPath, [System.Collections.Generic.List[string]]$finalClasses) {
    $skip = @('ShortcutBot', 'TestRoad', 'StateTrace', 'TestLogs', 'LossyRelay', 'TestKeyboard') + $explicitOnly + $allOnly
    $files = Get-PlayFiles
    $methodCache = @{}
    $memberCache = @{}
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($path in @($byPath.Keys | Sort-Object)) {
        if ($path -notlike 'Assets/*') { continue }
        $name = [System.IO.Path]::GetFileNameWithoutExtension(($path -replace '\.meta$', ''))
        if ($name.Length -le 4 -or $name.EndsWith('Tests')) { continue }
        $pick = $byPath[$path]
        $token = '\b' + [regex]::Escape($name) + '\b'
        $entries = New-Object System.Collections.Generic.List[object]
        foreach ($k in @($files.Keys | Sort-Object)) {
            if ($skip -contains $k) { continue }
            $lines = $files[$k]
            $hits = @(for ($n = 0; $n -lt $lines.Count; $n++) { if ($lines[$n] -match $token) { $n + 1 } })
            if ($hits.Count -eq 0) { continue }
            if ($pick.Classes -contains $k) { continue }
            if (-not $methodCache.ContainsKey($k)) { $methodCache[$k] = @(Get-TestMethods $lines) }
            $methodMissing = New-Object System.Collections.Generic.List[string]
            $outsideMissing = New-Object System.Collections.Generic.List[string]
            foreach ($n in $hits) {
                $m = @($methodCache[$k] | Where-Object { $n -ge $_.Start -and $n -le $_.End })
                $required = @($m | ForEach-Object { $_.Name })
                if ($m.Count -eq 0) {
                    if (-not $memberCache.ContainsKey($k)) { $memberCache[$k] = (Get-Members $lines).Members.ToArray() }
                    $via = Get-HopMember $memberCache[$k] $lines $n
                    if ($null -ne $via) {
                        $callers = Get-NameCallers $via.Name $lines $methodCache[$k] $memberCache[$k]
                        if ($callers.Outside -eq 0) { $required = @($callers.Tests) }
                    }
                }
                if ($required.Count -gt 0) {
                    foreach ($t in $required) {
                        $full = "$k.$t"
                        if (@($pick.Tests | Where-Object { $full -match ('^' + $_) }).Count -eq 0) { $methodMissing.Add($t) }
                    }
                } elseif (@($pick.Tests | Where-Object { $_.StartsWith("$k.") }).Count -eq 0) {
                    $outsideMissing.Add("(테스트 밖 $n 줄)")
                }
            }
            $missing = @(@($methodMissing | Select-Object -Unique) + @($outsideMissing | Select-Object -Unique))
            if ($missing.Count -eq 0) { continue }
            $shown = if ($missing.Count -gt 3) { ($missing[0..2] -join ', ') + " 외 $($missing.Count - 3)개" } else { $missing -join ', ' }
            $brief = if ($missing.Count -gt 1) { "$($missing[0]) 외 $($missing.Count - 1)개" } else { $missing[0] }
            $cover = if ($finalClasses -contains $k) { '있음' } else { '없음' }
            $entries.Add([pscustomobject]@{ Class = $k; Shown = $shown; Brief = $brief; Cover = $cover })
        }
        if ($entries.Count -eq 0) { continue }
        if ($entries.Count -eq 1) {
            $e = $entries[0]
            $out.Add("$path 의 이름 $name 이 $($e.Class) ($($e.Shown)) 에 나오는데 그 경로의 규칙이 고르지 않았다 (표 확인; 최종 선택에 $($e.Class) 클래스 전체 $($e.Cover))")
        } else {
            $briefs = @($entries | ForEach-Object { "$($_.Class)($($_.Brief); 최종 전체 $($_.Cover))" })
            $out.Add("$path 의 이름 $name 이 $($entries.Count)개 클래스에 나오는데 그 경로의 규칙이 고르지 않았다 (표 확인): $($briefs -join ', ')")
        }
    }
    return @($out)
}

# 1. 바뀐 파일
if ($Range -ne '') {
    $source = "git diff --name-only $Range"
    $changed = Invoke-Git @('diff', '--name-only', $Range)
} else {
    $source = 'git diff --name-only dev...HEAD + 커밋하지 않은 변경 + 추적하지 않는 파일'
    $changed = (Invoke-Git @('diff', '--name-only', 'dev...HEAD')) +
               (Invoke-Git @('diff', '--name-only', 'HEAD')) +
               (Invoke-Git @('ls-files', '--others', '--exclude-standard'))
}
$changed = @($changed | Sort-Object -Unique)

# 2. 표가 PlayMode 테스트 클래스를 모두 아는지 확인한다
$present = @(Get-ChildItem -Path $playDir -Filter *.cs -File | ForEach-Object {
    $m = Select-String -LiteralPath $_.FullName -Pattern '\bclass\s+(\w+Tests)\b' -Encoding UTF8 | Select-Object -First 1
    if ($m) { $m.Matches[0].Groups[1].Value }
})
$known = @($allOnly + $explicitOnly + ($rules | ForEach-Object { $_.Classes; $_.Tests | ForEach-Object { ($_ -split '\.')[0] } }) | Where-Object { $_ } | Sort-Object -Unique)
$warnings = New-Object System.Collections.Generic.List[string]
foreach ($c in $present) { if ($known -notcontains $c) { $warnings.Add("표에 없는 테스트 클래스: $c (표에 배정하기 전까지 전체로 돈다)") } }
foreach ($c in $known)   { if ($present -notcontains $c) { $warnings.Add("표에는 있으나 PlayMode 폴더에 없는 클래스: $c (표를 고친다)") } }

# 3. 파일마다 규칙을 고른다
$all = $warnings.Count -gt 0
$touchesAssets = $false
$touchesNonTest = $false
$selected = New-Object System.Collections.Generic.List[string]
$partial = New-Object System.Collections.Generic.List[string]
$notes = New-Object System.Collections.Generic.List[string]
$lapTracks = New-Object System.Collections.Generic.List[string]
$byPath = @{}

Write-Output "바뀐 파일 ($source): $($changed.Count)개"
foreach ($path in $changed) {
    $p = $path -replace '\.meta$', ''
    $rule = $null
    foreach ($r in $rules) { if ($p -match $r.Pattern) { $rule = $r; break } }

    if ($rule -eq $null) {
        Write-Output "  $path  →  없음 (Unity 가 읽지 않는다)"
        continue
    }
    if ($path -eq $p -and (Test-CommentOnlyChange $path)) {
        if ($p -like 'Assets/*') { $touchesAssets = $true }
        Write-Output "  $path  →  PlayMode 없음, 지문 없음 (주석·빈 줄만 바뀜, 컴파일로 확인)"
        continue
    }
    $paintOnly = $rule.CheckPaint -and (Test-OnlyPaintChange $p)
    if ($p -like 'Assets/*') { $touchesAssets = $true }
    if ($p -like 'Assets/*' -and $p -notlike ($scripts + 'Tests/*') -and $p -notlike ($scripts + 'Runtime/Net/*') -and $rule.Fingerprint -ne $false -and -not $paintOnly) { $touchesNonTest = $true }

    if ($rule.LapAsset) {
        $trackName = switch -Regex ($p) {
            'Circuit_Stadium\.' { 'STADIUM' }
            'Circuit_Skyway\.' { 'SKYWAY LOOP' }
            'Circuit_FingerLanes\.' { 'FINGER LANES' }
            'Circuit_PalmCoast\.' { 'PALM COAST' }
            'Circuit_SummitDrop\.' { 'SUMMIT DROP' }
        }
        $lapTracks.Add($trackName)
    }
    foreach ($trackName in $rule.LapTracks) { $lapTracks.Add($trackName) }
    if ($rule.CheckPaint) {
        if ($paintOnly) {
            $notes.Add('CircuitScenery: PaintMarkings 및 visual helpers only; Lap/지문 없음.')
        } else { $lapTracks.Add('*') }
    }
    if ($rule.All) {
        $all = $true
        Write-Output "  $path  →  전체 ($($rule.Why))"
    } else {
        $classes = @($rule.Classes | Where-Object { $_ })
        $tests = @($rule.Tests | Where-Object { $_ })
        $why = $rule.Why
        if ($rule.Own) {
            $own = $Matches[1]
            if ($present -contains $own) {
                $classes = @($own)
                if ($path -eq $p) {
                    $choice = Get-OwnTestSelection $path
                    $why = $choice.Why
                    if ($choice.Tests.Count -gt 0 -or $choice.None) {
                        $classes = @()
                        $tests = @($choice.Tests | ForEach-Object { "$own.$_(\(|$)" })
                    } elseif ($choice.Exposed) {
                        # The whole class is picked and something outside its tests may be called from other test
                        # classes as <Class>.<name> (docs/PROPOSAL_SELECT_TESTS_HELPER.md H3 (a)): they run whole too.
                        $cross = Get-CrossFileReferences $own
                        if ($cross.UsingStatic.Count -gt 0) {
                            $all = $true
                            $warnings.Add("PlayMode 테스트에 using static 이 있다 ($($cross.UsingStatic -join ', ')): $own 의 멤버를 클래스 이름 없이 부를 수 있어 파일 간 참조를 확정하지 못한다 (전체)")
                        }
                        $added = New-Object System.Collections.Generic.List[string]
                        foreach ($k in $cross.Refs) {
                            if ($explicitOnly -contains $k -or $allOnly -contains $k) {
                                $notes.Add("$k 가 $own 를 참조한다 — [Explicit]/전체 전용이라 이름으로 따로")
                            } elseif ($present -contains $k) {
                                $added.Add($k)
                            } else {
                                $all = $true
                                $warnings.Add("테스트 보조 파일 $k 가 $own 를 참조한다: 그 보조 파일을 쓰는 테스트를 확정하지 못한다 (전체)")
                            }
                        }
                        if ($added.Count -gt 0) {
                            $classes += @($added)
                            $why += " + $own 를 <클래스>. 로 부르는 $($added -join ', ') 클래스 전체 (테스트 밖 변경이 private 아닌 멤버로 나갈 수 있다)"
                        }
                    }
                }
            }
            else { $all = $true; $warnings.Add("테스트 클래스 파일인데 클래스를 못 찾았다: $path (전체)") }
        }
        $byPath[$path] = @{ Classes = @($classes); Tests = @($tests) }
        foreach ($c in $classes) { $selected.Add($c) }
        foreach ($t in $tests) { $partial.Add($t) }
        $parts = @($classes) + @($tests | ForEach-Object {
            if ($_.EndsWith('(\(|$)')) { $_.Substring(0, $_.Length - 6) } else { "$_*" }
        })
        $shown = if ($parts.Count -gt 0) { $parts -join ', ' } else { 'PlayMode 없음' }
        if ($rule.Fingerprint -eq $false) { $shown += ', 지문 없음' }
        Write-Output "  $path  →  $shown ($why)"
    }
    if ($rule.Note) { $notes.Add($rule.Note) }
}

if (-not $all) { foreach ($d in (Get-ReferenceDrift $byPath $selected)) { $warnings.Add($d) } }
foreach ($w in $warnings) { Write-Output "경고: $w" }
foreach ($n in ($notes | Sort-Object -Unique)) { Write-Output "참고: $n" }

# 4. 결과
Write-Output ''
Write-Output '고른 테스트 (① 빠른 확인 / ② 병합은 -Range dev...HEAD 로):'
Write-Output '  EditMode: 전체'

$lapTitles = @($lapTracks | Sort-Object -Unique)
if ($lapTitles -contains '*') { $lapTitles = @('STADIUM', 'SKYWAY LOOP', 'FINGER LANES', 'PALM COAST', 'SUMMIT DROP') }
if ($lapTitles.Count -eq 0) {
    Write-Output '  Lap: 없음 (구조/주행 경로 변경을 찾지 못함; 새 Lap 테스트 검증을 명시한 작업은 이름으로 따로 실행)'
} else {
    $titlePattern = ($lapTitles | ForEach-Object { [regex]::Escape($_) }) -join '|'
    $lapGroups = @('ChainRushFlowTests.Race_BotLap_.*\(.*(' + $titlePattern + ').*\)')
    if ($lapTitles -contains 'FINGER LANES') { $lapGroups += 'ChainRushFlowTests.Race_FingerLanesShortcuts_' }
    $lapQuoted = ($lapGroups | ForEach-Object { '"^ProtoHarness.Tests.PlayMode.' + $_.Replace('\', '\\') + '"' }) -join ', '
    Write-Output ("  Lap: " + ($lapTitles -join ', ') + ' × Normal/Fast/VeryFast (FINGER면 지름길 2건 포함; Explicit 진단은 별도)')
    Write-Output ('  ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = TestMode.PlayMode, assemblyNames = new[] { "ProtoHarness.Tests.PlayMode" }, groupNames = new[] { ' + $lapQuoted + ' }, categoryNames = new[] { "^Lap$" } }));')
}
if ($all) {
    Write-Output '  PlayMode: 표에서 범위 확정 못 함. 영향 평가로 이름 선택 (게이트 메뉴 실행 금지, 일반 선택은 !^Lap$; 위 Lap 칸은 별도).'
    exit 0
}
if (-not $touchesAssets) {
    Write-Output '  PlayMode: 없음 (Assets/·Packages/·ProjectSettings/ 변경 없음)'
    exit 0
}

$classes = @($selected | Sort-Object -Unique)
# 클래스 전체를 고른 곳의 일부는 뺀다.
$tests = @($partial | Sort-Object -Unique | Where-Object { $classes -notcontains ($_ -split '\.')[0] })
$groups = @($classes | ForEach-Object { "^$namespace.$_`$" }) + @($tests | ForEach-Object { "^$namespace.$_" })
if ($touchesNonTest) { $groups += "^$namespace.$fingerprint`$" }
if ($groups.Count -eq 0) {
    Write-Output '  PlayMode: 없음 (PlayMode 에서 고를 테스트가 없다)'
    exit 0
}
$quoted = ($groups | ForEach-Object { '"' + $_.Replace('\', '\\').Replace('"', '\"') + '"' }) -join ', '

$fpText = if ($touchesNonTest) { ' + 지문 1건' } else { ' (시뮬이 읽는 경로가 바뀌지 않아 지문 없음)' }
$partText = if ($tests.Count -gt 0) { " + 클래스 일부 $($tests.Count)개($($tests -join ', '))" } else { '' }
Write-Output "  PlayMode: 클래스 $($classes.Count)개$partText$fpText"
Write-Output '  Unity_RunCommand 로 실행 (결과 XML 은 메뉴 실행과 같은 파일):'
Write-Output ('  ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = TestMode.PlayMode, assemblyNames = new[] { "ProtoHarness.Tests.PlayMode" }, groupNames = new[] { ' + $quoted + ' }, categoryNames = new[] { "!Device", "!NetEndReplay", "!^Lap$" } }));')
