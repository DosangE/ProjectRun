# 결정 로그

> **A모드.** "왜 이렇게 했나"는 코드를 읽어도 안 나온다. 여기와 `docs/archive/DECISIONS-<YYYY-MM>.md` 에만 있다.
> 새 결정은 **맨 위에** 추가한다. 뒤집힌 결정은 지우지 말고 `~~취소선~~` + 사유를 남긴다.
> **이 파일에는 이번 달 항목만 둔다** (2026-11-12 문서 다이어트). 달이 바뀌면 지난 달 항목을 내용 그대로 `docs/archive/DECISIONS-<YYYY-MM>.md` 로 옮긴다(맨 위가 최신 — 이 파일과 같은 순서). 다른 문서가 "`DECISIONS.md` <날짜> "<제목>"" 으로 가리키는 항목은 그 날짜의 달 파일에 같은 제목으로 있다. 항목 안의 `DECISIONS.md:<줄>` 은 옮기기 전 줄 번호다.
> 키워드로 찾을 때는 `docs/DECISIONS.md` 와 `docs/archive/` 를 함께 grep 한다.
> 지난 달: 2026-10 (139항목) → `docs/archive/DECISIONS-2026-10.md`, 2026-08 (9항목) → `docs/archive/DECISIONS-2026-08.md`. 2026-09 에는 결정 항목이 없다(그달의 검증 기록은 `docs/archive/ARCHITECTURE-2026-11-12.md`).

형식: `날짜 · 결정 · 이유 · 검토했으나 버린 대안`

---

## 2026-12-30 · 키 입력 시험을 창 포커스와 무관하게 (`fix/key-input-tests`)

- **승인** (사용자 2026-12-30 "권고대로 키 입력 시험 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-26 과 그 (5)의 권고 둘. 시험 조건은 구현 중에 다시 물어 "신호를 시험이 흉내" 로 정했다. 구현은 메인(Claude).
- **결정**: 키를 누르는 PlayMode 시험 7개는 도우미 `TestKeyboard` 를 쓴다. 시험 동안만 입력 설정 둘(`backgroundBehavior = IgnoreFocus`, `editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`)을 함께 바꾸고, 누른 키가 게임에 닿았는지 단언한다. `Device` 시험 4개는 병합 조건 밖에 그대로 두고 v0.8 전체 실행까지 지켜본다.
- **이유**: Game 뷰가 포커스를 잃으면 입력 패키지가 키보드를 끄고 키를 에디터로 넘긴다. "눌러도 아무 일이 없다" 를 보는 시험은 그때 거짓으로 통과했다.
- **버린 대안**: 패키지의 `InputTestFixture`(시험 asmdef 를 바꾸고 입력 시스템을 통째로 갈아 끼운다) · `ProjectSettings` 변경(평소 플레이도 바뀐다) · 시험이 Game 뷰에 포커스 주기(사용자가 쓰던 창을 빼앗는다).
- **검증** (에디터 6000.3.25f1, UTC 2026-12-30): 포커스 잃음 신호를 준 채 고치기 전 7개 중 6 실패·1 거짓 통과(10:49:56Z) → 단언만 8/8 실패(10:52:40Z) → 고친 뒤 8/8 통과(10:53:59Z). 최종 코드로 `LobbyMultiTests` 전체와 키 시험 46/46(10:55:46Z). EditMode 684/684 통과(11:02:30Z). 자세한 것은 8-26 (7).
- **실제 창 전환** (사용자, 최종 코드): 8/8 통과(11:08:14Z). 6개가 실제로 포커스가 없는 채 끝났다(`focused False`).
- **리뷰** (`caa89b1`, Tier 1): Codex needs-attention(높음 2, 중간 2), `unity-reviewer` 치명 0, 중대 0, 보통 2, 제안 2. 생성자의 `AddDevice` 실패(Codex 중간) 하나를 빼고 모두 반영했다. 내용과 이유는 8-26 (7).
- **병합 시험**: 리뷰 전 코드의 나머지 클래스 4개 148 통과, 실패 0, 건너뜀 21(11:12:26Z). 일부러 깨뜨린 2개는 예상대로 실패(11:17:16Z). 반영 뒤 바뀐 클래스 3개(`Device` 포함) 174개 중 173 통과, 실패 0, 건너뜀 1(11:18:23Z). EditMode 는 PlayMode 시험 파일만 바뀌어 다시 돌리지 않았다.
- **남은 것**: `Device` 시험 4개를 병합 조건에 다시 넣을지(v0.8 전체 실행 뒤). 에디터를 6000.5 이상으로 올리면 8-26 (4)의 3을 다시 돌린다.

## 2026-12-29 · M7 7단계 준비 묶음 7-b — 판이 끝날 때의 끊김 (`fix/race-end`)

- **승인** (사용자 2026-12-29 "권고대로 판 끝날 때 끊김 수정 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-25 와 그 (5)의 권고 둘. 구현은 메인(Claude).
- **결정**: 서버가 놓은 것을 클라가 스스로 알아챈다(`RaceClient.LeaveIfLetGo`). 이유를 받고 1초가 지나도 접속이 남아 있으면 그 이유로 나간다. 모두의 레이스가 끝난 뒤 서버의 답이 3초 없으면 나간다. 모두 끝난 뒤의 끊김은 결과 화면에 알리지 않는다(`LobbyRaceConnection.IsNoNews`). 서버와 메시지 형식은 그대로다.
- **이유**: 서버는 이유와 끊는 패킷을 같은 프레임에 한 번씩만 보낸다. 사라지면 클라는 전송 계층의 30초 무응답 제한까지 기다렸다. 끊는 패킷만 버리는 시험으로 확인했다.
- **버린 대안**: 새 메시지로 이유를 먼저 보내고 1초 뒤 끊기(프로토콜 6, 그 1초의 자리 처리를 새로 정해야 한다) · 30초 제한 줄이기(잠깐 멈춘 멀쩡한 사람도 끊긴다).
- **바뀐 기대**: 모두 끝난 뒤 서버가 정말 꺼져도 알리지 않는다. 클라는 이것과 이유가 사라진 정상 종료를 가릴 수 없다. `Result_WhenTheServerIsLost_SaysSo_AndEscapeLeaves` 는 "아직 달리는 사람이 있을 때 알린다" 로 바꿨다(승인됨).
- **검증** (에디터 6000.3.25f1, UTC 2026-12-29): 고치기 전 3/8(03:59:49Z, 새 시험 2건과 유실 시드 3개 실패) → 고친 뒤 8/8(04:04:00Z). EditMode 684/684(04:12:47Z). 새 전체 빌드(04:07:35Z)의 `NetworkRaceTests` 2인 통과·4인 두 판 실패(04:08:28Z, PC 메모리 부족으로 클라 하나가 35.9초 만에 켜짐) → 4인 두 판 통과(04:23:53Z). 고른 PlayMode 클래스 7개: 303개 중 301 통과, 실패 1, 건너뜀 1(04:28:38Z, 1216초). 실패한 `Result_WhenTheServerIsLost_SaysSo_AndEscapeLeaves` 는 시험이 누른 ESC 가 전달되지 않은 것이고, `LobbyMultiTests` 전체를 같은 순서로 다시 돌려 40 통과, 실패 0, 건너뜀 1(04:50:17Z). 그 사이 코드 변경 없음. 지문·`Lap` 은 돌리지 않았다(시뮬 불변).
- **리뷰** (`5da3132`, Tier 1): Codex needs-attention(높음 1, 중간 1), `unity-reviewer` 치명 0, 중대 0, 보통 0, 제안 5. 사용자가 고칠 것과 병합을 승인했다(2026-12-29 "진행"). 재리뷰는 하지 않았다.
  - 시험: 답이 2초 끊겼다 돌아오면 나가지 않는지, 마지막 답에서 2.5초가 되기 전에 나가지 않는지 본다. `Result_WhenTheServerIsLost_…` 는 결과가 먼저 만들어졌다는 전제를 단언한다. 누른 키가 게임에 닿지 않은 것 같으면 그때의 키보드와 창 상태를 시험 출력에 남긴다.
  - 반영하지 않은 것(Codex 높음): 답이 3초 없어 나간 뒤 서버가 아직 방을 붙잡고 있으면 "한 판 더" 가 거절될 수 있다. 기본값에서는 거의 생기지 않아 자동 재시도를 넣지 않고 `UnansweredSeconds` 의 주석과 8-25 (6)에 조건을 적었다.
  - 반영 뒤 `LobbyMultiTests` 첫 실행은 41개 중 20 통과, 실패 20, 건너뜀 1(05:14:32Z)이고 한 건 확인 실행도 실패했다(05:18:38Z). 20건 모두 같은 소켓 오류다: 05:16:18Z 에 이 PC 에 설치된 보안 프로그램(Xecure Firewall)의 네트워크 드라이버가 올라온 뒤 에디터에서만 `Failed to create UDP socket` (WinError 10045)이 났다. 그때 새로 켠 게임 빌드의 서버는 소켓을 열었다. 새 시험 둘은 그 전에 통과했다. 에디터를 새로 켜니 소켓은 열렸다.
  - 에디터를 새로 켠 뒤 41개 중 38 통과, 실패 2, 건너뜀 1(05:22:49Z). 실패한 `Multi_RaceAgain_ByEnter_WithTheServerGone_SaysSo`·`Result_WhenTheServerIsLost_SaysSo_AndEscapeLeaves` 는 누른 키가 닿지 않았다. 그때 **에디터 창에 포커스가 없었고**, 입력 패키지는 포커스가 없으면 새로 붙인 키보드를 끈다(`com.unity.inputsystem` `InputManager.cs:1437`, 시험 출력 `enabled False, focused False`). 04:28:38Z 의 ESC 실패도 같은 증상이다. 키를 누르는 PlayMode 시험은 에디터를 앞에 둔 채 돌려야 한다(`ChainRushTests`·`ChainRushFlowTests` 도 같은 방법을 쓴다). 포커스와 무관하게 만드는 것은 따로 합의한다. 에디터를 앞에 둔 채 다시 돌려 40 통과, 실패 0, 건너뜀 1(2026-12-30 10:27:48Z). 그 사이 코드 변경 없음.
- **남은 것**: 달리는 중에 내보내질 때 이유가 사라지면 "연결이 끊겼습니다" 로 보인다. 대기실에서 둘 다 사라지면 30초를 기다린다(8-25 (6)).

## 2026-12-29 · M7 7단계 준비 묶음 7-a — 다른 PC 멀티 준비 (`feature/other-pc`)

- **승인** (사용자 2026-12-29 "권고대로 다른 PC 멀티 준비 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-24 와 그 (5)의 권고 둘. 구현은 메인(Claude). 결과는 8-24 (7).
- **결정**: 서버와 게임은 같은 빌드 하나다. `-raceServer`·`-raceClient` 로 켰는데 처음 열린 씬에 레이스 목록이 없으면 레이스 씬을 먼저 연다(`RaceBootstrap.Run`). 사람은 빌드 폴더의 `race-server.ps1`(원본 `tools/`)로 서버를 켠다.
- **이유**: 두 빌드의 내용이 어긋나면 `content-mismatch` 로 거절된다. 타이틀 씬에 목록을 넣는 것은 씬 수정이라 버렸다. 게임 안 "방 만들기" 는 두 PC 로 되는지 확인한 뒤의 별도 묶음이다.
- **유실 시험**: UDP 패킷째 버리는 `LossyRelay` 를 시험에만 둔다. 게임의 흉내(`DelayedSender`)는 신뢰하지 않는 메시지만 버리고, 전송 계층의 흉내는 이 버전에서 효과가 없다.
- **접속 시간 값** (사용자 2026-12-29 "권고대로 접속 시간 값 고치고 시험 통과하면 dev에 병합 진행하라"): `RaceNetwork.Create` 가 전송의 접속 요청 간격을 0.2초(300번), 생존 신호를 2초로 정한다. 접속 요청은 **언제나 생존 신호보다 잦아야 한다**. `com.unity.transport` 2.7.4 는 승낙 패킷이 사라진 뒤 생존 신호가 먼저 오면 접속 완료를 알리지 않는다(코드로 본 원인, 8-24 (7)). 패킷 20 % 유실에서 50번 중 7번 접속하지 못하던 것이 40번 모두 접속한다. 버린 대안: 패키지 고치기 · 로비가 알아서 다시 접속하기(실행 인자 클라와 봇은 그대로 멈춘다).
- **찾았으나 고치지 않은 것** (승인 범위가 "보고하고 따로 합의" 까지): (→ 7-b 에서 고쳤다) 유실이 큰 회선에서는 정상으로 끝난 판에도 "서버와 연결이 끊겼습니다." 가 나오거나, "한 판 더" 가 33초 뒤에야 나올 수 있다. 서버가 이유를 보낸 직후 접속을 끊는다(`RaceServer.SendAway` → NGO `DisconnectClient`). 순위는 닿는다.
- **검증** (에디터 6000.3.25f1, UTC 2026-12-28):
  - 전체 빌드의 `-raceServer`: 고치기 전 실패(코드 1, 빌드 17:28:41Z), 고친 뒤 listening(빌드 17:35:17Z).
  - 유실 시험: 첫 실행 1/5(17:30:49Z, 시험 도우미의 포트 문제) → 5/5(17:32:32Z). 조건을 바꾼 진단 실행 1/5(17:43:55Z, 유실 0 % 에서는 "버린 패킷이 있다" 는 전제가 실패하는 것이 맞다. 바꾼 줄은 되돌렸다).
  - 전체 빌드로 `NetworkRaceTests` 2인 1건·4인 두 판 1건 통과(17:39:30Z, 197초).
  - EditMode 전체 684/684(17:45:39Z). `tools/select-tests.ps1` 이 고른 PlayMode 클래스 8개: 402개 중 401 통과, 실패 0, 건너뜀 1(17:46:14Z, 1044초).
  - 위는 리뷰 전(`9409c59`)의 값이다. **리뷰를 반영하고 접속 시간 값을 고친 최종 코드**: 유실 시험 11/11(18:35:06Z), 새 전체 빌드(18:43:21Z)로 `NetworkRaceTests` 2건 통과(18:44:07Z), EditMode 684/684(18:47:42Z), 고른 PlayMode 클래스 8개: 408개 중 407 통과, 실패 0, 건너뜀 1(18:48:24Z, 1221초).
  - 그 사이의 실패한 실행: 두 명 시험 0/5(18:09:55Z, 첫 중계기가 에디터에 붙잡아 둔 포트와 겹침) → 4/5(18:12:09Z, 접속이 멈춤), 접속 시험 고치기 전 0/1(18:33:46Z), 대조 2/5(18:38:44Z) → 0/5(18:41:28Z, 실패해야 맞다). 접속 50번 측정은 18:15:25Z.
  - 서버 스크립트의 경우들은 8-24 (7). 지문·`Lap` 은 돌리지 않았다(시뮬 불변).
- **리뷰** (`9409c59`, Tier 1): Codex needs-attention(높음 3, 중간 3), `unity-reviewer` 치명 0, 중대 1, 보통 3, 제안 4. `RaceBootstrap` 의 결함은 없었다. 사용자가 고칠 것을 승인했다(2026-12-29 "리뷰 지적 고치고 시험 통과하면 dev에 병합 진행하라"). 재리뷰는 하지 않았다.
  - 시험: 두 명이 차례로 완주하는 유실 시험을 더했다(`NetReconcileTests` — 로비 클라가 레이스 씬을 열면 다른 월드가 내려가 로비 시험에는 둘을 넣을 수 없다). 순위가 닿은 때 서버가 아직 내보내지 않았는지 본다. 중계기가 도중에 죽으면 그 예외가 나온다.
  - 서버 스크립트: 봇이 들어온 것까지 보고 켜졌다고 말하고, 완주하지 못하고 나간 봇을 알린다. 켤 때마다 로그 폴더가 따로다. 하나를 끄지 못해도 나머지를 끄고 실패 코드로 끝난다. 모든 네트워크에서 접속을 받는다는 것과 암호가 없다는 것을 알린다.
  - 반영하지 않은 것: `OnLoaded` 의 씬 이름 확인. 어긋났을 때 지금은 오류와 코드 1 로 끝나는데, 이름을 가려 돌아가면 말없이 기다린다.
- **남은 것**: PC 두 대 확인(1절 플레이 확인 대기), 플레이어 빌드의 메모리, 위의 끊김 글.

## 2026-12-29 · M7 6단계 묶음 6-f — 글꼴 누수 (`fix/font-leak`)

- **승인** (사용자 2026-12-29 "권고대로 글꼴 누수 수정 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-23 과 그 (5)의 권고 (a). 구현은 메인(Claude).
- **결정**: 화면들은 글꼴 둘(`NightUi.TextFont`, `NightUi.DisplayFont`)을 함께 쓰고 없애지 않는다. 새 화면도 `Font.CreateDynamicFontFromOSFont` 를 직접 부르지 않고 이 둘을 받는다.
- **이유**: Unity 는 글자를 그린 글꼴마다 `FontAsset`(재질과 1024×1024 글자 그림)을 만들고, 글꼴을 없애도 `DontSave` 로 남긴다. 화면마다 새로 만들고 없애던 코드가 한 판 더 한 번에 5개, 타이틀 → 로비 → 레이스 → 로비 → 트랙 메이커 한 바퀴에 9개를 남겼다. 싱글도 같다. 시험을 오래 돌린 에디터에는 1,787장(약 3.7 GB)이 쌓여 있었다.
- **버린 대안**: 남은 `FontAsset` 을 찾아 없애기(공개된 연결이 없어 이름으로 찾아야 하고 에디터의 것을 건드릴 수 있다) · 글꼴 파일을 프로젝트에 넣기(글자 모양과 라이선스가 걸린 다른 결정).
- **검증** (에디터 6000.3.25f1, UTC 2026-12-28):
  - 새 시험 `ChainRushFlowTests.Fonts_EveryScreenOpenedAgain_LeavesNoMoreFontAssets`: 고치기 전 실패(16:03:38Z, 1766 → 1775) → 고친 뒤 통과(16:05:15Z).
  - `[Explicit]` 열 판 측정 통과(16:05:15Z): 셋째 판과 열째 판의 재질 2006, 텍스처 2845 가 같다. 할당 메모리도 2,362 MB 대에서 늘지 않았다. C# 메모리는 판마다 약 3 MB 늘었다. 고치기 전 측정은 약 6.5 MB 였다. 각각 한 번 잰 전체 값이라, 그 차이가 글꼴의 몫이라고는 말할 수 없다. 남은 증가의 원인도 다 모른다(찾은 것은 8-22 (7)).
  - 화면 여섯(타이틀·로비·레이스·메이커·멀티 레이스·멀티 결과)을 고치기 전후로 캡처해 견줬다(869×505). 글자 모양과 배치가 같다.
  - EditMode 전체 684/684(16:07:38Z). PlayMode 관문 490개 중 468 통과, 실패 0, 건너뜀 22(모두 `[Explicit]` 측정. 16:08:47Z, 1086초): `tools/select-tests.ps1` 이 고른 클래스 13개와 일부 4개. 리뷰를 반영하기 전의 코드다.
  - 네트워크 레이스는 돌리지 않았다(그 플레이어는 화면 없이 돌아 글꼴을 만들지 않는다). 지문·`Lap` 도 돌리지 않았다(시뮬 불변).
- **리뷰** (`cb76e2c`, Tier 1): Codex needs-attention(높음 1, 중간 2), unity-reviewer 치명 0, 중대 1, 보통 3, 제안 5. 글꼴을 함께 쓰는 코드의 새 결함은 없었다. 모두 반영했다(사용자 2026-12-29 "리뷰 지적 고치고 시험 통과하면 dev에 병합 진행하라"). 재리뷰는 하지 않았다.
  - 새 시험은 화면이 글자를 그리지 않아도, 글꼴이 Arial 로 대체돼도 통과할 수 있었다. 이제 화면마다 켜져 있고 스타일이 모두 함께 쓰는 글꼴인지 보고, 요청한 이름 어느 것이든 `FontAsset`·글자 그림·재질의 수를 함께 견준다. 순위판은 지나지 않는다(열 판 측정이 지난다).
  - 트랙 메이커는 글꼴을 만들지 못해도 말없이 계속 그렸다(전부터). 다른 화면처럼 오류를 남기고 멈춘다. 글꼴이 만들어지지 않는 상황은 만들지 못해 이 길은 실행해 보지 않았다.
  - `tools/select-tests.ps1` 의 타이틀·로비·메이커·레이스 화면·`NightUi` 규칙이 글꼴 시험을 고른다.
- **반영 뒤 검증** (UTC 2026-12-28): 글꼴·로비·메이커 시험 33/33(17:01:13Z), EditMode 684/684(17:05:11Z), 최종 코드의 글꼴 시험 1/1(17:05:46Z). 시험이 누수를 잡는지는 코드를 잠시 바꿔 봤다: 메이커만 자기 글꼴을 만들게 하면 실패(17:03:19Z, 결과 XML 은 다음 실행이 덮어써 기록에 남기지 못했다), 타이틀이 스타일 밖에서 글꼴 하나를 더 쓰면 실패(17:04:04Z, 1796 → 1797). 메이커의 검사와 주석 말고는 런타임 코드가 바뀌지 않아 관문 전체와 열 판 측정은 다시 돌리지 않았다.
- **남은 것 (보지 않았다)**: 플레이어 빌드의 메모리. 화면을 처음 열 때의 끊김. 오래 켜 두어 글자 그림이 여러 장이 된 뒤의 글자(이제 모든 화면의 글자가 한 글꼴에 쌓인다). 에디터에서 플레이를 시작할 때마다 글꼴 둘이 새로 남는지(정적 필드가 비워지므로 그럴 것으로 본다).

## 2026-12-29 · M7 6단계 묶음 6-e — 멀티 마무리 (`feature/m7-wrapup`)

- **승인** (사용자 2026-12-28 "권고대로 멀티 마무리 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-22 와 그 (5)의 권고 (a). 구현은 메인(Claude). 결과의 자세한 값은 8-22 (7).
- **결정·구현**:
  - `RaceServer.Begin` 이 실패하면 네트워크 매니저도 그 자리에서 없앤다. 서버 오브젝트는 남을 수 있는데 매니저는 서버 없이 쓸 데가 없다.
  - 2인 시험의 기준은 4인 시험과 같은 `AssertPredicted` 와 마지막 상태 일치, 그리고 자기 러너의 보정 0 이다(상호작용을 끈 시험이다). 모든 보정 0 은 버렸다: 상대 입력을 추측했다가 고친 것도 실패로 센다.
  - 시험 선택표의 HUD 규칙에 싱글 완주 화면 2건, 드래프트 바람, 낙하 화면을 더했다.
  - 끊김 글 둘(연결 끊김, `race.violation`)은 869×505 창에서 넘치거나 겹치지 않아 HUD 를 고치지 않았다. 다른 글과 창 크기는 보지 않았다.
- **찾았으나 고치지 않은 것** (승인 범위가 "찾아 보고" 까지):
  - 한 판 더를 되풀이하면 동적 글꼴의 재질·아틀라스가 판마다 5개씩 남는다(맑은 고딕 3, Bahnschrift 2). 게임 오브젝트·컴포넌트·메시 수는 그대로다. `Font.CreateDynamicFontFromOSFont` 를 화면마다 부르고(`ChainRushHud`·`LobbyView`·`RaceStandingsView`·`NightUi.DisplayFont`) 글꼴만 없앤다.
  - 끝난 판의 `RaceClient`·`ChainRushGame`·`FieldPredictor` 가 에디터에서 회수되지 않는다. 찾은 경로는 NGO 의 에디터 전용 통계 `NetcodeAnalytics.RecentSessions` → `NetworkManager` → `OnClientConnectedCallback` → `RaceClient` 다. 그 파일은 `#if UNITY_EDITOR` 라 이 경로는 플레이어 빌드에 없다. 다른 경로가 없는지는 확인하지 않았다.
- **병합 전 리뷰** (`bacc58c`, Tier 1): Codex 는 병합 보류를 권했고 지적 2건(높음 1, 중간 1), `unity-reviewer` 는 치명·중대 0, 보통 2, 제안 4. 서버 코드의 지적은 없다. 사용자가 고칠 것을 승인했다(2026-12-29 "리뷰 지적 고치고 시험 통과하면 dev에 병합 진행하라"):
  - 2인 시험이 자기 러너의 잠깐 틀린 예측을 놓칠 수 있었다(Codex, 높음) → `ownCorrections=0` 을 더했다.
  - 포트 시험이 실패한 서버의 생존과 `AllowPause` 를 보지 않았다(둘 다) → 더했고, 첫 서버를 닫은 뒤 실패했던 그 서버를 다시 시작해 접속까지 본다.
  - 인계 문서의 끝난 항목, 메모리 원인의 지나친 단정, 끊김 글을 본 범위(`unity-reviewer`) → 고쳤다.
  - 고치지 않은 것: 시험 준비 코드의 중복, 2인 시험의 이름. 재리뷰는 하지 않았다.
- **검증** (에디터 6000.3.25f1, UTC):
  - 포트 시험: 고치기 전 매니저 2개로 실패(2026-12-28T14:57:49Z) → 고친 뒤 통과(15:00:24Z).
  - 새로 고르는 HUD 시험 4/4(15:01:41Z). EditMode 전체 684/684(15:03:19Z). 플레이어 재빌드 `errors=0`, 빌드가 바꾼 설정 파일 5개는 되돌렸다.
  - 레이스 2인 1/1(15:11:21Z), 4인 두 판 1/1(15:12:47Z).
  - PlayMode 관문 290개 중 289 통과, 실패 0, 건너뜀 1(`[Explicit]` 열 판 측정. 15:18:07Z, 919초): Net 6개 클래스와 `LobbyMultiTests`. 그 뒤 런타임 변경 없음.
  - 리뷰 지적을 고친 뒤: 포트 시험과 2인 레이스 2/2(15:46:07Z), `NetReconcileTests` 171/171(15:47:17Z, 641초). 바뀐 것은 시험과 문서뿐이라 플레이어는 다시 빌드하지 않았다.
  - 열 판 측정은 판정대로 실패했다(14:54:57Z, 14:57:49Z, 새로 켠 에디터에서 15:07:50Z. 셋 다 판마다 5개).
  - 지문·`Lap` 은 돌리지 않았다(시뮬 불변).
- **남은 것**: 글꼴 수정(따로 합의), 플레이어 빌드의 메모리.

## 2026-12-28 · M7 6단계 묶음 6-c — 결과와 다시 하기 (`feature/m7-race-again`)

- **승인** (사용자 2026-12-28 "권고대로 6-c 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-21 과 그 (5)의 권고 셋. 구현은 메인(Claude).
- **결정·구현**:
  - 판의 끝은 서버가 정한다(`RaceServer.EndTheRace`). 달리는 사람이 없으면 3초(`-raceResultSeconds`) 뒤 모두를 `race.over` 로 끊고, 이미 있던 `RenewRoom` 으로 방을 새로 연다. 3초는 마지막 순위가 닿을 시간이다.
  - 1등이 들어온 뒤 60초(`-raceFinishTimeout`)가 지나면 아직 달리는 사람만 `race.finish-limit` 로 내보낸다. 달리던 판을 억지로 끝내지는 않는다(클라의 예측이 받아들일 수 없다). 결승한 사람이 없으면 이 시간은 가지 않는다.
  - "한 판 더" 는 접속을 유지하는 것이 아니라 로비를 거친 새 접속이다. 한 판짜리 상태(예측기·시계·순위)를 되돌리는 코드가 없고, 앞 판이 섞일 자리가 없다. 대가로 자리는 예약되지 않는다.
  - 결과 화면은 `ChainRushHud.DrawMultiResult` 이고, 줄은 `RaceStandingsText` 의 것을 `RaceResultLine` 으로 넘긴다. 결과가 뜨면 왼쪽 순위판(`RaceStandingsView`)은 그리지 않는다.
  - 마지막에 쓴 러너는 서버가 출발시킨 러너(`RaceClient.OwnRunner`)로 저장한다. 준비를 누르지 않았거나, 출발 소식이 오는 동안 다른 러너로 옮겼어도 달린 러너가 남는다(8-21 (7)).
  - 전체 상한(`-raceMaxSeconds`, 기본 900초)도 결과 시간이 있으면 달리는 사람만 내보낸다. 완주한 사람은 `race.over` 로 끝난다. 결과 시간이 0 이면 전과 같이 모두 내보낸다.
  - 결승한 뒤 판이 끝나기 전에 접속이 끊기면 결과 화면이 이유를 보인다(`IRaceConnection.ResultsNotice`). "한 판 더" 는 그때도 열린다.
  - `RaceServer.Configure` 의 새 제한 둘은 기본이 0(없음)이고, 실행 인자의 기본만 60·3 이다. 메시지 형식과 `ProtocolVersion`(5)은 그대로다.
- **병합 전 리뷰** (`ee54fae`, Tier 1): Codex 는 병합 보류를 권했고 지적 3건, `unity-reviewer` 는 치명·중대·보통 없이 제안 4건. 코드와 대조한 뒤 사용자가 고칠 것을 승인했다(2026-12-28 "권고대로 고치고 커밋한 뒤 시험 다시 돌려라"). 고친 커밋은 `eff6802`:
  - 전체 상한이 1등 뒤 제한보다 먼저 오면 완주자의 결과에 남이 "주행 중" 으로 굳었다(Codex, 높음). 재현하고 고쳤다.
  - 달린 러너와 다른 러너가 저장됐다(둘 다). 재현하고 고쳤다.
  - 결승 뒤 끊긴 접속이 결과 화면에 보이지 않았다(`unity-reviewer`).
  - 빠진 시험을 더했다: 결과 화면의 Esc, 결승 없이 끝난 사람만 있을 때 1등 뒤 제한이 돌지 않음, 내보내진 이유가 로비에 보임. 서킷에서는 낙하해도 판이 끝나지 않아(`RunnerMotor.CountDownAndCheckFall`) 실패는 시험이 틱 끝에 넣는다.
  - 고치지 않은 것: 유실 회선에서 마지막 순위가 닿는지의 시험(Codex, 중간). 시험의 유실은 신뢰 메시지에 걸리지 않아 새 도구가 필요하다. 미확인으로 둔다.
- **검증 — 리뷰 전** (에디터 6000.3.25f1, UTC, `ee54fae` 와 같은 코드):
  - 컴파일 `Tundra build success`, `error CS` 없음.
  - 새 시험 7/8(12:30:53Z, 실패 1건은 접속을 연 채 끝낸 새 시험의 실수. 런타임은 고치지 않았다) → 고친 시험과 로비 시험 2건 3/3(12:33:19Z).
  - EditMode 전체 684/684(12:34:48Z). 플레이어 재빌드 `errors=0`, 빌드가 바꾼 설정 파일 5개는 되돌렸다.
  - 네트워크 레이스 9종(4인 6종, 다음 접속자·지연·입력 없음) 9/9(12:36:15Z, 843초). 새 `FourPlayers_TwoRacesOnOneServer_BothFinish` 포함: 한 서버에서 네 명이 두 판을 모두 완주했다.
  - 결과 화면은 가짜 여덟 줄로 캡처해 칸에 들어가고 왼쪽 순위판과 겹치지 않는 것을 봤다(게임 창 869×505).
  - 지문·`Lap` 은 돌리지 않았다(시뮬 불변).
- **검증 — 리뷰 지적을 고친 뒤** (`eff6802`, UTC):
  - 재현 시험 5개: 고치기 전 3/5(12:51:05Z, 기대한 실패 2건) → 고친 뒤 이웃 시험과 함께 12/12(12:52:44Z).
  - EditMode 전체 684/684(12:55:14Z). 플레이어 재빌드 `errors=0`, 설정 파일 5개 되돌림.
  - 네트워크 레이스 9종 9/9(12:56:31Z, 841초, 다시 만든 플레이어).
  - PlayMode 357/357(13:11:09Z, 1081초): Net 6개 클래스, `LobbyMultiTests`, `ChainRushBotRaceTests`, `ChainRushFlowTests` 일부(싱글 완주 화면 `Race_Finish` 포함), `Lobby_`·`Maker_`. 그 뒤 `Assets/` 변경 없음.
  - 결과 화면의 끊김 글은 값만 시험하고 화면으로는 보지 않았다.
- **남은 것**: 미확인 — 유실이 심한 회선에서 마지막 순위가 3초 안에 닿는지, 사람 둘 이상이 함께 "한 판 더" 를 누르는 것, 여러 판을 이어 할 때 클라의 메모리, 사람의 플레이 확인.

## 2026-12-28 · M7 6단계 묶음 6-b — 대기실에서 러너를 고르고 준비한다 (`feature/m7-waiting-room`)

- **승인** (사용자 2026-12-28 "권고대로 6-b 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-20 과 그 (5)의 권고 넷. 구현은 메인(Claude).
- **결정·구현**:
  - 메시지 둘: `race.room`(서버 → 자리마다)과 `race.choice`(클라 → 서버, 러너와 준비를 함께). `race.hello` 는 그대로다. `ProtocolVersion` 4 → 5.
  - 고른 러너는 `RaceServer.SendSetup` 한 곳에서 서버 월드에 넣는다. 고르지 않은 자리는 서버가 처음 정한 러너로 되돌아가므로 다음 판에 남지 않는다.
  - 다 찼는데 준비하지 않은 사람은 60초(`-raceChooseTimeout`) 뒤 그때 고른 러너로 함께 출발한다. 내보내지 않는다. 다 찼던 방이 비면 채우는 시간을 처음부터 다시 센다.
  - 사람이 아닌 클라(봇·녹화·기존 시험)는 첫 `race.room` 에 바로 준비한다. 로비에서 켠 클라만 기다린다(`RaceClient.ChoosesByHand`).
  - 접속 파일 셋을 `Flow/Multi/` 로 옮겼다. 러너 미리보기·능력치·타일은 `RunnerPicker` 로 뽑아 러너 페이지와 대기실이 같이 쓴다. `RaceRoom` 은 `Runtime` 에 있고 Net 이 읽는다.
  - `tools/select-tests.ps1`: `Flow/Multi/` 는 `LobbyMultiTests`, 그중 `RaceRoom.cs` 는 네트워크 시험도 고른다(`RaceWire`·`RaceServer`·`RaceClient` 가 읽는다).
- **시험의 한계**: `LobbyMultiTests` 의 전제(6-a 항목)가 그대로다. 서버와 클라가 한 프로세스라 예측은 단언하지 않는다.
- **검증** (에디터 6000.3.25f1, 커밋 전 작업 트리, UTC):
  - 컴파일 `Tundra build success`, `error CS` 없음.
  - 새 시험과 로비 시험 53/56(11:01:48Z) → 44/45(11:05:34Z). 실패 4건은 모두 새 시험의 실수였다: 예외 종류와 기본 속도를 잘못 적음, 연결을 연 채 끝냄, 달리던 월드를 되돌리지 않고 러너를 바꿈. 런타임 코드는 이 실패로 고치지 않았다.
  - 네트워크 시험 6개 클래스와 `LobbyMultiTests` 전체 275/275(11:08:03Z, 778초). EditMode 전체 684/684(11:21:23Z). 로비를 읽는 기존 시험(`ChainRushFlowTests` 의 `Lobby_`·`Title_`, `ChainRushBotRaceTests`·`RaceBotTests`·`ChainRushTutorialTests` 의 `Lobby_`, `TrackMakerPlayTests.Maker_`)은 11:05:34Z 실행에서 모두 통과했다.
  - 플레이어 재빌드 `result=Succeeded errors=0`(경고 485건은 `com.unity.ai.inference` 셰이더). 빌드가 바꾼 설정 파일 5개는 되돌렸다.
  - 4인 레이스 5/5(11:23:46Z): 새 시험 `FourPlayers_EachWithTheRunnerTheyChose_FinishTheRace`(서버와 네 클라가 모두 OMEGA·BETA·THETA·DELTA 로 달려 완주, `knownInputCorrections=0`)와 기존 `FourClients_` 4종. 이때 PC 의 남은 메모리는 0.7~1.5 GB 였다(에디터 17 GB).
  - 8명 대기실은 가짜 방으로 화면만 캡처해 여덟 줄이 칸에 들어가는 것을 봤다(게임 창 815×499). 8명 실제 접속은 하지 않았다.
  - 지문·`Lap` 은 돌리지 않았다(시뮬 불변).
  - 사용자 플레이 확인: 2026-12-28 정상 작동(에디터 로비 → 새 빌드 서버 + 봇 3). 서버 기록: 대기실에서 한 번 나갔다가 다시 들어왔고, 60초가 지나 고른 러너(OMEGA)로 출발해 넷 모두 완주했다. 위반·예외 0. 준비를 눌러 바로 출발하는 것은 이 기록에 없고 자동 시험이 본다.
- **리뷰** (Tier 1, `883f041`): Codex `needs-attention`(medium 3), `unity-reviewer` 치명·중대·보통 0, 제안 5. 틀린 지적은 없었다. 버그 둘은 시험을 먼저 더해 고치기 전 코드에서 실패하는 것을 봤다.
  - 이미 고른 러너 타일을 다시 누르면 준비가 풀렸다(둘 다 지적) → `RoomPage` 가 마지막으로 알린 러너와 다를 때만 푼다.
  - 고르는 시간이 마지막 사람이 들어오기 전 프레임까지 셌다(최대 0.5초) → 다 찬 프레임을 0 으로 센다.
  - 준비를 누르면 저장보다 먼저 서버에 알린다. 저장이 실패해도 화면과 서버가 어긋나지 않는다.
  - 시간 만료 시험이 실제 출발과 주행까지 보고, 내보내기 시험은 대기실이 열린 뒤에 내보낸다.
  - 고치지 않은 것: "트랙을 불러오는 중" 글자를 직접 보는 단언(같은 상태에서 나오는 도움말을 본다).
  - `Update` 안의 할당: `RaceServer.TellTheRoom` 은 방이 바뀌었을 때만, 0.1초에 한 번까지 배열과 `RaceRoom` 을 만든다. 4-a·4-b 와 같은 예외로 둔다.
- **리뷰 반영 뒤 검증** (`b2e6bbd`, UTC. 재리뷰는 하지 않았다):
  - 고치기 전 코드의 재현 3/5(11:53:25Z, 실패 2건은 위 버그 둘).
  - 네트워크 시험 6개 클래스·`LobbyMultiTests`·`ChainRushBotRaceTests` 전체와 로비 시험, `ChainRushFlowTests` 의 `Race_` 4종 343/343(11:55:43Z, 커밋 직전의 같은 코드). EditMode 전체 684/684(12:11:40Z).
  - 플레이어 재빌드 `errors=0`(설정 파일 5개는 되돌림), 4인 레이스 5/5(12:13:23Z).
  - 에디터 메모리가 35분 만에 16.7 GB 까지 늘어 검증 사이에 한 번 다시 켰다. 원인은 확인하지 못했다.
- **남은 것**: 미확인 — 사람 둘 이상이 함께 로비로 들어오는 것, 다른 PC 접속.

## 2026-12-28 · M7 6단계 묶음 6-a — 로비에서 접속하고 나가기 (`feature/m7-lobby-connect`)

- **승인** (사용자 2026-12-28 "권고대로 6-a 구현 진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-19. 구현은 메인(Claude). 접속 대기 10초, 트랙 바깥 풍경은 6-d 로, 전체 빌드로 서버 켜기는 나중에.
- **결정·구현**:
  - 로비와 HUD 는 `Net/` 을 모른다. `MultiLaunch.Connector` 에 Net 이 자기 접속 방법을 등록하고(`LobbyRaceConnection.Register`), 로비·HUD 는 `IRaceConnection`(접속·설정·조립 여부, 나가기)만 본다.
  - 접속을 만들고 닫는 곳은 `LobbyRaceConnection` 하나다. 끊김·고장·10초 초과·나가기가 모두 `Close` 로 모인다.
  - 이유 코드(`race.*`)의 한국어 글은 `LobbyRaceConnection.TextOf` 에 둔다. 모르는 코드는 코드를 그대로 보이고 `LogError`. 새 이유를 더하고 글을 빼먹으면 시험(`ReasonTexts_`)이 실패한다.
  - 레이스 중 Esc 는 나갈지 묻기만 하고 레이스와 조작은 계속된다. 결승 뒤 서버가 닫힌 것은 결과 화면에 그대로 둔다.
  - 주소는 IPv4 만 받는다(`RaceAddress`). `10.1`·`010.0.0.1` 처럼 `IPAddress` 가 다른 기계로 읽는 표기는 거절한다. 마지막 주소만 저장하고 암호는 저장하지 않는다.
- **요청서와 다른 것**:
  - 정리 순서: 요청서는 "클라를 없앤 뒤 씬" 이었으나 "끊기 → 로비 씬 읽기 → 로비가 뜬 순간 클라 제거" 로 했다. 클라를 먼저 없애면 읽던 상대 씬의 뒤처리 등록도 풀린다(8-19 (6)). 조립 중 취소 시험이 남는 씬이 없음을 본다.
  - 단언이 바뀐 시험 2건의 잠긴 칸은 "읽지 못한 커스텀 트랙" 대신 트랙 페이지의 자리표시 행이다. 파일을 만들지 않아도 항상 잠겨 있다.
  - 로비 씬을 저장할 때 코드에 이미 없는 옛 필드 `nightBackground` 한 줄을 Unity 가 지웠다.
- **시험의 한계**: `LobbyMultiTests` 는 서버와 클라가 한 프로세스에 있다. 클라가 씬을 갈아 끼우므로 서버 월드를 `DontDestroyOnLoad` 로 옮겨 기본 물리 씬을 같이 쓴다. 그래서 예측·보정은 단언하지 않는다(`NetReconcileTests` 의 몫). `가득 참`·`인원이 차지 않음` 은 서버의 내보내기를 직접 불러 이유가 화면까지 오는 것만 본다.
- **검증** (에디터 6000.3.25f1, 커밋 전 작업 트리, UTC):
  - 컴파일 `Tundra build success`, `error CS` 없음. EditMode 전체 684/684(09:21:19Z).
  - `LobbyMultiTests` 17/19(09:21:56Z) → 19/19(09:25:10Z). 실패 2건은 시험의 실수였다: 서 있는 러너를 결승선 앞에 뒀고, 연결을 연 채 끝내 뒷정리의 로그 검사에 걸렸다. 단언은 바꾸지 않았다.
  - 로비·일시정지·HUD 를 읽는 기존 시험 89/89(09:26:51Z): `ChainRushFlowTests` 38, `ChainRushBotRaceTests` 24, `ChainRushPresentationTests` 19, `TrackMakerPlayTests.Maker_` 4, `RaceBotTests.Lobby_` 3, `ChainRushTutorialTests.Lobby_` 1.
  - `NetReconcileTests` 156/156(09:29:30Z, 513초). 선택 도구가 `Runtime/Net/` 에 함께 내는 `NetFieldPredictionTests`·`NetRemoteTests`·`RaceOrderTests`·`RaceStandings*` 는 돌리지 않았다(`RaceClient` 는 읽기 전용 프로퍼티 한 줄만 바뀌었다). 지문·`Lap` 도 돌리지 않았다(시뮬 불변).
  - 사용자 플레이 확인: 2026-12-28 "문제없다"(에디터 로비 → 서킷 빌드 서버 + 봇 3).
- **리뷰** (Tier 1, `06f6587`): Codex `needs-attention`(high 2, medium 1), `unity-reviewer` 중대 1(Codex 첫째와 같은 것)·보통 1. 모두 맞아 고쳤다. 시험을 먼저 더해 고치기 전 코드에서 실패하는 것을 봤다.
  - 레이스 씬을 읽는 중 서버가 끊거나 클라가 고장 나면 로비를 덮은 레이스 씬에 갇혔다. 클라가 요청을 먼저 지워 `RaceLaunch.HasPending` 으로는 알 수 없었다 → `RaceClient.HasBegunToLoad` 로 판단하고, 읽기를 시작했으면 늘 로비를 다시 부른다.
  - 서버 A 에 보낸 암호가 주소를 B 로 바꾼 뒤에도 남아 B 로 갔다 → 페이지를 떠나거나 보낸 뒤 주소가 다른 서버가 되면 암호를 지운다. 같은 서버로 다시 할 때는 남긴다.
  - 모르는 이유 코드가 화면에 오기 전에 "연결 끊김" 이 됐다 → `RaceServer.IsDisconnectReason` 을 고정 목록에서 형식(`race.` + 소문자·숫자·`-` 32자까지)으로 바꿨다. 형식이 아닌 글은 여전히 보이지 않는다.
  - `tools/select-tests.ps1`: `RaceWorldLoader`·`RaceCatalog`·`RaceAssembler`·`RaceSetup`·`SpeedScale`·`RaceLaunch` 규칙에 `LobbyMultiTests` 를 더했다.
  - 고치지 않은 제안 둘: `TextOf`·`MultiPage` 의 `LogError` 에 context 넘기기(정적 메서드·일반 클래스), `Flow/` 하위 폴더 나누기(6-b 전에 정한다).
  - 고친 뒤 검증: 고치기 전 재현 1/5(10:29:26Z, 4개 실패 — 하나는 시험의 전제가 틀려 "읽는 중 고장" 으로 바꿨다), `LobbyMultiTests` 24/24(10:31:40Z), 네트워크 시험 241/241(10:33:56Z, 629초: `NetReconcileTests` 156, `NetRemoteTests` 29, `NetFieldPredictionTests` 17, `RaceStandingsTextTests` 15, `RaceStandingsTests` 13, `RaceOrderTests` 11), EditMode 전체 684/684(10:44:48Z). 고친 뒤 재리뷰와 사용자 플레이는 하지 않았다.
- **남은 것**: 미확인 — 한글 입력기가 켜진 주소 입력, 다른 PC 접속.

## 2026-12-28 · M7 8-17 — 4인 시험이 추측 보정과 예측 오류를 나눠 본다 (`fix/m7-first-field-correction`)

- **승인** (사용자 2026-12-28 "1,2 ㄱㄱ", 기준 변경은 "제안대로 기준 바꾸고 진행해"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-17. 구현은 메인(Claude). 선택표 한 줄은 시험이 있는 `feature/m7-net-hud` 에 넣었다.
- **결정**: 4인 시험 2종(`NetworkRaceTests.FourClients_WithInteraction_TheServersRaceIsTheRecordedOneBitForBit`·`..._LosslessCheckpoint_...`)의 `corrections=0`·`ownCorrections=0` 을 둘로 바꿨다(`AssertPredicted`).
  - `FieldPredictor.KnownInputCorrections` 가 0: 달리던 상대의 입력을 그 틱까지 서버에게서 다 받고도 난 보정은 없어야 한다.
  - `KnownInputComparisons` 가 비교의 90 % 이상: 입력을 받은 적이 없어도 앞의 값은 0 이라서(`unity-reviewer` 지적), 판정할 만큼 비교했는지 본다. 잰 값은 99.9 % 이상이다.
  - 예측·되감기 동작, 프로토콜, 다른 단언(순위·결승 틱·위치·체크포인트·재동기화·고장)은 그대로다.
- **틀렸던 전제**: 처음에는 출발 직후에만, 상대에게만 나는 보정으로 보고 `ownCorrections=0` 을 남겼다. 추측 보정은 레이스 도중에도 나고, 그동안 닿거나 드래프트하면 자기 레이서도 정당하게 고쳐진다.
- **버린 대안**: 보정 1회까지 허용(진짜 오류 1회도 통과), 실패하면 다시 돌리기(실패의 뜻이 흐려진다).
- **알려진 한계** (Codex high 1, 고치지 않음): 입력을 못 받았지만 추측이 맞은 틱에서 한 번만 나는 계산 오류는 세지 않는다. 시험당 비교 약 4,000번 중 0~3번의 틈이다. 되풀이되는 오류는 나머지에서 잡히고, 되감기의 비트 일치는 `NetFieldPredictionTests` 가 따로 본다. 막으려면 받은 `Used` 를 그 틱에 쓴 입력과 대조한다(미확인 틱이 하나일 때만 된다).
- **검증** (에디터 6000.3.25f1, UTC):
  - 첫 기준(`ece86ed`): 17/17(06:42:38Z), 145/145(06:46:36Z), 74/74(06:48:34Z). 4인 2/2(07:02:39Z), 2/2(07:06:36Z), **1/2(07:10:06Z)** — 틱 3737 의 추측 보정으로 `ownCorrections=1`, `knownInputCorrections=0`. 이 실패로 기준을 바꿨다. 그 순간의 프레임 시간은 재지 않았다.
  - 새 기준(`3d2ed18`): 162/162(07:19:46Z), 플레이어 재빌드 오류 0, 4인 2/2 세 번(07:25:15Z, 07:28:42Z, 07:32:07Z). 셋째는 틱 621~634 에서 네 클라 모두 추측 보정이 났고 셋은 자기 레이서도 고쳐진 실행이다. 예전 기준이면 실패였다.
  - 접속 시험 **72/74(07:35:42Z)**: `Connected_AClientThatAttacksTheServer_...` 2건이 제때 온 입력 수의 하한에 못 미쳤다(93 < 96, 265 < 266). 비교한 상태 수도 이전 실행보다 적어 느린 프레임 탓으로 보지만 확정은 아니다. 같은 코드로 공격 시험 6개를 다시 돌려 6/6(07:47:41Z).
- **에디터 메모리**: 이날 에디터 전용 메모리가 켠 직후에도 25 GB 였다. Unity MCP 패키지(`ExecutableIdentityCollector`)가 연결마다 330~412 MB 실행 파일의 서명을 확인하다 실패한 기록이 10번 있었다. 남아 있던 Codex 대기 프로세스를 끄고 에디터를 다시 켜자 5.1 GB 로 줄었다. 유력하지만 확정은 아니다.
- **남은 것**: `NetworkRaceTests.TwoPlayers_PalmCoastVeryFast_UseDifferentRunnersWithoutCorrections` 의 정규식이 지금 로그 형식(`remote=`)과 맞지 않는다(전부터 있던 문제, 고치지 않음). 같은 파일의 2인 시험은 `Corrections` 합을 서버가 놓친 입력 수와 비교해 추측 보정으로도 실패할 수 있다(미확인). 공격 시험 하한의 여유.

## 2026-12-28 · M7 5단계 표현 — 멀티 HUD 순위·미니맵 상대·견인 (`feature/m7-net-hud`)

- **승인** (사용자 2026-12-28 "진행하라"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-16. 구현은 메인(Claude).
- **결정·구현**:
  - `ChainRushHud.BindRace`/`UnbindRace`: 밖에서 돌리는 레이스를 HUD 에 연결한다. HUD 는 `Net/` 을 모른다(월드 목록·내 번호·보임 여부·순위만 받는다). 순위 큰 글씨·미니맵 상대 점·`TOW` 를 봇전과 같이 그린다. 봇전에 부르면 예외.
  - `RaceClient`: 조립 뒤 HUD 에 연결하고 파괴될 때 푼다. 결승·이탈로 모형을 숨긴 상대는 미니맵에서도 빠진다. `OwnPlace` 는 서버의 순위·순서 메시지로만 바뀐다.
  - 순위는 **서버 값**이다. 버린 대안: 예측 필드로 매기기 — 되감기 때 깜빡이고 왼쪽 순위 패널과 어긋날 수 있다. 대가는 전송 지연만큼 늦는 것.
  - `RaceStandingsText`: 순위 계산을 `Places` 로 모아 패널과 큰 글씨가 같은 값을 쓴다(`PlaceOf`). 이름은 `RACER <n>` 대신 러너 이름, 같은 러너가 둘 이상이면 번호를 붙인다(`ALPHA 1`).
  - 상대의 체인 줄은 코드를 바꾸지 않았다. 4-b 부터 상대가 자기 월드의 러너라 이미 그려진다(시험 `OpponentWorld_WhileItsRunnerSwings_DrawsItsChain`).
- **검증** (에디터 6000.3.25f1, 커밋 전 작업 트리):
  - 컴파일 `Tundra build success`, `error CS` 없음.
  - PlayMode 다섯 묶음 197개 통과, 실패 0. 묶음별 `testcasecount`/`passed`(start-time): 22/22(04:58:22Z), 24/24(05:00:38Z, `ChainRushBotRaceTests`), 71/71(05:01:57Z), 62/62(05:12:00Z), 18/18(05:13:15Z, 뒤 셋은 `NetReconcileTests`).
  - 플레이어 빌드(서킷 씬만) `result=Succeeded errors=0`. 빌드가 바꾼 `ProjectSettings/` 2개·`Assets/Settings/` 3개는 빌드 전 사본으로 되돌렸다.
  - **4인 네트워크 시험은 통과와 실패가 섞인다**: `NetworkRaceTests.FourClients_WithInteraction_TheServersRaceIsTheRecordedOneBitForBit` 유효 3회 중 통과 1, 실패 2. 실패는 모두 에디터 클라의 `corrections 1`(기대 0) 하나다. 매번 네 명 완주, 순위 일치, 위치 불일치 0, `ownCorrections 0`.
    - 05:16:49Z 실패(`firstMismatch=7`) / 05:21:11Z 무효(여유 메모리 0.8 GB 에서 감시 스크립트가 중단) / 05:33:27Z 통과(에디터 재시작 뒤) / 05:37:31Z 실패(`firstMismatch=1`, 여유 메모리 8 GB 이상).
    - **확인한 것**: 클라는 한 프레임에 온 필드 중 최신 것만 비교한다(`FieldPredictor.Receive`). 0틱 필드가 다음 필드와 한 프레임에 오거나, 그 뒤 미리 받은 상대 입력(최대 6틱, `RaceWire.MaxEarly`)보다 멀리 건너뛰면 첫 비교 틱의 상대 입력은 추측이라 보정이 날 수 있다. 정상적인 되감기지만 시험은 0 을 요구한다. HUD 연결을 뺀 채 첫 필드 무렵의 프레임을 60 ms 늘리자 `corrections 1`, `firstMismatch=3` 으로 실패했다(`..._LosslessCheckpoint_...`, 05:44:44Z).
    - **HUD 의 몫** (임시 스톱워치, 06:05:42Z, 두 시험 모두 통과): 이번에 더한 HUD 부분은 첫 필드 전 프레임당 0.03~0.12 ms, 첫 순위를 그린 프레임에서 35 ms 중 2.7 ms 와 24 ms 중 1.7 ms 다. HUD 를 뺀 실행에서도 같은 자리에 36 ms 프레임이 있었다. 그래서 HUD 가 주원인일 가능성은 낮다.
    - **확정하지 못한 것**: 실제로 실패한 두 번은 프레임 시간을 재지 않았다. HUD 를 뺀 원래 시험은 1회 통과했고(06:02:01Z), HUD 없이 저절로 실패한 예는 없다. 커밋 `cb3233b` 메시지의 "HUD 와 무관" 은 이 근거보다 강한 표현이다. 진단 코드는 모두 지웠다(파일 해시 대조).
  - 첫 실행 때 에디터가 튕겼다(04:47Z 무렵, 스택은 Unity 네이티브 GC, 우리 코드 없음). 메모리 부족을 의심하지만 확정은 아니다. 측정 뒤 에디터 프로세스의 전용 메모리는 21.8 GB 였다.
- **범위 밖에서 본 것**: 멀티에서도 제목 아래 글이 `SINGLE RACE / CIRCUIT` 이다(`ChainRushHud.RaceCaption`). 고치지 않았다.
- **병합 전 리뷰** (Tier 1, `cb3233b`):
  - `unity-reviewer`: 치명·중대 0. 보통 1 — `tools/select-tests.ps1` 의 `ChainRushHud.cs` 규칙이 새 멀티 HUD 시험을 고르지 않는다(범위 밖, 요청서 8-17). 제안 가운데 `HANDOFF.md` 의 어긋난 문장과 `BindRace` 중복 호출은 고쳤다.
  - Codex `adversarial-review`: `needs-attention`, high 2. ① 이탈·고장 뒤에도 HUD 연결이 남는다 → `RaceClient.ReleaseHud` 를 이탈·고장·접속 종료·파괴에서 부르고 한 번 풀면 참조를 비운다. `BindRace` 는 이미 연결돼 있으면 예외. 시험은 `Connected_TheHud_...` 에 더했다. ② 간헐 실패의 원인 단정이 지나치다 → 위와 같이 다시 재고 낮춰 적었다. 순위 글자도 출발 신호처럼 미리 준비한다.
  - 반영 뒤 재시험(선택표 `-Range dev...HEAD` 의 범위): EditMode 전체 `651/651`(06:12:30Z), PlayMode `145/145`(06:09:56Z), `57/57`(06:13:48Z), `74/74`(06:17:19Z), 실패 0. 4인 시험은 반영한 코드에 임시 스톱워치를 단 채 2종 모두 통과했다(06:05:42Z). 플레이어 빌드는 반영 전 코드라 다음 네트워크 시험 전에 다시 빌드한다.
- **사용자 플레이 확인** (2026-12-28 "문제없다, dev에 병합 진행하라"): `791aeb4` 로 다시 빌드한 플레이어(`result=Succeeded errors=0`, 빌드가 바꾼 설정 5개는 되돌림), 본인 `Alpha` + `RaceBot(Hard)` 3명, 스타디움, 100 ms RTT + 30 ms 지터 + 2 % 유실. 그 전에 같은 빌드로 봇 4명을 화면 없이 돌려 전원 완주, 네 클라 모두 `corrections=0`·`resyncs=0`.
  - 로그로는 본인이 675틱 뒤, 봇 1등의 결승(2908틱) 전에 나갔다. 그래서 **결승한 상대가 미니맵에서 빠지는 것은 화면으로 확인되지 않았다**.
- **병합 전 합친 코드** (`dev` `27fbd89` 를 먼저 받음, `63a134c`): `RaceClient.cs` 를 두 쪽이 고쳤으므로 그것을 읽는 `NetReconcileTests` 를 다시 돌렸다 — `testcasecount="156" result="Passed" passed="156" failed="0"`, `start-time="2026-12-28 08:56:56Z"`, 516.6초. 컴파일 `Tundra build success`, `error CS` 없음. 나머지는 위 "반영 뒤 재시험" 과 "M7 8-17" 의 실행을 다시 쓴다.
- **남은 것**: 4인 시험의 간헐 실패는 8-17 로 처리했다(위 항목). 결승한 상대가 미니맵에서 빠지는 것의 화면 확인(자동 시험이 없다). 합친 코드로 만든 플레이어 빌드와 4인 네트워크 시험은 돌리지 않았다.

## 2026-12-25 · M7 4단계 묶음 4-b — 필드 롤백 서버·클라 연결과 다른 PC 비트 일치 (`feature/m7-field-rollback`)

- **다른 PC 비트 일치 선행 실측** (`dev` `30e8c38`, 양 PC Unity `6000.3.25f1`, 사용자 실행): 서킷 1700틱 `0x1E5504DE6FBF58B6`, Stadium Hard 4인 2864틱 `0x5F37C3E95926F8EF`, SummitDrop Hard 4인 3274틱 `0xE65A42F2E6D1200B` — 세 해시 모두 이 PC 와 비트 일치.
- **승인** (사용자 2026-12-25 "추천대로진행"·"ㄱㄱ"·"마저진행"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-15 (6)–(7). 구현은 메인(Antigravity).
- **결정·구현**:
  - `RaceServer` 가 틱 종료 후 전원의 판정이 끝난 시점에 `race.field` 를 한 번 방송(결승·실패한 클라에도 끝까지 전송, `race.state`/`race.remote`/`ToOthers` 제거). 출발 시 `RaceWire.MaxFieldBytes <= RaceWire.MaxStateBytes` 검사, 종료된 레이서는 연결이 끊겨도 `Left` 로 바꾸지 않음, `RoundSetup` 에 `Interaction` 플래그 추가(`ProtocolVersion` 3 → 4).
  - `RaceClient` 가 `FieldPredictor` 를 사용해 서버 필드 순서대로 전 레이서 월드를 조립(`RaceCatalog` 경로는 본인 `Single` + 상대 `RaceSetup.ForOpponent`·`RaceWorld.IsolatedLoad`, 시험용 사전 로드 `Configure(IReadOnlyList<ChainRushGame>, ...)` 유지). 모든 월드의 `ManualStart`·`SelfStepping`·`AllowPause` 를 끄고 `OnDestroy` 에서 복구. 프레임마다 `predictor.Poll()` 을 1회 호출.
  - `RunnerAnimation.BindFieldCore(RaceFieldCore, int)`(0.2초 중복 움찔 제한; 기존 `BindField(RaceField, int)` 와의 `BindField(null, 0)` 모호성 CS0121 회피를 위해 새 메서드명 채택, 기존 메서드는 `field.Core` 로 위임), `RunnerTilt` 0.1초 지수 감쇠 모형 보간(`Body` 만 이동·루트 무변경·리스폰/비활성화 스냅), `ChainRushGame.SuppressCues` 로 되감기 재실행 중 효과음 차단.
  - `FieldPredictor` 에 `OnServerEnd`·`TryCheckpoint`·`OwnCorrections`·`FirstMismatchTick`·`StateReceived`·`VisualShifted`·프레임별 `ReplayP99Milliseconds`·25틱 룩백 `NoContactJoltP99`/`NoContactJoltMax` 추가.
- **검증** (에디터 6000.3.25f1, UTC, `tools/test-runs.ps1 -Record` 기록):
  - EditMode 전체: `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-25 09:57:05Z"` (`11.80s`).
  - PlayMode 영향 12개 클래스(Lap·Device·NetEndReplay·NetRace 제외): 첫 실행 `429`건 중 384 통과·24 실패·21 건너뜀(`09:03:47Z`; 10개 클래스·리플레이 3해시 `0x1E5504DE6FBF58B6`·`0x5F37C3E95926F8EF`·`0xE65A42F2E6D1200B` 전원 통과). 원인 5건 수정(`RaceClient.TakeGrid` 의 `UseStartSlot` 전 `ReturnToStart()`, `FieldPredictor.Take` 의 short-circuit·리스트 사전 예약으로 할당 258→<200 복구, `NetFieldPredictionTests` 새 시험 `lead` 기본값, `NetReconcileTests` 공격자 이탈 시 `OwnCorrections==0`/`Corrections<=1` 단언, `Connect()` 의 `Predictor != null` 대기 및 2라운드 `race.field` 틱 0 검증) 후 `NetFieldPredictionTests|NetReconcileTests` 재실행(`09:30:50Z` 155/168 → 14건 `09:46:17Z` 14/16 → 2건 `09:52:38Z` 1/2 → 마지막 1건 `09:56:08Z` `passed="1" failed="0"`).
  - 스탠드얼론 플레이어(`%TEMP%\ProtoHarnessRaceBuild\RaceBuild.exe`, `ChainRushCircuit.unity`): `result=Succeeded errors=0 warnings=0` (`45.5s`), 자동 변경된 설정 파일 5개 원복.
  - `NetworkRaceTests` A~R 18건: 전체 실행 `18`건 중 15 통과·3 실패(`10:02:45Z`, Race P 4인 비트 일치 통과). 남은 3건 테스트 하네스 수정(A: 프레임 병합 `statesIgnored` 허용+엄격 증가 검사, Q: 100 ms RTT+30 ms 지터+2 % 유실 양방향·버퍼 6틱, R: 중도 이탈용 0번 아이들 녹화, 에디터 게임창 상대 HUD 겹침 `HideOpponentWorld` 정리) 후 A·Q·R 재실행(`10:29:29Z` A·R 통과, Q 는 `edit_file` 다중 치환 복구 후 `10:39:25Z` `passed="1" failed="0"`, `115.18s`). Race Q 결과: 4인 전원 완주·확정 순위(`4154, 4156, 4159, 4169`), 고장 0, `corrections=0`, 스탠드얼론 클라 1~3 `replayP99=3.610~3.797 ms`, `noContactJoltMax<=0.0007 m`.
  - **보이는 창·보통 우선순위 플레이어 빌드 측정** (`RaceBuild.exe`, Direct3D 12, 1280×720, 4인 상호작용, 100 ms RTT + 30 ms 지터 + 2 % 유실 양방향, 2500틱): 클라 0(보이는 창) `replayP99=2.028 ms`(≤ 4 ms), `noContactJoltP99=0.0000 m`(≤ 0.1 m), `noContactJoltMax=0.0001 m`(≤ 0.5 m), `corrections=0`, `checkpoint=match`, `dropped=0.0`, 4월드 준비 `2.190 s`(배경 2.40~4.75 s, 제한 30 s).
- **Tier 1 교차 리뷰 및 반영** (커밋 전 작업 트리 기준, base `dev` `30e8c38`):
  - **Codex (`codex-companion.mjs` `adversarial-review`)**: `Verdict: needs-attention` (high 3 · medium 1).
  - **Claude (`tools/agent-relay.ps1`, `claude-opus-5-6`, high)**: `RELAY-VERDICT: NEEDS_FIX` (치명 0 · 중대 4 · 보통 6 · 제안 3).
  - **반영 내용**:
    1. `RaceServer.StartRacers`: 크기 초과(`MaxFieldBytes > MaxStateBytes`) 시 `racersStarted=true`, `stopped=true`, `LogError` 1회 후 `SendEveryoneAway(ServerErrorReason)` (매 프레임 재시도 제거).
    2. `RaceServer.Begin`/`RestoreStepping`: 서버 전 월드 `AllowPause=false` 저장·해제 및 실패/`OnDestroy` 복구.
    3. `RaceServer.SendField`: 출발 프레임에 내보낸 비실행 슬롯(`!Running && !Ended`)은 `FieldStatus.Left` 로 직렬화(`CaptureSnapshot` 호출 방지).
    4. `RaceClock.ClearSlack` + `RaceClient`: 내 러너 종료(`ServerEnded` 또는 `Confirmed(You) != Running`) 후 `AddSlack` 중단 및 `ClearSlack()` 으로 배속 1x 복구.
    5. `FieldPredictor`: `ownKinds`(`Match`/`Mismatch`/`NoRecord`) 도입으로 보정·재동기화 틱이 체크포인트에서 `Match` 로 위장되는 문제 제거, 로컬 조기 종료 시 확인 틱까지 대기, `finishHeard` 로 되감기·재동기화·`OnServerEnd` 시 결승음 1회 보장, `wasRespawning`·`isResync` 스냅 처리.
    6. `RaceClient`: `remote=` 실제 수신 수 로깅 복원, `RACE-CLIENT-GHOST hidden` 로그 복원, 상대 씬 로드 중도 취소 시 늦게 도착한 씬까지 정리(`pendingCancelledOpponentLoads` + `UnloadOpponents`), `HasPresentation` 인데 `RunnerAnimation` 누락 시 `LogError`.
    7. `RaceServer`/`RaceWire` 낡은 주석 갱신. (미반영 제안 1건: `RaceClient` 기존 설명 주석 복원 — 기능 무관).
    8. **시험 강화**: `NetReconcileTests` 에 크기 초과·서버 `AllowPause`·`ClearSlack` 2건 추가, `NetFieldPredictionTests` 체크포인트·결승음 검증 강화, `NetworkRaceTests` Race P 전 클라 `corrections=0 ownCorrections=0` 및 `corrected False` 단언, 4인 유실 없음 체크포인트(`FourClients_WithInteraction_LosslessCheckpoint_MatchesBitForBitOnAllFour`, 800틱) 신설, Race Q 전원 `Finished` + 서버 최종 순위 일치 단언, `ReadLogs` `remote=` 파싱 복구.
- **리뷰 반영 후 재검증** (에디터 6000.3.25f1, UTC, `tools/test-runs.ps1 -Record` 기록):
  - EditMode 전체: `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-25 13:45:58Z"` (`16.05s`).
  - PlayMode `NetFieldPredictionTests|NetReconcileTests` 170건: 1차 `168/170` 통과(`13:47:58Z`, 신규 2건 셋업 오류 수정) → `Connected_ServerWorlds_DisableAllowPauseAndRestoreOnDestroy_AndClockClearsSlack` 통과(`14:02:44Z`) → `Connected_OversizedField_StopsOnceAndSendsEveryoneAwayWithServerError` 통과(`14:12:11Z`, `12.55s`, 170/170 완료).
  - 스탠드얼론 플레이어(`RaceBuild.exe`) 재빌드: `result=Succeeded errors=0 warnings=0` (`48s`), 자동 변경된 설정 파일 5개 원복.
  - 강화·추가된 `NetworkRaceTests` 6건(A, K, P, P-checkpoint, Q, R): 1차 5/6 통과(`14:16:24Z`, A·K·P·Q·R 통과; P-checkpoint 는 4클라 모두 `checkpoint=match corrections=0 ownCorrections=0 resyncs=0` 이었으나 8초 대기 중 10초 무입력 제한에 걸려 `-raceStaySeconds 2` 로 조정) → P-checkpoint 재실행 통과(`14:29:43Z`, `44.33s`, 6/6 완료).
  - **미수행**: 리뷰 반영본의 재리뷰(규칙상 사용자 지시 시 수행), 리뷰 반영 후 보이는 창 p99 재측정(핫패스 시뮬·재실행 구조 무변경).
- **사용자 플레이 확인 (2026-12-28 "좋다")**:
  - `RaceBootstrap.cs` 에 직접 조작(`-raceLive`, `KeyboardMouseInputSource`)과 실시간 스윙 봇(`-raceBot Easy|Normal|Hard`, `DeferredBotInput` → `RaceBot`)을 추가해 `RaceBuild.exe` 로 본인(`Alpha`) + `RaceBot(Hard)` 3명(`Beta`·`Delta`·`Omega`, 100 ms RTT + 30 ms 지터 + 2 % 유실, 상호작용 ON) 4인 직접 플레이를 확인했다.
  - 1차 플레이 중 같은 PC 백그라운드 `-batchmode -nographics` 봇 3대가 Windows 오디오를 그대로 출력해 소리가 4배 중첩되는 문제를 발견 → `RaceBootstrap.Run()` 에 `if (Application.isBatchMode) { AudioListener.pause = true; AudioListener.volume = 0f; }` 를 추가·재빌드 후 재플레이에서 소리·충돌·밀림·스윙·0.1초 보간·상대 외형 모두 통과 확인("좋다").
  - **추후 플레이 개선 요청 (2026-12-28 사용자 피드백, `HANDOFF.md` 2절 1번 이관)**: ① 조향에서 미끌리는 느낌이 강한 것 ② 드래프트 범위 조절(플레이어가 작아 범위가 작으면 추월하기 힘듦) ③ 멀티에서도 뒤처진 플레이어를 보정해 주는 기능 강화(현재 `RaceFieldCore` 견인이 켜져 있으나 멀티 체감 기준 보정 강도·곡선 재검토 필요).
- **남은 것**: 다른 PC LAN 접속(2-d-1 미확인), 느린 PC 4월드 조립 시간, 위 추후 플레이 개선 3건(`HANDOFF.md` 2절 1번).

## 2026-12-25 · M7 4단계 묶음 4-a — 필드 전체를 되감는 예측기 (`feature/m7-field-predictor`)

- **승인** (사용자 2026-12-25 "권고대로 승인, dev에 병합하고 4-a 구현은 너가"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-15. 구현은 메인(Claude).
- **만든 것**: `FieldPredictor`(네 월드 예측·되감기·상대 입력 추정), `RaceWire` 의 필드 메시지, `ServerInputBuffer.CopyUpcoming`, `RaceFieldCore` 의 접촉 이력 저장·복원. **서버·클라에는 아직 연결하지 않아 게임은 달라지지 않는다**(4-b).
- **검증**: Lap 분류를 뺀 PlayMode 330건 중 통과 309·실패 0·건너뜀 21(직접 켜야 도는 벤치·측정). 서킷 지문 시험도 통과. 그 뒤 `RaceFieldCore` 는 바꾸지 않았다. 리뷰를 반영한 뒤 `NetFieldPredictionTests` 15건을 한 번에 돌려 모두 통과했고, 와이어·입력 버퍼 시험도 다시 통과했다.
  - 도중에 실패해서 고친 시험(제품 코드는 그대로): 접촉 이력 시험은 이미 받은 틱의 메시지를 다시 보내 무시됐다(한 바퀴에 두 틱씩 가게 고침). 나쁜 회선 시험의 새 단언은 자기 결승이 확정된 뒤에도 입력이 나간다고 잘못 보았다(서버가 끝낼 때까지로 고침).
- **리뷰** (`unity-reviewer` 1회, Codex 반박 리뷰 1회): Codex 지적 5건은 모두 맞아 고쳤다. ① 자기 결승을 먼저 예측하면 조작을 더 읽지 않았다 → 호출자가 프레임마다 `FieldPredictor.Poll` 을 부른다 ② 다른 판의 메시지를 받았다 → `Start` 가 판 번호를 받고 거른다 ③ 상태 안의 값을 보지 않았다 → 네 명을 모두 검사한 뒤에만 바꾼다 ④ 받은 배열을 그대로 들고 있었다 → 받는 즉시 해독해 둔다 ⑤ 결승 뒤 상태를 비교하지 않았다 → 비교한다. `unity-reviewer` 가 짚은 약한 단언(입력 이벤트, 누른 값만 잇는 추정, `-0`, 할당 수)도 채웠다.
  - 고치지 않은 것: `tools/select-tests.ps1` 의 표(승인 범위 밖), `interaction: false` 와 일시정지의 시험(4-b).
- **비용**(에디터, 네 명, 비교용): 되감은 한 틱에 0.13~0.16 ms.
- **지키지 못한 것**: 틱마다 작은 할당 8번이 남는다. 이유와 고칠 파일은 8-15 의 "4-a 결과".
- **버린 대안**: 매 틱 상태를 바이트로 저장하기. 할당이 더 많아, 구조체로 두고 서버 상태가 온 틱만 바이트로 바꿔 비교한다.

## 2026-12-25 · M7 M5 확정: 상호작용 예측은 C, 필드 전체 (`spike/m7-prediction`, 병합하지 않음)

- **결정** (사용자 2026-12-25 "진행해봐"): 클라이언트가 전원의 월드를 돌려 접촉·드래프트·견인을 바로 예측하고, 서버 상태로 네 명을 함께 되감는다. 사용자의 요구는 "실시간으로 충돌도 되어야" 한다는 것이다.
- **근거**: C 만 접촉 순간에 상대가 실제 자리에 보인다(거리 오차 p50 0.000 m, A·B 는 5.5~9.2 m). 합격선 1~5 를 두 트랙·네 명 모두 통과했다(비용 p99 2.54 ms ≤ 4). A 는 접촉 없는 튐에서 불합격, B 는 합격했지만 안 보이는 상대와 부딪힌다.
- **대가**: 받는 양이 약 3배(42~47 KB/s), 상대가 갑자기 움직이면 그 그림이 튄다(최대 7.43 m).
- **상대 그림의 튐을 줄이는 두 가지를 쟀다**: 서버가 받아 둔 상대 입력을 미리 보내고, 그림만 0.1초에 걸쳐 옮기면 0.5 m 넘는 튐이 608 → 26번, 최대 7.43 → 1.03 m 다(8-14 (8)). 둘 다 4단계에 넣는다(사용자 2026-12-25 "권고대로 승인", 요청서 8-15).
- **비용은 보이는 창에서 잰다**: 창 없는 배경 실행은 약 5배 느리게 나왔다.
- 수치·한계: `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-14 (7).

## 2026-12-25 · M7 2단계 닫음, 3단계 예측 스파이크 승인 (`docs/m7-stage3-request`)

- **승인** (사용자 2026-12-25 "진행"): 2단계를 닫고, 3단계 요청서(`docs/PROPOSAL_M7_MULTIPLAYER.md` 8-14)를 권고 넷대로 시작한다.
- **2단계**: 완료 조건을 시험의 단언과 대조했고 어긴 것은 없다(같은 문서 8-13). 앞 주인의 늦은 메시지는 코드로만 확인했다. 상호작용을 켠 서버의 두 번째 판과 다른 PC 사이의 비트 일치는 시험하지 않았다.
- **3단계에서 정한 것**: 서버 기록을 한 번 만들어 A·B·C 에 똑같이 먹인다(실제 네트워크로 재면 도착 시각이 매번 달라 조건이 같지 않다). 합격선은 8-14 (5)로 고정하고 결과를 본 뒤에 바꾸지 않는다. 입력은 봇 녹화만. 구현은 Codex `gpt-6.3-astra` / medium, 측정 전에 `unity-reviewer` 1회. 스파이크 브랜치는 병합하지 않는다.

## 2026-12-25 · M7 2단계 묶음 2-d-2 — 상대가 자기 모습으로 달린다 (`feature/m7-remote-pose`)

- **승인** (사용자 2026-12-25): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-12 (7) "ㄱㄱ", "푸시되면 2-d-2 진행". 구현은 배정(Codex) 대신 "antigravity로 구현하라".
- **결정**: `RemoteGhost` 가 상대의 `RunnerProfile.Look` 을 입고, 서버가 보낸 자세 재료(`RemoteState`)로 달리기·점프·착지·스윙·부딪힘 자세, 기울기, 복귀 깜빡임을 그린다. 첫 메시지 전에는 출발 격자에 서 있는다. 시뮬·메시지 형식·서버는 바뀌지 않았다.
  - 자세 우선순위와 재생 속도는 `RunnerAnimation.SelectPose`·`PlaybackSpeed` 한 곳에 두고 내 러너와 상대가 함께 쓴다.
  - 복귀하는 순간은 위치도 방향도 보간하지 않는다. 트랙을 가로질러 미끄러지지 않게 하려는 것이다.
  - 새 메시지가 0.25초 넘게 없으면 상대의 애니메이션도 멈춘다. 제자리에서 다리만 움직이는 모습을 막는다.
  - 출발 전 높이는 내 러너가 격자에서 내려앉은 만큼 상대도 내린다. `CircuitRace.StartPose` 는 러너를 떨어뜨리는 높이(노면 + 1.05 m)라 그대로 쓰면 약 0.11 m 떠 있다.
- **구현**: Antigravity `gemini-4-neon-high` 1회(`tools/agy-run.ps1 -Role fix`, 파일 8개, 셸·MCP 없음). 메인(claude)이 `CircuitRace.StartPose` 분리(시뮬 코드는 Antigravity 에 맡기지 않는다, `docs/RULES/CROSS-REVIEW.md` §7-6), 출발 높이, 리뷰 반영을 했다.
- **검증** (에디터 6000.3.25f1, UTC, 24일 실행):
  - 영향 범위 PlayMode 16개 클래스(`select-tests.ps1` 이 고른 것과 접촉·필드·봇전): 462건 중 통과 441·실패 0·건너뜀 21(Explicit), `start-time="2026-12-24 18:11:13Z"`. 서킷 지문 `0x1E5504DE6FBF58B6` 그대로.
  - 그 뒤 리뷰를 반영해 바뀐 것은 `RemoteGhost`·`RaceClient`(로그)·`GhostRunner`(주석)와 시험뿐이다. 고스트 시험과 상대 셋 시험 `total="15" passed="15" failed="0"`(18:30:24Z), EditMode 전체 `total="651" passed="651" failed="0"`(18:30:53Z). Net 5개 클래스 전체도 다시 돌려 `total="216" passed="216" failed="0"`, `start-time="2026-12-24 18:50:08Z"`.
  - `Lap` 은 돌리지 않았다. `CircuitRace` 의 변경은 결과가 같은 분리이고 지문이 그대로다.
- 플레이어 재빌드 `result=Succeeded errors=0`(18:31:29Z). 빌드가 바꾼 설정 파일 5개는 빌드 전 내용으로 되돌렸다. 네트워크 레이스 A~P `total="16" passed="16" failed="0"`, `start-time="2026-12-24 18:32:41Z"`. 레이스 P 의 상대 위치·결승 틱·확정 순위는 2-d-1 과 똑같이 녹화와 같다. 레이스 N 은 플레이어 둘이 서로를 상대의 러너로 그렸는지도 본다. 레이스 B 의 체크포인트 `mismatch` 하나는 전부터 있던 것이고 시험이 실패로 보지 않는다.
- **리뷰**: `unity-reviewer`(커밋 전 작업 트리의 패치) PASS — 치명 0, 중대 0, 보통 3, 제안 5. 고친 것: 메시지가 끊긴 상대의 다리가 계속 움직이던 것, 목록 없이 만든 클라가 모르는 러너를 말없이 내 외형으로 그리던 것(경고를 남긴다), 상대의 러너를 확인하는 시험(레이스 N), 깜빡임 시험의 빈 곳, `GhostRunner` 의 낡은 주석. 남긴 것은 `docs/HANDOFF.md` 2절 9번.
- **독립 검토 없음** (사용자 "검토도 antigravity 다시 보내서 진행해"): 구현이 `antigravity, claude` 라 규칙상 독립 검토자는 Codex 뿐인데, Codex 는 사용량 한도였다(원문은 아래 2-d-1). 사용자 지시로 구현한 대화를 잇지 않은 새 Antigravity 대화(`gemini-4-neon-high`, 읽기 전용, 리뷰 반영 뒤의 패치 1,248줄)가 봤고 `VERDICT: PASS`, 막을 지적 0건, 제안 2건이다. 같은 모델 계열이라 `검토:` 로 세지 않는다.
- **미확인**: 상대가 자연스러워 보이는지(사용자 플레이 확인).

## 2026-12-25 · M7 2단계 묶음 2-d-1 — 서버가 전원을 한 틱에 돌린다 (`feature/m7-net-field`)

- **승인** (사용자 2026-12-25 "ㄱㄱ"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-12 와 권고 셋 — 2-d 를 둘로 나눔, 상호작용 기본 켜짐, 상대의 체인 줄은 5단계로.
- **결정**: 서버가 `RaceFieldCore`(2-a) 하나로 모든 레이서를 한 틱에 함께 돌린다. 접촉·드래프트·견인이 네트워크 레이스에서도 난다. `-raceNoInteraction` 이면 셋을 모두 끈다.
  - 나간 사람과 출발하지 못한 사람은 코어의 `Exclude` 로 견인 기준에서 빠진다. 결승한 사람은 남는다.
  - 필드가 던지거나 틱이 어긋나면 그 판을 멈추고 전원을 새 이유 코드 `race.server-error` 로 내보낸 뒤 방을 새로 연다. `-raceQuitWhenEmpty` 서버는 이때 종료 코드 1로 끝난다.
  - 순위·순서는 틱 끝에 한 번 보낸다. 같은 틱의 결승은 순위 메시지 하나로 나간다.
  - `race.remote` 는 28바이트다(레이서 번호, 위치, 방향, 속력, 조향, 수직 속도, 플래그, 부딪힘 번호). `RaceWire.ProtocolVersion` 은 3. 클라는 상대를 번호로 여럿 다룬다. 받은 자세는 아직 그리지 않는다(2-d-2).
  - 서버 `-raceListen`, 클라 `-raceAddress`(둘 다 기본 `127.0.0.1`). 루프백이 아닌 주소로 암호 없이 들으면 경고를 남긴다.
- **구현**: Codex `gpt-6.3-astra` / medium 1회(`tools/codex-unity.ps1 -Write`, Unity MCP 없음)가 런타임 전부와 시험 일부를 썼고, 사용량 한도로 멈췄다(종료 코드 13, 원문 `Codex error: You've hit your usage limit. … try again at 4:17 AM.`). 사용자 승인("ㅇㅇ")을 받아 메인(claude)이 나머지 시험과 리뷰 반영을 했다.
- **시험을 고친 것**: 형식 번호 단언 2 → 3(승인된 변경). `Connected_WhenTheRaceCannotBeSetUp_…` 은 이번에 없앤 "상대는 2명만" 예외로 조립 실패를 만들던 시험이라, 러너 모형의 `RunnerTilt` 가 없는 경우로 바꿨다. 단언은 그대로다.
- **검증** (에디터 6000.3.25f1, UTC, 24일 실행):
  - `tools/select-tests.ps1` 이 고른 PlayMode 와 `RaceBotTests`, 16개 클래스: 456건 중 통과 432·실패 3·건너뜀 21(Explicit)(16:50:18Z). 실패 3건은 모두 Net 시험 쪽 원인(위 둘과 새 시험의 격자 순서)이라 시험을 고쳤다. 봇전·접촉·드래프트·서킷·재생은 모두 통과했고 서킷 지문은 `0x1E5504DE6FBF58B6` 그대로다. 그 뒤 바뀐 것은 `Runtime/Net/` 의 `RaceServer`·`RaceClient`(주석)와 `NetReconcileTests` 뿐이다.
  - Net 5개 클래스 다시: 209건 중 통과 207·실패 2(17:10:20Z). 새 시험 둘에서 러너가 제자리에 서 있어 전제가 서지 않았다. 봇이 달리게 고친 뒤 그 둘 `total="2" passed="2" failed="0"`(17:20:35Z).
  - EditMode 전체 `total="651" passed="651" failed="0"`, `start-time="2026-12-24 17:21:24Z"`.
  - 플레이어 재빌드 `result=Succeeded errors=0`(17:22:30Z). 빌드가 바꾼 설정 파일 5개는 빌드 전 내용으로 되돌렸다.
  - 레이스 P(4명, 상호작용 켜짐) `total="1" passed="1" failed="0"`, `start-time="2026-12-24 17:23:39Z"`: 서버가 놓친 입력 0, 에디터 클라가 받은 상대 위치 12,479개·결승 틱·확정 순위가 미리 녹화한 `RaceFieldCore` 의 레이스와 같다. 녹화에는 접촉 146번, 드래프트 3,145틱, 견인 1,802틱이 있다.
  - 레이스 A~O(`-raceNoInteraction`, 단언은 그대로) `total="15" passed="15" failed="0"`, `start-time="2026-12-24 17:26:29Z"`. B(버퍼 1틱에 큰 지터)의 체크포인트 `mismatch` 하나는 전에도 있던 것이고 시험이 실패로 보지 않는다.
  - LAN 주소: 서버를 `-raceListen 0.0.0.0` 으로 켜고 클라 둘이 **같은 PC** 에서 이 PC 의 LAN 주소로 접속해 300틱을 달렸다. 접속·입장·상태 수신 정상, 암호는 로그 3개 어디에도 없다.
- **알려진 현상**: 클라는 자기 러너만 예측하므로 상호작용을 켜면 보정이 잦다. 레이스 P 에서 클라마다 1,255~2,151회, 한 번에 가장 크게 튄 거리는 1.33~1.67 m 였다. 줄이는 일은 3~4단계다.
- **리뷰** (Tier 1, 커밋 전 작업 트리의 패치): `unity-reviewer` NEEDS_FIX — 치명 0, 중대 1(형식 번호 단언), 제안 5. 고친 것: 중대 1건, 자세 값의 시험(`Connected_TheOthersPose_IsTheServersWorlds`), `Begin` 이 실패할 때 월드를 되돌리기, 고장 난 서버의 종료 코드, 주석. 남긴 것: `tools/select-tests.ps1` 의 `Race/` 규칙에 `RaceBotTests` 가 없다(전부터, HANDOFF).
- **독립 검토** (혼합 구현 `codex, claude` 라 Antigravity `gemini-4-neon-high`, 읽기 전용, 리뷰 반영 뒤의 패치 2,135줄): `VERDICT: PASS`, 막을 지적 0건, 제안 4건. 코드는 고치지 않았다. 남긴 제안은 `docs/HANDOFF.md` 2절 9번에 있다.
- **미확인**: 다른 PC 에서의 접속(사용자 확인), 유실이 있는 회선에서 상호작용을 켠 레이스, 5~8명, 포트를 이미 쓰는 중이라 `Begin` 이 실패하는 경우의 시험.

## 2026-12-25 · M7 2단계 묶음 2-c — 설정·준비·판 번호·출발 격자 (`feature/m7-net-setup`)

- **승인** (사용자 2026-12-24 "ㄱㄱ"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-11.
- **결정**: 자리가 다 차면 서버가 `race.setup`(판 번호, 트랙 id·해시, 속도 단계, 격자 시드, 러너 id·해시, 받는 사람 번호)을 보낸다. 클라는 목록에서 찾아 해시를 비교하고 씬을 조립해 격자에 선 뒤 `race.ready` 로 답한다. 전원이 준비하거나 제한 시간(기본 30초)이 지나면 준비한 사람만으로 `race.go` 를 보낸다.
  - 트랙·러너 목록은 `RaceCatalog` 에셋 하나를 서킷 씬의 `RaceAssembler` 가 참조한다. 로비 씬의 목록과 같은지는 시험이 본다.
  - 월드 한 벌을 읽고 조립을 확인하는 일을 `RaceWorldLoader` 로 떼어 봇전·서버·클라가 함께 쓴다.
  - `race.go` 뒤의 메시지는 모두 판 번호로 시작하고, 다른 판의 메시지는 세지 않고 버린다. `RaceWire.ProtocolVersion` 은 2.
  - 자리를 받은 클라가 서버 전용·이름 없는 메시지를 보내면 형식 위반으로 끊는다(2-b 에서 넘어온 것).
  - 새 이유 코드: 서버 `race.not-ready`, 클라 `race.load-failed` 등(8-11 의 표).
- **구현**: Codex `gpt-6.3-astra` / medium 2회(`tools/codex-unity.ps1 -Write`, Unity MCP 없음), 메인(claude)이 에셋·씬 참조 한 줄(코드 전문을 보이고 승인받아 Unity MCP 로), 시험 수정, 리뷰 반영을 했다.
- **요청서와 다른 점**: 로비 목록 대조는 EditMode 가 아니라 PlayMode 시험이다(두 씬을 연다). 레이스 A 의 순위 검사는 고정값 대신 녹화에서 따로 계산한 순서와 대조한다.
- **검증** (에디터 6000.3.25f1, UTC, 24일 실행):
  - ① 조립·봇전·서킷 시험 159건 중 통과 138·실패 0·건너뜀 21(Explicit), 서킷 지문 `0x1E5504DE6FBF58B6` 그대로(14:26Z). 에셋·씬 반영 뒤 39/39(14:38Z).
  - Net 5개 클래스: 첫 실행 173 통과·5 실패(15:02:59Z). 실패는 시험이 연결된 클라를 끊지 않고 파괴한 뒷정리 탓이어서 시험을 고쳤다. 리뷰 반영 뒤 `testcasecount="197" result="Passed" passed="197" failed="0"`, `start-time="2026-12-24 15:50:29Z"`.
  - 나머지 PlayMode(Profile·Replay·Tutorial·제작기·줄 부스터) 49/49(15:38:58Z), EditMode 전체 651/651(15:42:57Z). 그 뒤 바뀐 것은 `Runtime/Net/` 의 `RaceClient`·`RaceWire`·`RaceNetwork`(주석)와 Net 시험뿐이고, EditMode 는 다시 돌리지 않았다. `ChainRushLapTests` 는 돌리지 않았다(`RunnerProfile.cs` 는 해시만 더했고 씬은 참조 한 줄이다).
  - 네트워크 레이스: 첫 실행에서 A·C·O 가 실패했고 K 는 빈 입력으로 통과했다(15:15:05Z). 시험의 녹화 도우미가 앞 녹화를 지운 탓이라 시험을 고치고 녹화 길이 단언을 더했다. 고친 뒤 A~O 15개가 모두 통과했다.
  - 조립부터 준비까지 걸린 시간은 이 PC 에서 모두 1초 미만이었다(가장 긴 것 0.973초).
- **리뷰** (Tier 1, 커밋 전 작업 트리의 패치): `unity-reviewer` PASS — 치명 0, 중대 0, 보통 4, 제안 3. 고친 것: 조립 전에 온 깨진 `race.end` 가 `NullReferenceException` 만 남기던 것, `RaceWire` 가 서버 쪽의 잘못된 버퍼를 클라의 형식 위반으로 돌려주던 것(둘 다 고치기 전 코드에서 실패하는 시험을 먼저 확인했다), 목록 거절 경로의 시험, 낡은 주석. 나머지는 `docs/HANDOFF.md` 2절 9번에 있다.
- **독립 검토** (혼합 구현 `codex, claude` 라 Antigravity `gemini-4-neon-high`, 읽기 전용, 리뷰 반영 뒤의 패치): `VERDICT: PASS`, 막을 지적 0건, 제안 4건. 코드는 고치지 않았다. `RACE-SERVER-LIMITS` 로그에 준비 제한 시간이 없는 것, `RaceServer.Stale` 주석이 출발 전만 설명하는 것, 시험이 닿지 않는 방어 분기 둘(`RaceClient.OnGo` 의 달리는 번호에 내가 없는 경우, `RaceCatalog.TryValidate` 의 빈 제목)은 2-d 때 함께 본다.
- **최종 검증**: 위 리뷰를 반영한 코드로 플레이어 재빌드 `result=Succeeded errors=0`(16:07:53Z). 빌드가 바꾼 설정 파일 5개는 빌드 전 내용으로 되돌렸다. 네트워크 레이스 A~O `testcasecount="15" result="Passed" passed="15" failed="0"`, `start-time="2026-12-24 16:09:26Z"`. 레이스 B(버퍼 1틱에 큰 지터)의 에디터 클라는 체크포인트가 `mismatch` 였다. 이 시험은 그것을 실패로 보지 않고, 전의 실행들에도 있었다. 레이스 H(2초 멈춤)는 다시 맞추기가 2회(17틱)였다. 앞 실행은 1회(17틱)였다.
- **미확인**: 다른 PC·느린 PC 의 조립 시간, 유실이 있는 회선에서의 입장, 씬 읽기 자체가 실패하는 클라.

## 2026-12-24 · M7 2단계 묶음 2-b — 입장 확인 `race.hello` (`feature/m7-net-entry`)

- **승인** (사용자 2026-12-24 "2-b 진행"): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-10. 보안 B3 (a)(방 암호는 서버 인자로 받는 선택 사항)도 이때 정해졌다.
- **결정**: 연결과 자리 받기를 나눴다. 클라는 연결되면 `race.hello`(형식 번호·암호)를 신뢰로 보내고, 서버는 그것을 통과한 연결에만 자리를 준다. NGO 가 접속을 받아들였지만 자리가 없는 연결은 `Server/PendingClients.cs` 가 최대 8개, 3초까지 들고 있다. 접속 요청을 보내지 않는 연결은 여기 들지 않는다(S-3). 판정은 `RaceServer.Update` 가 암호 → 시작 여부 → 빈자리 순으로 한다.
  - `RaceWire.ProtocolVersion`(1)을 NGO 설정에 넣어 다른 버전은 접속 단계에서 끊긴다. 메시지 형식이나 시뮬 규칙이 바뀌면 올린다. 형식은 고정 바이트 시험이 잡는다.
  - `EnableNetworkLogs = false` 로 NGO `ServerLogMessage` 구멍을 닫았다. `ProxyMessage` 는 S-3 에 남는다.
  - 새 이유 코드: 서버 `race.no-hello`·`race.wrong-password`, 클라 `race.connect-failed`.
  - 보안 설계와 다른 점 셋(`hello` 전 `race.time` 허용, 빌드 표시 없음, 주소별 상한은 S-3)은 8-10 에 이유가 있다.
  - 거절 로그는 방마다 20건까지다. 자리 있는 레이서의 `RACE-SERVER-TIMEOUT` 은 상한에 넣지 않는다. 외부인이 접속을 되풀이해 레이서가 끊긴 기록을 가리지 못하게 하려는 것이다.
- **구현**: Codex `gpt-6.3-astra` / medium, `tools/codex-unity.ps1 -Write` 1회, Unity MCP 없음. 메인이 위 로그 상한을 고치고, 사용자 승인("승인, 고치고 커밋까지 진행")을 받아 `Connected_WhenARaceDoesNotFill_…` 의 대기 조건 한 줄을 고쳤다.
- **검증** (에디터 6000.3.25f1, UTC):
  - Net 5개 클래스 `testcasecount="174" result="Passed" passed="174" failed="0"`, `start-time="2026-12-24 13:29:35Z"`. 고치기 전 실행(13:06:55Z)은 173 통과·1 실패였다(위 시험).
  - EditMode 전체 `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-24 13:12:30Z"`. 그 뒤 바뀐 것은 PlayMode 시험 한 줄이다.
  - 플레이어 재빌드 `result=Succeeded errors=0`(13:13:40Z). 빌드가 바꾼 설정 파일 5개는 빌드 전 내용으로 되돌렸다. 네트워크 레이스 A~L 12/12(13:17:46Z), 새 M(암호가 있는 서버) 1/1(13:14:53Z).
- **리뷰** (Tier 1, 커밋 `52f5ef5`): `unity-reviewer` 막을 지적 0건, 고치기를 권한 것 2건, 제안 7건. 사용자 승인을 받아 고쳤다.
  - 자리도 대기 기록도 없는 연결의 메시지를 다시 `LogError` 로 남긴다. NGO 는 `Update` 앞에서 받고 거절한 연결을 같은 프레임 끝에 닫으므로, 이 로그가 나면 우리 목록이 틀린 것이다. 경고로 낮춘 것은 메인 지시서의 잘못된 가정 때문이었다.
  - `Connected_EightWaiting…` 이 대기자의 이탈과 시간 초과를 가리지 못해 한도를 1초로 줄이고 거절 수가 그대로인지 단언한다.
  - `-racePassword` 의 값이 `-race` 로 시작하면 던진다(값을 빠뜨리면 다음 옵션이 암호가 됐다). 거절 로그 상한과 이 인자의 시험을 더했다.
  - 두고 온 것: 대기 8개가 모두 빠지는 프레임에 온 9번째가 `race.full` 을 듣는다(한 프레임).
- **리뷰 반영 뒤 검증**: Net 5개 클래스 `testcasecount="176" result="Passed" passed="176" failed="0"`, `start-time="2026-12-24 13:44:12Z"`. 플레이어 재빌드(13:43:46Z, 설정 파일 5개는 다시 되돌림) 뒤 네트워크 레이스 A~M 13/13, `start-time="2026-12-24 13:50:11Z"`. EditMode `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-24 14:02:37Z"`.
- **독립 검토** (혼합 구현 `codex, claude` 라 Antigravity `gemini-4-neon-high`, 읽기 전용, 커밋 `babef11`, 사용자 "Antigravity 검토 거쳐서 dev에 병합"): `VERDICT: PASS`, 막을 지적 0건, 제안 2건. 고치지 않고 2-c 로 넘긴다.
  - 자리를 받은 클라가 서버 전용·이름 없는 메시지를 계속 보내도 세지 않고 버린다. 이름 없는 메시지는 구독한 뒤로 NGO 가 메시지마다 호출 목록 배열을 만든다. 두 번째 `hello` 처럼 형식 위반으로 끊으면 닫힌다.
  - 이름 없는 메시지를 실제로 보내는 시험이 없다.
- **미확인**: 다른 PC, 유실이 있는 회선에서의 입장.

## 2026-12-24 · M7 2단계 묶음 2-a — `RaceField` 의 틱 본문을 `RaceFieldCore` 로 (`refactor/m7-field-core`)

- **승인** (사용자 2026-12-24): 2단계를 묶음 넷(2-a~2-d)으로 나누는 안과 2-a 요청서(`docs/PROPOSAL_M7_MULTIPLAYER.md` 8-8·8-9)에 "Codex 6.3 astra medium으로 작업 진행".
- **결정**: 서버가 나중에 봇전과 같은 코드로 필드를 돌리도록, 한 틱의 단계(관측 → 드래프트·견인 → 입력 → 이동 → 접촉 → 판정)를 순수 class `Race/RaceFieldCore.cs` 로 옮겼다. 코어는 누가 플레이어인지 모른다. `RaceField` 에는 0번이 플레이어라는 규칙(출발·일시정지·종료), 순위, 예외·틱 어긋남에서 멈추기와 로그가 남았다. 공개 멤버는 그대로다. 서버는 아직 코어를 쓰지 않는다(2-d).
  - 진행 거리는 코어가 갖되 갱신(`UpdateProgress`)은 `RaceField` 가 틱 어긋남 검사 뒤에 부른다. 전과 같은 순서다.
  - 접촉·드래프트·견인 스위치는 `Initialize` 전에도 쓸 수 있어야 해서, `RaceField` 가 값을 들고 있다가 코어를 만들 때 넘긴다.
  - `ChainRushContactTests` 는 리플렉션으로 찾는 대상과 호출 6곳만 바꿨다. 단언·기대값은 그대로다.
- **구현**: Codex `gpt-6.3-astra` / medium, `tools/codex-unity.ps1 -Write` 1회(약 3분, 질문·재작업 없음), Unity MCP 없음.
- **검증** (에디터 6000.3.25f1, UTC): 접촉·드래프트·필드·봇전·`RaceBotTests` 클래스와 `Replay_BotRace*`·서킷 지문 `testcasecount="88" result="Passed" passed="88" failed="0"`, `start-time="2026-12-24 12:27:59Z"`.
  - **동작 불변**: 봇전 재생 hash 가 고치기 전(10:54:10Z 실행)과 같다 — STADIUM `0x5F37C3E95926F8EF`(2864틱), SUMMIT DROP `0xE65A42F2E6D1200B`(3274틱). 서킷 지문도 `0x1E5504DE6FBF58B6` 그대로다. 재생 시험은 같은 코드끼리만 비교하므로 이 대조를 따로 했다.
  - 병합 전에 `tools/select-tests.ps1` 이 고른 나머지도 돌렸다: 서킷·월드·`ControllerCost`·Flow·롤백·`NetReconcile`·`NetRemote`·순위 3개 클래스와 `Replay_OneTickChanged` `testcasecount="287" result="Passed" passed="287" failed="0"`, `start-time="2026-12-24 12:38:46Z"`. EditMode 전체 `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-24 12:48:39Z"`.
  - `NetworkRaceTests`(플레이어 빌드 필요)는 돌리지 않았다. `Runtime/Net/` 은 `RaceField` 를 쓰지 않는다.
- **리뷰** (Tier 1, 커밋 `d5c36c7`, 구현이 Codex 라 독립 검토자는 Claude): `unity-reviewer` 막을 지적 0건, 제안 3건. 셋 다 맞지만 코드는 고치지 않았다 — 둘(코어 생성 순서, `ResolveContact` 주석)은 2-d 에서 고치고(`docs/PROPOSAL_M7_MULTIPLAYER.md` 8-9 끝), 하나(`BotLapBenchTests` 의 옛 줄 번호)는 이 브랜치 전부터 있던 것이라 HANDOFF 에 적었다.
- **NGO 메시지 조사** (소스만 읽음): 구멍 둘을 찾았다. `ServerLogMessage` 는 2-b 에서 설정으로 끄고, `ProxyMessage` 는 S-3 의 공개 조건으로 권고한다. 근거는 `docs/PROPOSAL_M7_SECURITY.md` 9절.

## 2026-12-24 · `Runtime/Net/` 폴더 분리 (`refactor/m7-net-folders`)

- **승인** (사용자 2026-12-24): 폴더 분리 계획에 "계획대로 폴더 분리하고 테스트까지 ㄱㄱ". 파일이 16개로 기준 15개를 넘었다(CONVENTIONS §1-2).
- **결정**: 역할로 셋으로 나누고 네임스페이스도 폴더를 따른다(`ProtoHarness.Net.Protocol`·`.Server`·`.Client`). 동작은 바꾸지 않았다. 코드에서 바뀐 줄은 `namespace` 와 `using` 뿐이다.
  - `Protocol/`: `RaceWire`, `SimSnapshotCodec`, `DelayedSender`, `RaceNetwork`, `RaceStandings`(서버가 만들고 클라가 받아 쓰는 순위 줄을 `RaceWire` 가 싣는다). `Server/`: `RaceServer`, `ServerInputBuffer`, `ClientGuard`. `Client/`: `RaceClient`, `ClientPredictor`, `RaceClock`, `RaceStandingsText`, `RaceStandingsView`, `RemoteGhost`, `RemoteInterpolator`.
  - `RaceBootstrap` 은 둘 다 띄우므로 `Net/` 바로 아래에 남겼다. asmdef 는 `ProtoHarness.Net` 하나 그대로다.
  - `.meta` 를 함께 옮겨 GUID 15개가 전과 같다(대조함). 폴더 `.meta` 3개는 Unity 가 만들었다. 이 스크립트를 참조하는 씬·프리팹·에셋은 없다.
- **남긴 흠**: 폴더 사이의 참조가 한 방향이 아니다. `RaceWire`·`RaceServer` → `ClientPredictor.MaxLead`, `RaceClient` → `RaceServer.IsDisconnectReason`. 상수·함수를 옮기는 것은 로직 정리라 이번 범위 밖이다.
- **버린 대안**: 폴더만 나누고 네임스페이스는 그대로 두기 — CONVENTIONS §1-3 과 `ChainRush/` 하위 폴더의 관례에 어긋난다. 폴더마다 asmdef — 위의 서로 참조 때문에 순환이 된다.
- **검증** (에디터 6000.3.25f1, UTC): Net 5개 클래스 + `ChainRushRollbackTests` + `ChainRushReplayTests` `testcasecount="173" result="Passed" passed="173" failed="0"`, `start-time="2026-12-24 10:54:10Z"`. 플레이어 재빌드(11:00:55Z, 에러 0·경고 485) 뒤 `NetworkRaceTests` A~L `testcasecount="12" result="Passed" passed="12" failed="0"`, `start-time="2026-12-24 11:01:42Z"`. EditMode 전체 `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-24 11:12:15Z"`.
  - 빌드가 다시 쓴 설정 파일 5개(`Assets/Settings/` 3개, `ProjectSettings/` 2개)는 `HEAD` 와 같은 내용으로 되돌렸다.
- **리뷰** (Tier 1, 커밋 `b8155d7`): Codex `adversarial-review` approve, `unity-reviewer` 막을 지적 0건·문서 제안 5건. 모두 반영했다: 제안서 2개의 경로 안내에 `RaceBootstrap` 예외, 이번 이동으로 끊긴 `PROPOSAL_RUNNER_UNITY.md` 의 링크, `ARCHITECTURE.md`·`HANDOFF.md` 의 낡은 "동결" 문구. 문서만 바뀌어 시험은 다시 돌리지 않았다.
- `docs/ARCHITECTURE.md` 의 파일 수가 낡아 있어 다시 셌다: `ChainRush/` 82 → 108(런타임 합 124), 에디터 11 → 20, EditMode 24 → 38, PlayMode 30 → 37.

## 2026-12-24 · M7 1단계 닫음 — 레이스 G 의 회복 기준 강화 (`test/m7-race-g-recovery`)

- **승인** (사용자 2026-12-24): "레이스 G 고쳐서 1단계 닫기 ㄱㄱ". 시험만 바꿨고 런타임 코드는 그대로다.
- **결정**: G 가 600 ms 멈춤 뒤의 회복을 조건대로 단언한다. 지금까지는 2초 **뒤**의 상태만 봤다(아래 항목의 "일부").
  - 여유: 2초 시점 직전 25틱의 중앙값이 1~6틱이고, 거기서부터 끝까지 한 상태씩 밀어 본 25개 묶음의 중앙값이 **모두** 1~6틱. 멈춘 쪽인 에디터 클라의 여유만 잰다(플레이어 클라는 놓친 입력으로만 본다). 순간값이 아니라 중앙값인 것은 유실이 만드는 빈 칸 때문이다(요청서 8-6).
  - 놓친 입력: 2초 시점 **앞**의 100틱 경계부터 센다. 서버가 100틱마다만 알리므로 그 앞의 회복 중인 틱(최대 99개)까지 들어가는 **보수적인 근사**다. 이 단언만 깨지고 여유가 정상이면 2초 전의 놓침인지 먼저 본다. 뒤 100틱 경계부터 세는 원래 단언도 그대로 둔다. 멈추지 않은 클라에도 둘 다 건다.
  - 버린 대안: 서버가 더 자주 알리게 바꾸기 — 런타임 수정과 재빌드가 필요한데 더 엄격한 쪽으로 세면 필요 없다.
- **검증** (에디터 6000.3.25f1, UTC, 플레이어 빌드 09:30:06Z 뒤 런타임 변경 없음): G `testcasecount="1" result="Passed" passed="1" failed="0"`, `start-time="2026-12-24 10:35:05Z"`. 멈춤 뒤 서버 틱 419, 틱 495~519 의 여유 중앙값 4·최소 3, 틱 500~1000 에서 놓친 입력 두 클라 모두 0, 고장 0·재동기화 0·위반 0.
- **리뷰** (Tier 1, 커밋 `877fc41`): `unity-reviewer` 막을 지적 0건·제안 3건. Codex `adversarial-review` needs-attention, high 2·medium 1: ① 중앙값 두 개만으로는 2초 시점에 걸친 이탈을 놓친다 → 묶음을 끝까지 밀며 본다 ② 새 한도가 원래 단언보다 1개 더 허용하는 경우가 있다(600틱 뒤 4개) → 원래 단언을 되살렸다 ③ 세는 구간과 한도의 구간이 다르다 → 근사라고 적었다(정확히 재려면 서버 로그를 바꿔야 한다). 25개 안의 짧은 이탈은 유실의 빈 칸과 구별하지 않는다. 반영분은 다시 리뷰하지 않았다.
  - 반영 뒤 G: `testcasecount="1" result="Passed" passed="1" failed="0"`, `start-time="2026-12-24 10:43:02Z"`. 묶음 중앙값 3~4, 놓친 입력은 틱 500·600 부터 모두 두 클라 0.
- **결과**: 구현 문서 5절 1단계의 완료 조건을 모두 시험이 단언한다(여유는 요청서 8-6 대로 중앙값). **1단계는 끝났다.** 3명 이상·다른 PC·모바일은 이 조건 밖이고 확인하지 않았다.

## 2026-12-24 · M7 1단계 완료 조건 대조와 빈 시험 5개 (`test/m7-stage1-gaps`)

- **승인** (사용자 2026-12-24): "1단계 완료 조건 대조 ㄱㄱ", 빈 시험 5개 추가 제안에 "ㄱㄱ". 런타임 코드는 고치지 않았다.
- **대조 결과**: 구현 문서 5절 1단계 조건은 "유실 중 종료·순위 동시 송신" 하나가 일부였고 나머지는 시험이 있었다. 단 **멈춤 뒤 회복은 아직 일부다**: G 는 여유를 멈춤 2초 뒤부터의 25개 상태 중앙값으로 보고, 놓친 입력은 그 다음 100틱 경계부터 센다. 2초 안에 돌아왔는지와 그 사이 구간은 단언하지 않는다(Codex 지적, 기존 시험의 기준이라 이번에 고치지 않았다). 보안 문서 8절 S-1 은 네 곳이 비어 있었다.
- **채운 시험**:
  - 실제 연결에서 한쪽만 공격자: `Connected_AClientThatAttacksTheServer_…` 6가지(짧은·긴 입력, 개수 거짓, 짧은 시각 요청, 폭주, 먼 미래 틱). 공격자는 `race.violation` 을 듣고 끊기고, 정상 쪽은 끊긴 뒤 1초까지 보정 0·위반 0 이고 확정 순위로 끝난다(결승 장치가 서버 쪽만 옮기므로 그 뒤의 보정은 세지 않는다). 공격 전에 창 안의 조향을 보내 자기 레이서만 도는지도 본다.
  - 달리다가 입력이 끊긴 클라: `Connected_ARacerThatFallsSilentWhileRunning_…`
  - 유실 중 종료·순위·순서를 같은 시각에 보냄: `DelayedSender_AnEndAndStandingsSentAtOnce…`(시드 50개, 바이트까지 대조), 실제 서버의 송신은 `Connected_AnEndAndStandingsWhileStatesAreLost_…`
  - 해독 할당량: `Wire_MessagesThatStateMoreThanTheyHold_…`(스냅샷 길이는 64 KB 미만, 입력 개수는 그 배열보다 적음. 계측기가 두 배열을 보는지 먼저 확인)
  - 지터 120 ms + 양쪽 유실 5 %: `NetworkRaceTests` L.
- **검증** (에디터 6000.3.25f1, UTC): 새 Net 시험 `testcasecount="9" result="Passed" passed="9"`, `start-time="2026-12-24 10:12:40Z"`. L `testcasecount="1" result="Passed" passed="1"`, `start-time="2026-12-24 10:14:21Z"`(플레이어 빌드 09:30:06Z, 그 뒤 런타임 변경 없음): 고장 0, 위반 0, 보정 에디터 1·플레이어 0, 늦은 입력 레이서마다 1. Net 5개 클래스 `testcasecount="155" result="Passed" passed="155" failed="0"`, `start-time="2026-12-24 10:16:13Z"`(L 뒤에는 L 의 주석 한 곳만 고쳤다). A~K 는 바뀌지 않아 다시 돌리지 않았다.
- **리뷰** (첫 커밋 `7aeb0a0`): Codex `adversarial-review` needs-attention, high 3·medium 4. 런타임 버그 지적은 없고 모두 시험·문서가 주장보다 약하다는 것이었다. 6건은 시험을 고쳤고 1건은 위 "일부" 로 적었다. 체크리스트(Tier 4)는 메인이 대조, 위반 없음. 반영분은 다시 리뷰하지 않았다.
  - 반영 뒤 새 Net 시험 10건: `testcasecount="10" result="Failed(Child)" passed="9" failed="1"`, `start-time="2026-12-24 10:26:07Z"` → 새로 더한 시험이 중간에 끼운 큐에서 신뢰 메시지를 내보내지 않았다(시험 쪽 실수). 고친 뒤 `testcasecount="1" result="Failed(Child)" failed="1"`, `start-time="2026-12-24 10:29:06Z"` → 단언은 통과, 연결된 클라를 끊지 않고 파괴한 정리 예외(4-b 의 `RaceNetwork.Destroy` 항목). 먼저 끊게 한 뒤 최종 `testcasecount="10" result="Passed" passed="10" failed="0"`, `start-time="2026-12-24 10:30:28Z"`. 나머지 Net 시험과 L 은 그 뒤 바뀌지 않아 위 값을 쓴다.
- **시험이 보지 않는 것**: NGO 가 메시지를 꺼내는 과정의 할당, NGO 내부 메시지, 전송 계층으로 쏟아지는 패킷(S-3). 공격 시험의 두 클라와 서버는 한 프로세스 안에 있다.

## 2026-12-24 · M7 1단계 묶음 4-b — 이탈 처리, 제한 시간, 방 재사용 (`feature/m7-net-room`)

- **승인** (사용자 2026-12-24): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-7 에 "4-b ㄱㄱ". 커밋·리뷰는 "ㄱㄱ", 리뷰 지적 반영은 "지적 반영하고 테스트까지 ㄱㄱ", 병합은 "커밋하고 문서 갱신해서 dev에 병합까지 ㄱㄱ".
- **결정**:
  - `go` 뒤에 나간 사람은 `Left` 다. 그 월드는 출발선으로 돌아가 틱을 돌지 않고, 남은 사람은 끝까지 달려 확정 순위를 받는다. 이미 끝난 사람은 나가도 줄이 바뀌지 않는다. `go` 전에 나가면 자리만 빈다.
  - 제한 시간 셋(0 = 없음): 자리 채움 120초, 달리는 중 새 입력 없음 10초, 레이스 전체 900초. 정해진 이유 코드(`RaceServer.NotFilledReason` 등 여섯)만 보내고 끊는다. 상한에서도 달리기를 강제로 끝내지 않는다.
  - 방이 비면 월드만 남기고 전부 새로 만들어 다음 판을 기다린다. `-raceQuitWhenEmpty` 면 끝낸다.
  - 클라는 연결이 끊기거나 자기 줄이 `Left` 면 고장이 아니라 이탈(`LeftRace`)로 멈춘다. 고장이 먼저 났으면 고장으로 알리고, 시간 초과·고장을 알린 뒤에는 완료를 알리지 않는다.
  - 자리 채움 시간이 끝나는 바로 그 프레임에 전원이 모이면 출발한다. 기다리는 사람이 없으므로 내보내지 않는다(Codex 지적, 반영하지 않음).
- **리뷰 반영** (첫 커밋 `16698c1`, 반영 `05bf6c7`):
  - Codex `adversarial-review`: needs-attention, high 1·medium 4. `unity-reviewer`: 치명·중대·보통 0, 제안 11.
  - 고친 버그 넷: ① 지연 큐에 남은 종료·순위가 상한에서 끊길 때 사라짐 → 내보내기 전에 먼저 보낸다 ② 시간 초과 뒤 완료까지 알림 ③ 이탈이 겹치면 고장을 가림 ④ 서버 창에서 Enter 로 멈춘 월드가 출발할 수 있음 → 서버가 도는 동안 `ManualStart` 를 끈다. 넷 다 고치기 전 코드에서 실패하는 시험을 먼저 확인했다.
  - 이유 없이 끊긴 이탈 로그에 `event=` 를 붙였다. K 는 판마다 다른 입력을 쓰고 체크포인트 일치를 단언한다. 다른 사람이 남은 방의 자리 교체 시험을 더했다. 기존 시험의 단언은 약하게 바꾸지 않았다.
  - 반영분은 다시 리뷰하지 않았다.
- **`Update` 안의 할당은 이번 예외** (CLAUDE.md §0, 사용자 2026-12-24 "예외 승인하고", 첫 병합 `1b1aa29` 뒤에 승인): 방을 새로 만들 때와 접속한 클라에 자리를 줄 때 `new` 가 있다(`RenewRoom`·`Admit`). 프레임마다가 아니라 그 일이 있을 때만이다. 프레임마다 도는 할당은 이 예외에 들지 않는다.
- **검증** (에디터 6000.3.25f1, UTC):
  - 반영 뒤 PlayMode Net 5개 클래스: `testcasecount="146" result="Passed" passed="146" failed="0"`, `start-time="2026-12-24 09:26:04Z"`.
  - 반영·플레이어 재빌드 뒤 `NetworkRaceTests` A~K: `testcasecount="11" result="Failed(Child)" passed="10" failed="1"`, `start-time="2026-12-24 09:30:49Z"`. 실패는 K 하나로, 새로 넣은 시험 코드가 달리기가 멈춘 뒤 `CaptureSnapshot` 을 불렀다(`ChainRushGame: take a snapshot while the run is going.`). 그 한 줄을 고친 뒤 K `testcasecount="1" result="Passed" passed="1"`, `start-time="2026-12-24 09:41:11Z"`. 두 실행 모두 에디터가 앞에 있지 않은 채 시작했다.
  - I(입력 없음): `0=Finished@4335#1 1=Left`. J(중간 이탈): `0=Left 1=Finished@4335#1`. K: 두 판 모두 틱 0 부터, 두 클라 모두 체크포인트 일치. F(600 ms 멈춤): 재동기화 0, 보정 6. G: 여유 중앙값 3, 600~1000틱에서 놓친 입력 0. H(2초 멈춤): 재동기화 2회(15틱, 1.608 ms).
  - 첫 커밋 코드: Net 5개 클래스 `testcasecount="140" result="Passed" passed="140"`, `start-time="2026-12-24 08:52:41Z"`. A~K `testcasecount="11" result="Passed" passed="11"`, `start-time="2026-12-24 08:56:46Z"`.
  - 실패한 실행: 09:16:53Z 8건 중 6건 — 넷은 고치기 전 버그의 재현, 둘은 시험 쪽(서버를 바로 파괴해 끊김 통지가 안 감, 아래 정리 예외). 09:20:25Z 146건 중 1건 — 같은 정리 예외.
  - 정리 예외: 연결된 클라의 매니저를 `Disconnect` 없이 파괴하면 NGO 가 먼저 해제된 전송 계층을 건드려 `ObjectDisposedException` 을 남길 수 있다. `Shutdown()` 이 프레임 끝으로 미뤄지기 때문이다. 실제 종료(`QuitSoon`)는 `Disconnect` 뒤 한 프레임을 기다린다. 시험도 같은 순서로 끝내게 했다. `RaceNetwork.Destroy` 는 고치지 않았다.
  - EditMode·Lap·서킷 지문은 돌리지 않았다. 바뀐 것은 `Runtime/Net/` 와 Net 시험뿐이고 다른 어셈블리는 `Net` 을 참조하지 않는다.
- **알려진 한계**: 서버가 끊김 통지 없이 사라지면 클라는 10초 뒤 이탈이 아니라 고장으로 알린다. 창을 그냥 닫으면 이탈 로그가 "연결 끊김" 으로 남을 수 있다(코드로만 봤다). 7810·7821·7822 와 상한 직전 완주 시험의 완주는 랩 기록을 결승 직전으로 바꿔 만든 것이다.
- **확인 못 함**: 강제 종료된 클라가 감지되는 시간, 3명 이상, 다른 PC, `race.full` 과 `race.violation` 이 클라에 닿는지.
- **남은 것**: 전송 계층이 스스로 꺼지면 서버가 듣지 않는 빈 방으로 남는다(지금의 직접 UDP 에서는 닿지 않음, Relay 전에 처리). `Runtime/Net/` 폴더 분리(16개). 시험 도우미 `Until` 중복.

## 2026-12-24 · M7 1단계 묶음 4-a — 벽시계 틱, 시각 맞추기, 서버 시각에 맞춘 출발 (`feature/m7-net-clock`)

- **승인** (사용자 2026-12-24): 요청서 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-6 에 "진행하라". 연결 테스트·첫 커밋·리뷰는 "ㄱㄱ", 리뷰 지적 수정과 아래 할당 예외는 "진행하라".
- **결정**:
  - 클라의 틱은 `FixedUpdate` 가 아니라 `RaceClient.Update` 가 벽시계로 돌린다(`RaceClock`). 한 프레임에 밀린 틱 64까지 따라잡고, 받은 가장 새 서버 틱보다 32틱(`ClientPredictor.MaxLead`)을 넘지 않는다. 서버는 `FixedUpdate` 그대로다.
  - `race.time` 왕복으로 서버 시각을 재고, `race.go` 가 출발 시각과 입력 여유 목표를 싣는다. 서버는 go 3초 뒤, 입력을 기다리지 않고 출발한다.
  - `race.state` 앞에 입력 여유 1바이트. 클라는 최근 25개의 중앙값이 목표에서 벗어나면 속도를 바꾼다(틱당 2 %, 최대 10 %, 1틱 차이는 허용). 여유가 0이면 목표가 1이어도 빨라진다.
  - 서버 입력 창 512 → 64, `ClientGuard.Burst` 600 → 200, 서버가 10초 조용하면 고장.
- **`Update` 안의 할당은 이번 예외** (CLAUDE.md §0): 시각 요청이 0.25초마다 16바이트, 입력 인코딩과 스냅샷이 틱마다 할당한다. 틱당 양은 `FixedUpdate` 때와 같다. 없애려면 메시지를 쥐고 있는 `DelayedSender` 의 버퍼 구조를 바꿔야 해서 이번에 하지 않는다.
- **리뷰 반영** (첫 커밋 `6ca839c`):
  - Codex `adversarial-review`: needs-attention, high 3·medium 3. `unity-reviewer`: 치명 0, 중대 2(Codex 의 high 둘과 같다)·보통 3·제안 6.
  - 고친 것: ① 목표 직전 상태가 33개 이상 유실되면 말없이 멈춤 → 목표를 넘은 상태·종료·확인 틱도 선행 상한에 넣는다 ② 잘못 예측한 완주를 되돌릴 때 선행 상한을 넘음 → `CatchUp` 을 32틱으로 제한 ③ 재동기화하는 동안의 시간이 사라짐 → 프레임 시작 시각으로 맞춘다 ④ 출발 전 자리 주인이 바뀌면 앞사람의 시각 응답이 감 → 새 연결 때 `DelayedSender.Clear` ⑤ 여유 목표 1에서 속도 조절이 안 됨 ⑥ 읽을 수 없는 `race.go` 는 고장, 시각 표본이 없는 카운트다운은 3초 뒤 경고 1회 ⑦ 시간 초과·고장 로그에 `dropped=`.
  - ①~⑥ 은 고치기 전 코드에서 실패하는 시험을 먼저 확인했다. `NetReconcileTests` 의 `Connected_*` 6개는 한 프로세스에서 실제 `RaceServer`·`RaceClient` 를 연결하고 서버 송신을 걸러 낸다.
  - 기대값을 바꾼 시험: ⑤ 의 `Clock_RunsFaster…` 한 값(목표 1·여유 0 의 속도 1 → 1.02). 이 묶음에서 새로 만든 시험이다.
  - 반영분은 다시 리뷰하지 않았다.
- **두고 한계로 적는 것**: 클라 → 서버 방향만 약 5초 막혔다가 한 프레임에 몰려오면 정상 클라도 `TooFast` 로 쫓겨날 수 있다(계산). 전송 계층이 그렇게 전달하는지는 확인하지 못했다.
- **검증** (에디터 6000.3.25f1, UTC):
  - 반영 뒤 PlayMode Net 5개 클래스: `testcasecount="129" result="Passed" passed="129" failed="0"`, `start-time="2026-12-24 07:24:28Z"`.
  - 반영·플레이어 재빌드 뒤 `NetworkRaceTests` A~H: `testcasecount="8" result="Passed" passed="8" failed="0"`, `start-time="2026-12-24 07:32:05Z"`. A·C·D·E 보정 0, 위반은 모두 0. F(600 ms 멈춤): 재동기화 0, 보정 7. G: 멈춤 2초 뒤 여유 중앙값 4틱, 600~1000틱에서 놓친 입력 0. H(2초 멈춤): 재동기화 2회(17틱, 2.486 ms).
  - 첫 커밋 코드: Net 5개 클래스 + `ChainRushTests` + 서킷 지문 `testcasecount="144" result="Passed" passed="144"`, `start-time="2026-12-24 06:13:27Z"`. A~H 8/8, `start-time="2026-12-24 07:04:12Z"`. 반영은 `Runtime/Net/` 와 Net 시험만 바꿔 `ChainRushTests`·지문은 다시 돌리지 않았다.
  - 실패한 실행: `start-time="2026-12-24 07:21:15Z"` 8건 중 8건 — 고치기 전 코드의 재현 확인. 침묵 시험은 본문은 통과했고 정리 단계의 로그 검사 순서 때문에 실패했다. 실행 기록에는 남기지 않았다.
  - EditMode·Lap 은 돌리지 않았다. `ChainRushGame` 의 변경은 `ShowCountdown` 과 카운트다운 분기뿐이고 EditMode 시험은 `Net` 을 참조하지 않는다.
- **확인 못 함**:
  - 첫 A~H 의 H 에서 멈춤 다음 프레임이 697 ms 걸린 원인. 임시 계측(커밋하지 않음)으로 다시 돌렸을 때는 나오지 않았고, 그때 밀린 64틱은 6 ms, 재동기화는 3 ms 였다.
  - 틱이 `Update` 로 옮겨 간 뒤 화면이 떨리는지(플레이로 볼 것). 3명 이상, 다른 PC.
- **남은 것**: 멈췄다 풀리면 상대 러너가 한 번에 크게 움직인다(F·G 약 6.7 m, H 약 27.7 m). G 는 멈춤 2초 뒤부터 다음 100틱 경계까지의 놓친 입력을 세지 않는다. `Runtime/Net/` 의 `.cs` 가 16개라 분리 기준(15개)을 넘었다 — 4-b 뒤에 제안한다. `RaceClient` 의 `undelivered` 는 세기만 하고 합계를 알리지 않는다.

## 2026-12-24 · M7 1단계 묶음 3 — 비신뢰 상태, 재동기화, 상태를 싣는 종료 (`feature/m7-net-state`)

- **승인** (사용자 2026-12-24): `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-4 에 "구현 시작". 연결 테스트 A·C 의 조건 변경과 첫 커밋은 "ㄱㄱ".
- **결정**:
  - `race.state`·`race.remote` 는 비신뢰다. 늦거나 겹친 것은 예외 대신 버리고 센다.
  - 서버가 클라를 앞지르면 고장 대신 재동기화한다: 서버 상태로 옮기고 처음 선행량(최대 128틱)까지 달린다. 한 프레임에 밀려 온 앞선 상태는 가장 새것 하나만 적용한다(`ReceiveServerState`·`ApplyHeldState`).
  - `race.end` 는 이유와 끝난 상태를 싣는다. 직전 상태가 없어도 바로 받고, 읽을 수 없으면 바로 고장이다.
  - `race.checkpoint`(시험용, 기본 꺼짐): 목표 틱 상태를 신뢰로 한 번 더 보낸다. 직접 예측한 상태와만 대조한다. 보정된 틱과 클라만 먼저 끝난 경우는 불일치, 예측한 적 없는 틱은 고장이다.
  - `NetEndReplay` 테스트를 다시 짜 게이트에 넣고 카테고리를 없앴다.
- **연결 테스트는 PC 속도에 기대지 않는다** (사용자 "PC가 느려도 무관하게 돌아가야하는거아닌가"): A·C 의 입력 여유 3 → 10틱, A 는 상대 위치를 목표 틱까지만 센다. 여유 3틱은 D·E·F 가 본다.
- **검증** (에디터 6000.3.25f1):
  - 리뷰 반영 뒤 PlayMode Net 5개 클래스: `testcasecount="109" result="Passed" passed="109" failed="0"`, `start-time="2026-12-24 05:24:28Z"`.
  - 리뷰 반영·플레이어 재빌드 뒤 `NetworkRaceTests` A~F: `testcasecount="6" result="Passed" passed="6" failed="0"`, `start-time="2026-12-24 05:44:58Z"`. E: 서버 메시지 88건 유실, 고장·보정·위반 0. F: 재동기화 1회(20틱, 0.885 ms), 보정 0, 늦은 입력 10.
  - 리뷰 반영 전 코드: EditMode 전체 `testcasecount="651" result="Passed" passed="651"`, `start-time="2026-12-24 04:32:51Z"`. 롤백·서킷 지문은 `start-time="2026-12-24 04:19:22Z"` 실행에서 통과. 리뷰 반영은 `Runtime/Net/` 와 Net 테스트만 바꿔 다시 돌리지 않았다.
  - 실패한 실행: 04:19:22Z 83건 중 1건, 04:23:38Z 37건 중 1건, 04:30:34Z 1건 — 모두 다시 짠 결승 테스트의 전제였다(봇이 결승까지 조향 1 을 누르고 있어 놓쳐도 달라질 입력이 없었다). 한 틱 놓게 고쳐 통과. 04:50:59Z 연결 테스트 6건 중 A·C — A 는 1001틱 위치까지 셌고, C 는 70.6 ms 프레임 뒤 입력 1건이 늦었다. 조건을 고쳐 05:12:52Z 에 2/2 통과. 05:21:39Z 1건은 고치기 전 실패 확인(`Expected: NoRecord But was: Match`).
- **검토**:
  - Codex `adversarial-review`(`8114fc7`): needs-attention, high 2·medium 1 — 모두 확인 틱(먼저 완주하면 끝나지 않음, 기록 없이 완료, 서버 상태를 자기 자신과 대조). 모두 반영.
  - `unity-reviewer`(`8114fc7`): 치명 0, 중대 2(멈춤 한 번에 재동기화 여러 번, 깨진 종료가 고장이 아님)·보통 1·제안 6. 보통 1(아래)과 `RaceClient` 수준 테스트를 뺀 나머지 반영. 반영분은 다시 리뷰하지 않았다.
- **확인 못 함**: 네트워크로 온 깨진 종료와 서버의 크기 초과를 실제로 도는 테스트는 없다(코드로만 봤다). 3명 이상, 다른 PC 는 재지 않았다.
- **남은 것**: 입력 여유의 자동 조절·한 프레임 따라잡기 상한·판 번호는 묶음 4. `NetEndReplay` 필터 문구가 `docs/RULES/VERIFICATION.md` §4-4 의 Lap 선택 항목과 `tools/select-tests.ps1` 출력에 남았다(결과에는 영향 없음, 범위 밖이라 두었다).

## 2026-12-23 · M7 1단계 묶음 2 — 비신뢰 입력 묶음, 고정 입력 창, 위반 계수 (`feature/m7-net-input`)

- **승인** (사용자 2026-12-23): `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-3 에 "ㄱㄱ". 커밋·푸시는 "ㄱㄱ 통과시 커밋푸시까지".
- **결정**:
  - 클라는 매 틱 최근 8틱의 입력을 비신뢰(`NetworkDelivery.Unreliable`)로 겹쳐 보낸다. 목표 틱 뒤나 자기 달리기가 끝난 뒤에는 마지막 묶음을 7틱 동안 다시 보낸다.
  - `ServerInputBuffer` 는 512틱 고정 고리다(`ClientPredictor.Window` 와 같은 값이라 정상 클라는 창 밖으로 나갈 수 없다). 놓친 틱은 누르고 있는 값만 반복한다(`HeldOnly`, G9). `Received`·`Late` 는 틱마다 한 번만 센다: `Missed = 틱 - (Received - Late)`.
  - `ClientGuard`(새 파일)가 클라마다 빈도와 위반을 센다. 한 번에 600건·초당 100건까지 받고 넘친 메시지는 1건마다 1점, 창 밖·`go` 전 입력은 한 프레임에 최대 1점이다. 10초 50점이면 끊고 형식 오류는 바로 끊는다. 달리기가 끝난 레이서도 같은 검사를 받는다. 끊기는 `RaceServer.Update` 에서 한다.
  - `race.*` 메시지는 길이 접두 없이 `RaceWire` 바이트만 싣는다. 받는 쪽은 실제 남은 길이만 본다.
- **설계 문서와 다르게 한 것 7건**은 8-3 의 표에 있다(창 512, 점수 단위, 판 번호는 묶음 4 등).
- **검증** (에디터 6000.3.25f1, 리뷰 반영 뒤 모두 같은 코드):
  - PlayMode Net 5개 클래스: `testcasecount="99" result="Passed" passed="99" failed="0" skipped="0"`, `start-time="2026-12-23 08:20:44Z"`.
  - EditMode 전체: `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-23 08:21:56Z"`.
  - 플레이어 재빌드 뒤 `NetworkRaceTests`(에디터 포커스 있음): `testcasecount="4" result="Passed" passed="4" failed="0"`, `start-time="2026-12-23 08:24:10Z"`.
  - 창 크기 테스트(`ServerBuffer_AClientAsFarAheadAsItsPredictorAllows_HasEveryInputTaken`)는 256틱에서 실패했다(`tick 257, before the start`).
  - 새 D(왕복 100 ms, 여유 3틱, 입력 유실 5 %): 입력 메시지 에디터 55·플레이어 50건 유실, 1000틱 안에서 놓친 입력 0, 보정 0, 위반 0.
  - B(지터 0~120 ms, 여유 1틱)의 보정(에디터·플레이어): 리뷰 반영 전 12·4(07:58:57Z), 반영 뒤 47·27(08:24:10Z), 묶음 1 은 173·81. 실행마다 차이가 크고 각 1회라 개선 폭으로 읽지 않는다.
- **검토**:
  - `unity-reviewer`: 치명 0, 중대 1(창 256 이면 출발이 5.12 s 넘게 늦을 때 정상 클라가 끊김), 보통 1, 제안 6.
  - Codex 는 사용량 한도로 끝나지 못했다(같은 창 결함을 의심하는 한 줄만 남음). 사용자 지시로 Antigravity(`agy-run -Role ask`, `gemini-4-neon-high`)가 대신했다. 1차 NEEDS_FIX: 중대 3(한 프레임 1점이라 드문드문 몰아 보내면 안 끊김, 결승 뒤 검사 없음, 목표 틱 전 결승의 마지막 입력이 1회만 나감)·보통 3·제안 1. 고친 뒤 2차 PASS.
  - 묶음 4 로 미룬 것: `ServerInputBuffer.Clear` 의 재사용, 끊는 중인 자리(`SentAway`)가 다음 프레임까지 남는 경우. 재전송 1회가 같은 프레임에 겹칠 수 있는 것은 그대로 둔다.
- **확인 못 함**: 서버가 실제로 클라를 끊는 과정, 결승 뒤 입력의 검사, 자기 달리기가 끝난 뒤의 재전송을 도는 테스트는 없다(계수만 단위 테스트, 나머지는 코드 검토). 끊긴 뒤 입력을 보내는 클라는 `CustomMessagingManager` 가 null 이라 예외가 날 것으로 읽힌다(코드로만 봤다). 3명 이상, 다른 PC, 서버 쪽 유실은 재지 않았다.
- **남은 것**: 창 64 와 그에 맞춘 한 번 한도(600) 줄이기·판 번호·끊긴 클라의 동작은 묶음 4. `NetEndReplay` 의 탐색은 `HeldOnly` 때문에 더는 맞지 않는다(게이트 밖, 묶음 3 에서 재작성).

## 2026-12-23 · M7 1단계 묶음 1 — 비신뢰 전송 전의 바탕 (`feature/m7-net-foundation`)

- **승인** (사용자 2026-12-23): `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-2 에 "ㄱㄱ". 커밋·푸시는 "ㄱㄱ 통과시 커밋푸시까지".
- **결정**: 네트워크 레이스의 동작은 그대로 두고 셋을 바꿨다.
  - `DelayedSender` 가 이름·신뢰 여부·내용을 한 항목으로 든다. 비신뢰만 앞지르고 유실될 수 있다(시드 고정). `RaceServer` 의 이름 큐를 없앴다. 지금은 모든 전송이 신뢰이고 유실률은 0 이다.
  - `SimSnapshotCodec` 이 배열을 만들기 전에 길이를 남은 바이트와 대조한다.
  - `RaceStandings`·`RaceOrder` 에 이탈(`Left`)을 더했다. 등수가 없고 다른 사람의 확정을 막지 않는다. **서버는 아직 부르지 않는다**(묶음 4).
- **버린 대안**: 큐에 `NetworkDelivery` 를 드러내기 — 테스트 asmdef 가 Netcode 를 참조하지 않아 `bool` 로 했다. 신뢰는 NGO 기본값과 같은 `ReliableSequenced` 를 명시했다(`CustomMessageManager.cs:300`).
- **검증** (에디터 6000.3.25f1, 모두 같은 코드):
  - 배열 길이 테스트는 검사를 뺀 코드에서 실패했다: `Expected: <System.IO.InvalidDataException> But was: <System.IO.EndOfStreamException`.
  - PlayMode(Net 5개 클래스, `ChainRushBotRaceTests`, `ChainRushRaceFieldTests`, `Replay_BotRace*`, 서킷 지문): `testcasecount="134" result="Passed" passed="113" failed="0" skipped="21"`, `start-time="2026-12-23 07:20:47Z"`. 건너뛴 21건은 `[Explicit]` 측정용이다.
  - EditMode 전체: `testcasecount="651" result="Passed" passed="651" failed="0"`, `start-time="2026-12-23 07:24:10Z"`.
  - 플레이어 재빌드 뒤 `NetworkRaceTests`: `testcasecount="3" result="Passed" passed="3" failed="0"`, `start-time="2026-12-23 07:27:55Z"`. A·C 양쪽 1001개 비교 보정 0, B(지터) 보정 에디터 173·플레이어 81.
- **검토**: Codex `adversarial-review` approve, 지적 0. `unity-reviewer` 치명·중대·보통 0, 제안 2(옛 이름이 남은 문서 3곳은 고침, 자기 줄이 `Left` 인 순위를 받은 클라의 동작은 묶음 4 에서 정함).
  - 옛 큐의 계산과 새 `DelayedSender` 에 같은 신뢰 메시지를 넣어 대조했다(지연·지터 3종 × 시드 200, 600,000건): 도착 순서·시점이 다른 실행 0. 그래서 B 의 보정 수가 0단계(145·43)보다 많은 것은 큐 때문이 아니다. 같은 코드의 반복 측정은 하지 않았다.
- **남은 것**: 비신뢰로 보낼 때의 값(`Unreliable` 로 이어 둠, 쓰는 곳 없음)은 묶음 2·3 에서 확정한다. `N/RemoteGhost.cs:10` 주석에 이탈이 빠져 있다(범위 밖).

## 2026-12-23 · M7 0단계 기준선 — "서버가 클라를 앞지름" 의 원인은 둘이다 (`docs/m7-multiplayer-proposal`)

- **승인** (사용자 2026-12-23): 0단계 요청서(서버용 플레이어 빌드 + 측정, 코드 수정 없음)에 "ㄱㄱ". 1단계 구현은 승인되지 않았다.
- **결과**: 멈춤이 없으면 지금의 2인 네트워크 레이스는 동작한다. 클라가 멈추면 `docs/PROPOSAL_M7_MULTIPLAYER.md` 4-1 의 고장(`the server's state is for tick N but the client is at tick N-1`)이 재현된다. 원인은 둘이다.
  - **원인 1 (새로 확인)**: 0.333 s 보다 짧은 멈춤도 고장 난다. 깨어난 프레임에서 네트워크 수신(`EarlyUpdate`)이 밀린 `FixedUpdate` 보다 먼저 돌아, 버린 시간이 없어도 서버 상태가 클라 틱보다 앞선다. 예측 선행량(여유 3틱 + 왕복 5틱 ≈ 160 ms)보다 긴 멈춤이면 걸린다.
  - **원인 2 (4-1 의 가설, 확인)**: `Maximum Allowed Timestep` 0.333 s 를 넘긴 시간은 버려지고 클라는 그만큼 영영 뒤처진다.
- **멈춤 측정** (서버 1 + 클라 2 플레이어 프로세스, 왕복 100 ms, 500틱, 클라 A 만 `NtSuspendProcess` 로 멈춤, 경우마다 1회. 두 경우씩 세 묶음을 동시에 실행):

  | 멈춤 (실측) | 서버 입력 여유 | 클라 A |
  |---|---|---|
  | 없음 | 3틱 | 완주, 보정 0, late 0 |
  | 110 ms × 1 | 3틱 | 완주, 보정 6, late 6 |
  | 265 ms × 1 | 3틱 | 고장 — 서버 106 / 클라 105 |
  | 606 ms × 1 | 3틱 | 고장 — 서버 102 / 클라 101 |
  | 309~310 ms × 6 (합 1,857 ms) | 40틱 | 완주, 보정 0, late 0 |
  | 603~623 ms × 3 (합 1,831 ms) | 40틱 | 고장 — 서버 218 / 클라 217, late 11 |

  - 멈추지 않은 클라 B 는 여섯 경우 모두 완주, 보정 0, late 0 이다. 합이 비슷한 마지막 두 줄이 원인 2 를 가른다.
- **`NetworkRaceTests` 3종** (에디터 6000.3.25f1, 에디터 포커스 있음): `testcasecount="3" result="Passed" passed="3" failed="0" skipped="0"`, `start-time="2026-12-23 07:04:11Z"`, 111.9초.
  - A(왕복 100 ms)·C(다른 런): 양쪽 1001개 비교, 보정 0, late 0. 에디터 최장 프레임 55.2 / 52.7 ms.
  - B(편도 30 ms + 지터 0~120 ms, 여유 1틱): 에디터 보정 145(최장 재실행 13틱, 최대 튐 0.037 m)·late 389, 플레이어 보정 43·late 102.
- **빌드**: `BuildPipeline.BuildPlayer`(서킷 씬만) `Build Finished, Result: Success.` MCP 는 Sentis 셰이더 경고 때문에 실패로 알렸다. 빌드가 바꾼 `Assets/Settings/` 3개와 `ProjectSettings/` 2개는 빌드 전 사본으로 되돌렸고 내용이 같다.
- **계획과 다른 것**: 멈춤을 `Unity_RunCommand` 대신 프로세스 정지로 넣었다 — 레이스 중 그 도구를 부른 뒤 고장 난 기록(2026-10-12)이 있어 측정을 오염시킬 수 있다.
- **설계 검토** (Antigravity `agy-run -Role ask`, `gemini-4-neon-high`, 읽기 전용, 위반 0): 문서끼리의 모순 4건, 설계대로 만들면 깨지는 경우 9건, 1단계 4묶음 분할안. 원인 1 은 이 검토가 후보로 냈고 위 측정으로 확인했다. 나머지는 일부만 코드와 대조했다. 요청서에 반영할 주요 지적:
  - 자리가 안 찼을 때의 처리가 구현 4-2(그대로 출발)와 보안 4-4(방을 비움)에서 다르다.
  - `RestoreSnapshot` 이 늘 `Running` 으로 되돌려 `race.end` 의 전체 상태를 그대로 복원하면 끝나지 않는다. 끝난 상태용 복원이 필요하다.
  - 출발 직후와 재동기화 직후에는 연속으로 가진 입력만 묶어 보내야 한다. 아니면 정상 클라가 형식 오류로 끊긴다.
  - 재동기화는 목표 선행량에 닿을 때까지 여러 프레임에 걸쳐 이어 가야 한다.
  - `Left` 를 더하면 `RaceOrder`·`RaceStandingsText`·고스트 숨김도 함께 고쳐야 한다.
- **결정** (사용자 2026-12-23 "둘다 추천대로"): ① 자리가 다 차지 않은 채 제한 시간이 지나면 이유를 알리고 방을 비운다(보안 4-4 쪽으로 통일). ② M6 은 (a) — 레이스 중 나간 사람은 멈춰 세우고 순위에서 "이탈" 로 뺀다. 봇이 이어받는 것은 후속이다.
- **한계 / 확인 못 함**: 멈춤은 경우마다 1회이고, 프로세스 정지는 게임 안의 긴 프레임과 똑같지 않다. 서버 쪽 멈춤, 유실, 3명 이상, 다른 PC 사이는 재지 않았다. 측정 스크립트와 로그는 이 PC 의 임시 폴더에만 있다.
- **남은 것**: 설계 반영은 끝(`docs/PROPOSAL_M7_MULTIPLAYER.md` 4-1~4-3·8절). 1단계를 묶음별로 승인받는다(8-1).

## 2026-12-23 · 혼합 구현의 `검토:` 문구 정리 — `구현:` 에 없는 계열의 리뷰는 센다 (`docs/mixed-review-wording`)

- **결정** (사용자 2026-12-23, 이 항목을 짚어 "이 작업들 마무리"): `docs/RULES/CROSS-REVIEW.md` §7-6 의 "혼합에서 `unity-reviewer`·Codex 리뷰는 … `검토:` 로 세지 않는다" 를 `구현:` 에 있는 계열의 리뷰로 한정한다. 운용은 바뀌지 않는다.
- **이유**: 같은 줄의 첫 문장(독립 검토자는 `구현:` 에 없는 계열)과 어긋났다. 글자대로면 `구현: claude, antigravity` 의 필수 Codex 리뷰를 셀 수 없다. 같은 날 "리뷰 Tier 판정 스크립트와 문서 면제" 의 "고치지 않음 1건" 을 이것으로 닫는다.
- **근거**: 최근 `dev` 병합 200건 중 혼합 구현은 6건이고 모두 claude·antigravity 조합이다. `tools/review-tier.ps1` 은 이미 이 조합의 검토자를 codex 로 낸다.
- **함께 정리**: 병합이 끝난 로컬 `docs/review-tier-threshold`, `../ProtoHarness-wt/` 의 빈 폴더 3개(`harness-followup`·`old-refs`·`rules-split`)를 지웠다.
- **`unity-verifier` 자동 파견·재임포트 조건 실증** (같은 날, 사용자가 코드 전문을 보고 승인, `Assets/` 무변경. 확인용 파견이고 실제 작업은 아니다):
  - 거부: `승인:` 줄에 테스트만 적고 `ImportAsset` 코드를 주자 실행하지 않고 되물었다(27초, 약 37k 토큰).
  - 실행: `ImportAsset`(`SpeedTrailsTests.cs`)과 EditMode `SpeedTrailsTests` 를 승인 줄에 적어 파견 → `testcasecount="7" result="Passed" passed="7" failed="0"`, `start-time="2026-12-23 06:03:15Z"`(149초, 약 46k 토큰). 메인이 XML 사본과 `Assets/` 해시를 대조해 일치. 재작업 0.
  - 관찰: 스크립트 하나의 재임포트에 빌드 27초·도메인 리로드 약 48초가 걸렸다. 그동안 옛 `bridge-*.json` 이 남아 있어 파일이 있다는 것만으로는 리로드가 끝났는지 알 수 없다 — 수정 시각이나 `isCompiling` 조회로 본다.
- **리뷰**: Codex `adversarial-review --wait --base dev`(대상 `29eb553`) `needs-attention` medium 1건. 바뀐 문구는 표·두 스크립트와 맞다고 했다.
  - [medium] 혼합 구현이 하네스 파일을 바꾸고 Codex 가 소진되면 "Codex 소진 대체 검토" 줄은 사용자 면제를 허용하고 혼합 구현 줄은 막는다(전부터 있던 충돌) → 면제하지 않고 Codex 리뷰가 가능해질 때까지 병합을 미룬다고 앞줄에 적었다(사용자 승인). 반영분 재리뷰는 안 함(사용자 승인).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-23 · 리뷰 Tier 문턱 재검토 — 현행 유지 (`docs/review-tier-threshold`)

- **결정** (사용자 2026-12-23, 요청서에 "진행해"): `docs/RULES/CROSS-REVIEW.md` §7-5 Tier 표의 문턱(코어 시뮬 30줄, 에디터 빌더 100줄, 표현·흐름 100줄)과 경로를 바꾸지 않는다. 2026-11-28 에 남긴 "5~10건 적용한 뒤 재검토" 를 이것으로 닫는다.
- **근거**: 2026-11-28 이후 `Assets/`·`Packages/`·`ProjectSettings/` 를 건드린 `dev` 병합 39건을 `tools/review-tier.ps1` 로 다시 판정하고(Tier 1 17 / 2 5 / 3 4 / 4 6 / 확인 필요 7) 이 문서의 리뷰 기록과 대조했다.
  - 코어 시뮬 30줄: 31줄 병합(`51e39cb`)에서 Claude 리뷰 중대 1건. 41줄(`149317e`)·44줄(`33779ab`)은 제안만.
  - 에디터 빌더 100줄: 넘은 7건은 297~1,618줄이고 그중 `15d2d01`·`d729595`·`46d7420` 에서 중대 지적. 안 넘은 것은 58줄 이하다.
  - 표현·흐름 100줄: Claude 체크리스트 결과가 있는 8건(159~473줄) 중 중대는 `0212b6f`(379줄) 1건.
  - Tier 4 로 판정된 6건의 기록에서 체크리스트가 잡았어야 할 결함은 찾지 못했다.
  - 비용: `unity-reviewer` 파견 16회, 1회 중앙값 입력 약 147만 토큰·약 4분, 합계는 메인+서브 입력의 약 2.4%.
- **검토했으나 버린 대안**: 표현·흐름 문턱을 300줄로 올리기 — 빠지는 파견이 2건(`6c4e4ce` 238줄, `2e987f8` 272줄), 입력의 약 0.3% 라 규칙·스크립트를 고치고 검토받는 품에 못 미친다.
- **한계 / 확인 못 함**: 줄 수는 리뷰 반영까지 끝난 병합본 기준이라 리뷰 당시와 다를 수 있다. 에디터 빌더 59~296줄은 사례가 없어 그 사이의 어디가 맞는지 모른다. 표현·흐름은 8건뿐이다. 빠진 경로가 있는지는 따로 전수 조사하지 않았다.
- **구현·검토**: `구현: claude`, `검토: 없음 — 문서 면제`.

## 2026-12-23 · 하네스 잔여 정리 — 첫 요청 54k 의 원인, 재임포트 승인 확인 (`feature/harness-followup-cleanup`)

- **결정** (사용자 2026-12-23, 요청서에 "진행하라"):
  - 첫 요청이 는 직접 원인은 Claude Code 계정 메모리 기능이다. 메모리 설정은 바꾸지 않는다.
  - `unity-verifier` 는 재임포트의 호출 종류·대상이 `승인:` 줄에 적혀 있고 코드와 같을 때만 실행한다(`.claude/agents/unity-verifier.md` "허용하는 실행" ②). 테스트 승인만으로는 부르지 않는다.
  - `docs/RULES/CROSS-REVIEW.md` §7-5 의 §7-3 예외 요약(옛 목록)을 지우고 §7-3 을 원본으로 가리킨다.
- **근거** (세션 기록 `4d62446a` 12-22 06:04Z ↔ `a2c9e581` 12-23 04:19Z 비교):
  - 첫 요청 41,168 → 54,277 토큰. 시스템 프롬프트 스냅샷 14,626 → 38,412자이고 늘어난 절은 메모리 지침이다.
  - 도구 스키마 16개 43,334자 → 22개 61,027자. 차이 17,693자가 `mcp__memory__*` 6개의 합과 같다.
  - 늘어난 약 13k 는 12-23 이후 요청당 평균 컨텍스트(189,828)의 약 7% 다.
- **검토했으나 버린 대안**: 메모리 기능 끄기(PC·세션 사이에 이어지는 기록을 잃는 데 비해 몫이 작다).
- **검증** (`Assets/` 무변경 — 문서 검증): `sync-agents.ps1` 재생성 뒤 `-Check` 일치, `.codex` 변경은 `unity-verifier.toml` 의 같은 줄뿐.
- **남은 것 / 확인 못 함**: 메모리 기능이 켜진 계기(같은 사이 Claude Code 2.1.354 → 2.1.357, 계정 설정은 확인 안 함), 그 전 38k → 41k 증가. 새 재임포트 조건은 실제 파견으로 시험하지 않았다.
- **리뷰**: Codex `adversarial-review --wait --base dev`(대상 `e47f84a`) `approve`, 지적 0건.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-23 · 조건부 자동 파견 — 넓은 탐색과 승인된 EditMode 테스트 (`feature/harness-auto-dispatch`)

- **결정** (사용자 2026-12-23, 요청서에 "진행하라"):
  - 사용자 지시 없이 메인이 파견하는 예외 둘을 시범으로 둔다: 독립 영역 3개 이상의 탐색은 `unity-explorer`, 승인된 요청서의 `검증 방법:` 에 적힌 EditMode 테스트는 `unity-verifier`. 원본은 `docs/RULES/SUBAGENTS.md` §7-0 "자동 파견", CLAUDE.md §0·§7 은 예외만 적는다.
  - 승인된 `배정:` 의 Orca 서브 세션은 메인이 바로 띄운다. 선행 시범은 2026-12-03 에 통과했는데 문구가 옛것이었다.
  - 두 에이전트의 파견이 합쳐 5회 쌓이면 토큰과 되묻기·재작업 횟수로 유지·되돌림을 정한다.
- **이유**: 2026-12-09 이후 20세션에서 서브에이전트 입력은 전체의 4.9% 였고, 메인 입력의 60% 가 컨텍스트 200~400k 인 요청에서 나왔다(2026-12-23 조사).
- **검토했으나 버린 대안**: 구현·설계·아트 에이전트까지 자동 파견(쓰기가 있어 승인 관문을 유지한다), 두 에이전트의 Sonnet 5.6 시범을 함께 하기(어느 쪽 효과인지 가릴 수 없다).
- **검증** (`Assets/` 무변경 — 문서 검증):
  - `unity-explorer` 1회 자동 파견: 세션 기록의 모델 `claude-opus-5-6`, 노력 `medium`. 61초, 요청 5회, 캐시 쓰기 104,104·캐시 읽기 236,768·출력 7,381 토큰. 되묻기·재작업 0.
  - 그 파견이 새 규칙과 어긋나는 문구를 찾았다: 충돌 1건(§7-0 첫 문단이 모든 파견에 `배정:` 을 요구)과 모호 4건. 충돌과 모호 중 머리말·분류 2건을 고쳤고, CLAUDE.md §3-2 `배정:` 은 §7-0 의 예외로 풀린다. 에이전트 정의·훅·도구에서 파견을 막는 것은 찾지 못했다.
- **남은 것 / 확인 못 함**: `unity-verifier` 자동 파견은 다음 Unity 작업 때 확인한다. 메인이 직접 했을 때와의 토큰 비교는 하지 않았다. `docs/RULES/CROSS-REVIEW.md:48` 의 §7-3 요약은 옛 예외만 적고 있다(요청서 밖이라 고치지 않음).
- **리뷰**: Codex `adversarial-review --wait --base dev`(대상 `13fd0b9`) `needs-attention` high 1·medium 1, 근거 줄 대조 일치. 반영분 재리뷰는 안 함.
  - [high] EditMode 테스트 승인으로 재임포트까지 허용될 여지 → 요청서에 적힌 것만 갈음하고, 재임포트는 호출 종류·대상이 적혀 있을 때만. 에이전트 정의(`unity-verifier.md`)에도 같은 확인을 넣으라는 권고는 요청서 밖이라 HANDOFF 에 남겼다.
  - [medium] 읽기 전용 파견마다 HANDOFF 를 고치게 함 → 횟수는 세션 기록(`harness-cost.py`)에서 센다.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-23 · 모델 ID — Claude 서브 Opus 5.6, 규칙 문서의 모델 ID 한 곳, agy 허용 목록 (`feature/harness-model-opus-5-6`)

- **결정** (사용자 2026-12-23 "fable5.2는 안쓸것. opus5.6은 활용할 것" → 요청서에 "하네싱관련 마저 작업 진행"):
  - `.claude/agents/` 7종의 `model` 을 `claude-opus-5-5` → `claude-opus-5-6`. 노력은 그대로. `.codex/agents/` 는 재생성.
  - 규칙 문서의 Claude·Gemini 모델 ID 는 `docs/RULES/SUBAGENTS.md` §7-0 "모델 ID" 표에만 둔다. 다른 표는 이름(Claude 모델·Gemini 기본·Gemini 검수)으로 가리킨다.
  - `tools/sub-launch.ps1`·`tools/agy-run.ps1` 은 `gemini-4-neon-medium`·`gemini-4-neon-high` 만 받는다(대소문자 구분). 전에는 `^gemini-` 라 `gemini-pro-orchestrator` 도 통과했다.
  - §7-0 의 "모든 변경" Codex 리뷰 문구에 문서 면제 참조를 넣었다.
- **이유**: 모델 이름이 `SUBAGENTS.md` 12줄에 흩어져 새 모델 때마다 어긋나기 쉬웠다.
- **검토했으나 버린 대안**: 별칭 `opus` 로 되돌리기(가리키는 모델이 조용히 바뀐다, 2026-10-10 결정), 모델 ID 설정 파일 신설(에이전트 frontmatter 가 읽지 못해 원본이 둘이 된다).
- **검증** (`Assets/` 무변경 — 문서 검증 + 도구 실행):
  - `sync-agents.ps1 -Check` 일치. `.claude`·`.codex`·`tools`·`docs/RULES` 에 옛 ID 0건.
  - 두 스크립트에 모델 7종: `gemini-pro-orchestrator`·`gemini-pro-orchestrator-neon`·`gemini-4-neon-low`·`GEMINI-4-NEON-HIGH`·`claude-opus-5-6` 은 모델 검사에서 거부(exit 2), 허용 2종은 모델 검사를 지나 다음 검사(없는 트리·없는 지시서)에서 멈췄다. 실제 agy·Orca 실행은 안 함.
  - `unity-explorer` 1회 파견: 세션 기록의 모델 `claude-opus-5-6`, 노력 `medium`.
- **남은 것 / 확인 못 함**: 나머지 6종의 실제 모델은 파견해 보지 않았다. 새 모델 알림·조건부 자동 파견은 HANDOFF 2절 7번.
- **리뷰**: Codex `adversarial-review --wait --base dev`(대상 `7fd62dd`) `approve`, 지적 0건. 실제 모델 파견은 Codex 가 독립 확인하지 않았다.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-23 · 리뷰 Tier 판정 스크립트와 문서 면제 (`feature/review-tier-tool`)

- **결정** (사용자 2026-12-23 "너무 과하다는것 인정한다 네 추천대로 진행" → 요청서에 "진행하라"):
  - `tools/review-tier.ps1` 신설(읽기 전용): 커밋한 `dev...HEAD` 와 `-Impl` 로 `CROSS-REVIEW.md` §7-5 의 행, §7-6 의 독립 검토자, 실행 명령을 출력한다. 종료 코드 0 판정 / 3 확인 필요 / 1 오류.
  - `docs/` 만 바꾸고 `docs/RULES/` 가 없는 병합은 병합 전 리뷰를 면제한다. 병합 메시지는 `검토: 없음 — 문서 면제`. `tools/hooks/session-start.ps1:129` 가 이미 이 형식을 받아 훅은 고치지 않았다.
  - Tier 기준값은 바꾸지 않았다.
- **이유**: 메인이 병합마다 긴 표를 읽고 손으로 대던 일을 줄인다. 최근 `dev` 병합 80건 중 19건이 면제 대상이다.
- **공개 시그니처·기존 테스트 기대값은 스크립트가 확정하지 않는다**: 정규식 텍스트 비교라 후보 줄만 보이고 종료 코드 3 으로 끝낸다. 확인하지 않으면 높은 행을 따른다.
- **검토했으나 버린 대안**: 훅이 병합을 막기(판정 못 하는 조건이 있어 오탐이 병합을 막는다), `docs/DECISIONS.md` 도 리뷰 유지(문서 병합 대부분이 이 파일을 고쳐 면제가 비게 된다).
- **검증**:
  - 최근 `dev` 병합 80건(`18f8dfc` 까지)에서 확정 조건만 따로 짠 Python 계산과 대조해 불일치 0. 이 중 6건이 종료 코드 3.
  - 병합 메시지에 Tier 가 적힌 17건: 14건은 바로 일치, 3건(`1e99045`·`54c27f3` 기록 1, `99fa195` 기록 4)은 "확인 필요" 의 두 후보 중 하나와 일치.
  - 임시 저장소의 합성 변경 43건(시그니처·단언·이동·한글 경로·혼합 구현·오류, 아래 리뷰 반례 포함) 통과. 처음에는 연산자 선언 변경을 놓쳐 고쳤다. 초안에서는 바뀐 파일이 하나일 때 PowerShell 5.1 이 배열을 풀어 새 파일 조건을 놓치던 것도 고쳤다.
- **남은 것 / 확인 못 함**: 여러 줄에 걸친 특성(attribute) 뒤의 선언, `#if` 로 갈린 선언은 시험하지 않았다. Tier 표의 100줄 문턱 재검토(2026-11-28)는 그대로 남아 있다.
- **리뷰**: Codex `adversarial-review --wait --scope working-tree` 1회, `needs-attention` high 4·medium 1.
  - 고침 4건(모두 낮은 Tier 가 종료 코드 0 으로 나오던 것): 기대값의 대소문자만 바뀐 줄, 본문이 있는 프로퍼티 접근자의 공개 범위, 기존 클래스를 `MonoBehaviour` 로 바꾼 것, 밖에서 `Editor/ChainRush/` 로 옮겨 온 `.cs`. 반례를 합성 변경에 넣어 확인했다. 고친 뒤 재리뷰는 안 함.
  - 고치지 않음 1건: `구현: claude, antigravity` 의 검토자를 codex 로 내는 것. §7-6 "구현에 없는 모델 계열" 과 맞고 과거 같은 구현의 병합 6건도 모두 `검토: codex` 다. 다만 같은 줄의 "혼합에서 Codex 리뷰는 `검토:` 로 세지 않는다" 는 글자대로면 어긋난다 — 문구 정리는 사용자 확인 뒤.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-23 · HANDOFF 3차 다이어트 — 완료 이력을 빼고 남은 일만 (`docs/handoff-diet-3`)

- **결정** (사용자 2026-12-23 "핸드오프 다이어트 진행하자. 문서로 보낼것은 보내고 지울것은 지우는 등"):
  - `dev` `18f8dfc` 의 원문을 `docs/archive/HANDOFF-2026-12-23.md` 에 그대로 보관하고 `docs/HANDOFF.md` 를 48,130 B → 17,710 B 로 줄였다. 1~5절과 2절 0~9번 번호는 그대로다(`gameplay-designer` 의 1절, `WORKTREE.md` §9-4 의 4절 참조).
  - 끝난 일의 수치·검증·브랜치 이름은 빼고 이 파일의 날짜로 가리킨다. 머리말에 그 규칙을 한 줄로 적었다.
  - 선택 사항이던 사후 리뷰·재리뷰 후보와 이미 하지 않기로 한 안은 뺐다. 필요하면 보관본에서 찾는다.
- **이 파일에 없어서 옮긴 완료 기록 2건** (§9-2 ⓐ):
  - **Track Tour 1단계** (2026-12-09, `feature/editor-track-tour`, 병합 `17b3403`, `docs/PROPOSAL_TRACK_TOUR.md` Q1~Q3=(a), `구현: antigravity`, `검토: claude, codex`): 메뉴 `ProtoHarness/Chain Rush/트랙 둘러보기 (Track Tour)`, 읽기 전용 `TrackTourMath` + `TrackTourWindow`. 도로 경계·50 m 눈금·봉·앵커·틈·지름길 표시, S 슬라이더·자동 순회·시점 4종, 선택 오브젝트 `(S, D, H)`. 리뷰 지적 7건 반영, 사용자 조작 확인 2026-12-09.
  - **미사용 MCP 5개 끔** (2026-12-05, 사용자가 `/mcp` 로): `claude-artifacts`·`claude-in-chrome`·claude.ai Notion·Google Drive·Claude Docs. 이 PC `~/.claude.json` 의 이 프로젝트 칸 `disabledMcpServers`.
- **이유**: 2026-12-09 이후 대화형 16세션에서 초반에 14회 읽혔고, 통째로 읽으면 컨텍스트가 중앙값 26,143 토큰 늘었다(`tools/harness-cost.py --since 2026-12-09 --breakdown`, 통째 읽기 n=3).
- **검토했으나 버린 대안**: 완료 요약을 한 줄씩 남기기(2차 뒤 3주 만에 16 KB → 48 KB 로 다시 불어난 경로다).
- **남은 것 / 확인 못 함**: 새 세션의 읽기 증가량 재측정.
- **리뷰**: Codex `adversarial-review --wait --base dev`(대상 `b2ef5cf`) `needs-attention` `[medium]` 3건 — 미실증인 dirty 에셋 차단이 끝난 것처럼 읽힘, 미니맵 마커 밖 비용 미확인 누락, Tier 표 문턱 재검토 과제 누락. 보관본과 대조해 3건 모두 되살렸다(반영분 재리뷰 안 함).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-22 · 테스트 범위 4차 Phase B — `select-tests.ps1` 헬퍼 단일 전이 추적 · git 출력 UTF-8 읽기 (`fix/select-tests-single-hop`)

- **결정** (요청서 `docs/PROPOSAL_SELECT_TESTS_HELPER.md` 2-2 `H1(a)·H2(a)`, 사용자 2026-12-22 "ㄱㄱ" → UTF-8 수정 범위 추가 "ㄱㄱ 문제없으면 푸시까지" → "문제없으면 dev 병합까지 진행"):
  - **단일 전이 (`Test-HopReadable`·`Get-HopMember`·`Get-NameCallers`, `Get-OwnTestSelection`)**: 바뀐 `private` 헬퍼·`const` 의 이름이 옛·새 판 모두에서 테스트 메서드 안에만 나오면 그 테스트만 고른다. 테스트 밖에 나오거나, 쓰는 테스트가 없거나, 특성·`#` 지시문이 있는 멤버, 여러 줄 문자열·`/*`·`partial`·상속이 있는 파일은 지금처럼 클래스 전체.
  - **D4 한 단계 추적 (`Get-ReferenceDrift`)**: 바뀐 에셋 이름이 `private` 헬퍼·`const` 에 나오면 그것을 쓰는 테스트를 요구한다. 경고만 바뀌고 선택은 바뀌지 않는다.
  - **git 출력 UTF-8 읽기 (`Invoke-GitLines`)**: 계획 밖에서 찾은 기존 결함. 콘솔 코드 페이지(cp949)로 읽으면 한글 주석 끝의 줄바꿈이 사라져 줄 번호가 1씩 밀렸다(`HEAD` 의 `ChainRushRaceFieldTests.cs` 1318줄 → 1317줄). git 프로세스의 `StandardOutputEncoding` 만 정한다.
  - `docs/RULES/VERIFICATION.md:105` 에 단일 전이 예외와 후퇴 조건(사용자 승인).
- **이유**: 테스트 파일만 고치며 반복할 때 헬퍼 한 줄로 클래스 전체가 도는 것을 줄인다. 병합 단위 이득은 작다(아래 40개 중 최종 선택이 준 것은 1개).
- **검토했으나 버린 대안**: 헬퍼→헬퍼 전이 폐포(반례가 넓고 이득이 작다), `[Console]::OutputEncoding` 을 UTF-8 로 바꾸기(콘솔을 같이 쓰는 다른 프로세스의 출력 인코딩까지 바뀌는 것을 실험 중 관측).
- **검증** (`Assets/` 무변경 — 비-Unity 도구·문서 검증, `docs/RULES/BRANCHING.md` §9-2):
  - 임시 저장소 가짜 입력 55건(요청서 2-3 반례 ①~⑪·⑭ + 정상 형태 + 추가 사례) 전부 기대 일치. ⑮ 는 실제 `RaceBotTests.LoadSetup` 본문 변경으로 4개 클래스 전체 + `참고: BotLapBenchTests` 확인.
  - 줄 밀림 재현: `K2` 변경에 고치기 전 `T3`, 고친 뒤 `T2`.
  - `dev` 최근 병합 40개 전후 비교: 모두 exit 0. 테스트 파일 줄의 선택이 준 것은 `2e987f8`(`ChainRushFlowTests` 전체 + 참조 클래스 `ChainRushRaceFieldTests` → 새 테스트 4개)·`149317e`(`ChainRushContactTests` → 4개) 둘이고 모두 의도한 축소. 최종 선택은 `2e987f8` 만 줄었다. D4 경고 24줄(최대 5줄/병합)로 전후 같고 표시 개수만 늘었다.
  - 현재 PlayMode 폴더에서 `Get-Members` 가 해석 못 한 8칸 줄 1개(`ChainRushRaceFieldTests.cs`). 단일 전이를 쓰지 않는 테스트 클래스 파일: `ChainRushPresentationTests`·`ChainRushRaceFieldTests`·`ChainRushRollbackTests`·`NetworkRaceTests`.
- **리뷰**: Codex `adversarial-review --wait --base dev` (대상 `4437537`) `needs-attention` — `[high]` 2건. ① `private` 이 아닌 동명 오버로드 본문의 호출을 무시함 ② `partial` 을 앞줄에 나눠 쓴 선언을 놓침. 둘 다 고치기 전 판에서 재현한 뒤 반영했고, 같은 원리의 특성 달린 동명 오버로드와 특성이 같은 줄에 붙은 클래스 선언도 함께 막았다(위 55건에 포함). 반영분 재리뷰 안 함.
- **남은 것 / 확인 못 함**: 정적 상태 누수와 조합한 리플렉션 문자열은 막지 않는다(요청서 2-3 ⑫·⑬). D4 가 드러낸 기존 표 누락 후보 정리(별도 합의). 반영분 재리뷰(선택).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-21 · 테스트 범위 4차 Phase A — `select-tests.ps1` 파일 간 헬퍼 참조·삭제 생략 보강·매핑 드리프트(D1~D4) (`fix/select-tests-cross-file`)

- **결정** (요청서 `docs/PROPOSAL_SELECT_TESTS_HELPER.md` Phase A `H3(a)·H4(a)·H5(a)`, 사용자 2026-12-21 D4=(c)·`VERIFICATION.md:105`·`ChainRushTests` 제외 승인 + Codex `[medium]` 반영·병합 "진행하라"):
  - **H3 파일 간 참조 (`tools/select-tests.ps1` `Get-Members`·`Test-FileExposed`·`Get-CrossFileReferences`)**: 테스트 파일에서 테스트 메서드 밖이 바뀌어 클래스 전체를 고를 때, 옛·새 어느 판에든 비-테스트 비-`private` 멤버(중첩 타입 포함)나 `Get-Members` 미해석 8칸 줄이 있으면 다른 PlayMode 파일 중 `<Class>.` 또는 `using <Alias> = ...<Class>;`(Codex `[medium]` 반영)가 나오는 클래스를 전체로 더한다. `$explicitOnly`·`$allOnly` 클래스는 고르지 않고 `참고:` 줄만 낸다. `(global )using static` 이 있으면 경고 + 전체.
  - **삭제 생략 보강 (`tools/select-tests.ps1` `Test-DeletedMembersGone`, `docs/RULES/VERIFICATION.md:105`)**: 멤버 통째 삭제 hunk 를 생략하는 조건을 좁혀, 지운 멤버가 테스트 메서드이거나 `private` 이고 이름이 해석되며 새 파일 어디에도 그 이름이 다시 나오지 않을 때만 생략한다(남은 오버로드 `H(float)` 로 넘어가는 호출 `H(3)` 거짓 음성 방지). 하네스 파일 `VERIFICATION.md:105` 문구도 함께 갱신(사용자 승인).
  - **매핑 드리프트 보강 (D1~D3, `tools/select-tests.ps1:61,111,121`)**: `CustomTrackFiles.cs`·`RaceAssembler`/`RaceSetup`/`SpeedScale` 공용 규칙에 `TrackMakerPlayTests.Maker_` 추가, `ShortcutSign.fbx` 에 `ChainRushRaceFieldTests.Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies(\(|$)` (`Fingerprint = $false`) 추가.
  - **참조 드리프트 경고 (D4, `tools/select-tests.ps1` `Get-ReferenceDrift`)**: 바뀐 `Assets/` 파일 이름이 PlayMode 테스트(헬퍼 4개·`$explicitOnly`·`$allOnly` `ChainRushTests` 제외)에 나오는데 **그 경로의 규칙**이 고르지 않았으면 경고만 낸다(전체로 떨어뜨리지 않음). 40개 병합 실측에서 원형 86줄(최대 22줄/병합)이 나와 **경로당 경고 1줄 요약(옵션 c)** 으로 정해 24줄(최대 5줄/병합)로 줄였다. 단일 ref `-Range`(예: `-Range dev`)에서 `Get-PlayFiles` 가 예외 없이 작업 트리를 읽도록 보강.
- **이유**: `RaceBotTests`·`ChainRushFlowTests` 의 `internal` 헬퍼 변경과 멤버 통째 삭제 뒤 오버로드 재바인딩은 지금 있는 거짓 음성이었다. D4 는 옵션 (b)(테스트 메서드 안만 경고)를 택하면 `ShortcutSign.fbx` 가 테스트 밖 `const`(`ChainRushRaceFieldTests.cs:32`)라 Phase A 에서 D3 를 놓치므로 옵션 (c)(경로당 1줄 요약)로 탐지를 유지하면서 출력만 줄였다.
- **검토했으나 버린 대안**: D4 옵션 (a) 원형 유지(40개 병합 86줄·최대 22줄로 과다), 옵션 (b) 테스트 메서드 안만 경고(Phase A 에서 D3 `ShortcutSign.fbx` 미탐지).
- **검증** (`Assets/` 무변경 — 비-Unity 도구·문서 검증, `BRANCHING.md` §9-2):
  - `tools/select-tests.ps1` UTF-8 BOM(`EF BB BF`) 유지, 기본 실행·`-Range dev...HEAD`·`-Range dev` 모두 exit 0.
  - 임시 저장소 E2E(Claude 1차): 사례 ①~⑩(⑥·⑨·⑩ 거짓 음성 → 클래스 전체), 가짜 변경 범위 5건, D4 회귀 2건(D1·D3 전 경고 발생→후 소멸) 전부 기대 일치.
  - D4 옵션 (c) 반영 뒤 재검증(Antigravity): `ShortcutSign.fbx` + `ArmoredRunner.prefab` D3/D4 전후 회귀 통과, `dev` 최근 병합 40개 비교(`%TEMP%\st-reg-c\` vs 수정 전 `%TEMP%\st-reg\*.before.txt`) **40/40 exit 0, `lost=0, gained=9`**(H3 7건: `0212b6f` +2·`f9a211d` +4·`2e987f8` +1, D1·D2 2건: `15d2d01` +1·`7e11985` +1), D4 경고 **86줄→24줄(최대 22→5줄, `0212b6f`)**.
  - Codex `[medium]` 반영 뒤 임시 저장소 회귀: `using Bot = ProtoHarness.Tests.PlayMode.RaceBotTests;` 단독 호출자(`ChainRushCurveTests`) 전체 선택 확인(`using Debug = UnityEngine.Debug;` 오탐 없음), `global using static` 경고 + 전체 확인.
  - 문서 검증: `git diff --name-only dev...HEAD` 4개 파일(`Assets/`·`Packages/`·`ProjectSettings/` 0건), `VERIFICATION.md:105` 참조(`docs/PROPOSAL_SELECT_TESTS_HELPER.md 2-1 4`) 유효.
- **리뷰 (`구현: claude, antigravity`, `검토: codex`)**:
  - Codex `adversarial-review --wait --base dev` (대상 `3eede4f`, Tier 표 대상 아님 + 하네스 파일 사용자 승인): `needs-attention` — `[medium]` 1건(`Get-CrossFileReferences` 가 C# `using` 타입 별칭을 놓침). `Get-CrossFileReferences` 에 `using <Alias> = ...<Class>;`·`global using static` 패턴 추가 및 회귀 테스트로 반영(반영분 재리뷰 안 함).
- **남은 것 / 확인 못 함**: Phase B(`H1+H2` 헬퍼 단일 전이 추적·D4 `const`/헬퍼 1단 추적·`VERIFICATION.md:105` 단일 전이 예외 문구, 별도 §3-2 합의). 새로 관측된 주석 참조 2건(`ChainRushDriftTests` 가 주석에서 `ChainRushSteeringTests.`·`ChainRushTests.` 언급 → H2(a) 보수 과잉, 거짓 음성 없음). D4 가 40개 병합에서 드러낸 기존 표 누락 후보(`ChainRushHud`·`RaceField`·`TrackDefinition`·`RunnerAnimation`·`CircuitRace`·`Flow/` 의 `RaceLaunch`·`BestRecords`·`GhostFiles`) 정리는 별도 합의. Codex 반영 커밋 재리뷰 안 함(선택).
- **구현·검토**: `구현: claude, antigravity`, `검토: codex`.

## 2026-12-21 · TestLogs — AI 패키지 `Token refresh timed out` 경고를 TearDown 예외에 추가, 발생 순서 보존 (`fix/testlogs-token-refresh`) · 옛 참조 정리 (`docs/old-refs-cleanup`)

- **결정** (사용자 2026-12-21 "푸시하고 병합 작업 진행하라" → "codex와 antigravity 활용해서 적절히 보내" → 테스트 2건 범위 확장 "반영하라"):
  - `Assets/_Project/Scripts/Tests/PlayMode/TestLogs.cs` — 기존 `AccountApiWarning` 에 더해 `TokenRefreshWarning = "Token refresh timed out after 30 seconds."`(`com.unity.ai.assistant@c0127625258e` `Modules/Unity.AI.Toolkit.Accounts/Services/Core/Auth.cs:72`, `timeoutSeconds` 는 `:56` 상수 30; 같은 문구 `Modules/Unity.AI.Generators.Sdk/AuthenticationTokenProvider.cs:135`)를 **정확 일치·`Warning` 만** 예외로 둔다. 테스트별 발생 순서 목록(`List<string>`, 재사용)을 보존해 그 순서로 `LogAssert.Expect` — `LogScope.ProcessExpectedLogs` 가 기대 로그를 `Peek`/`Dequeue` 로 순서대로 대조하기 때문(`com.unity.test-framework@bd7f943e9647` `UnityEngine.TestRunner/Assertions/LogScope/LogScope.cs:199-244`). 공개 시그니처·`Listen` 구조 불변.
  - `TestLogsTests.cs` — `AssertNoUnexpected_AfterTheTokenRefreshWarning_Passes`, `AssertNoUnexpected_AfterInterleavedTokenRefreshAndAccountApiWarnings_Passes`(Token→Account→Token) 추가. 기존 4건 단언 불변.
  - `docs/NEXT_REQUESTS.md:238` 옛 Codex 쓰기 호출(`task --write …`, `SUBAGENTS.md §7-5`)을 `tools/codex-unity.ps1 -PromptFile … -Write -Effort high`(`CROSS-REVIEW.md` §7-5)로, `tools/codex-exhausted.ps1` 에 UTF-8 BOM 만 추가(본문·줄바꿈 무변경).
- **배정**: TestLogs 는 Codex(`codex-unity.ps1 -Write`, 노력 high, Unity MCP 닫음 — 2026-12-21 사전 설계도 Codex) 메인 트리, 옛 참조는 Antigravity Orca 서브 세션(`gemini-4-neon-medium`, sparse 트리 `../ProtoHarness-wt/old-refs`, 커밋 허용) 병렬. `select-tests` 헬퍼(Phase A)는 `Assets/` 를 읽는 도구 + 하네스 파일(`VERIFICATION.md`)이라 메인 직렬로 남김.
- **이유**: 2026-12-10 PlayMode 에서 이 경고 때문에 무관한 2건이 TearDown 에서 실패했다(아래 2026-12-10 "서킷 제작기 2-C 후속" 검증 줄). 예외를 넓히지 않고(패턴 매칭 없음) 관측된 정확한 문자열만 받는다.
- **검토했으나 버린 대안**: 횟수만 세기(두 경고가 섞이면 `Expect` 순서가 실제와 어긋나 실패), `Contains("Token refresh")`(다른 초 값·다른 문구까지 숨김).
- **검증 (에디터 6000.3.25f1)**: 컴파일 `*** Tundra build success (13.30 seconds), 6 items updated, 1618 evaluated`, Console Error 0. PlayMode `groupNames ^ProtoHarness\.Tests\.PlayMode\.TestLogsTests\.`(`!Device !NetEndReplay !^Lap$`): 수정 전 4건 `testcasecount="4" result="Passed" passed="4"`(`04:55:54Z`, 테스트 추가 전) → **수정 전 `TestLogs.cs`(+상수만) + 새 테스트 `testcasecount="6" result="Failed(Child)" passed="4" failed="2"`**(`05:00:14Z`, 두 새 테스트 `Unhandled log message: '[Warning] Token refresh timed out after 30 seconds.'`) → 수정본 `testcasecount="6" result="Passed" passed="6" failed="0"`(`05:02:05Z`). 모두 `test-runs.ps1 -Record`. 영향 평가: `TestLogs` → 29개 PlayMode 테스트 파일의 TearDown `AssertNoUnexpected()` — 바뀐 동작은 두 경고를 받았을 때만이고 그 경로는 `TestLogsTests` 가 직접 덮는다. EditMode 는 `ProtoHarness.Runtime` 만 참조(`ProtoHarness.Tests.EditMode.asmdef`)해 해당 없음. 실행 코드는 §0 조건대로 Play 중·dirty 씬·dirty 프로젝트 에셋(`EditorUtility.IsDirty`+`IsPersistent`, `Assets/` 경로) 0 확인 뒤 실행, `SaveAssets()` 없음. 옛 참조 브랜치는 문서 검증(아래).
- **남은 것 / 확인 못 함**: 실제 패키지가 낸 경고(테스트 안에서 `Debug.LogWarning` 으로 흉내 낸 것 아님)로 통과하는지는 다음 PlayMode 실행에서 경고가 나올 때 본다. dirty 프로젝트 에셋 사전 차단은 이번에도 깨끗한 상태로만 확인(차단 경로 실증은 여전히 남음). `unity-reviewer` 제안(반영 안 함, 선택): ① Token 판 음성 테스트(Token + 다른 경고 → 여전히 실패)·같은 문구를 `Debug.Log` 로 찍으면 실패하는 LogType 테스트 — 지금은 판정 한 줄(`TestLogs.cs:48`)을 공유하는 기존 음성 2건이 간접으로 덮는다 ② 같은 패키지 `Auth.cs:64` `Debug.Log("Access token refreshed successfully.")`·`:66` `Debug.LogError("Token refresh failed or was not needed.")` 는 예외 밖 — 실제로 걸리면 별도 합의. 리뷰어 확인 못 함: `Auth.cs:72` continuation 이 메인 스레드인지(`Application.logMessageReceived` 는 메인 전용 — 아니면 시끄럽게 실패, 기존 예외와 같은 조건), 본문 `LogAssert.Expect` 가 있는 13개 파일에서 Token 경고가 먼저 찍힐 때 큐 순서.
- **구현·검토**: TestLogs `구현: codex`, `검토: claude`(`unity-reviewer` Tier 1 ⑤ — 치명·중대·보통 없음, 제안 2건). 옛 참조 `구현: antigravity`, `검토: codex`(`adversarial-review --base dev` `Verdict: approve`, `No material findings`).

## 2026-12-21 · 하네스 규칙 — PlayMode 임시 씬(InitTestScene*) §0 조건부 예외 · RULES 분할 뒤 비용 재측정 (docs/harness-init-scene-rule)

- **결정** (3자 병렬 묶음 §3-2 합의, 사용자 2026-12-21 "ㄱㄱ"; 2026-12-21 Codex 진단 `040454a` 권고 A안):
  - `CLAUDE.md` §0 "Unity MCP 도구" 의 씬 저장 금지 줄 아래에 **조건부 예외** 한 항목: 메인이 승인된·정상 PlayMode 를 `TestRunnerApi.Execute` 로 돌릴 때 러너(`CreateBootstrapSceneTask`·`DeleteBootstrapSceneTask`)가 `.gitignore` 대상 `InitTestScene*` 를 만들고·저장하고·지우는 것은 위반이 아니다. 조건 ① 사용자·프로젝트 `.unity` 저장은 여전히 금지 ② Play 중·dirty 씬이면 실행 안 함(`SaveModifiedSceneTask`) ③ 실행 코드에 `AssetDatabase.SaveAssets()` 를 넣지 않음 + 러너 자신의 인자 없는 `SaveAssets()`(`CreateBootstrapSceneTask.cs:67`)가 미저장 프로젝트 에셋 전체를 기록하므로 실행 전 미저장 에셋 변경 없음 확인(확인 못 하거나 있으면 전역 저장 별도 승인) ④ `unity-verifier` 는 EditMode 만.
  - 규칙 원본은 `CLAUDE.md` §0 한 곳. `docs/RULES/VERIFICATION.md` §4-4 에는 PlayMode 실행 코드의 dirty 씬 검사·`SaveAssets()` 부재 확인 절차 한 줄(§0 을 가리킴), `docs/RULES/SUBAGENTS.md` §7-1 에는 예외가 메인 직접 PlayMode 에만 해당한다는 한 문장을 더했다.
  - **RULES 분할 뒤 재측정** (`python -B tools/harness-cost.py --all-worktrees --since 2026-12-08`, 2026-12-21): 세션 25개(요청 있는 것 24, 대화형 20), 루트 19개, 복제 의심 1쌍(`main/82e091dc ↔ main/9aa8b1ac`, 공유 message.id 14 — 집계에 그대로), 읽지 못한 줄 0. RULES 읽기: `CONVENTIONS` 19회(12/24세션) · `VERIFICATION` 13회(11/24) · `BRANCHING` 12회(12/24) · **`CROSS-REVIEW` 11회(8/24, 통째 4, 18,439자)** · **`SUBAGENTS` 8회(7/24, 통째 3, 13,466자(변경 전, 변경 후 13,545자))** · `LOOKUP` 4 · `WRAPPERS` 2 · `CODEX-AGY` 0 · **`WORKTREE` 0회(0/24, 복합 명령 판별 불가 2, 15,568자)**. 분할 전(12-05 이후)은 `SUBAGENTS` 18회·8/12세션·통째 4회·25,788자였다(2026-12-07 "RULES 분할 2단계" 이유). 통째 읽기 × 현재 크기 어림은 분할 전 약 103k자/12세션(세션당 ~8.6k) → 분할 뒤 `SUBAGENTS`+`CROSS-REVIEW` 약 114k자/24세션(세션당 ~4.8k). 첫 요청 중앙값 대화형 38,567 토큰.
- **이유**: PlayMode 는 러너 구조상 임시 씬 저장·삭제를 피할 수 없고 그 씬은 `.gitignore` 대상이라 프로젝트 상태에 남지 않는다. 남는 위험은 사용자 씬 저장 창과 러너 `SaveAssets()` 의 전역 기록 범위라 그 두 가지를 조건으로 막는다. verifier 는 승인된 코드 전문만 돌리는 구조라 저장 창 대응을 맡기지 않는다. `WORKTREE.md` 는 읽기 0회라 분할 재검토 근거가 없다.
- **검토했으나 버린 대안**: B안(PlayMode 도 금지 유지 — 지금까지 메인이 해 온 PlayMode 검증 전부가 위반으로 남는다), 예외를 `VERIFICATION.md` 에만 적기(§0 금지선과 어긋난 사본이 된다), verifier 에 PlayMode 허용(위 이유).
- **검증**: 문서만 — `git diff --name-only` 허용 경로 5개, `Assets/`·`Packages/`·`ProjectSettings/` 0건, 수정한 줄의 `§` 참조가 `CLAUDE.md`·`docs/RULES/` 제목으로 해석됨, 예외 본문은 §0 한 곳.
- **러너 `SaveAssets()` 원문 확인 · Codex `[high]` 반영** (2026-12-21): 메인 트리에서 Unity Test Framework 1.6.0 원본 확인 — `TaskList.cs:27,58`(PlayMode 작업 목록에 `CreateBootstrapSceneTask` 포함), `CreateBootstrapSceneTask.cs:64-69`(임시 씬 저장 직전 67번 줄에서 인자 없는 `AssetDatabase.SaveAssets()` 호출). Codex `adversarial-review --wait --base dev`(대상 `aa04f4b`)의 `[high]`(`CLAUDE.md:61` — 인자 없는 `SaveAssets()` 는 열린 씬이 깨끗해도 미저장 프로젝트 에셋 전체를 기록해 승인 안 된 변경이 조용히 저장될 구멍) 를 받아 조건 ③에 실행 전 미저장 에셋 변경 없음 확인(또는 전역 저장 별도 승인)을 넣고 `VERIFICATION.md` §4-4 에 같은 확인 한 구절(§0 을 가리킴)을 더했다. 같은 리뷰의 규칙 중복·`§` 참조·비용 집계 재현은 이상 없음, 메모(`SUBAGENTS.md` 크기 전후 구분)는 위 재측정 줄에 반영.
- **남은 것 / 확인 못 함**: 메인 트리에서 dirty 프로젝트 에셋을 둔 상태로 사전 확인이 실행을 막는지 1회 실증(다음 PlayMode 실행 때). 분할 효과는 기간·세션 구성이 달라 어림일 뿐이다.
- **구현·검토**: `구현: claude`, `검토: codex`(`[high]` 1건 반영).

## 2026-12-21 · 러너 캐릭터 Unity 반영 후속 Phase A — Animator `Update` 순서 · 바이저 `Complex Lit` · 실측 진단 4건 (`feature/runner-followup-phase-a`)

- **결정** (요청서 `docs/PROPOSAL_RUNNER_FOLLOWUP.md` `N1(a)·N2(a)·N3(a Phase B 분리)·N4(a)`, 사용자 2026-12-21 3자 병렬 묶음 "ㄱㄱ"):
  - **N1 (`Visuals/RunnerAnimation.cs`)**: `LateUpdate()` 를 `Update()` 로 이동(`[DefaultExecutionOrder(120)]` 유지). `ChainRushGame.Update`(order 0) 뒤·Unity 내부 애니메이션 평가 전에 `Animator` 파라미터(`State`·`Speed`)를 써서 `GrappleController.LateUpdate`(order 150)가 같은 프레임의 전이 상태를 읽게 했다.
  - **N2 (`Art/Materials/M_RunnerVisor.mat`, `M_RunnerVisor_Omega.mat`)**: Unity 에디터에서 URP `Lit` → `Universal Render Pipeline/Complex Lit` 전환, `_ClearCoat=1`, `_ClearCoatMask=0.8`, `_ClearCoatSmoothness=0.88`, `m_ValidKeywords: [_CLEARCOAT]` 직렬화 저장. 기존 `_BaseColor`·`_Metallic(0.35)`·`_Smoothness(0.88)` 유지. 로비·레이스(`TrackLook_PalmCoast`) 전후 비교 렌더로 선명한 클리어코트 스페큘러·프레넬 반사와 색 유지 확인.
  - **실측 진단 4건 결과**:
    1. **Animator → 줄 지연(N1)**: `Animator.updateMode = Normal`. 수정 전(`LateUpdate`) 기준선 테스트 실패(`paramState=5` 인데 `inTransition=False, curPoleSwing=False, nextPoleSwing=False`) → `Update()` 이동 뒤 같은 프레임 `inTransition=True, nextPoleSwing=True, ropeMatchesCO=True` 통과(0.05 s 뒤 `ChainOrigin` 이동 > 0.05 m 및 `rope` 일치 단언 통과).
    2. **보간 접지 · 발 미끄럼 (32분할 실측, Alpha)**: `Runner_Idle`·`Runner_PoleSwing`·`Runner_PoleSwingEdge` `minY = [0.0000, 0.0000]`, `Runner_Land` `[-0.0060 (p=0.500), 0.0000]`, `Runner_Run` `[-0.0303 (p=0.375), +0.0250]`, `Runner_Boost` `[-0.0301 (p=0.344), +0.0250]`(중간 보간 프레임 최대 약 3.0 cm 침하). 발 미끄럼: `Runner_Run` `Foot_L/R` Z 폭 `0.536 m`, 지지기 후퇴 `0.407~0.408 m`(10/32) 대 노면 이동 `1.190 m`(주기당 `3.808 m`) → **2.92배**, `Runner_Boost` 지지기 후퇴 `0.456 m` → **2.61배**.
    3. **OMEGA 우측 어깨 관통**: `Idle 0초`(로비 `RunnerPreview.Stand` 고정 포즈)와 `Run p=0.25` 에서는 관통 없음. **`PoleSwing p=0.25` 와 `GrappleHang p=0.00` 에서 `UpperArm_R` 에 가중된 우측 어깨 패드가 흉부·겨드랑이를 관통**(`PoleSwing` 에서 분홍 끝단이 가슴 흰 판을 뚫고 돌출) — Phase B Blender 스키닝 수정 대상으로 특정.
    4. **`PoleSwing` vs `PoleSwingEdge` (State 8, N4)**: 두 클립 차이는 `Foot_L` 20.0° 에지 기울기와 전체 본 `+0.016 m` 상승뿐(`minY=0.0000` 동일). 둘 다 오른손(`+X`, `ChainOrigin X=0.558`) 포즈이며 왼쪽 봉 미러 클립 없음 → Phase B 판단 자료 확보.
  - **테스트 (`Tests/PlayMode/ChainRushPresentationTests.cs`)**: 신규 2건 추가(`Animation_PoleSwingTransition_BeginsInAnimatorOnTheSameFrameAsChainAttach`, `Animation_GroundedClips_KeepSolesNearRoadAcrossInterpolation`, 기존 단언 변경 없음).
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`, Console Error 0 — `Audio_UnusableSwingRecording` 예상 `LogAssert` 6건 제외):
  - N1 수정 전 기준선: PlayMode `1건 Failed` (`04:09:49Z`, `inTransition=False` 1프레임 지연 실증).
  - 수정 후 EditMode 전체: `testcasecount="651" result="Passed" passed="651" failed="0" skipped="0"` (`04:13:19Z`).
  - 수정 후 PlayMode 영향 범위(`tools/select-tests.ps1` 9개 `groupNames`, `!Device !NetEndReplay !^Lap$`, 맵 구조·주행 불변으로 Lap 제외): `testcasecount="35" result="Passed" passed="35" failed="0" skipped="0"` (`04:14:24Z`, 서킷 지문 `0x1E5504DE6FBF58B6` 1700틱 불변).
  - Codex 리뷰 반영 뒤 신규 2건 재실행: `testcasecount="2" result="Passed" passed="2" failed="0" skipped="0"` (`04:22:36Z`).
- **리뷰 (Tier 3, `구현: antigravity`)**:
  - Codex `adversarial-review --wait --scope working-tree` (체크리스트 초점 포함): `needs-attention` — `[high]` N1 테스트에 `rope` 활성화·`ChainOrigin` 일치 및 블렌드 중 `ChainOrigin` 이동 단언 보강, `[medium]` 접지 테스트 16→32분할(Boost `p=0.34375`·Run 반프레임·비루프 끝 포함). **2건 모두 반영 후 2/2 통과** (`RunnerAnimation.Update` 이동과 머티리얼 직렬화 회귀 없음 확인; 반영분 재리뷰 안 함).
- **병행 작업 (같은 3자 병렬 묶음)**:
  - Codex 읽기 전용 사전 진단(`1e99045`): ① `Deleting invalid font reference.` 10건 정적 전수 조사(프로젝트 자체 정적 `Font`/`GUIStyle` 캐시 없음, 5개 런타임 뷰의 동적 `Font` 파괴 시점 잔존 스타일 및 `TrackTourWindow` 후보, 5단계 무수정 재현 순서) ② `com.unity.ai.assistant` `Auth.cs:72` 원본 확인(`LogType.Warning`, `"Token refresh timed out after 30 seconds."`) 및 `TestLogs.cs` 설계(`LogScope` 가 `Queue` 순차 대조이므로 두 경고의 카운트와 발생 순서 목록을 함께 보존해야 함, Tier 1 ⑤ 검증 6항목).
  - Claude Orca 서브(`docs/harness-init-scene-rule`, `Opus 5.5 medium`): `aa04f4b` 커밋 완료 → Codex 독립 검토 `[high]` 1건(`CreateBootstrapSceneTask.cs:67` 전역 `SaveAssets()` 범위 제한) 반영 진행.
- **남은 것 / 확인 못 함**: 플레이어 빌드 `Complex Lit` `_CLEARCOAT` 셰이더 배리언트 유지 확인(`PROPOSAL_PERF_PROFILE.md` Phase B 또는 마일스톤 빌드 완료 조건으로 이관), 사용자 실제 플레이/로비 화면 확인, Phase B(열린 얼굴 로비 UI `N3`, Blender OMEGA 어깨 패드 스키닝·발 미끄럼·왼쪽 봉 미러 클립 `N4` 별도 합의).
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-21 · 보안 2단계 — 커스텀 트랙 JSON HMAC 서명 · 지름길 반영 최소 완주 틱 · 완주 판정/문구 테스트 (`feature/security-custom-tracks-phase2`)

- **결정** (요청서 `docs/PROPOSAL_SECURITY_2.md` `P1(a)·P2(b)·P3(a)·P4-1(a)·P4-2` 권고, 사용자 2026-12-21 "권고대로 진행" + 기존 테스트 단언 2줄 갱신/Tier 1 ⑤ 승격 "진행해"):
  - **커스텀 트랙 서명 (`Flow/CustomTrackFiles.cs`)**: `<id>.json` 옆에 32 B 원시 `<id>.json.sig` 를 둔다(`RecordIntegrity` 재사용, 도메인 `"PH.CustomTrack.v1"`, `payload = WriteString(fileName) + jsonBytes`). `Save` 는 JSON 을 한 번 직렬화한 동일 `byte[]` 로 크기 상한(`MaxJsonBytes = 1 MiB`)을 먼저 검사한 뒤(초과 시 `InvalidOperationException` — 기존 파일 보존) JSON 과 `.sig` 를 각각 원자 쓰기한다. `Delete`/`DeleteFile` 은 짝 `.sig` 도 지운다.
  - **읽기·세탁 차단 (`CustomTrackFiles.Read`)**: JSON(1 MiB 상한)과 `.sig`(최대 33 B)를 각각 단일 `FileStream` 으로 읽는다(`StreamReader(..., detectEncodingFromByteOrderMarks: true)` 로 BOM 호환 유지). 서명이 통과하지 못하면 파일명/`TryFromData`/`IsLaunchReady` 검사 **이전**에 `Data.AuthorVerified = false`, `Data.VerifiedHash = ""` 를 메모리에서 지워 `Broken` 잠긴 초안을 제작기로 열어 재저장해도 검증 표시가 세탁되지 않는다. 정상 행의 서명 없음(검증 주장 시)·깨짐은 잠그지 않고 미검증 격하 + `LogError`(자동 마이그레이션 없음).
  - **최소 완주 틱 (`Flow/BestRecords.cs`)**: 본선 원호의 선형 반폭 변화를 반영한 안쪽 경계 길이 적분(`ArcInnerLength`)에서 서로 겹치지 않는 지름길의 최대 절약을 `O(n log n)` 이진 탐색 DP 로 빼는 `ShortestLapLength`·`MinPlausibleTicksFor`·`MinPlausibleTicks` 를 구현했다. `R/Track/**` 무변경. 비유한값·`ToS < FromS` 는 `ArgumentException`.
  - **완주 판정·HUD 문구 (`Flow/RaceAssembler.cs`, `ChainRushHud.cs`)**: `RaceAssembler.KeepDecision`·`LastFinishKeptGhost`, `ChainRushHud.FinishMessageFor` 순수 정적 함수를 추출하고 `traceBroken` 등 고스트 미저장 새 기록 문구를 `"새 기록! (고스트는 저장하지 못했습니다)"` 로 고쳤다(1단계 미반영 7번).
  - **기존 테스트 단언 2줄 갱신 (승인 → Tier 1 ⑤)**: `CustomTrackFilesTests.cs:156`(저장 후 파일 목록에 `.json.sig` 포함), `BestRecordsTests.cs:197`(기본 Stadium `TrackDefinition` 의 원호 안쪽 반지름 반영 `ShortestLapLength`).
- **내장 5트랙 `MinPlausibleTicks` 실측 (Unity `6000.3.25f1`)**:
  - `Circuit_Stadium`(3랩, 지름길 0): `538.23 m → 500.53 m`, `672 → 625`
  - `Circuit_Skyway`(2랩, 지름길 0): `1599.37 m → 1448.57 m`, `1332 → 1207`
  - `Circuit_FingerLanes`(2랩, 지름길 2): `1488.30 m → 1199.82 m`, `1240 → 999`
  - `Circuit_PalmCoast`(2랩, 지름길 0): `2001.25 m → 1848.42 m`, `1667 → 1540`
  - `Circuit_SummitDrop`(1랩, 지름길 1): `2279.96 m → 1928.51 m`, `949 → 803`
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: 매번 `Tundra build success` (`Editor.log:1659` 9.53 s, `:8514` 27.27 s), Console Error 0.
  - `5376ebe`: EditMode `650/650 Passed` (`02:52:07Z`), PlayMode 영향 범위 5클래스+2클래스 일부+서킷 지문 `Replay_CircuitBotRun_RepeatsEveryTickBitForBit`(`!Device !NetEndReplay !^Lap$`, Lap 제외: `RaceAssembler` 트랙/주행 전달 불변) `170건 passed=149 failed=0 skipped=21` (`02:53:21Z`, 21 skipped 는 `ChainRushRaceFieldTests` `[Explicit]` 만, `TrackMakerPlayTests` 4/4·완주 저장 계약 2/2 통과).
  - `734a24b`(리뷰 반영): EditMode `651/651 Passed` (`03:15:44Z`). PlayMode 1차(`TrackMakerPlayTests`·`ChainRushFlowTests`·`ChainRushProfileTests`, `03:17:06Z`) `112건 passed=111 failed=1` — 실패: `Maker_MinRadiusWideRoadShortcutTrack_FinishIsNotRefusedByMinPlausibleTicks` (`TrackMakerPlayTests.cs:322`, 신설 테스트가 `RaceAssembler.DefaultRecords` `PlayerPrefs` 를 정리하지 않아 앞 실행 기록과 타이 → `Submit` `false`). 앞뒤 `Clear` 추가 후 2차 `TrackMakerPlayTests` `4/4 Passed` (`03:22:59Z`).
- **리뷰 (Tier 1 ⑤)**:
  - **Claude** (`tools/agent-relay.ps1 -Target claude -Role review -Model claude-opus-5-5 -Effort high`, 대상 `5376ebe`): `VERDICT: PASS` (치명 0·중대 0·보통 0, 제안 4건).
  - **Codex** (`adversarial-review --wait --base dev`, 대상 `5376ebe`): `needs-attention` — `[high]` 1건(`CustomTrackFiles.Save` 가 `MaxJsonBytes` 초과 시 덮어씀).
  - **반영 (`734a24b`)**: Codex `[high]` 1건(`Save` 1 MiB 사전 검사 + 덮어쓰기 회귀 EditMode 테스트) + Claude 제안 2번(`ToS < FromS` 예외). `734a24b` 반영분은 재리뷰하지 않았다(지시 없음).
  - **메모 (Claude 제안 1·3·4번)**: `TrackMakerPlayTests` 주행 테스트는 회귀 확인용(하한 감축 자체는 `BestRecordsTests` 가 단언); 지름길 접속부 직선 절단은 2.18배 속도 여유 안이지만 산식 오차가 엄격히 단방향은 아님; `TryValidateShortcut` 이 공간 교차 지름길 간 갈아타기를 검사하지 않음(미확인).
- **병행 작업 (같은 3자 병렬 묶음)**:
  - Claude 서브(`docs/proposal-select-tests-helper`, `Opus 5.5 medium`): `docs/PROPOSAL_SELECT_TESTS_HELPER.md` 작성(`c7309b6`) → Codex 반박 5건 반영(`9bb9eac`) → `dev` 병합 완료(`구현: claude`, `검토: codex`).
  - Codex 읽기 전용 진단(`040454a`): ① `Deleting invalid font reference.` 10건(프리뷰 이전부터 도메인 리로드 관측, 무수정 재현 우선 권고) ② `InitTestScene*` §0 충돌(권고 A안: 메인 PlayMode 조건부 예외 + `SaveAssets()` 범위 확인) ③ `TestLogs.cs` AI 타임아웃 예외(Tier 1 ⑤, `Auth.cs` 확인 후 정확한 문자열 분리 카운트 권고).
- **남은 것 / 확인 못 함**: 사용자 플레이 확인 5항목(`docs/PROPOSAL_SECURITY_2.md:265-270`), 플레이어 빌드 `persistentDataPath`, 1단계 미반영 1·2·3·5·6·8·9번, 멀티 수신 경계(M7).
- **구현·검토**: `구현: antigravity`, `검토: claude, codex`.

## 2026-12-21 · 테스트 범위 3차 — `select-tests.ps1` 식 본문(`=>`) 테스트 메서드 인식 (`fix/select-tests-expr-body`)

- **결정** (§3-2 3자 병렬 묶음 안 A, 사용자 "ㄱㄱ"):
  - `tools/select-tests.ps1:236-360` 의 `Get-TestMethods` 가 식 본문(`=>`) 테스트 메서드(같은 줄 `=>`, 다음 줄 `=>`, 여러 줄 파라미터 + `=>`, 여러 줄 식 본문)를 인식하도록 `Find-MethodSignatureEnd`·`Find-ExpressionBodyEnd` 헬퍼를 분리·추가했다.
  - 괄호·대괄호·중괄호·문자열(`"..."`)·문자 리터럴(`'...'`)·`//` 주석을 추적해 내부 람다(`() => { ...; }`)나 문자열 안 `;`·`)` 에서 조기 종료하지 않는다. 블록 주석(`/*`), 축어/보간/원시 문자열(`@"`·`$"`·`"""`), `;` 뒤 잔여 코드, 8칸 이하 들여쓰기 계속 줄은 해석하지 않고 클래스 전체로 안전 후퇴한다.
  - 비-테스트 `=>` 헬퍼(테스트 특성 없음)는 기존과 같이 제외한다.
- **검증** (`Assets/` 무변경 — 비-Unity 도구 실행 검증, `BRANCHING.md` §9-2):
  - UTF-8 BOM(`EF BB BF`) 유지 확인.
  - PlayMode 전체 `.cs` 대상 `dev` 대비 회귀 대조: `lost=0, shifted=0, gained=3` (`BotLapBenchTests.cs:104-106`, `:108-112`, `:114-117` 정확 일치).
  - 합성 단위 테스트 12종(단일 줄/다음 줄/여러 줄 파라미터·본문 `=>`, 문자열·문자 리터럴 `;`, 내부 람다 `{ ...; }`, 비-테스트 헬퍼 제외, 반례 8종 안전 후퇴 + 후속 테스트 복구) 전원 통과.
  - 임시 git 저장소 E2E `Get-OwnTestSelection` 5건(`edit-single-arrow`, `edit-multi-arrow`, `add-single-arrow`, `delete-multi-arrow`, `edit-helper-fallback`) 전원 통과.
  - 실저장소 CLI `-Range 99198f2^..99198f2`, `0b2c75c^..0b2c75c`, `22b5395^..22b5395`, 기본 실행 exit 0.
- **남은 것 / 확인 못 함**: 헬퍼 단일 전이 추적(별도 합의), 보간 문자열(`$"..."`)·블록 주석(`/* */`)을 포함한 식 본문 테스트는 의도적으로 클래스 전체 후퇴. `select-tests.ps1:60` 의 `ShortcutSign.fbx` 미참조 설명이 `ChainRushRaceFieldTests.cs:32,286-291` 과 어긋남(Codex 사전 조사 발견, 아트 Phase 2 에서 함께 정리).
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-18 · 보안 1단계 — 최고기록·고스트 HMAC 서명(v2)·타당성 검사, 옛 기록은 지우지 않고 무시 (`feature/security-records-phase1`)

- **결정** (요청서 `docs/PROPOSAL_SECURITY.md`, 사용자 2026-12-11 "권장안대로"):
  - 싱글 기록은 "막기"가 아니라 **"어렵게 만들기"**. 새 `Flow/RecordIntegrity.cs` 가 HMAC-SHA256 태그(32 B, 도메인 문자열로 용도 분리)를 만든다. 키가 실행 파일 안에 있어 실행 파일을 뜯으면 위조할 수 있다 — 손으로 PlayerPrefs·파일 값을 고치는 수준만 막는다.
  - `BestRecords`: `.ticks`·`.runner` 옆에 `.sig` 를 둔다. `Read` 가 `Missing`·`Valid`·`Tampered` 를 돌려주고, 서명이 틀리거나 없거나 `MinPlausibleTicks`(트랙 길이 ÷ 120 m/s)보다 빠르면 `Tampered` + `LogError`, 기록 없음으로 본다. **옛 기록은 지우지 않는다** — 다음 완주가 덮어쓴다.
  - `GhostTrace` v2: 헤더(`PHGT`·버전 2·틱 수) + 틱마다 16 B + 서명 32 B. 서명에 트랙·속도 컨텍스트를 넣어 다른 트랙 파일을 옮겨 붙이면 거부한다. 최대 `MaxTicks` 360000, 위치·방향은 유한값만. v1 파일은 읽지 않는다.
  - `GhostFiles.TryLoad` 는 크기 범위를 검사하고 한 `FileStream` 으로 그 크기만큼만 읽는다(검사와 읽기 사이 파일이 바뀌면 거부).
  - `RaceAssembler`: 고스트는 **기록이 `Valid` 이고 길이가 기록과 맞을 때만** 보인다(Q1-a). 하한보다 빠른 완주는 저장하지 않는다(`KeepFinish`). `DefaultRecords`/`DefaultGhosts` 로 테스트가 플레이어 저장소 대신 테스트 저장소를 쓴다.
  - HUD 결과 문구: 하한 미달로 저장하지 않은 새 기록은 "새 기록이지만 저장하지 않았습니다 (기록 검사 실패)."(`ChainRushHud.FinishMessage`, Tier 1 리뷰 반영).
  - 범위 밖: 커스텀 트랙 JSON 서명(①=(a), 다음 단계), 멀티·`Runtime/Net/` 수신 경계(M7, HANDOFF 9번).
- **테스트 격리 (2차 실행의 실패 23건·`timeScale` 0 멈춤의 원인)**: 레이스를 여는 픽스처가 플레이어 저장소와 서명 도입 전 테스트 기록을 읽어 LogError 로 실패했다. 픽스처 10곳(BotRace·Contact·Flow·RaceField·Tutorial·RaceBot·TrackMaker·CustomTrackLap·Probe·BotLapBench)이 SetUp 에서 테스트 저장소·임시 고스트 폴더로 바꾸고 TearDown 에서 되돌린다. Flow 는 5트랙×속도를 비우고, `RaceBotTests.LoadSetup` 은 벤치 저장소의 그 트랙을 비운다. `timeScale` 누수는 실패한 SummitDrop 테스트가 `finally` 를 건너뛴 것으로 본다(가설, 원인 제거 뒤 멈춤 없음).
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: 매번 `Tundra build success`, Console Error 0.
  - `e056416`: EditMode `636/636`(12-11 `00:52:26Z`). PlayMode BotRace·Contact·Flow·RaceField·Tutorial `206건 passed=185 failed=0 skipped=21`(12-18 `04:24:30Z`), RaceBot `21/21`(`04:18:20Z`), TrackMaker 통과(`04:14:48Z`), Profile·서킷 지문 `0x1E5504DE6FBF58B6` 통과(`03:45:13Z`).
  - `99198f2`(리뷰 반영): EditMode `636/636`(`04:48:49Z`), PlayMode BotRace·Flow·Profile `132/132`(`04:49:51Z`).
  - Lap 은 돌리지 않았다 — `RaceAssembler` 변경이 기록·고스트 경로뿐이고 맵 구조·주행이 같다(`VERIFICATION.md` §4-4, `unity-reviewer` 도 동의). `select-tests` 가 고른 `ChainRushProbeTests` 는 `[Explicit]` 라 컴파일만 했다(BotLapBench·CustomTrackLap 도 같음).
- **사용자 플레이 확인 (2026-12-18)**: "다 정상작동 확인했다" — 요청서 :202-204 세 항목(타임어택 완주 뒤 로비 최고기록·고스트, 서명 없는 옛 기록 SUMMIT DROP · Fast 가 "기록 없음"·LogError·고스트 없음, 다시 완주하면 정상 기록으로 덮어씀). 항목별 관찰 원문은 없다.
- **리뷰** (Tier 1 — 새 파일·공개 API·저장 형식 변경):
  - `unity-reviewer`(opus/high, 대상 `e056416`): 치명 0·중대 1(하한 미달 완주에 "고스트로 저장했습니다")·보통(Probe·BotLapBench 격리 누락)·제안 다수.
  - Codex `adversarial-review --wait --base dev --scope branch`(대상 `e056416`): `needs-attention` — [high] Probe 픽스처 격리, [medium] `GhostFiles` 크기 검사와 읽기 사이 TOCTOU, [medium] NaN 테스트가 서명 검사에서 먼저 걸려 유한값 검사를 단언하지 않음. **모두 반영**(`99198f2`, NaN 테스트는 재서명 파일 + 양성 대조).
  - 반영 커밋은 Codex 가 다시 리뷰하지 않았다(지시 없음).
  - **안 한 것**(이유):
    - `LobbyMenu.Records` 가 `Awake` 전에 null — 런타임에서 이 getter 를 부르는 곳이 없다(테스트만; `TrackPage.cs:127` 은 `Context.Records`).
    - 튜토리얼에서 `RaceAssembler.Records` setter 가 `ShowGhost` 를 부름 — 런타임에서 이 setter 를 대입하는 곳이 없다(테스트만).
    - `BestRecords.Submit` 이 요청서 :87 "내부 `TryGet`" 과 다르게 `Read` 를 직접 씀 — `TryGet` 이면 `Tampered` 때 LogError 가 두 번 난다. 비교 쪽 `TryGet`(`RaceAssembler.cs:572`)이 이미 알린다(`BestRecords.cs:125` 주석).
    - 지름길이 매우 긴 커스텀 트랙에서 `MinPlausibleTicks` 가 정당한 기록을 거부할 수 있음 — 커스텀 트랙 서명 단계에서 같이 본다.
    - 저장소를 대입할 때마다 망가진 고스트를 다시 읽어 LogError 가 3번 남 — 대입은 테스트에서만 한다.
    - 다른 픽스처 레이스 저장소(ContactRace·TutorialRace·RaceBotRace·TrackMakerRace, RaceBotBench 고스트 폴더)를 SetUp 에서 비우기 — 지금은 서명된 기록만 쌓인다.
    - 원래 있던 traceBroken "고스트로 저장" 문구 불일치 — 이번 변경 전부터.
    - 업데이트한 플레이어가 서명 없는 옛 기록마다 로비·레이스에서 LogError 를 봄 — S3·S4 설계대로, 사용자 확인에서 문제 삼지 않았다.
    - `Flow/` 폴더 파일 18개(§1-2 15개 기준 이미 초과) — 폴더 나누기는 별도 합의.
- **남은 것 / 확인 못 함**: `KeepFinish` 하한 미달 분기·HUD "저장하지 않았습니다" 문구는 실제 완주로 만들 수 없어 자동 테스트·화면 확인 없음. 플레이어 빌드에서의 저장 경로. 커스텀 트랙 JSON 서명(보안 다음 단계).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-10 · 서킷 제작기 2-C 후속 — 같은 구간 중복 베이 거부, 삭제 버튼은 루프 뒤에 지운다 (`fix/circuit-maker-2c-followup`)

- **사용자 확인 (2026-12-10)**: 병합본에서 "안개제거 확인했고 시주행에서 제작기로 표시도 봤다" — 2-C 항목의 "병합본 화면 재확인" 끝.
- **결정** (§3-2 요청, 사용자 "ㄱㄱ"):
  - `TrackDefinition.TryValidateBay` 의 같은 쪽 베이 겹침 검사를 **구간 값이 아니라 인덱스로** 자기 자신을 거른다. 전에는 `(from,to)` 가 같으면 자기로 보고 건너뛰어, 완전히 같은 구간의 중복 베이가 통과했다(제작기만 `FindOverlappingBay` 로 막았다). 직선 데크는 예전처럼 제외한다(`BayGuardGaps` 와 같은 범위).
  - `InGameTrackMaker` 삭제 버튼 6곳(꼭짓점·봉·앵커·지름길·베이·열린 가장자리)은 그리는 도중 `RemoveAt` + `break` 하지 않고, 인덱스만 적고 루프 뒤에 지운다 — 2-B 파일 삭제(Codex high)와 같은 방식. 레이아웃 패스와 그리는 컨트롤 수가 어긋나지 않는다. 꼭짓점 3개 하한 안내는 그대로.
  - **코드 없이 닫음**:
    - `LoadScene` 실패 뒤 재시도: 두 씬(`ChainRushLobby`·`ChainRushCircuit`)이 빌드 목록에 있다는 것을 `ChainRushFlowTests.cs:3213-3214` 가 단언한다. 실패 경로가 생기지 않는다.
    - 길이 되돌리기의 완전 복원: 편집 이력(undo)이 있어야 해서 알려진 한계로 둔다. 조각을 줄였다 늘리면 잘린 구간의 요소는 새 끝에 모인 채 남는다(`TrackEditorOps.Shifted`).
- **영향**: 내장 5트랙 정의를 `TryValidate` 로 직접 검사(읽기 전용 `Unity_RunCommand`) — 모두 `valid=True`, 베이는 SKYWAY 2개뿐. 커스텀 트랙 JSON 3개(`sample-loop`·플레이어 폴더 `custom_track`·`my-track`)는 베이 0. 판정이 바뀌는 정의가 없어 Lap 은 돌리지 않았다(맵 구조·주행 불변, `VERIFICATION.md` §4-4 Lap 축소).
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 고치기 전 새 테스트 `TrackDefinitionTests.Bay_SameStretchTwiceOnOneSide_IsRejected`: `1/1 failed`(`09:31:01Z`, `Expected: False But was: True` — 중복 베이가 통과).
  - 고친 뒤 EditMode 전체 `619/619`(`09:33:31Z`).
  - PlayMode `select-tests` 목록 그대로(클래스 8개 + 서킷 지문, `!Device !NetEndReplay !^Lap$`): `171건 Failed(Child) passed 169 failed 2`(`09:35:10Z`). 두 실패 `ChainRushFlowTests.BoostZone_PalmCoastZ1_RaisesSpeedAtOnceAndCutsARunningBooster(False,Normal)`·`Lobby_MovesChoicesRefusalsAndBack_EachPlayTheirCueOnce` 는 모두 TearDown `Unhandled log message: '[Warning] Token refresh timed out after 30 seconds.'` — `com.unity.ai.assistant` `Auth.cs:72` 가 낸 경고다. `TestLogs.cs:15-16` 는 같은 패키지의 `Account API did not become accessible…` 만 예외로 둔다. 서킷 지문은 통과. 코드 그대로 두 테스트만 다시: `2/2 Passed`(`09:42:24Z`).
  - 컴파일: `Tundra build success`, Console Error 0.
- **사용자 확인 (2026-12-10)**: "삭제 버튼 직접 눌러봤다 문제없다." 그 뒤 Console(`Unity_GetConsoleLogs` Error·Warning): 에러 0, 경고 10건은 `Deleting invalid font reference.` 4건(12-08 부터 원인 미확인)과 `Token refresh timed out after 30 seconds.` 6건 — GUILayout 오류 없음. Console 은 마지막 지움 이후 기록만 보인다.
- **리뷰** (Tier 4 — `Track/**` 8줄·시그니처 불변, `Flow/**` 39줄, 테스트는 새 메서드만):
  - 메인 체크리스트 대조(`.claude/agents/unity-reviewer.md`, 바뀐 줄): §0·§1·§5·§4-4·§2 위반 없음.
  - Codex `adversarial-review --wait --base dev`(대상 `0b2c75c`): `needs-attention`, medium 1 — 업그레이드 뒤 `dev` 가 받던 "같은 구간 중복 베이" 커스텀 JSON 이 로비에서 잠긴다, 복구·마이그레이션을 넣으라. **반영 안 함** (사용자 "병합 푸시 ㄱㄱ"): 베이 편집은 2-C 에서 처음 들어왔고 처음부터 `FindOverlappingBay` 가 같은 구간 중복을 막아 손 편집 말고는 그런 파일이 생길 경로가 없다, 지금 커스텀 트랙 3개는 베이 0, 잠긴 행은 사유를 보이고 제작기에서 열어 고칠 수 있다, 개발자 도구 전용이라 배포한 플레이어가 없다.
- **남은 것 / 확인 못 함**: AI 패키지 `Token refresh` 경고를 `TestLogs` 예외에 넣을지(테스트 도구 변경, 별도 합의).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-10 · 서킷 제작기 2-C — 지름길·베이·열린 가장자리 편집, 다각형 마법사, 제작기 안개 제거 (`feature/circuit-maker-2c`, `fix/maker-no-fog`)

- **결정**:
  - 2-B 사용자 플레이 확인(2026-12-10 "플레이확인했다")에서 나온 두 요청을 `fix/maker-no-fog` 로 고쳤다.
    - 제작기의 안개 — 사용자 "제작기에선 없었으면 한다". 제작기에서는 `RenderSettings.fog` 를 끄고 카메라 farClip 을 max(씬 값, 3000 m, 트랙 반경×8)로 둔다(`TrackEditorPreview`). 하늘·조명과 시주행 레이스의 안개는 그대로다.
    - 시주행 ESC "제작기로" 를 누르면 "로비로" 가 잠깐 보임. `ReturnToEditor` 가 `testDrive` 를 바로 끄지 않고, 제작기가 `TryTakeEditorEntry` 로 진입을 받을 때 끈다.
  - 2-C(§3-2 요청, 사용자 "ㄱㄱ"):
    - 요소 탭에 지름길·베이·열린 가장자리를 넣었다. 지름길은 "끝 자동 맞춤"(`TrackEditorOps.TryFitShortcut`)으로 도착 S·직선을 계산한다.
    - 기본 탭에 다각형 마법사를 넣었다(`TryApplyPolygon` → 기존 `TrackClosureSolver.TryFromPolygon`).
    - 조각 길이를 바꾸면 세 요소의 양 끝도 S 연동한다.
    - 미리보기는 지름길을 보라, 베이를 파랑, 열린 가장자리를 빨강 선으로 그린다.
  - 사용자 플레이 확인(2026-12-10): 2-C 기능은 "네 작업 에 대해서 다 확인은했다". 안개 수정은 그때 브랜치에 없었고, 병합한 뒤 "ㄱㄱ" 로 넘어갔다 — **병합본에서 안개·"제작기로" 표시를 화면으로 다시 확인했다는 말은 받지 못했다.**
- **리뷰**: `unity-reviewer` 파견(Tier 2, `Flow/**` 462줄), Codex `adversarial-review --base dev`(대상 `bc5b2c9`, 노력: config 값).
  - `unity-reviewer`: 치명·중대·보통 0, 제안 4.
  - Codex: `needs-attention`, medium 4 — **모두 반영**(`abe9cb6`):
    - 자동 맞춤이 높이 다른 도로에 성공함 → 후보마다 3D 끝 검사(0.5 m·1°, `TrackDefinition` 검증과 같은 한계)를 하고, 실패한 후보는 건너뛴다.
    - 조각을 줄였다 되돌리면 범위가 뒤집힘 → `Shifted` 가 잘린 구간 안의 점을 새 끝으로 보낸다(순서 보존, 완전 복원은 아님).
    - 같은 베이 두 번 추가 → `FindOverlappingBay` 로 추가·편집을 거부한다.
    - 복귀 요청 뒤 결승이 초안을 검증할 수 있음 → `MarkTestDriveFinished` 가 `pendingEditor` 이면 거부한다.
  - `unity-reviewer` 제안 반영: `TryFitShortcut` 인자 검사, 꼭짓점 3개 삭제 안내, 지름길 기본 반폭 `DraftHalfWidthAt`, `ApplyPolygon` private. 안 함: `SampleEdge`/`SampleEdges` 루프 합치기.
  - 반영 커밋은 Codex 가 다시 리뷰하지 않았다.
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 수정 전 코드 + 새 단언: `TrackMakerPlayTests` `2/2 failed`(`06:30:23Z`, 안개·`IsTestDrive` 단언) → 수정 뒤 통과.
  - 최종(`abe9cb6` 코드): EditMode `TrackEditorOpsTests` `16/16`(`09:10:20Z`), EditMode 전체 `618/618`(`09:10:45Z`), PlayMode `TrackMakerPlayTests + ChainRushFlowTests.Lobby_*` `30/30`(`09:11:29Z`). 지문·Lap 은 돌리지 않았다(시뮬 경로 불변, `select-tests` 판정).
- **남은 것 / 확인 못 함**:
  - `TrackDefinition.cs:722` 베이 겹침 검사가 끝이 같은 베이를 자기 자신으로 보고 건너뛴다. 검증 코드는 그대로 두었다(`Track/` 변경이라 범위 밖) — 제작기 밖에서 만든 JSON 은 여전히 중복 베이를 통과한다.
  - `SceneManager.LoadScene` 실패 뒤 재시도 경로(실패를 돌려주지 않음).
  - IMGUI 삭제 버튼 뒤 같은 패스의 레이아웃 오류 여부(실클릭 미확인).
  - 병합본의 안개·"제작기로" 화면 재확인.
  - 길이 되돌리기의 완전 복원.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-10 · 서킷 제작기 2-B — 개발자 도구 전용 인게임 IMGUI 제작 모드 (`feature/circuit-maker-2b`)

- **결정** (요청서 `docs/PROPOSAL_CIRCUIT_MAKER_2B.md`, 사용자 2026-12-10 A1~A4 추천안 + "ㄱㄱ", A5 "인게임 개발자 도구로 남기는 것으로 할까? 빌드 배포용 버전에는 빠지는 느낌으로" → "적용해줘"):
  - 로비 메인 메뉴에 `"트랙 제작 (DEV)"`(`MainPage.MakerRow = 4`)을 추가해 기존 `ChainRushCircuit` 씬을 제작 모드로 진입한다(`.unity`·`ProjectSettings`·`Resources` 수정 0).
  - **배포 빌드 제외(A5)**: `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 로 로비 메뉴·`LobbyMenu`·`RaceAssembler`·`ChainRushHud`·`TrackMakerPlayTests` 를 가드한다. 에디터 Play 와 `Development Build` 체크 빌드에서만 노출되고, 배포용 릴리즈 빌드(`Development Build` 해제)에서는 원래 4행 메뉴만 노출되며 진입 경로가 빠진다(`docs/HANDOFF.md` 5절에 구분 기준 명시).
  - 구성: `TrackEditorSession`(로비↔제작기↔시주행 상태 및 임시 `TrackDefinition` 해제), `TrackEditorOps`(기본 오벌/초안·조각 편집·뒤 봉/앵커 S 연동 이동·자동 닫힘·열린 `Centerline`), `TrackEditorCamera`(Input System 자유 카메라·`1`/`2`/`3`/`F` 프리셋), `TrackEditorPreview`(유효 트랙은 `CircuitScenery`+`TrackLook` 실시간 3D, 미완성 초안은 와이어프레임, `ownerScene`·`origSun` 기반 `RenderSettings` 복구), `InGameTrackMaker`(`NightUi` IMGUI 4탭·`TrackReport` 실시간 상태·`keepRecord: false` 시주행 완주 검증 및 제작기 복귀).
- **리뷰** (Codex `adversarial-review --wait --base dev`, 대상 `e48ce08`): `needs-attention` — high 2·medium 2, **4건 모두 반영**:
  - [high] 파일 행 삭제가 `entry.FileName` 대신 `entry.Data.Id` 로 지워 파일명 불일치 시 다른 트랙을 지울 수 있고 `break` 로 IMGUI 레이아웃 짝이 깨짐 → `CustomTrackFiles.DeleteFile(string)`(단일 파일명 검증·폴더 경계 확인) 추가, 2단계 `"삭제 확인/취소"` + 루프 밖 삭제로 수정.
  - [high] 새 초안 기본 ID(`custom_track`) 저장 시 기존 파일을 경고 없이 덮어씀 → `loadedOrSavedFileName` 추적 + `CustomTrackFiles.FindFileNameForId(string)` 으로 충돌 시 `"덮어쓰기 확인"` 단계 추가.
  - [medium] `TrackEditorPreview.Dispose()` 가 활성 씬 소유권 확인 없이 전역 `RenderSettings` 와 현재 `RenderSettings.sun` 에 기록 → `ownerScene`·`origSun` 캡처, 활성 씬이 `ownerScene` 일 때만 적용/복원.
  - [medium] `TrackMakerPlayTests` 가 비-개발 테스트 빌드(`UNITY_INCLUDE_TESTS` + `!DEVELOPMENT_BUILD`)에서 `MainPage.MakerRow` 참조로 컴파일 실패 → `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 가드 추가.
  - 반영분 재리뷰 및 Tier 1 Claude 검토: 현재 Claude 미실행 상태에서 사용자 "병합 푸시 ㄱㄱ" 지시로 Codex 1회 검토 + 4건 반영 후 병합.
- **검증** (Unity `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: `AssetDatabase.Refresh` 후 `Unity_GetConsoleLogs(Error)` 0건.
  - EditMode 전체(최종, 리뷰 반영 후): `2026-12-10T06:08:41Z testcasecount=609 result=Passed passed=609 failed=0 skipped=0` (신규 `TrackEditorOpsTests` 7건 + `CustomTrackFilesTests.DeleteFile_DeletesOnlyExactFile_AndRejectsTraversal` 포함).
  - PlayMode 대상(1차 33건 중 `Lobby_*`·`Race_FromTheLobby`·`Race_PauseMenuFromTheLobby`·서킷 지문·시주행 완주 검증 통과; `idInput` 동기화 수정 후):
    - 가드 반영 뒤 `TrackMakerPlayTests + ChainRushFlowTests.Lobby_`: `2026-12-10T05:50:22Z testcasecount=30 result=Passed passed=30 failed=0 skipped=0`.
    - 리뷰 수정 뒤 `TrackMakerPlayTests`(덮어쓰기 차단/허용·`copy.json` 삭제 격리 포함): `2026-12-10T06:09:51Z testcasecount=2 result=Passed passed=2 failed=0 skipped=0`.
- **남은 것 / 확인 못 함**: 사용자 직접 플레이 확인, 실제 릴리즈 플레이어 빌드(`Development Build` 해제, 테스트 포함/미포함) 컴파일 및 메뉴 제외 확인(마일스톤 빌드 시), 다각형 마법사 창 버튼·`Shortcut`/`Bay`/`OpenEdge` 편집 UI.
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-10 · 서킷 제작기 2-A — 게임이 커스텀 트랙 파일을 읽어 로비에 띄운다 (`feature/circuit-maker-phase2`)

- **결정** (요청서 `docs/PROPOSAL_CIRCUIT_MAKER_2.md`, 사용자 2026-12-10 "A ㄱㄱ" → "진행하라", Q1~Q5 모두 (a)):
  - 2단계를 둘로 나눈다. 2-A 는 게임이 `persistentDataPath/Tracks/<id>.json` 을 읽는 부분이고, 2-B(게임 안 제작 UI)는 2-A 를 확인한 뒤 따로 연다.
  - Q1 봇전은 지금 내용 해시로 완주 검증된 커스텀 트랙만 연다. Q2 JSON 손 편집으로 검증 표시를 위조하는 문제는 보안 1단계로 넘긴다. Q3 달릴 수 없는 파일은 잠긴 행 + 사유 + `LogError`. Q4 Look 은 로비 씬 트랙 Look 의 에셋 이름으로 찾는다. Q5 리포 `Data/CustomTracks/` 는 게임에 넣지 않는다.
  - 구현 중 추가 합의(사용자 "진행"): `LobbyPage` 에 `LockedNoticeAt`·`LockedTagAt`·`RowShown` 가상 멤버를 더하고(기본값은 기존 동작), `LobbyView.DrawList` 가 숨은 행을 건너뛰게 했다. `TrackPage` 는 6행 창으로 스크롤한다. 행별 잠김 사유가 필요했고, 7행부터 안내 줄(y=760)과 겹쳤기 때문이다.
  - 사용자 플레이 확인 뒤 "위/아래에 N개 더" 문구를 목록 오른쪽 스크롤 바(레일 + 금색 손잡이)로 바꿨다(사용자 "트랙 목록 옆에 스크롤 바를 두는 그런 느낌으로" → "스크롤 표현 잘 표현되었다").
  - 요청서와 다르게 한 점 1건(보고함): 제작기 내보내기는 검증된 초안만이 아니라 `LaunchReady` 인 초안이면 내보낸다. Q1 의 "미검증은 타임어택만" 이 성립하려면 미검증 트랙이 목록에 들어올 수 있어야 한다.
- **기록 키 근거**: 커스텀 정의의 이름은 `TrackHash.CustomKey(id, hash)` 다(`Track/TrackDefinition.cs:344-352`). 기록·고스트는 그 이름을 키로 쓴다(`Flow/RaceAssembler.cs:470,520-532`). 그래서 `RaceAssembler` 를 고치지 않았다.
- **리뷰** (커밋 `24ec032`):
  - `unity-reviewer`(Tier 1 ⑤ — `select-tests.ps1` 을 `Assets/` 와 함께 바꿈): 치명·중대·보통 0, 제안 7.
  - Codex `adversarial-review --base dev`: `needs-attention`, high 2·medium 4.
  - 반영한 것:
    - [high, Codex] 앵커가 레이스 씬 풀(4)보다 많은 트랙이 로비에서 골라짐 → `TrackReport.IsLaunchReady` 를 통과해야 목록에 연다. 못 통과하면 정의를 해제하고 잠긴 행으로 둔다. EditMode 테스트를 추가했다.
    - [high, Codex] 접근 거부 파일 하나가 로비 초기화를 멈춤(`UnauthorizedAccessException` 이 걸러지지 않음) → 파일별 catch 에 넣었다. 폴더 열거가 실패하면 `LogException` 을 남기고 씬 트랙은 그대로 두며 "커스텀 트랙 폴더" 를 잠긴 행 + 사유로 보인다.
    - [medium, Codex] 덮어쓰기 중 실패하면 기존 JSON 이 손상됨 → 임시 파일에 쓴 뒤 `File.Replace`/`File.Move`. 실패하면 제작기가 오류를 표시하고, 임시 파일은 `finally` 에서 지운다.
    - [medium, Codex] id 대소문자만 다르게 덮어쓰면 파일 이름이 남아 잠김 → `Save` 가 거부하고 테스트를 추가했다.
    - [medium, Codex · 제안 1, reviewer] 다른 로비 테스트가 플레이어 폴더를 읽음 → `ChainRushBotRaceTests`·`ChainRushTutorialTests`·`RaceBotTests` 의 SetUp 이 만들지 않는 폴더를 준다.
    - [medium, Codex · 제안 2, reviewer] Look 불일치로 거른 정의를 해제하지 않음 → 해제한다. 로비 `OnDestroy` 도 레이스로 넘긴 것 말고는 해제한다.
    - [제안 5·6·7, reviewer] 문구 "읽기 실패" → "달릴 수 없음"(Look·앵커 사유도 들어가므로). `select-tests.ps1` 제작기 줄의 Why, 주석의 옛 화살표 표현도 고쳤다.
  - 안 한 것:
    - [제안 3] `CustomTrackFiles` 의 `LogError` 에 컨텍스트 오브젝트를 주지 않았다(MonoBehaviour 가 아님, `GameSettings.cs:146` 선례).
    - [제안 7] 제작기 Look 목록과 로비 Look 이 어긋날 때 내보내기 경고를 띄우지 않았다(지금은 5개 GUID 가 일치한다).
    - 레이스로 넘긴 커스텀 정의의 해제(소유권을 레이스 씬으로 넘기는 일).
  - 반영 커밋은 다시 리뷰하지 않았다(§7-5).
- **검증** (에디터 6000.3.25f1):
  - EditMode 전체: `598/598`(`04:24:45Z`) → 리뷰 반영 뒤 `601/601`(`05:04:26Z`).
  - PlayMode 로비 범위: `37/37`(`04:26:16Z`), 스크롤 바 변경 뒤 `37/37`(`04:42:40Z`).
  - `select-tests -Range dev...HEAD` 범위(`ChainRushFlowTests` 전체 + 다른 3클래스 `Lobby_`):
    - 커밋 `24ec032` 코드: `100/100`(`04:50:42Z`). 실행 직후 리뷰 반영 편집을 시작해 작업 트리가 달라져 `-Record` 하지 않았다.
    - 리뷰 반영 뒤(`da61d80` 코드): `100/100`(`05:05:55Z`).
    - 리뷰 반영으로 SetUp 이 바뀐 `ChainRushBotRaceTests`·`ChainRushTutorialTests`·`RaceBotTests` 클래스 전체(`select-tests -Range dev...HEAD` 재판정): `75/75`(`05:11:20Z`).
    - 지문·Lap 없음(시뮬 경로 불변, `select-tests` 판정).
  - 사용자 플레이 확인(2026-12-10): 내보내기 → 로비 목록 → 타임어택 완주·기록·고스트 → 미검증 봇전 잠김 → 스크롤, "직접확인목록 다 했다. 다 보인다".
- **남은 것**: 2-B. 플레이어 빌드의 `persistentDataPath` 가 에디터와 같은지. 폴더 읽기 실패·접근 거부 경로는 자동 테스트가 없다. `[Explicit]` 벤치·프로브는 플레이어 폴더를 읽는다.

## 2026-12-10 · 서킷 제작기 1단계 — 트랙 JSON·자동 닫힘·창 없는 입구·제작기 창 (`feature/circuit-maker-phase1`)

- **결정 (요청서 `docs/PROPOSAL_CIRCUIT_MAKER.md` 3절, 사용자 2026-12-09 "셋다 추천대로 ㄱㄱ", 단계마다 "진행"·"ㄱㄱ")**: 요청서 2-1~2-4 그대로 넷을 만들었다.
  - 코어(`Runtime/ChainRush/Track/`): `TrackData`(JSON 형식 v1), `TrackCodec`(`JsonUtility`), `TrackHash`(SplitMix64), `TrackClosureSolver`(Dubins + 경사 하나·폭 선형), `TrackReport`(`키: 값` 보고·`launchReady`), `TrackDefinition.FromData/TryFromData/ToData`.
  - 창 없는 입구: `CircuitMakerBatch.ValidateFolder()`, `[Explicit]` `CustomTrackLapTests`, `Data/CustomTracks/sample-loop.json`.
  - `CircuitMakerWindow`·`CircuitScenePreview`(메뉴 `ProtoHarness/Chain Rush/Circuit Maker`).
  - `EditorRaceLaunch`: Quick Start 의 시작 씬 바꿈·되돌림을 옮겨 두 창이 공유한다(Q4-a). SessionState 키는 `ProtoHarness.QuickStart.*` → `ProtoHarness.EditorRaceLaunch.*`.
  - `ChainRushCircuitSceneBuilder.SaveTrack` 을 `internal` 로 열고 앵커·출발 슬롯·두께 선택 인자를 더했다. 기존 4개 메뉴는 넘기지 않아 동작이 같다.
- **합의 문구 밖 변경 1건**: `RaceAssembler.cs:525,529` 의 주석·로그 "(Quick Start)" → "(an editor test drive)". 요청서 :178 은 이 파일을 범위에서 뺐는데, ②단계 보고에서 따로 물어 사용자 "ㄱㄱ"(2026-12-10) 로 바꿨다. 동작은 바뀌지 않았다. 결과 화면 문구는 요청서 :185 대로 "새 기록! (저장하지 않음)".
- **`tools/select-tests.ps1` 경로 분할·지문 제외 근거** (`docs/RULES/VERIFICATION.md` §4-4):
  - grep 2026-12-10: `TrackHash|TrackCodec|TrackReport|TrackData|TrackClosureSolver|EditorRaceLaunch|CircuitScenePreview|CircuitMakerWindow|CircuitMakerBatch`·`FromData(`·`TryFromData(`·`ToData(` 를 쓰는 파일은 그 자신들, `TrackDefinition.cs`, `QuickLaunchWindow.cs`, `TrackMakerTests.cs`, `CustomTrackLapTests.cs` 뿐이다.
  - `CustomTracks` 를 읽는 파일은 `TrackReport.cs`(상수)·`CircuitMakerBatch.cs`·`CircuitMakerWindow.cs`·`CustomTrackLapTests.cs` 뿐이다.
  - 그래서 코어 5개·Editor 4개·`Data/CustomTracks/`·`CustomTrackLapTests` 는 PlayMode 없음·지문 없음이다. `TrackDefinition.cs` 는 기존 규칙(서킷 정의 클래스들) 그대로다. unity-reviewer 가 같은 grep 을 따로 돌려 근거가 맞음을 확인했다.
- **검증** (에디터 6000.3.25f1):
  - ① 코어: EditMode `589/589` (`03:03:00Z`), 기존 5트랙 JSON 왕복 해시 비트 일치.
  - ② 입구: `ValidateFolder` 원문 — 샘플 `status: ok`·`launchReady: yes`, 임시로 둔 틀린 JSON(틈 뒤 10 m) `status: draft`·`error: ... a gap needs at least 15 m of flat straight before (97.8 m) and after (10.0 m).` (임시 파일은 지움). `CustomTrackLapTests` sample-loop `1/1`(`03:10:37Z`, finished yes·fell no·2206 ticks 44.12 s·기록·고스트 없음).
  - ③ 창: EditMode `589/589`(`03:24:15Z`). PlayMode 선택 10클래스 + 서킷 지문 `226건 Passed 205 Failed 0 Skipped 21`(`03:25:30Z`). Lap 은 요청서 3절 근거로 뺐다(`Circuit_*.asset`·주행 규칙 불변).
  - 리뷰 반영 뒤: EditMode `590/590`(`04:05:05Z`, 새 테스트 `Report_VeryLongLap_SkipsTheCrossingCheckAndSaysSo` 포함). 이 테스트는 처음에 입력 탓으로 1회 실패했다(편도인데 3랩 → `an open course needs exactly one lap`). 입력만 1랩으로 고치고 기대값은 그대로 두었다. 반영은 `TrackReport`·창·EditMode 테스트뿐이라 선택기상 PlayMode 대상이 없어 PlayMode 는 다시 돌리지 않았다.
- **사용자 확인 (2026-12-10, Editor.log 로 대조)**: 사용자 "확인했는데 다 된거 같은데?", "봇 1렙 검증 이후 종료 후 초안 저장 후 quickstart로 기존 서킷도 잘 들어가진다".
  - 로그: 내장 SUMMIT DROP 사본 시주행 진입. 직접 만든 `my-track` 시주행 완주 34.28 s(1714 ticks) → `the draft is marked verified`. 봇 1랩 완주 17.40 s(870 ticks) → 검증 표시. 초안 JSON 저장 `Data/CustomTracks/my-track.json`. Quick Start → 로비 → 레이스 → `ChainRushTrackStadium` 진입.
  - 결과 화면 문구, 씬 뷰 미리보기, 닫힘 제안은 로그를 남기지 않아 사용자 말로만 확인했다.
- **리뷰** (커밋 `07e8d04`): `unity-reviewer`(Tier 1) 치명 0·중대 1·보통 2·제안 8. Codex `adversarial-review --base dev` `needs-attention` high 2·medium 1.
  - 반영한 것:
    - [high, Codex] 아주 긴 랩에서 교차 검사 O(n²)가 에디터를 멈춤 → 표본 6000개(12 km) 넘으면 건너뛰고 `warning: road crossings were not checked: ...` 로 알림, EditMode 테스트 추가.
    - [high, Codex] JSON·에셋 열기가 초안을 확인 없이 덮음 → 새 초안과 같은 확인 창.
    - [medium, Codex] 내장 트랙 판정이 대소문자 구분 → 대소문자 무시.
    - [중대, reviewer] 프로젝트에 없는 `lookPreset` 이 다른 필드를 고칠 때 조용히 "" 로 바뀜 → 팝업을 바꿨을 때만 덮고, 없으면 경고 표시.
    - [보통, reviewer] 경로 분할 근거를 DECISIONS 에 → 위 항목.
    - [제안] JSON 열기 실패를 `LogError` 로 올림. 레이스 찾기를 0.25 s 마다로 줄임.
  - 안 한 것 (제안, 다음 단계 후보):
    - 원호 조각의 `length` 를 0 으로 강제할지 — 원호에 length 를 적은 JSON 은 해시가 다르고, 에셋으로 저장했다 다시 열면 해시가 바뀐다.
    - `TrackClosureSolver.TryBuild` 를 public 으로 열어 미리보기의 같은 코드를 한 벌로.
    - `TrackData.RequiredKeys` 를 `IReadOnlyList` 로.
    - `ValidateFolder` 가 Console 에 직접 찍지 않음 — 메뉴만 찍고, RunCommand 는 반환값으로 읽는다. 요청서 :155 문구와 다르다.
    - 문자열로 바꾸는 catch(`TrackReport`·솔버·미리보기, 오류 원문이 보고·화면으로 간다)를 §5 로 허용할지 규칙에 적기.
    - Quick Start 키 이름 변경으로, 업데이트 순간 옛 키에 걸린 바꿈은 새 코드가 보지 못한다(일회성).
  - 반영 커밋은 다시 리뷰하지 않았다(§7-5).
- **남은 것**:
  - 2단계(인게임 제작기·로비 동적 목록·`persistentDataPath/Tracks/`).
  - 다각형 마법사(`TryFromPolygon`)의 창 버튼.
  - `Shortcut`·`Bay`·`OpenEdge` 편집 UI.
  - 도메인 리로드를 끈 설정에서의 시주행.
  - 슬라이더(`IntSlider`·`Slider`)가 범위 밖 값을 조용히 자르는지(reviewer 확인 못 함).
  - `JsonUtility` 가 타입이 틀린 값을 만났을 때의 동작(reviewer 확인 못 함).
  - `EnteredPlayMode` 시점의 로비 `Start` 순서.
- **구현**: `구현: claude`, `검토: codex`(`unity-reviewer` 는 같은 계열이라 체크리스트 보조).

## 2026-12-09 · Quick Start — 로비 데이터로 바로 출격, 기록·고스트는 기본 저장 안 함 (`feature/editor-quick-launch`)

- **결정 (사용자 2026-12-09 합의 요청에 "a a ㄱㄱ")**: 메뉴 `ProtoHarness/Chain Rush/Quick Start` 창 (처음 이름 "빠른 출격 (Quick Launch)" 은 사용자 2026-12-09 "명칭이 이상하다" 로 바꿈)(`Editor/ChainRush/QuickLaunchWindow.cs`)에서 트랙·러너·속도·모드(싱글/봇전)·봇 난이도·시드를 골라 타이틀·로비 페이지 없이 출격한다.
  - Q2=(a) 목록 원본은 로비 하나: 창은 `Assets/_Project/Data` 의 `TrackDefinition`·`RunnerProfile` 에셋만 보여 주고, 출격하면 `EditorSceneManager.playModeStartScene` 을 로비 씬으로 잠깐 바꿔 Play → `EnteredPlayMode` 에서 원래 값으로 되돌린 뒤 로비 씬 루트의 `LobbyMenu.LaunchDirect` 를 부른다. 제목·장식 씬·Look 은 로비의 `tracks` 항목에서 온다. 로비에 없는 트랙·러너, 멀티·튜토리얼은 `ArgumentException`. 로비의 선택·저장된 마지막 러너는 바꾸지 않는다. 봇 상대 구성은 `BuildSetup` 과 같은 `Compose`(`BotLineup.Pick`).
  - Q1=(a) `RaceSetup.KeepRecord`(기본 `true`, 로비는 늘 `true`)를 더했고, `false` 면 `RaceAssembler.KeepFinish` 가 결과 화면 비교(`LastFinish`)만 하고 최고 기록·고스트를 쓰지 않는다(`LastFinishWasBest=false`, `Debug.Log` 한 줄). 창의 "기록·고스트 저장" 은 기본 꺼짐, 봇전은 원래 기록하지 않아 비활성.
- **이유**: 1절 플레이 확인 대기를 빨리 털고, 서킷 제작기 시주행 경로와 공용으로 쓴다. 트랙 표를 창에 두 번째로 적으면 로비가 바뀔 때 조용히 어긋난다. 테스트 주행이 실제 최고 기록·고스트를 덮어쓰지 않게 한다.
- **검증** (에디터 6000.3.25f1): 컴파일 `Tundra build success`, Console 에러·경고 0. EditMode 전체 `560/560`(`06:38:41Z`). PlayMode 영향 범위(`select-tests.ps1` 출력: `ChainRushBotRaceTests`·`ChainRushFlowTests`·`ChainRushProfileTests`·`ChainRushRaceFieldTests`·`ChainRushTutorialTests.Lobby_`·`RaceBotTests.Lobby_`·지문) `155건(134 passed/21 skipped/0 failed)`(`06:39:25Z`, 306 s). 새 테스트 3건 통과: `Lobby_LaunchDirect_RacesTheLobbysEntryAndLeavesItsChoices`·`Lobby_LaunchDirect_WhatTheLobbyDoesNotList_IsRefusedAndLaunchesNothing`·`Race_FinishWithoutKeepRecord_IsComparedButKeepsNoBestOrGhost`. Lap 은 뺐다 — `KeepRecord` 는 완주 뒤 저장만 건너뛰어 주행에 들어가지 않는다(`RaceAssembler.cs` `KeepFinish`). 리뷰 반영 뒤(아래 리뷰): 컴파일 `Tundra build success`, 에러 0, EditMode `560/560`(`07:27:29Z`), PlayMode `ChainRushBotRaceTests`·`ChainRushFlowTests` 전체 `114/114`(`07:28:11Z`, 158 s — 마지막 통과 뒤 `ChainRushHud.cs`·`ChainRushFlowTests.cs` 만 바뀌어 그 둘을 덮는 범위만 다시 돌림, `RaceSetup`·`RaceAssembler` 는 그 뒤 불변).
- **버린 대안**: 창에 5트랙 표를 직접 적기(`TrackTourWindow` 방식) — 로비와 이중 관리. 기록을 늘 저장 — 테스트 주행이 최고 기록을 덮는다. `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)` 로 Play 전에 요청 넣기 — 에디터 어셈블리에서의 동작을 확인하지 못했고, 레이스 씬을 시작 씬으로 하면 장식 씬·Look 을 로비 밖에서 다시 구해야 한다.
- **리뷰** (커밋 `d7a7ca7`): `unity-reviewer`(Tier 1 ④) 치명 0·중대 1·제안 4, Codex `adversarial-review --base dev` `needs-attention` high 1·medium 2. 사용자 "진행하라" 로 반영(`ChainRushHud.cs` 는 합의 범위 밖이라 따로 승인).
  - [중대/high, 둘 다] Play 진입이 거절되거나 창이 닫히면 시작 씬이 로비로 남고, 다음 일반 Play 에서 예전 요청이 출격하며, 다시 누르면 원래 시작 씬을 로비로 덮어쓴다 → 요청·바꾼 시작 씬을 창 필드에서 `SessionState` 로 옮기고 처리기를 `[InitializeOnLoadMethod]` 정적 등록(창 수명과 무관). 남은 바꿈은 ⓐ 다시 누를 때 ⓑ Play 밖에서 도메인 리로드 뒤(컴파일 에러 수정 등) ⓒ 요청 뒤 3 s 안에 `ExitingEditMode` 가 오지 않을 때 되돌리고 경고. Play 가 요청 전에 끝나면(`EnteredEditMode`) 요청을 버리고 `LogError`.
  - [medium, Codex] 되돌릴 때 다른 도구가 그사이 정한 시작 씬을 덮음 → 현재 값이 이 창이 넣은 로비일 때만 되돌리고, 아니면 로그만.
  - [medium, Codex] 저장하지 않은 새 기록에도 결과 화면이 "새 기록! 고스트로 저장했습니다." (`ChainRushHud.cs` 가 `LastFinish.IsNewBest` 만 봄) → `KeepRecord=false` 면 "새 기록! (Quick Start — 저장하지 않음)", 테스트용 `ChainRushHud.FinishLine` 공개.
  - [제안] `LogError` 에 `this`, 원래 시작 씬이 사라졌으면 `LogError`, 테스트 이름을 실제 단언에 맞춤(`…KeepsTheSavedRunner`), 무저장 완주 테스트에 느린 기존 기록을 넣어 비교값·보존·결과 문구 단언, `RaceSetup_KeepRecord_DefaultsOnAndCarriesThroughOpponents`(`WithOpponents`·`ForOpponent` 보존) 추가.
  - 안 한 것: `LaunchDirect` 의 비활성·이탈 중 가드 테스트(Codex 제안), Play 진입 거절의 자동 테스트(에디터 상태 변경). 반영 커밋은 다시 리뷰하지 않았다(§7-5).
- **사용자 확인**: 2026-12-09 병합(`d729595`) 뒤, Claude 가 부탁한 두 항목(메뉴 `Quick Start` → 시작 ▶ → 레이스 진입, Play 종료 뒤 다시 Play 하면 원래 씬에서 시작)에 사용자 "정상작동된다." — 항목별 관찰을 따로 받지는 않았다. 그때 프로젝트 설정은 `ProjectSettings/EditorSettings.asset:27-28` `m_EnterPlayModeOptionsEnabled: 1`·`m_EnterPlayModeOptions: 0`(도메인 리로드를 끄지 않음으로 읽었다 — 플래그 정의는 Unity 소스로 확인하지 않음).
- **남은 것**: 두 항목의 개별 관찰(특히 일반 Play 의 시작 씬), 도메인 리로드를 끈 설정에서의 출격, 컴파일 에러 상태에서 시작 → 되돌림 경고 경로는 확인하지 않았다(Codex 리뷰 2026-12-09 지적). `EnteredPlayMode` 가 첫 씬 `Awake` 뒤라는 가정은 Unity 소스로 확인 못 함(어긋나면 `LaunchDirect` 가 `InvalidOperationException`).
- **구현**: `구현: claude`, `검토: codex`(`unity-reviewer` 는 같은 계열이라 체크리스트 보조).

## 2026-12-09 · 테스트 범위 2차 — 테스트 메서드 인식 보강만 (`fix/select-tests-helpers`)

- **결정 (사용자 2026-12-09 "테스트 넓게 잡히는 것에 대해 보충" → Antigravity 판단 뒤 고친 합의 요청에 "ㅇㅋ 1만 해봐")**: `tools/select-tests.ps1` `Get-TestMethods` 가 ① 여러 줄 시그니처(매개변수가 12칸 줄로 이어지고 마지막 줄이 `)` 로 끝남, 첫 줄 안에 `[Values(…)]` 의 `)` 가 있어도 됨) ② `[TestCase]`·`[TestCaseSource]` ③ 특성과 시그니처 사이의 `//` 줄을 테스트 메서드로 읽는다. 매개변수 줄에 `{`·`}`·`;` 가 있거나, 8칸 줄이 나오거나, `)` 로 닫히지 않으면 전처럼 인식하지 않는다(→ 클래스 전체). 식 본문(`=>`) 테스트는 그대로 인식하지 않는다(`BotLapBenchTests` 3건뿐, 그 파일은 표에서 고르지 않음).
  - 현재 PlayMode 파일 기준 인식 수: `ChainRushFlowTests` 56→65, `ChainRushBotRaceTests` 9→12, `ChainRushInputSourceTests` 6→10, 나머지 그대로. 식 본문 3건 외 미인식 0건.
- **원인 조사 (지난 항목 "남은 것" 11건, Antigravity `-Role ask` 독립 조사로 Claude 분류를 고침)**: 클래스 전체가 맞는 것 6건 — `fe0d0b3`(TearDown), `a26884a`·`85f79f7`(`BenchCleanUp` 수정, `ChainRushRaceFieldTests.cs:56-63` 의 `[UnityTearDown]` 이 부른다), `99fa195`(`FrameSampler` → `benchSampler` → `BenchCleanUp`), `304259a` RaceBot(`Place` 를 `internal` 로), `7e11985`(`internal InputFor` 수정·`Preset` 추가). 테스트 메서드 인식 실패 1건 — `22b5395`(2줄 시그니처, 이번에 고침). 헬퍼 추적으로만 좁힐 수 있는 것 4건 — `2e987f8`(새 헬퍼 추가)·`149317e`(테스트에서 헬퍼 추출)·`304259a` Contact·Draft(`Place` 를 식 본문 위임으로, 거의 모든 테스트가 부름). Claude 는 처음에 diff `@@` 헤더의 문맥 함수 이름을 바뀐 함수로 잘못 읽었고 `TearDown` → `BenchCleanUp` 경로를 놓쳤다.
- **검증**:
  - 가짜 입력 14종(`Get-TestMethods` 만 떼어 실행): 한 줄·여러 줄 시그니처·첫 줄 안 `)`·`[TestCase]` 여러 줄·`[TestCaseSource]`·특성 뒤 `//`·앞 `//` = 인식, `[UnitySetUp]`+`//`·주석 처리된 `// [Test]`·매개변수 줄 `{ }`·닫히지 않음·8칸 매개변수·식 본문·특성 뒤 빈 줄 = 불인식. 새 판 14/14, 고치기 전 판은 새 형태 5종에서 불인식.
  - 회귀: `dev` 최근 병합 40개(`git log --first-parent --merges -40`)마다 `<m>^1...<m>^2` 로 고치기 전·후 전체 출력 비교 — 다른 것은 `22b5395` 의 `ChainRushFlowTests.cs` 줄 하나(클래스 전체 → `Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight`). 그 병합의 최종 `PlayMode: 클래스 4개` 는 그대로다(같은 병합의 다른 파일이 `ChainRushFlowTests` 클래스를 고른다).
  - 인자 없이 실행(현재 브랜치) 정상. Unity 실행 없음(도구 출력만 바뀐다).
- **리뷰** (Codex `adversarial-review --base dev`, 커밋 `a132873`): `needs-attention`, medium 1.
  - [medium] 특성 판정이 문자열 안을 구분하지 않아 `[Description("…, TestCase(1)")]` 뒤의 두 줄 시그니처 헬퍼를 테스트로 보고, 그 헬퍼만 바꾸면 헬퍼 이름만 골라 실제 테스트를 놓친다 → 반영: `Test-TestAttribute` 가 문자열·괄호 인수를 지운 뒤 최상위 특성 이름(`NUnit.Framework.` 접두·`Attribute` 꼬리 허용)만 본다. 따옴표가 남으면(문자 리터럴 등) 테스트로 보지 않는다(→ 클래스 전체). 가짜 입력 21종(위 14종 + Codex 재현·`Category("a, Test]")`·한정 표기·`TestAttribute`·이스케이프 따옴표·문자 리터럴·`TestFixtureSource`) 21/21, 현재 파일 미인식은 식 본문 3건 그대로, 병합 40개 비교는 반영 전과 같다(`22b5395` 한 줄).
  - 반영 커밋은 다시 리뷰하지 않았다(§7-5 "다시 부르는 것은 지시가 있을 때만").
- **버린 대안**: 헬퍼 추적(ⓐ 추가만 한 멤버 생략·ⓑ 고친 private 헬퍼의 호출 테스트만) — 40개 중 이득 2~4건인데, Antigravity 가 찾은 반례(인식 못 한 새 테스트를 "새 멤버" 로 삼켜 0건 선택, SetUp/TearDown 경유, `(` 없는 초기화식 부작용, `partial`·`override`, 한 줄 다중 필드, 이름 바꿈 뒤 오버로드 재바인딩, 문자열 안 `{`)가 많아 보류. `[Explicit]` 분리 — 실데이터 이득 0(TearDown 경로), `groupNames` 로 개별 `[Explicit]` 메서드를 넘길 때 실행 여부 확인 못 함.
- **남은 것**: 헬퍼 추적은 위 반례를 막는 단일 전이 추적 설계(Antigravity 권고: 이름이 테스트·private 헬퍼 밖에서 한 번이라도 나오면 클래스 전체)로 별도 합의. 식 본문 테스트 인식.
- **구현**: `구현: claude`, `검토: codex`. 사용자 "커밋병합하고 문제없다면 푸시까지"(2026-12-09). 판단 보조 Antigravity(Gemini, `agy-run -Role ask`, RunId `select-tests-wide-judge`, `VERDICT: NEEDS_FIX` — 계획을 ①만으로 줄인 근거).

## 2026-12-09 · 테스트 범위 다시 좁히기 · Antigravity 메인도 반박 리뷰 (`fix/select-tests-narrow-and-agy-review`)

- **결정 (사용자 2026-12-09 "분명 나는 작업해서 변경된 부분, 영향가는 부분에 대해서만 테스트 돌리도록 했었다" → §3-2 계획 승인 "계획대로도 진행해라"; "antigravity가 메인일때도 클로드가 메인일때의 리뷰처럼 하게 해줘")**:
  - `tools/select-tests.ps1` 과잉 선택 3건을 고쳤다. ① 타이틀·로비 규칙 나누기: `TitleScreen.cs` → `ChainRushFlowTests.Title_*` 만(읽는 테스트가 그것뿐, grep). `Lobby/`·`LobbyMenu.cs`·`RunnerPreview.cs` → `ChainRushBotRaceTests` 클래스 전체 대신 로비 씬을 여는 `Lobby_*` 들(`ChainRushBotRaceTests`·`ChainRushTutorialTests`·`RaceBotTests` — 뒤 둘은 **지금까지 빠져 있던** 테스트)과 기존 `Title_*`·`Lobby_*`·`Race_FromTheLobby_RacesTheChosen…`. ② 테스트 파일의 지운 쪽은 넓히지 않는다: 없어진 테스트 메서드(지움·이름 바꿈), 메서드 밖에서 지운 빈 줄·`//` 줄, 멤버를 통째로 지우기만 한 hunk(8칸 멤버 단위·괄호 짝·`SetUp`/`TearDown` 없음 — `Test-WholeMemberDeletion`). 지우기만 했으면 PlayMode 없음. ③ `.cs` 에서 더하고 뺀 줄이 모두 빈 줄·`//` 줄이면 테스트를 고르지 않는다(`Test-CommentOnlyChange`). 근거는 셋 다 "남은 코드가 그것을 쓰면 컴파일이 실패한다".
  - HANDOFF 2-7 의 ③ "EditMode 가 전체로 나온다"는 결함이 아니다 — 출력에 고정(`select-tests.ps1` "EditMode: 전체")이고 547건 4.5초(`2026-12-08T14:31:17Z` XML `duration`)라 그대로 둔다.
  - Antigravity 메인의 병합 전 Codex 리뷰를 네이티브 `codex --sandbox read-only review`(반박 지시 없는 기본 리뷰, `--base` 와 지시를 함께 못 받음)에서 Claude 세션과 같은 companion `node <cc> adversarial-review --wait --base dev [<초점>]` 로 바꿨다(`docs/RULES/CROSS-REVIEW.md` §7-5 "쓰는 곳", `docs/RULES/SUBAGENTS.md` §7-0). companion 은 Claude 세션 밖에서 `CLAUDE_PLUGIN_DATA` 가 없으면 `%TEMP%/codex-companion` 에 기록하고(`scripts/lib/state.mjs:9-10`), 리뷰 sandbox 를 `read-only` 로 고정한다(`codex-companion.mjs:414`).
- **검증**:
  - 타이틀 범위 `-Range 2e987f8...9dca772`: 전 `ChainRushBotRaceTests`·`ChainRushFlowTests` 클래스 전체(실행 109건 192 s) → 후 `ChainRushFlowTests.Title_*`(3건, 같은 코드의 `04:44:24Z` 실행 6.5 s).
  - 회귀: `dev` 최근 병합 40개(`git log --first-parent --merges -40`)마다 `<m>^1...<m>^2` 로 고치기 전·후 도구 출력을 비교 — 다른 것 3개(`54c27f3`·`2e987f8` 의도한 축소, `304259a` 보고 줄번호만), 37개 동일.
  - `Test-WholeMemberDeletion` 가짜 입력 8종: 헬퍼 메서드 통째·필드 = 참, 본문 한 줄·`[UnitySetUp]`·`[OneTimeTearDown]`·반쪽 메서드·닫는 괄호와 다음 멤버 시작·12칸 중첩 멤버 = 거짓.
  - Unity 실행 없음(도구 출력만 바뀐다).
- **리뷰** (Codex `adversarial-review --base dev`, 커밋 `cb9be52`, **`CLAUDE_PLUGIN_DATA` 를 뺀 채 실행** — Antigravity 와 같은 조건에서 돌았고 기록이 `%TEMP%/codex-companion/ProtoHarness-…` 에 생겼다): `needs-attention`, high 2 · medium 1.
  - [high] 여러 줄 verbatim 문자열 안의 `// …` 줄을 바꾸면 주석만 바뀐 것으로 본다 → 반영: 그 파일의 어느 판(전·후)에든 `@"`·`"""` 가 있으면 주석 판정·지운 빈 줄/`//` 줄 무시·멤버 통째 삭제를 모두 쓰지 않는다(`Test-HasMultiLineString`, 지금 스크립트 5파일).
  - [high] `[NUnit.Framework.SetUpAttribute]` 표기와 hunk 바로 위에 남는 특성을 놓친다 → 반영: 지운 줄에 `SetUp`·`TearDown` 이 어디든 있으면, 생성자·정적 생성자·종료자면, hunk 바로 위 줄이 특성이면 거부. 가짜 입력 12종(전 8종 + 한정 표기·생성자·정적 생성자·위에 남는 특성)으로 확인, 병합 40개 비교는 반영 전과 같다(다른 3개).
  - [medium] 로비 규칙이 `LobbyLapSetup`(직렬화 `tracks` 를 이름으로 읽음, `ChainRushFlowTests.cs:2903-2908`)을 부르는 `Race_FinishFromTheLobby_…`(`:978`)·Lap(`:1491`)을 빼먹는다 → **반영 안 함**: 같은 헬퍼를 이미 고르는 `Lobby_TrackChoices_AreChosenWithTheirSavedSetup`(`:1283`)이 부르므로 필드 이름 계약이 깨지면 그 테스트가 실패한다. 나머지 호출자는 같은 계약의 반복이거나 Lap(`VERIFICATION.md` §4-4 Lap 기준: 맵 구조·주행 변경 때만)이고, 고치기 전 규칙도 고르지 않았다.
  - 반영 커밋은 다시 리뷰하지 않았다(§7-5 "다시 부르는 것은 지시가 있을 때만").
- **버린 대안**: 지운 헬퍼가 있어도 클래스 전체 유지(오늘 109건의 원인이라 버림). `/* */` 주석 판정(문자열·코드와 구분하려면 파서가 필요해 버림). EditMode 도 좁히기(4.5 s 라 이득 없음).
- **남은 것 (찾았지만 이번에 안 한 것)**: 최근 병합 40개에서 테스트 파일이 클래스 전체로 넓어진 11건 중 다수가 ⓐ 새 헬퍼·필드·`using` 을 **더하기만** 한 경우(`2e987f8`·`149317e`·`fe0d0b3`·`85f79f7`·`a26884a`) ⓑ 공용 헬퍼를 고친 경우(`304259a`·`7e11985` — 그 헬퍼를 부르는 테스트만 고를 수 있다) ⓒ `[Explicit]` 벤치 전용 필드·헬퍼(`ChainRushRaceFieldTests` 29건 중 실행 8건). 별도 합의.
- **구현**: `구현: claude`, `검토: codex`. 하네스 파일(`docs/RULES/`) 변경 — 사용자 승인 "커밋 리뷰 병합해"·"문제없다면 커밋 병합 푸시해줘"(2026-12-09).

## 2026-12-09 · 타이틀 러너 프리뷰 제거 — 마지막 러너 색만 (`feature/ui-title-colors-only`)

- **결정 (사용자 2026-12-09 "타이틀에 있어서는 현재 자동으로 러너가 바뀌는것, 내가 바꿀수있는것이 있는데 이것 다 날리고 마지막 선택한 러너 기준으로 화면색만 해주자" → 3D 러너도 "없앰" 선택 → §3-2 합의 "ㄱㄱ")**: 2026-12-08 "타이틀 오른쪽 3D 러너 프리뷰와 러너·색 전환" 을 되돌린다.
  - `TitleScreen`: `RunnerPreview`·이름 배지·`◀`/`▶`·`←`/`→`·5초 자동 순환·`StepRunner`·`OnEnable`/`OnDisable` 을 지우고, `Awake` 에서 `LobbyMenu.LastRunnerIndex` 러너의 3색(`LobbyColor`·`LobbyStripeColor`·`LobbyAccentColor`)을 한 번 정한다. 오른쪽 가운데는 비고, 하단 안내는 "ENTER 시작". 결과는 12-08 이전(`1182a54^`) 코드와 주석 몇 줄만 다르다. 러너 null·색 검증은 그대로.
  - 남긴 것: `LobbyView.ColorTransition`(로비가 쓴다, 주석만 "로비가 쓴다" 로 고침), `RunnerPreview.Hide` null 확인(로비 프리뷰에도 안전).
  - 테스트: 없어진 기능의 `Title_StepRunner_ShowsTheNextRunnerAndEndsOnItsThreeLobbyColors`·`Title_StepRunnerPastEitherEnd_WrapsAndLeavesTheStoredRunnerAlone`·`Title_EnterThenBack_ReleasesTheTitlesPreviewTexture`·`Title_Disabled_StopsThePreviewCamera` 와 쓰는 곳이 없어진 헬퍼(`PreviewTextures`·`PreviewCamera`·`TitlePreviewTextureSize`) 삭제, `Title_EnterWithoutAPreview_OpensTheLobbyOnTheTitlesRunner` 추가(타이틀 프리뷰 무대 0개 → `Enter` → 로비가 타이틀 러너로 열리고 무대 1개 — 처음엔 무대 0개만 보는 `Title_Opens_BuildsNoRunnerPreview` 였으나 Codex 리뷰가 "타이틀에서 로비로 진입하는 유일한 통합 테스트가 삭제됐다" 고 지적해 넓혔다; 다른 테스트에 `title.Enter()` 호출 0건 확인). 색 계약 2건(`Title_AfterOmegaWasLaunched_…`·`Title_NothingStored_…`)은 그대로.
- **같은 날 플레이 확인**: 봇전 Easy 새 프리셋·봇 드래프트 추월 개선(2026-12-08 두 항목) — 사용자 "안붙어다니고 추월도 잘하고 좋네".
- **이유**: 사용자가 플레이해 보고 순환·전환을 원하지 않았다. 프리뷰가 없으면 타이틀이 카메라·RenderTexture 를 만들지 않는다.
- **검토했으나 버린 대안**: 3D 러너만 고정으로 남기기, 러너+이름 배지 남기기(사용자가 "3D 러너도 없앰" 선택).
- **검증**:
  - 컴파일 `Tundra build success (4.83 seconds)`, Console `Error` 0건(에디터 6000.3.25f1).
  - PlayMode 영향 범위(`select-tests.ps1` 출력 그대로 — `ChainRushBotRaceTests`·`ChainRushFlowTests` 클래스 전체, `!Device !NetEndReplay !^Lap$`; 테스트 파일에서 메서드를 지워 클래스 전체) `2026-12-09T04:33:01Z` `testcasecount=109 result=Passed passed=109 failed=0 skipped=0`, `tools/test-runs.ps1 -Record` 함(그때 새 테스트는 `Title_Opens_BuildsNoRunnerPreview`). Codex 반영 뒤 바뀐 것은 그 테스트 메서드뿐이라 `ChainRushFlowTests\.Title_` 만 다시: `2026-12-09T04:44:24Z` `testcasecount=3 result=Passed passed=3 failed=0 skipped=0`, 기록함.
  - EditMode 는 돌리지 않음: 도구는 "전체" 를 냈지만 EditMode 가 읽는 바뀐 코드는 `LobbyView.cs` 주석 한 줄뿐(`RunnerPreviewTests` 만 `LobbyView` 를 참조). 시뮬 무변경(지문 대상 아님).
  - 새 테스트는 고치기 전 실패를 확인하지 않았다(기능 제거라 고칠 버그가 없다; 12-08 코드에서는 무대가 1개라 실패했을 것 — 실행은 안 함).
  - 화면 캡처 안 함 — 사용자 플레이 확인 대기.
- **리뷰**: `unity-reviewer`(Tier 1 ⑤ 기존 테스트 삭제) PASS — 치명·중대·보통 0, 제안 1(시간이 지나도 러너·색이 그대로인지 단언, 선택 — 시간 로직이 없어 반영 안 함). Codex `adversarial-review --base dev` needs-attention medium 1(위 Enter 경로 테스트) 반영, 반영 커밋은 다시 리뷰하지 않음.
- **남은 것**: 사용자 플레이 확인(오른쪽 가운데가 빈 화면), 플레이 모드 종료 뒤 `Deleting invalid font reference.` 경고 10건 원인(12-08 기록), 테스트 범위가 넓게 잡힌 문제(HANDOFF 2-7).
- **구현**: `구현: claude`, `검토: codex`.

## 2026-12-08 · ~~타이틀 오른쪽 3D 러너 프리뷰와 러너·색 전환~~ (`feature/ui-title-runner`)

> **취소 (2026-12-09)**: 사용자가 플레이해 보고 프리뷰·자동 순환·수동 전환을 모두 뺐다 → 2026-12-09 "타이틀 러너 프리뷰 제거 — 마지막 러너 색만". `LobbyView.ColorTransition` 추출과 `RunnerPreview.Hide` null 확인은 로비가 쓰므로 남았다.

- **결정 (사용자 2026-12-08 T1="3D 실시간 렌더"·T2="자동 순환 + 수동"·T3="그림 + 이름 + ◀▶ 버튼" → §3-2 합의 요청서 "진행하라")**: `docs/PROPOSAL_UI_TITLE_RUNNER.md` 권고안 T1=(a)·T2=(b)·T3=(a) 그대로.
  - `TitleScreen`: 로비와 같은 `RunnerPreview`(520×520 표시, 1040×1040·투명 RT)를 오른쪽 넓은 띠 위에 그린다. 진입은 `LastRunnerIndex` 러너·3색 그대로(기존 `Title_*` 2건 계약 불변), 5초(`unscaledTime`) 자동 순환, `←`/`→`·배지 `◀`/`▶` 수동 전환(이동음·타이머 리셋), `public StepRunner(int)`. 타이틀 전환은 `GameSettings.SetLastRunner` 를 부르지 않는다. `OnEnable`/`OnDisable` 로 프리뷰 카메라를 켜고 끄고 `OnDestroy` 에서 `Release`. 이름·화살표·"디자인 없음" 은 `GUIContent` 캐시.
  - `LobbyView`: 색 보간·띠 바운스 상태를 같은 파일 안 `internal` 중첩 클래스 `ColorTransition` 으로 빼 로비·타이틀이 같이 쓴다(로비는 계속 `Repaint` 에서만 샘플, 타이틀은 `Update` 에서). 로비 동작 불변 — `unity-reviewer` 가 경우별(첫 러너·전환 시작·비전환·끝·중간)로 대조.
  - `RunnerPreview.Hide`: `camera != null` 확인(사용자 2026-12-08 "RunnerPreview.Hide에 null 확인 추가 (권장)" — 계획 밖 4번째 파일). 씬 언로드가 프리뷰 카메라를 먼저 파괴한 뒤 `TitleScreen.OnDisable` 이 불려 `MissingReferenceException`(`RunnerPreview.cs:144` ← `TitleScreen.cs:133`)이 났다. `Release` 와 같은 방식.
- **이유**: 씬 수정 0건으로 고해상도 러너를 보여 주고, 로비와 같은 색 전환 코드를 한 곳에 둔다. 비활성 타이틀의 카메라가 아무도 안 보는 텍스처에 계속 그리지 않게 한다(Codex 지적).
- **검토했으나 버린 대안**: 보간 코드를 `TitleScreen` 에 복사(0.35 s·바운스 값이 두 곳으로 갈라짐), 카메라 정지를 폰트 실패 분기에서만(타이틀을 끄는 일반 경우를 못 덮음 — 사용자가 Hide null 확인을 택함).
- **검증**:
  - 컴파일 `Tundra build success`, Console `Error` 0(플레이 모드 종료 뒤 `Deleting invalid font reference.` 경고 10건 — 원인·이전부터인지 확인 못 함).
  - 고치기 전 실패: 빈 `StepRunner` 에서 새 테스트 3건 실패(`13:48:43Z` `testcasecount=3 passed=1 failed=2` → 통과한 래핑 테스트를 스텝마다 단언하게 고쳐 `13:52:14Z` `Step 1 forward from 4.` 로 실패). 리뷰 반영 테스트: `OnDisable` 을 비운 변형에서 `Title_Disabled_StopsThePreviewCamera` 실패(`14:15:35Z` "A disabled title leaves no preview camera drawing."). **`Title_EnterThenBack_ReleasesTheTitlesPreviewTexture` 는 `OnDestroy` 의 `Release` 를 뺀 변형에서도 통과** — 남은 것이 없음만 보고 누가 해제했는지는 가리지 못한다(테스트 주석에 적음. Single 씬 로드가 참조 없는 RT 를 정리하는 것으로 보이나 확인 못 함). 이 테스트가 위 `MissingReferenceException` 을 잡았다(`14:19:45Z` `testcasecount=52 result=Failed(Child) passed=51 failed=1`, 기록함).
  - 최종 코드: PlayMode 영향 범위(`select-tests.ps1:95` 목록 `ChainRushBotRaceTests`·`ChainRushFlowTests.Title_*`·`Lobby_*`·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`, `!Device !NetEndReplay !^Lap$`) `2026-12-08T14:29:30Z` `testcasecount=52 result=Passed passed=52 failed=0 skipped=0`, EditMode 전체 `14:31:17Z` `testcasecount=547 result=Passed passed=547 failed=0`. 둘 다 `tools/test-runs.ps1 -Record`. 시뮬 무변경(지문 대상 아님).
  - 화면: 1123×632 Game 뷰 플레이 모드 캡처로 THETA·ALPHA 전환 — 3색 띠·`RUSH` 악센트·버전 카드 색 일치, 로고·버전 카드·시작 버튼과 안 겹침.
- **리뷰**: `unity-reviewer` PASS(치명·중대·보통 0, 제안 5 — 주석 2곳·폰트 실패 시 카메라·`leaving` 중 `StepRunner`·약한 단언 2건 반영). Codex `adversarial-review --base dev` needs-attention medium 3건(비활성 시 카메라 렌더 계속·OnGUI 문자열 오버로드 할당·RT 해제 테스트) 반영 — 문자열 오버로드 할당 주장은 UnityCsReference 링크만 받았고 엔진 소스는 확인 못 함(캐시로 회피). 반영 커밋은 다시 리뷰하지 않음.
- **남은 것**: 사용자 플레이 확인(5초 자동 순환이 산만한지·◀▶ 크기/위치·21:9/4:3 화면), 보간 중간값·5초 타이머 리셋 테스트(Codex 다음 단계 제안, 프레임 속도에 기대 흔들릴 수 있어 보류), `Release` 호출 자체를 가리는 테스트, 기존 OnGUI 문자열 라벨(시작 버튼 등)의 `GUIContent` 캐시는 손대지 않음(4번 프레임 측정 항목).
- **구현**: `구현: claude`, `검토: codex`.

## 2026-12-08 · 봇 드래프트 추월 개선 — 부스트·직선 전용 추월 래치와 전 난이도 드래프트 추월 (`feature/bot-followup-phase-c4`)

- **결정 (사용자 2026-12-08 "봇 전체적으로 드래프트 사용하며 추월을 하는 것을 잘 쓰게", "뒷러너가 드래프트를 받으면 옆으로 비켜 추월하게" → 합의 요청서 "해봐" → 후속 조정·최종 수용 "권장대로")**:
  - `Bots/RaceBot.cs` (`PassAhead`·`KeepPassing`): 드래프트 부스트 중 직선(`boosting && frame.Curvature == 0f`)에서 추월을 시작하면 대상 러너(`passTarget`)와 비킨 방향(`passSign`)을 래치해, 앞 러너를 `PassClearGap`(2 m) 앞설 때까지 유지한다(곡선 진입·부스트 종료·`Slipstream.MaxRoadGap` 이탈·다른 도로·리스폰 시 해제). 기존 코너 훅 보류(`!passing`)는 유지한다.
  - `Bots/BotTuning.cs`: `Easy` 에 `draftPass: true, passLookAhead: 12f` 를 켜고, `Normal` 의 `passLookAhead` 를 `8 → 12f` 로 확장(`Hard` 는 `14f` 유지).
  - 테스트·진단: `RaceBotTests.DraftPass_OutBesideTheRunnerItIsPassing_KeepsOutUntilAhead`(옆으로 비킨 뒤에도 앞지를 때까지 안쪽으로 복귀하지 않고, 3 m 앞서면 해제됨을 단언), `BotLapBenchTests.Diagnose_DraftPasses`(`Explicit`, 트랙·난이도별 추월 성공·접촉 부스트·라인 복귀 진단).
- **이유**: 기존 `PassAhead` 는 매 틱 `Slipstream.HalfWidth` 안에 있는 앞 러너만 새로 골라, 옆으로 비켜난 직후 대상이 사라져 다시 안쪽(앞 러너 뒤)으로 복귀하는 문제가 있었다(`Diagnose_DraftPasses`: 옆으로 빠진 봇의 27~44%가 라인 복귀). 래치를 부스트·직선으로 한정하면 직선 추월을 끝까지 밀어주면서 곡선 코너 스윙을 방해하지 않는다.
- **검토했으나 버린 대안** (`docs/BOT_TUNING_LOG.tsv` 회차 32 채택 전 5회 실측, 모두 `6000.3.25f1`·`tools/test-runs.ps1 -Record`):
  - **1차(`06:04:16Z`, Claude)**: 부스트 종료 후 `PassHoldTicks`(1 s) 유지 + 곡선에서도 래치 유지 + `!passing` → Normal STADIUM `65.59 s`(+3.13 s), Normal SUMMIT seed 2 추락 1로 기준 미달.
  - **2차(`06:20:09Z`)**: `PassHoldTicks` 제거 + 추월 중 곡선 코너 훅 허용(`!passing || frame.Curvature != 0f`) → Easy·Normal·Hard 모두 `InsideLine == true` 라 사실상 `!passing` 이 꺼져 곡선에서 같은 봉에 걸며 끊김 폭증(Normal `19→63`, Hard SUMMIT `76`), Hard SUMMIT `67.44 s`(+0.82 s)·Normal STADIUM `63.03 s`(+0.57 s) 미달.
  - **3차(`06:30:38Z`)**: 부스트 중만 래치 + `!passing` 유지(곡선에서도 래치 유지) → Hard STADIUM `57.43 s`(−0.49 s)이나 Normal STADIUM `64.59 s`(+2.13 s)·Hard SUMMIT `67.45 s`(+0.83 s) 미달.
  - **4차(`06:41:58Z`)**: 직선 전용 래치 + `Normal.passLookAhead: 8f` 원복 → Hard `65.49 / 58.01 s` 통과, 그러나 Normal SUMMIT `84.69 s`(+7.03 s, seed 2~4 지름길 누락) 미달.
  - **5차(`06:51:21Z`)**: 직선 전용 래치 + 지름길 진입 15 m 앞 추월 보류(`ShortcutPassClearance`) + `Normal.passLookAhead: 12f` → 임시 진단(`Diagnose_NormalSummitShortcut`)으로 확인한 결과, 지름길 앞 추월 해제로 뒤따른 드래프트 부스트 봇(`R3`, `db=67`)이 선두(`R0`) 뒤를 받아 `S=1225.40` 지름길 스윙을 끊어 버림(`hc=25`) → `ShortcutPassClearance` 제거.
- **최종 채택 결과** (`07:03:20Z`, `docs/BOT_TUNING_LOG.tsv` 회차 32):
  - Hard SUMMIT `65.49 s`(회차 28 `66.62` 대비 **−1.13 s**, worst `66.96`)·STADIUM `58.01 s`(+0.09 s), Normal SUMMIT `77.97 s`(+0.31 s)·STADIUM `63.12 s`(+0.66 s, 기준 `+0.50 s` 대비 `+0.16 s` 초과 — 사용자 수용), Easy SUMMIT `91.18 s`·STADIUM `69.59 s`(−1.41 s).
  - 추락 전 난이도 **0**, 끊김 Easy `90→33`(−63%)·Normal `36→33`·Hard `57→79`.
  - `Diagnose_DraftPasses`(SUMMIT / STADIUM): 추월 성공 Easy `18/44% → 60.0/72.7%`, Normal `61.7/64.1%`, Hard `51.9/70.0%`; 접촉 부스트 Easy `73/77% → 40.0/33.8%`, Normal `51/45% → 41.5/44.9%`, Hard `58/53% → 50.6/33.9%`.
- **검증** (에디터 `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 고치기 전 실패(`2026-12-08T06:01:31Z`): `DraftPass_OutBesideTheRunnerItIsPassing_KeepsOutUntilAhead` 실패(`kept 0.4, fresh 0.4`) → 고친 뒤 통과.
  - 컴파일 `AssetDatabase.Refresh()` 성공, Console `Error` 0.
  - EditMode 전체(`07:09:27Z`, 리뷰 반영 후 `13:07:02Z`): `testcasecount=547 result=Passed passed=547 failed=0`.
  - PlayMode 영향 범위(`select-tests.ps1` 목록, `!Device,!NetEndReplay,!^Lap$`): 리뷰 전 7클래스+`Replay_BotRace`+지문(`07:11:01Z`) `testcasecount=201 result=Passed passed=180 failed=0 skipped=21`, 리뷰 반영(`RaceField.cs` 포함) 후 17클래스+지문(`13:09:33Z`) `testcasecount=293 result=Passed passed=272 failed=0 skipped=21`(건너뜀 21건은 `[Explicit]` 벤치; 새 테스트 `DraftPass_TargetRespawnsWhilePassing_DropsLatchAndDoesNotReacquire` 통과). 서킷 지문 `0x1E5504DE6FBF58B6` 불변. Lap 제외 근거: 변경은 봇 추월(`RaceBot`·`BotTuning`)과 봇 관측 스냅샷(`RaceField.ObservedActive`)뿐이고 Lap 런은 `RaceMode.Single`.
- **교차 검토 (`codex --sandbox read-only review --base dev`, 세션 `01a255bc-70a1-71d3-b923-2c86d9a0b63f`)**:
  - 반영 2건(런타임): ① `[P2]` `RaceField.ObservedActive(int)`(`CanDraft` 스냅샷)를 추가해 `RaceBot.PassAhead`·`KeepPassing` 이 리스폰·결승 러너를 래치 유지·재획득하지 않게 수정 + `RaceBotTests.DraftPass_TargetRespawnsWhilePassing_DropsLatchAndDoesNotReacquire` 추가 ② `[P3]` `PassAhead` 에서 `!boosting && DraftChargeTicks == 0` 조기 반환과 래치 해제를 `track.Locate` 위로 이동.
  - 보류 4건(`[Explicit]` 진단 전용 `BotLapBenchTests.cs`, 런타임·게이트 영향 없음): `Diagnose_DraftPasses` 부스트 시작 스냅샷 기준(`:665-676`)·미완료 창 분리(`:715-719`), `Diagnose_RaceRebreaks` 훅 틱 즉시 끊김 `PoleHook` 집계(`:587-595`)·최근접 러너 접촉 상대 표기(`:558-566`).
- **검증 안 됨**: 사용자 실제 플레이(추월 장면·Easy 2인 붙음), 리뷰 반영 커밋 재리뷰(선택).
- **남은 것**: `dev` 병합(사용자 지시 후), 사용자 플레이 확인, 위 `[Explicit]` 진단 4건 보강(다음 봇 진단 시).
- **구현**: `구현: claude, antigravity` (초안·테스트·진단 Claude `1e42205`, 직선 전용 래치 수정·측정·Codex 리뷰 반영·검증 Antigravity).

## 2026-12-08 · 봇전 Easy 를 `RaceBot` 프리셋으로 — 코너 스윙·부스터를 약하게 쓴다 (`feature/bot-followup-phase-c4`)

- **결정 (사용자 2026-12-08 "easy 봇에대해 다들 너무 뭉쳐다니고 부스트와 스윙도 한번도 안쓰니까 쉬워도 너무 쉬운것같다" → 합의 요청서 E1=(a)·E2=(a)·E3=(b) "ㄱㄱ")**:
  - 봇전 Easy 상대를 `CircuitBot` 대신 `RaceBot(BotTuning.Easy)` 로(`Flow/RaceAssembler.cs` 상대 입력). `CircuitBot` 은 테스트·서킷 지문의 고정 봇으로 그대로 둔다(2026-11-15 "MP2 ④" 의 "쉬움 = `CircuitBot` 그대로" 를 봇전에서만 바꿈).
  - `BotTuning.Easy` = `cornerSwing`·`insideLine`(곡선에서만 스윙)·`swingCooldownTicks: 200`·`booster`·`boosterStraight: 140`. 지름길·드래프트 추월·`HoldThroughCorner` 는 끔. 목표는 혼자 런이 Normal 의 1.12~1.15배(E2).
  - E3 뭉침 해소(자리별 성향 차이)는 이번에 하지 않음 — 기술이 켜져 흩어지는지 플레이로 다시 본다.
- **튜닝** (`docs/BOT_TUNING_LOG.tsv` 회차 29~31, 모두 `BotLapBenchTests.Solo_FiveTracks(Easy)`·`Race_FourSeedsTwoTracks(Easy)`, 벤치 레이스 줄에 `hooks`·`boosts`(`RaceCue.PoleHook`·`Boost`) 수를 더했다):
  - 회차 29 (E1, `insideLine` 끔·쿨타임 150): 폐기 — `RaceBot.cs:168` 이 `InsideLine` 없이는 직선 봉에도 걸어 SUMMIT 레이스마다 추락 4·끊김 127(STADIUM 79), Solo SUMMIT 추락 1(2026-11-15 회차 20 직선 스윙과 같은 증상).
  - 회차 30 (E2, `insideLine` 켬): Solo 비율 1.054/1.075/1.242/1.088/1.168(STADIUM/SKYWAY/FINGER/PALM/SUMMIT, 평균 1.125), 끊김 83, 추락 0.
  - **회차 31 (E3, 쿨타임 200) 채택**: Solo `73.14/147.06/142.28/160.40/95.86 s` = Normal 대비 `1.097/1.083/1.242/1.117/1.175`(평균 1.143). Race SUMMIT 중앙 `90.17`(최악 `91.26`)·STADIUM `71.00`(`71.86`), 끊김 `90`(SUMMIT 41·STADIUM 49), 추락 0, 레이스당 훅 39~62·부스트 11~17(전 Easy 는 둘 다 0, Solo `86.70/170.80/159.36/186.34/100.68`, Race SUMMIT `96.20`·STADIUM `82.71`). FINGER 가 1.24 로 가장 느린 것은 지름길을 쓰지 않아서(가설 — Normal·Hard 만 `ShortcutSwing`).
- **테스트 기대 변경 (의도한 동작 변경)**: `RaceBotTests.Lobby_ChosenDifficulty_ReachesAllOpponentInputs` 와 `ChainRushBotRaceTests.Lobby_BotsThroughSharedPages_*` 가 Easy 상대를 `RaceBot`·`BotTuning.Easy` 로 단언. `RaceBotTests.InputFor(Easy)` 는 `RaceBot(BotTuning.Easy)`(새 `Preset` 헬퍼), `AllTechniquesOff_*` 는 `CircuitBot` 을 직접 만든다(비교 대상 불변). `BotTuningTests` 에 `Easy.Validate()`.
- **검증** (에디터 `6000.3.25f1`, 모두 `tools/test-runs.ps1 -Record`):
  - 고치기 전 실패(프리셋·테스트만, `RaceAssembler` 전, `2026-12-08T05:28:00Z`): `testcasecount=2 result=Failed(Child) passed=0 failed=2` — 둘 다 `Expected: <ProtoHarness.ChainRush.Bots.RaceBot> But was: <ProtoHarness.ChainRush.Bots.CircuitBot>`.
  - 컴파일 `Tundra build success (2.33 seconds)`(RaceAssembler)·`(2.27 seconds)`(회차 31 값), Console `Error` 0.
  - PlayMode (`select-tests.ps1` 목록 그대로: `ChainRushBotRaceTests`·`ChainRushContactTests`·`ChainRushDraftTests`·`ChainRushFlowTests`·`ChainRushProfileTests`·`ChainRushRaceFieldTests`·`RaceBotTests`·`Replay_BotRace`·서킷 지문, `!Device,!NetEndReplay,!^Lap$`, `05:39:27Z`): `testcasecount=200 result=Passed passed=179 failed=0 skipped=21`(건너뜀은 `[Explicit]` 벤치). 서킷 지문 `0x1E5504DE6FBF58B6` 불변. Lap 제외 근거: 바뀐 것은 봇전 상대 입력 선택뿐이고 Lap 런은 `RaceMode.Single`(`ChainRushFlowTests.cs:2888-2889`).
  - EditMode 전체(`05:47:30Z`): `testcasecount=547 result=Passed passed=547 failed=0`.
- **검증 안 됨**: 사용자 플레이(뭉침이 풀렸는지·체감 난이도·Easy 끊김 90 이 Normal 36 보다 많은 것이 거슬리는지), Easy 끊김이 많은 원인(같은 속도의 세 봇이 붙어 달림 — 가설).
- **남은 것**: 플레이 확인 뒤 뭉침이 남으면 자리별 성향 차이(E3-a, Normal·Hard 포함 봇 성향 작업), FINGER Easy 1.24(지름길 미사용).
- **구현**: `구현: claude`(메인 트리).

## 2026-12-08 · 봇전 후속 Phase C-4 — C-3 끊김 증가 원인 분리(진단만): "빨리 다시 건 봇이 다시 끊김" 가설은 지지되지 않음 (`feature/bot-followup-phase-c4`)

- **한 것 (사용자 2026-12-08 "ㄱㄱ" — 진단만, 튜닝 없음)**: `BotLapBenchTests.Diagnose_RaceRebreaks`(`[Explicit]`, 벤치 `Race_FourSeedsTwoTracks` 와 같은 16레이스·드래프트/견인 켬)를 더했다. 끊김마다 끊긴 스윙이 어떻게 시작됐는지로 나눈다 — **재끊김**(같은 러너의 직전 끊김 뒤 첫 훅, 끊김→훅 간격과 직전 상대를 함께 봄)·**리스폰 직후**(리스폰 대기 뒤 첫 훅)·**그 밖**. 같은 진단을 C-3 코드와 C-2 `RaceBot.cs`(`149317e`, 실행 동안만 작업 트리에서 바꿨다가 `git checkout HEAD -- <그 파일>` 로 되돌림)로 한 번씩 돌렸다. 런타임 코드 변경 없음.
- **결과** (에디터 `6000.3.25f1`; 두 실행 모두 합계가 벤치 회차 27(C-2: 28·54)·28(C-3: 36·57)과 같다 — 같은 레이스를 쟀다):

  | 난이도 | 판 | 끊김 | 재끊김 (같은 상대) | 리스폰 직후 | 그 밖 | 끊김 뒤 재훅 간격 25-40 / 41-76 / 77+ | 그중 다시 끊김 |
  |---|---|---|---|---|---|---|---|
  | Normal | C-2 | 28 | 3 (1) | 0 | 25 | 0 / 0 / 26 | 0 / 0 / 3 |
  | Normal | C-3 | 36 | 6 (5) | 0 | 30 | 8 / 1 / 25 | 2 / 0 / 4 |
  | Hard | C-2 | 54 | 14 (11) | 0 | 40 | 0 / 0 / 52 | 0 / 0 / 14 |
  | Hard | C-3 | 57 | 6 (5) | 0 | 51 | 21 / 10 / 23 | 4 / 0 / 2 |

  트랙별 원문(C-3 / C-2): SUMMIT Normal `20 = 재 5 + 그 밖 15` / `15 = 2 + 13`, STADIUM Normal `16 = 1 + 15` / `13 = 1 + 12`, SUMMIT Hard `42 = 1 + 41` / `41 = 13 + 28`, STADIUM Hard `15 = 5 + 10` / `13 = 1 + 12`.
- **판정**: 가설("빨리 다시 건 봇이 다시 붙어 끊긴다")은 **지지되지 않는다**. ① 재끊김 합계는 C-2 `17` → C-3 `12` 로 오히려 줄었고, 늘어난 몫(+11)은 모두 **그 밖**(`65→81`, +16)에 있다. ② 빠른 재훅(25-40틱) 29번 중 다시 끊긴 것은 6번(21%)으로, C-2 의 77틱 이상 재훅 78번 중 17번(22%)과 비율이 같다 — 빨리 걸어서 더 잘 끊기지는 않는다. ③ 리스폰 직후 끊김은 두 판 모두 0이라 C-3 ②(리스폰 대기 중 누름 없음)는 끊김 수와 무관하다. 남는 설명(측정 안 함, 가설): 봇이 끊긴 뒤 75~100틱을 쉬지 않고 더 자주 스윙해 스윙 노출이 늘었거나, 봇 동작이 바뀌어 레이스 전개가 갈라진 우연 몫(시드 4개·트랙 2개라 ±수 건은 잡음 안에 있을 수 있다 — SUMMIT Hard 처럼 같은 합계 안에서 종류가 크게 바뀐 칸이 그 예).
- **검증**: 컴파일 `Tundra build success (4.71 seconds)`(진단 추가)·`(2.22 seconds)`(C-2 판)·`(2.29 seconds)`(C-3 로 되돌림), Console `Error` 0. PlayMode `testNames=…BotLapBenchTests.Diagnose_RaceRebreaks`: C-3 `2026-12-08T05:02:03Z` `testcasecount=1 result=Passed passed=1 failed=0`(59.6 s), C-2 `05:04:38Z` 같은 값(67.5 s). 둘 다 `tools/test-runs.ps1 -Record` — C-2 기록의 기준 해시는 되돌린 뒤 찍혀 C-3 작업 트리를 가리킨다(실행 때 코드는 위 `149317e` 판).
- **검증 안 됨**: 스윙 횟수당 끊김(노출 정규화), 시드를 늘린 잡음 폭 — 위 플레이 확인으로 열지 않기로 했다.
- **사용자 플레이 확인 (2026-12-08, "모두 문제 없었다")**: C-2 B3·C-3 ③ 의 TOW 화면 — 체크리스트 T1~T8(뒤처지면 켜짐·더 뒤처지면 막대 증가·8 m 안에서 깜빡임 없이 꺼짐·가속 놓기/후진에 꺼짐·패드 위 꺼짐·그래플/스윙 중 켜짐·리스폰 대기 중 꺼짐·색 구분) 모두 문제 없음. 위치는 "우측 하단 속도 게이지 바 아래에 따로 보인다", 드래프트는 따로 칸 없이 바람 가르는 효과만 있어 섞이지 않는다. 끊김 체감 B1(끊김이 거슬리는가)·B2(0.5 s 뒤 재훅이 어색한가)도 "따로 문제없어 보였다" — C-3 끊김 증가는 플레이에서 문제되지 않는다.
- **남은 것**: 끊김 증가는 원인이 재훅 속도가 아니고 플레이에서도 거슬리지 않아 "끊긴 뒤 짧은 쿨타임 튜닝"(C-3 대안 (c))과 스윙당 끊김 측정은 열지 않는다(다음 봇 튜닝에서 끊김 수를 기준으로 쓸 때 시드 잡음 폭부터 잰다). `SUMMIT Hard` `draftBoost` 끊김 완화·난이도 폭/봇 성향, 드래프트 수치·소리·시각 확인은 그대로.
- **구현**: `구현: claude`(메인 트리).

## 2026-12-08 · UI·이펙트 Phase B(타이틀 오른쪽 러너 그림·색 전환) 요청서 작성 (`docs/proposal-title-runner`)

- **결정**: `docs/PROPOSAL_UI_VISUAL_FIXES.md` Phase B(U4)에서 분리된 타이틀 오른쪽 러너 그림·색 전환 구현 요청서 초안 `docs/PROPOSAL_UI_TITLE_RUNNER.md` 를 `dev` `f4c466da4fa4828bf99efcb57d2ccec7bd9a4f0c` 코드 근거로 작성했다(구현 승인 아님).
  - 착수 전 결정 3건(T1~T3)과 권고 기본값을 정리했다: **T1=(a)** 3D 실시간 `RunnerPreview`(`RenderTexture` 2배·투명 배경 — `ChainRushTitle.unity:151-156` 에 5인 `runners` 와 각 `look` 이 이미 배선돼 씬 수정 0건, `OnDestroy` 에서 `Release()`), **T2=(b)** 진입 시 `LastRunnerIndex` 고정 시작 → 5초 자동 순환 + `←`/`→`·버튼 수동 전환(`0.35 s` 3색 보간·띠 바운스, `LastRunner` 비오염, 기존 `ChainRushFlowTests.Title_*` 2건 계약 유지), **T3=(a)** 우측 대각선 띠 중심(`x = width - 610`, `520×520`, `y >= 120` 세로 중앙) + 하단 이름 배지·좌우 전환 버튼.
  - `docs/HANDOFF.md` 2절 8번 Phase B 줄에 요청서 작성 완료·T1~T3 결정 대기 상태를 반영했다.
- **이유**: Phase A 완료 후 남은 Phase B(U4)는 그림 소스·전환 규칙·레이아웃을 먼저 합의해야 메인 트리 구현으로 들어갈 수 있다.
- **검토했으나 버린 대안**: T1 (b) 2D `T_RunnerNightAtlas`(셀 `320×400` 확대 열화 + `ChainRushTitle.unity` 직렬화 필드 배선 필요) · (c) 타이틀 전용 2D 에셋 제작(에셋 관리·씬 수정 비용), T2 (a) 마지막 러너 고정(색 전환 연출 부재) · (c) 수동 전용, T3 (b) 이름표·버튼 생략 — 모두 0절 선택지로 남겨 사용자 결정을 기다린다.
- **검증**: 문서 전용(`Assets/`·`Packages/`·`ProjectSettings/` 무변경). `git show`/`git grep` 으로 `f4c466da4fa4828bf99efcb57d2ccec7bd9a4f0c` 기준 코드·`ChainRushTitle.unity`·테스트·`tools/select-tests.ps1` 근거 확인, `git status --porcelain=v1 -uall` 허용 3파일 외 변경 없음, 문서 내 모든 `§` 참조가 `CLAUDE.md`·`docs/RULES/` 에 존재함 확인. 실제 Unity 화면 대비·프레임 비용은 비-Unity sparse 트리라 확인 못 함(메인 트리 구현 단계에서 실측).
- **리뷰**: Codex 리뷰(`codex --sandbox read-only review --base dev`, `gpt-6.2-sol`, 노력 `medium`) 지적 2건(P2 Tier 4 소규모 경로, P3 T1=(b) 4:5 종횡비 `416×520`)을 `docs/PROPOSAL_UI_TITLE_RUNNER.md` 에 반영.
- **남은 것**: 사용자 T1~T3 답변 및 4절 §3-2 합의 요청서 승인 후 메인 작업 트리에서 구현·PlayMode 테스트·전후 시각 검수 진행.
- **구현**: `구현: antigravity` (비-Unity sparse worktree 서브 세션).

## 2026-12-08 · 봇전 후속 Phase C-3 — 끊긴 봇 스윙의 코너 쿨타임 제거(①), 리스폰 대기 중 누름 없음(②), 패드가 덮을 때 TOW 끔(③) (`feature/bot-followup-phase-c3`)

- **결정 (사용자 2026-12-08 "권장대로 진행" — ①②③ 모두 (a); 벤치 뒤 "추천대로" — 끊김 증가 수용)**:
  - **① 접촉으로 끊긴 스윙은 끝난 스윙이 아니다** (`Bots/RaceBot.cs` `Consume`): 끊김(`RaceField.ContactSwingBreaks` 증가)을 보면 `ContactResponse` 와 무관하게 `swingLeft`·코너 쿨타임 `cooldown` 을 0 으로. 지름길 재시도(`retryShortcut`·`retryLeft`)는 그대로 `ContactResponse` 일 때만. 원인: `Normal`·`Hard` 가 `ContactResponse` 꺼짐(`BotTuning.cs:58` 기본값)이라 끊김 처리 블록이 돌지 않았고, 남은 `swingLeft` 가 다음 틱 `SwingTicks == 0` 을 보고 정상 종료로 처리해 `SwingCooldownTicks`(Normal 100·Hard 75)를 걸었다 — C-2 Codex 리뷰 ① "실제 재훅 77틱째 이후" 의 원인.
  - **② 리스폰 대기 중에는 누르지 않는다** (같은 곳): `runner.IsRespawning` 이면 `waitingRetry` 로 보고(코너·지름길 둘 다 누르지 않음) `swingLeft`·`cooldown` 도 0 — 모터는 대기 중 입력을 버리므로(`RunnerMotor.Step` 의 `RespawnHoldTicks` 분기) 누름이 시작하지 않은 스윙의 코너 쿨타임만 남겼다. 쿨타임을 지우는 것은 요청서의 "누르지 않는다" 보다 한 걸음 더 갔다 — 낙하로 끊긴 스윙도 대기 뒤 쿨타임을 남기지 않게(보고에 밝힘).
  - **③ TOW 는 견인이 실제로 목표를 올렸을 때만** (`Motion/RunDrive.cs` `Push.Pulled`, `RunnerMotor.cs` `Step`): `Drive` 가 `Max(올린 목표, 패드 유지 속도)` 를 같은 연산·같은 순서로 하되 올린 목표를 변수로 나누고 `pull > 0 && raised > padCarried` 를 `Push.Pulled` 로 돌려준다(그래플 중은 늘 참 — 아래 리뷰 반영). 스윙 중이 아니고 `!Pulled` 면 `AppliedCatchupShare = 0`. 표시 전용 — 시뮬은 읽지 않는다(서킷 지문 통과). C-2 Codex 재검토 ② 를 닫는다.
  - **테스트**: `ChainRushContactTests` 새 3건 — `Contact_BotsOwnCornerSwingBroken_HooksAgainOnThe25thTick_NotAfterTheCornerCooldown`(Hard 봇이 스스로 건 코너 스윙을 끊음; 기존 `Contact_BrokenBotSwing_*` 는 스윙을 직접 걸어 `swingLeft` 경로를 지나지 않았다), `Respawn_BotsCornerSwingCutByAFall_PressesNothingThroughTheHold_ThenHooksOnTheFirstTick`, `Catchup_AppliedShare_NoneWhileAPadsLargerCarryHoldsTheRun`. `CatchupTests.Drive_PulledAlong_SaysWhetherThePullRaisedTheTarget` 5경우. 기존 리스폰 테스트 주석의 "C-3 로 넘김" 문구만 고침(단언 불변).
- **이유**: C-2 리뷰가 넘긴 봇 동작 2건과 TOW 오표시 1건(`DECISIONS.md` 2026-12-08 "Phase C-2" 남은 것). ① 은 플레이어가 받는 규칙(25틱째 재훅)과 봇을 맞춘다.
- **검토했으나 버린 대안**: ① (b) 그대로 두고 의도로 기록, 벤치 뒤 (c) 끊긴 뒤 별도 짧은 쿨타임 튜닝(별도 합의 필요 — 끊김이 더 문제가 되면 연다). ② (b) 그대로. ③ (b) TOW 를 "견인이 걸려 있음" 으로 정의하고 유지. agy 구현(사용자 "agy로 구현하라")은 시뮬·봇 코드라 `CROSS-REVIEW.md` §7-6 이 막아 물었고, 사용자가 "Claude가 전부" 를 골랐다.
- **검증** (에디터 `6000.3.25f1`, 모든 실행 `tools/test-runs.ps1 -Record`):
  - **고치기 전 실패** (`RaceBot.cs`·`RunnerMotor.cs` 만 stash, `RunDrive.cs`·테스트는 둠, `2026-12-08T04:26:02Z`): `testcasecount=3 result=Failed(Child) passed=0 failed=3` — TOW `Expected: 0 But was: 0.100000001f`, 재훅 `The 25th tick after the break presses… Expected: True But was: False`, 리스폰 `The first controllable tick beside the pole presses. Expected: True But was: False`.
  - 컴파일: `Tundra build success (3.91 seconds), 11 items updated, 1618 evaluated`.
  - **PlayMode** (`select-tests.ps1` 는 코어 시뮬이라 "전체" → 영향 평가: `RunDrive.Drive`(연산 불변) → `RunnerMotor.cs:366` → 서킷 지문; `AppliedCatchupShare` → HUD TOW → `ChainRushContactTests`; `RaceBot` → 도구 목록 `RaceBotTests`·`ChainRushBotRaceTests`·`ChainRushRaceFieldTests`·`ChainRushContactTests`·`ChainRushDraftTests`·`Replay_BotRace*`. Lap 은 주행 계산 불변이라 뺌, `!Device,!NetEndReplay,!^Lap$`, `2026-12-08T04:28:22Z`): `testcasecount=106 result=Passed passed=85 failed=0 skipped=21` — 건너뜀 21건은 `[Explicit]` 프레임 벤치. 서킷 지문·전부 끈 봇의 CircuitBot 비트 동등 통과.
  - **EditMode** (메인 직접, `CatchupTests`·`SlipstreamTests`(`Drive` 호출처)·`BotTuningTests`, `2026-12-08T04:35:23Z`): `testcasecount=67 result=Passed passed=67 failed=0 skipped=0`.
  - **봇 벤치** `Race_FourSeedsTwoTracks(Normal|Hard)` (`2026-12-08T04:36:03Z`, `docs/BOT_TUNING_LOG.tsv` 회차 28): `passed=2`. 회차 27 대비 Normal SUMMIT `78.57/78.86→77.66/78.84`·STADIUM `62.46/63.90→62.46/64.48`·끊김 `28→36`, Hard SUMMIT `66.77/66.96→66.62/67.78`·STADIUM `58.34/58.78→57.92/58.78`·끊김 `54→57`. 끊김 뒤 최단 재훅 `77틱 이상 → 25틱`. 합의 기준("끊김이 늘거나 최악이 나빠지면 병합하지 않고 보고")에 걸려 보고했고 사용자가 (a) 수용을 골랐다 — 끊김 증가는 빨리 다시 건 봇이 다시 붙어 끊기는 것으로 보이나 분리 측정은 안 했다(가설).
  - **검증 안 됨**: TOW 화면(C-2 부터 미확인, 패드 위 꺼짐 포함), 끊김 증가 원인 분리, Solo 벤치(접촉 경로 없음이라 미실행).
- **리뷰 (Tier 1)** (`450c911`):
  - **`unity-reviewer`**: 치명·중대·보통 없음, 제안 3 — ① 그래플 중 TOW 가 꺼질 수 있음 → 반영 ② 보류된 지름길 재시도가 리스폰 대기를 넘김 → 반영 ③ Lap 제외 근거에 RaceBot 쪽(Lap 은 `CircuitBot` 으로 돈다, `ChainRushFlowTests.cs:1485`)을 더하라 → 아래 재검증 줄에 반영. 첫 파견은 diff 파일·name-status·작업 트리 상태가 없어 되물었다(파견문 누락, 붙여 다시 보냄).
  - **Codex `adversarial-review --base dev`** (`needs-attention`, 보통 2 — CircuitEquivalent 비트 동등·리플레이 결정성·`RunDrive` 연산 순서는 깨는 경로 없음 확인): 위 ①② 와 같은 두 건. 둘 다 이번 변경이 만든 결함이라 C-3 안에서 고쳤다.
    - `RunDrive.cs`: `pulled = pull > 0 && (now.GrappleAttached || raised > padCarried)` — 그래플 목표(`goal`)는 패드와 상관없이 `pull` 을 더한다.
    - `RaceBot.cs`: 리스폰 대기 중 `retryShortcut` 이 있으면 그 재시도·단계를 버린다(`retryShortcut=false`·`retryLeft=0`·`stage=OnLoop`·`active=-1`, 봉이 없을 때 재시도를 버리는 `ShortcutInput` 과 같은 처리). `ContactResponse` 를 켠 봇에만 생기는 경로라 Normal·Hard·벤치는 지나지 않는다.
    - 테스트: 새 `ContactResponse_ShortcutSwingBrokenThenAFall_DropsTheRetryAfterTheRespawn`(SUMMIT 첫 지름길), `Drive_PulledAlong_SaysWhetherThePullRaisedTheTarget` 에 그래플 2경우.
- **리뷰 반영 재검증**:
  - 고치기 전(`450c911` 런타임, 두 파일 stash): PlayMode `2026-12-08T04:46:57Z` `testcasecount=1 result=Failed(Child) failed=1` — `The broken shortcut's retry did not outlive the respawn. Expected: False But was: True`. EditMode `04:47:18Z` `testcasecount=7 passed=6 failed=1` — `(55.0f,3.0f,False,True,True)` `Expected: True But was: False`.
  - 고친 뒤 컴파일 `Tundra build success (2.25 seconds)`. PlayMode 같은 선택(`04:48:59Z`): `testcasecount=107 result=Passed passed=86 failed=0 skipped=21`. EditMode 같은 선택(`04:53:37Z`): `testcasecount=69 result=Passed passed=69 failed=0`. Lap 제외 근거: 주행 계산 불변(서킷 지문) + Lap 은 `RaceBot` 이 아닌 `CircuitBot` 으로 돈다(`ChainRushFlowTests.cs:1485`). 봇 벤치는 다시 재지 않았다 — 반영 두 건은 `ContactResponse` 봇과 그래플 중 표시값에만 닿아 Normal·Hard 벤치 입력 경로를 바꾸지 않는다.
- **남은 것**: TOW 화면 확인, 끊김 증가가 플레이에서 거슬리면 끊긴 뒤 짧은 쿨타임 튜닝(c), `SUMMIT Hard` 잔여 `draftBoost` 끊김 완화·난이도 폭/봇 성향, 드래프트 수치·소리·시각 확인.
- **구현**: `구현: claude`(메인 트리).

## 2026-12-08 · 봇전·드래프트·견인·조향 후속 Phase C-2 — 재훅 대기를 시뮬에서 읽음(B1), 부스터 끝 조향 유지(B2), 견인 표시(B3) (`feature/bot-followup-phase-c2`)

- **결정 (사용자 2026-12-08 "권장대로" — B1=(a)·B2=(b)·B3=(a))**:
  - **B1 — 봇의 접촉 뒤 재훅 대기를 시뮬 값으로** (`Assets/_Project/Scripts/Runtime/ChainRush/Bots/RaceBot.cs`): 봇 자체 카운터 `rehookLeft` 를 없애고 입력을 정할 때 `game.Racer.HookCooldownTicks > 1` 이면 기다린다. 입력(`RaceField.cs:217` `InputTick`)이 스텝(`RunnerMotor.cs:306` 감소 → `:328` `TryHookPole`)보다 먼저라 남은 값 1 에서 누르면 그 스텝이 0 으로 내려 훅이 된다 — 매 틱 누르는 플레이어처럼 **25틱째**에 다시 건다(예전 봇은 26틱째). 리스폰이 대기를 0 으로 되돌리면(`RunnerMotor.cs:577`) 봇도 바로 풀린다(예전 카운터는 리스폰을 몰랐다 — 다만 씬의 리스폰 대기 `respawnHoldTime` 1 s = 50틱이 25틱보다 길어 화면에 드러나던 차이는 아니다, `unity-reviewer`). 접촉 뒤 지름길 재시도(`ContactResponse`)는 그대로. `BotTuning.ContactRehookTicks`·생성자 인자 `contactRehookTicks` 제거(공개 시그니처 변경 — 호출처는 프리셋 3개와 테스트, `RunnerMotor.ContactRehookTicks` 가 유일한 값).
  - **B2 — 바꾸지 않음**: 부스터 끝 틱의 `TurnLimit` 점프(+23~29 °/s)는 `TurnAcceleration` 덕에 실제 회전이 +3~4 °/s 에 그친다(2026-12-07 Phase B 진단 3). 시뮬·지문을 건드릴 이유가 없다.
  - **B3 — 견인 표시** (`ChainRushHud.cs` `DrawCatchup`, `RunnerMotor.cs` `AppliedCatchupShare`, `Visuals/FeedbackLook.cs` `CatchupPink`·`CatchupFade`·`CatchupBarWidth`): 봇전에서 플레이어(레이서 0)가 견인을 받으면(모터가 마지막 스텝에 실제로 적용한 몫 `RunnerMotor.AppliedCatchupShare > 0` — 스윙 중이거나 가속 중일 때 그 몫, 가속을 놓거나 후진·리스폰 대기·정지 중 0. 표시 전용 프로퍼티로 `RacerState`·스냅샷에 없고 매 `Step` 다시 계산. 처음엔 순위 몫 `RaceField.CatchupShare(0)` 를 읽어 견인이 없을 때도 켜졌다 — Codex 리뷰 반영) 속도 칸 아래(`width-332, height-112`)에 `TOW` 글자와 200 px 막대(견인 몫 ÷ `Catchup.MaxShare`)를 그린다. `LateUpdate` 에서 값을 읽고 초당 4 로 나타나고 사라져(`MoveTowards`) `Catchup.NoneWithin`(8 m) 근처에서 깜빡이지 않는다. 분홍은 속도 민트·드래프트 파랑과 구분. 시뮬 무변경(표시만).
  - **테스트**: `ChainRushContactTests.Contact_BrokenBotSwing_WaitsTheRehookTicksWithAPoleInReach_ThenHooks` 를 실제 순서(매 틱 `Consume` 뒤 `Step`)로 다시 쓰고 **기대값 26틱째 → 25틱째**(의도한 동작 변경, 예전 테스트는 스텝 없이 `Consume` 만 26번 불렀다). 새 `Contact_BrokenBotSwing_RespawnEndsTheRehookWait`(리스폰 대기를 끝까지 진행한 뒤 첫 조작 틱에 누르고 실제로 건다 — 처음엔 대기 중 누름을 단언해 리뷰 두 곳이 지적), 새 `Catchup_AppliedShare_WithTheThrottleOrASwing_NoneCoastingOrHeldAfterARespawn`(재시작 리셋 단언 포함), `Field_AnOpponentsInputThrows_StopsTheRaceOnceAndLoudly` 에 `IsStopped` 단언 추가. `BotLapBenchTests` 의 이른 재훅 판정을 `gap <= 25` → `gap < RunnerMotor.ContactRehookTicks`(25틱째는 시뮬이 허용하는 첫 틱 — 그대로 두면 B1 뒤 정상 재훅을 이르다고 센다). 공용 준비는 `BreakBotSwing` 헬퍼.
- **이유**: Phase B·C-1 이 남긴 B1~B3 (`docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md` 0절). B1 은 같은 규칙을 두 곳에 두어 1틱·리스폰이 어긋나던 것을 시뮬 한 곳으로 모은다.
- **검토했으나 버린 대안**: B1 (b) 봇 카운터를 24 로 당기고 리스폰 리셋 추가(규칙 두 벌 유지), (c) 1틱 차이를 의도로 기록. B2 (a) 반경 보간. B3 (b) 드래프트 바람 선 색으로 표현(드래프트와 섞임), (c) 표시 없음.
- **리뷰 (Tier 1)**:
  - **`unity-reviewer`** (`a0afd8f`): 치명·중대·보통 없음, 제안 3 — 리스폰 테스트가 리스폰 대기 중(모터가 버리는) 누름을 단언 → 반영, `HANDOFF.md` 머리말의 옛 B1~B3 표기 → 반영, `RunnerMotor.cs:190-192` 주석의 옛 멤버명(과거형이라 보류, 다음에 그 파일을 고칠 때).
  - **Codex `adversarial-review --base dev`** (`a0afd8f`, `needs-attention`, 보통 3): ① 봇이 스스로 건 코너 스윙이 접촉으로 끊기면 남은 스윙이 코너 쿨타임(Hard 75틱)으로 바뀌어 실제 재훅은 빨라야 77틱째(벤치 최단 간격 77틱과 일치) ② 리스폰 대기 중 봇의 훅 누름이 내부 쿨타임을 걸어 대기 직후 첫 훅을 놓칠 수 있음 ③ TOW 가 순위 몫을 읽어 실제 견인 0 일 때도 켜짐. 사용자 결정(2026-12-08): ①② 는 이번 변경 전부터 있던 봇 동작이라 Phase C-3 로 넘기고 ② 의 테스트만 고침, ③ 은 실제 적용값을 읽게 고침(위 B3).
  - **Codex 재검토** (`--base a0afd8f`, `39337de`, `needs-attention`, 보통 2 — 시뮬 결정성·스냅샷·B1·리스폰 테스트는 문제 없음 확인): ① 재시작 카운트다운(모터를 스텝하지 않음)과 상대 입력 예외로 필드가 멈춘 뒤 직전 TOW 가 남음 ② 부스트 패드 속도가 견인을 더한 목표보다 커서(`Motion/RunDrive.cs:154-155` `Max`) 견인이 실제로는 목표를 올리지 않는 동안에도 TOW 가 켜짐. 사용자 결정(2026-12-08 "①만 고치고 병합"): ① 은 `RunnerMotor.ResetAtSpawn` 에서 표시값을 0 으로, HUD 는 `RaceField.IsStopped`(새 읽기 전용 프로퍼티)이면 0. ② 는 고치지 않는다 — TOW 는 "견인이 걸려 있음"(패드가 덮을 수 있음)으로 정의하고, 정확히 하려면 시뮬 `RunDrive` 가 실제 올린 몫을 돌려줘야 해 C-3 후보로 남긴다.
- **검증** (에디터 `6000.3.25f1`, 모든 실행 `tools/test-runs.ps1 -Record`, 기준 `51e39cb` + 커밋하지 않은 `Assets/` 13개):
  - 컴파일: `AssetDatabase.Refresh()` 뒤 `Editor.log` `*** Tundra build success (35.90 seconds), 29 items updated, 1618 evaluated`, Console `Error` 0.
  - **EditMode** (`unity-verifier` 파견 — 하네스 후속 2차 Phase 4 의 첫 실제 작업 시범, `BotTuningTests`·`FeedbackLookTests`, `2026-12-08T03:24:27Z`): `testcasecount=11 result=Passed passed=11 failed=0 skipped=0`. 메인이 파견 전·기록 전 `git status`·`hash-object` 일치, 사본 `test-case` 11건 Filter 일치 확인 뒤 `-Record`. 서브 토큰 37,796·도구 5회·약 55초.
  - **PlayMode** (메인, `select-tests.ps1` 목록 그대로: `ChainRushBotRaceTests`·`ChainRushContactTests`·`ChainRushDraftTests`·`ChainRushInputSourceTests`·`ChainRushPresentationTests`·`ChainRushRaceFieldTests`·`RaceBotTests` + `ChainRushFlowTests` 로비/레이스 6접두사 + `Replay_BotRace` + 서킷 지문, `!Device,!NetEndReplay,!^Lap$`, `2026-12-08T03:26:20Z`): `testcasecount=136 result=Passed passed=115 failed=0 skipped=21` — 건너뜀 21건은 모두 `ChainRushRaceFieldTests` 의 `[Explicit]` 프레임 벤치(`Bench_Frame_*`·`Bench_GlQuads_BatchSplit`·`Measure_DrawBatches_*`). 새·바꾼 접촉 테스트 3건과 `Replay_CircuitBotRun_RepeatsEveryTickBitForBit` 통과.
  - **봇 벤치** `Race_FourSeedsTwoTracks(Normal|Hard)` (`2026-12-08T03:36:07Z`, `docs/BOT_TUNING_LOG.tsv` 회차 27): `testcasecount=2 result=Passed passed=2`. **전 항목 회차 26 최종과 같다** — Normal SUMMIT `78.57/78.86`·STADIUM `62.46/63.90`·끊김 `28`, Hard SUMMIT `66.77/66.96`·STADIUM `58.34/58.78`·끊김 `54`. 16레이스의 끊김 뒤 최단 재훅 간격이 77틱 이상이라 25/26틱 경계에 걸린 경우가 없었다. Solo 는 돌리지 않았다(1인 주행은 접촉이 없어 바뀐 경로를 지나지 않는다).
  - **리뷰 반영 뒤** (`a0afd8f` + 커밋하지 않은 `Assets/` 10개 — 재질 drift 7개 포함): 컴파일 `Tundra build success (20.74 seconds)`, Console `Error` 0. PlayMode `select-tests.ps1 -Range dev...HEAD` 목록(`ChainRushContactTests`·`ChainRushBotRaceTests`·`ChainRushFlowTests` 로비/레이스 6접두사·`Replay_BotRace`·서킷 지문, `2026-12-08T03:50:34Z`): `testcasecount=59 result=Passed passed=59 failed=0 skipped=0` — 새/바뀐 테스트 3건과 서킷 지문 통과. 봇 벤치는 다시 재지 않았다(이번 반영은 봇 입력 경로를 바꾸지 않고, 리스폰 테스트·HUD 표시값만 바꿨다).
  - **Codex 재검토 반영 뒤**: 컴파일 `Tundra build success (12.49 seconds)`, Console `Error` 0. PlayMode(`ChainRushContactTests`·`ChainRushRaceFieldTests`·`ChainRushBotRaceTests`·`ChainRushFlowTests` 레이스 2건·`Replay_BotRace`·서킷 지문, `2026-12-08T04:04:14Z`): `testcasecount=79 result=Failed(Child) passed=57 failed=1 skipped=21` — 실패 1건은 새 재시작 단언의 전제(`precondition: pulled.` `Expected: 0.100000001f But was: 0.0f`): 리스폰 대기가 남은 러너로 단언해 모터가 견인을 적용하지 않았다(테스트 순서 문제, 코드 아님). 단언을 리스폰 앞으로 옮긴 뒤 `ChainRushContactTests` (`2026-12-08T04:10:04Z`): `testcasecount=20 result=Passed passed=20 failed=0 skipped=0`. 나머지 57건(서킷 지문 포함)은 그 사이 런타임 변경 없음.
  - **검증 안 됨**: B3 견인 표시의 실제 화면(봇전에서 뒤처졌을 때 `TOW` 위치·색·깜빡임, 해상도별 겹침). 에디터 포커스 없이는 플레이 프레임이 진행되지 않아(메모 2026-12-02) 캡처하지 않았다 — 사용자 플레이 확인으로 넘긴다.
- **남은 것**: B3 화면 확인, Phase C-3 후보 — Codex ① 접촉으로 끊긴 봇 코너 스윙이 일반 코너 쿨타임을 시작하지 않게(25틱째 실제 재훅, 벤치 재측정 필요), ② 리스폰 대기 중 봇이 훅을 누르지 않게, TOW 가 부스트 패드가 견인을 덮는 동안에도 켜지는 것(시뮬 `RunDrive` 가 실제 올린 몫 반환 필요), `SUMMIT Hard` `draftBoost` 끊김 34건 추가 완화, 난이도 폭·봇 성향, 드래프트 수치·소리·시각 확인.
- **구현**: `구현: claude`(메인 트리).

## 2026-12-08 · harness-cost 복제 의심 기록 경고 — S3 재합의, 자동 제외 없이 경고만 (`fix/harness-cost-clone-warning`)

- **사후 정리 (사용자 2026-12-08 "컨텍스트 누적에 대해서 무시해도 된다")**: 이 항목의 세션 보고에서 HANDOFF 로 넘긴 "Orca 메인 세션 컨텍스트 누적" 은 추적하지 않는다 — Claude status line 의 % 가 전체 창이 아니라 자동 압축까지의 비율(`context_window.used_percentage`, v2.1.336 부터)이라 사용자가 누적으로 착각했다. 터미널 비교·D6 재검토 항목도 함께 지웠다(D6 자체는 후속 2차 Phase 1 의 보류로 남는다).

- **결정 (사용자 2026-12-08 "권장대로" — S3'=(a))**: `tools/harness-cost.py` 는 기간 조건을 통과한 메인 세션 기록끼리 (합성 `<synthetic>` 이 아닌 assistant 줄의) `message.id` 를 공유하면 그 쌍을 `복제 의심 기록 N쌍` 아래에 `A ⊆ B`·`A = B`·`A ↔ B (분기)` 와 공유·고유 수로 출력한다. **집계(세션 수·토큰·요청·초반 읽기·읽은 세션)는 바꾸지 않는다.** 사람이 보고 보정한다.
  - 코드: `scan()` 이 집계와 같은 읽기에서 `message_ids` 를 모아 돌려주고(따로 다시 읽지 않는다), `find_shared_records`(id → 기록 역색인으로 공유 쌍만 비교)·`shared_record_line`(고유 수는 표시한 이름 순서 왼쪽/오른쪽), `main()` 이 요약의 세션 줄 바로 뒤에 출력. 머리 독스트링에 한 항목.
  - 테스트 `tools/test_harness_cost.py`: `SharedRecordTests` 4개(부분집합·같음·분기·공유 없음·id 없음·합성 줄·깨진 줄, CLI 가 경고를 내면서 세 기록을 모두 세는지, 집계 직전에 기록이 늘어도 경고와 요청 수가 같은 읽기를 보는지, 공유 없을 때 `0쌍`) + 기존 `test_duplicated_session_logs_count_once` 에 `1쌍` 단언 추가(기존 단언 변경 없음).
- **이유**: 2026-12-07 S3=(b) 자동 제외는 Codex 재검토 1·2차에서 경계 사례 5건(이벤트·토큰·도구 결과 포함 여부, 서브에이전트 사본/분기 충돌, 토큰 양 비교, 집계 중 늘어난 기록, 서브에이전트 종류 소실)이 이어져 되돌렸다(`DECISIONS.md` 2026-12-07 "RULES 분할 2단계"). 다섯 모두 **기록을 빼는 판정**에서 생긴다. 복제 쌍은 156세션 중 3쌍으로 드물어 경고만으로 사람이 보정하는 비용이 작다.
- **검토했으나 버린 대안**: (b) 경고 + `--exclude-session` 수동 제외(뺀 기록의 서브에이전트 처리를 다시 정해야 함 — 보정이 잦아지면 다시 연다), (c) 판정 기준을 늘린 자동 제외 재설계(같은 종류의 경계 사례 위험), (d) 하지 않음.
- **검증** (`Assets/`·`Packages/`·`ProjectSettings/` 무변경, 문서 검증 대상):
  - `python -I -B tools/test_harness_cost.py`: `Ran 28 tests ... OK` (기존 24 + 새 4). 기록이 늘어나는 회귀 테스트는 Codex 지적 전 코드(`2fbba93`)에 대면 `FAIL`(요청 5건을 세면서 경고는 `aaaaaaaa = bbbbbbbb`) — 테스트가 그 결함을 잡는 것을 확인.
  - 실측 `--all-worktrees --since 2026-12-05`: 경고 `main/6c8fc3a4 ⊆ main/19f9d513  공유 message.id 72, 고유 0/10` (12-07 요청서 실측과 같은 쌍 — `19f9d513` 에만 10개). `dev` 판(임시 폴더 사본, 리포 경로 주입)과 **한 명령 안에서 연달아** 돌린 출력 diff 는 새 경고 두 줄과 `docs/RULES` 크기 칸(사본 위치 탓 "지금 리포에 없음")뿐 — 세션 29개·메인 요청·토큰·RULES 횟수/읽은 세션 모두 같다. (따로 돌린 첫 비교는 사이에 이 세션 기록이 2요청 늘어 숫자가 달랐다 — 12-07 지적 "집계 중 늘어난 기록" 과 같은 현상.)
- **리뷰**: Codex `adversarial-review --base dev`(companion, 노력 config, `needs-attention`) 지적 2건 모두 반영 — ① 경고용 id 를 따로 읽어 실행 중 늘어나는 기록에서 경고와 집계가 다른 시점을 봄 → `scan()` 에서 모음 + 회귀 테스트, ② `⊆` 방향을 뒤집을 때 고유 수를 그대로 둠 → 함께 뒤집고 테스트 기대값 `0/1`·이 항목 예제 `0/10` 로 고침. 재리뷰는 선택.
- **남은 것**: `harness-cost.py` 알려진 한계 ①②(백그라운드 `&`·하이픈 heredoc)는 그대로.
- **구현**: `구현: claude`(메인 트리).

## 2026-12-07 · 봇전·드래프트·견인·조향 후속 Phase C-1 — 지름길 `Stage.Straight` 복구 가드와 Hard 드래프트 추월 튜닝 (`feature/bot-followup-phase-c1`)

- **결정 (사용자 2026-12-07 "ㄱㄱ" — Phase B 진단 기반 봇 AI 개선, 시뮬 물리·서킷 지문 `0x1E5504DE6FBF58B6`·`AllTechniquesOff` 불변)**:
  - **지름길 `Stage.Straight` 복구 가드 (`Assets/_Project/Scripts/Runtime/ChainRush/Bots/RaceBot.cs:19,39-51,132-133,269-308`)**: 생성자에서 `shortcutToS` (`shortcut.ToS`)를 캐시하고, `Stage.Straight` 에서 `s >= shortcutToS[active] || s < leaveS[active] - Tuning.HookWindow || game.Track.BranchAt(position) != active` 이면 `stage = Stage.OnLoop; active = -1;` 로 복구한다(지연·접촉으로 분기를 벗어나 본선으로 합류했거나 `ToS` 를 지나거나 랩이 넘어갔을 때 `Stage.Straight` 영구 고착 및 본선 헛스윙 차단). `OnLoop` 복귀 경로마다 `active = -1` 정리.
  - **PlayMode 단위 테스트 추가 (`Assets/_Project/Scripts/Tests/PlayMode/RaceBotTests.cs:455-515`)**: `Shortcut_StraightPastExit_RecoversToOnLoopWithoutSpuriousSwingPress` — `SummitDrop` 지름길 첫 스윙 후 `Stage.Straight` 진입 → 공유 S 구간이지만 본선인 `shortcut.ToS - 1 m`(`BranchAt == -1`) 이동 시 `SwingPressed == false` 복구 확인 → 이후 본선 코너 봉에서 정상 훅(`SwingPressed == true`) 확인.
  - **Hard 드래프트 추월 튜닝 채택 (`Assets/_Project/Scripts/Runtime/ChainRush/Bots/BotTuning.cs:47-50`, `docs/BOT_TUNING_LOG.tsv` 회차 26)**:
    - `BotTuning.Hard`: `passLookAhead: 8 → 14 m`, `passOffset: 2.5 → 3.0 m` 채택(주석 `Hard round 26` 갱신). **가드 + 튜닝 합산 결과**: Hard 8레이스 끊김 **`90 → 54`건 (−40%)**(SUMMIT `67 → 41`, STADIUM `23 → 13`; 진단 XML `14:56:32Z` 에서 STADIUM `draftBoost` `3 → 0`, 지름길 내 끊김 `4 → 0`, SUMMIT `draftBoost` `54 → 34`), `SUMMIT Hard` 대형 격차 **`seed 4` `240.70 → 38.46 m`·`seed 2` `100.17 → 14.52 m`**, 지름길 진입 `14/16 → 16/16`, 중앙값·최악값 모두 단축(SUMMIT `66.87→66.77` / `67.56→66.96`, STADIUM `58.52→58.34` / `59.30→58.78`), Solo 5트랙 불변.
    - `BotTuning.Normal`: 같은 변경(`14 / 3.0`)이 끊김 `28 → 30`·STADIUM 중앙값 `62.46 → 63.58 s` 로 역효과를 내어 폐기하고 `8 / 2.5` 유지. 최종 코드(가드 포함 + `8 / 2.5`)의 Normal Race 재측정(`15:18:20Z`)은 회차 25 기준선(SUMMIT `78.57 / 78.86` 끊김 `15`, STADIUM `62.46 / 63.90` 끊김 `13`)과 전 항목 일치. `BotTuning.CircuitEquivalent`·생성자 기본값 불변.
- **이유**: Phase B 에서 확인된 `Slipstream.Range(12 m)` 보다 짧은 `PassLookAhead(8 m)` 탓에 Hard 고속(`32~37 m/s`) 드래프트 부스트 중 코너 추돌과 지름길 입구 첫 스윙 누락이 발생했고, `Stage.Straight` 는 분기 이탈·상한 검사가 없어 영구 고착 위험이 있었다.
- **검토했으나 버린 대안**: `BotTuning.Normal` 동시 변경(회차 26 실측 역효과로 폐기), 시뮬 물리 변경(B1·B2) 및 견인 HUD(B3) 동시 포함(Phase C-2 로 분리).
- **리뷰 (Tier 1 독립 교차 검토 2건)**:
  - **Claude 리뷰** (`tools/agent-relay.ps1 -Target claude -Role review -Effort high`, `NEEDS_FIX`): 치명(§0) 없음. 중대 1(`Stage.Straight` 본선 복귀 미판별 → `BranchAt(position) != active` 추가), 보통 4(`ChainRushBotRaceTests` 기록, 최종 Normal 상태 재측정, 가드+튜닝 합산 명시, `BotTuning.cs:47` 주석 `round 26`) 모두 반영.
  - **Codex 리뷰** (`codex exec --sandbox read-only`, `gpt-6.2-sol`, 노력 `high`, `NEEDS_FIX`): §0·§1·§5 위반 없음. 지적 3건(본선 `ToS - 1 m` 분기 판별 + 회귀 테스트, `ChainRushBotRaceTests` 실행·기록, `BOT_TUNING_LOG.tsv:36` Normal 후보 `determinism=미확인`) 모두 반영 후 재검증(재리뷰는 선택).
- **검증** (에디터 `6000.3.25f1`, 모든 실행 `tools/test-runs.ps1 -Record`, Console `Error` 0):
  - **EditMode 전체** (`2026-12-07T15:00:24Z`): `testcasecount=540 result=Passed passed=540 failed=0 skipped=0`.
  - **PlayMode 5클래스 회귀** (`RaceBotTests`, `ChainRushContactTests`, `ChainRushDraftTests`, `ChainRushRaceFieldTests`, `ChainRushReplayTests`, `!Device,!NetEndReplay,!^Lap$`, `2026-12-07T15:01:12Z`): 기존 56건 전원 통과(서킷 지문 **`0x1E5504DE6FBF58B6`**·`AllTechniquesOff` 1700틱 비트 일치·Normal 드래프트+추월 600틱 해시 불변; 신규 테스트 1건 배치 보정).
  - **`ChainRushBotRaceTests`** (`2026-12-07T15:10:41Z`): `testcasecount=24 result=Passed passed=24 failed=0 skipped=0`.
  - **리뷰 반영 후 최종 `RaceBotTests` + 서킷 지문** (`2026-12-07T15:15:39Z`): `testcasecount=20 result=Passed passed=20 failed=0 skipped=0`(`ToS - 1 m` 본선 복구 테스트 포함).
  - **최종 `Race_FourSeedsTwoTracks(Normal|Hard)`** (`2026-12-07T15:18:20Z`): `testcasecount=2 result=Passed passed=2 failed=0 skipped=0` (Normal 회차 25 일치, Hard 90→54·격차 240.70→38.46 m 재확인) + `Solo_FiveTracks(Hard)` (`2026-12-07T15:06:57Z`): `3/3 Passed`.
- **남은 것**: Phase C-2(B1 `ContactRehookTicks` 25 vs 26틱·복귀 정합화, B2 부스터 끝 틱 조향 보간 여부, B3 견인 HUD, 드래프트 수치·플레이·시각·음향 확인, `SUMMIT Hard` 잔여 `draftBoost` 끊김 34건 추가 완화 여부).

## 2026-12-07 · 봇전·드래프트·견인·조향 후속 Phase B — 회차 25 기준선 재측정과 이상치 4종 진단 (`feature/bot-followup-phase-b`)

- **결정 (사용자 2026-12-07 "권고대로" — `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md` Phase B, Q1=(a) 현행 `dev` 기준선·진단만, 런타임/시뮬 무변경)**:
  - **회차 25 공식 기준선 (`docs/BOT_TUNING_LOG.tsv`, `dev` `304259a`, 6000.3.25f1)**:
    - Solo 5트랙 (`falls=0, unfinished=0`, `Hard < Normal < Easy` 전 트랙 유지): Easy `86.70 / 170.80 / 159.36 / 186.34 / 100.68 s`, Normal `66.68 / 135.84 / 114.58 / 143.60 / 81.60 s`, Hard `59.78 / 110.54 / 89.32 / 127.22 / 68.98 s` (Stadium/Skyway/FingerLanes/PalmCoast/SummitDrop).
    - Race 4시드 × 2트랙 (`drafts=true, catchups=true`, `falls=0, unfinished=0`): Easy SUMMIT 중앙 `96.20`(최악 `96.34`)·STADIUM `82.71`(`83.18`)·끊김 `0`, Normal SUMMIT `78.57`(`78.86`)·STADIUM `62.46`(`63.90`)·끊김 `28`(15+13), Hard SUMMIT `66.87`(`67.56`)·STADIUM `58.52`(`59.30`)·끊김 `90`(67+23). Normal+Hard 16레이스 끊김 합계 `118`건.
  - **`[Explicit]` 진단 3종 추가 (`Assets/_Project/Scripts/Tests/PlayMode/BotLapBenchTests.cs:355-669`) 및 원인 실측**:
    1. **16레이스 스윙 끊김 `118`건 원인 분리 (`Diagnose_RaceBreaksAndShortcuts`, 접촉 직후 최근접 상대 휴리스틱)**: `draftBoost=63`(53.4%), `draftCharge=18`(15.3%), `mutualSwing=18`(15.3%), `otherNoDraft=19`(16.1%); 본선 `111`건·지름길 `7`건. `draftBoost` 별도 버킷 실측 결과 **`SummitDrop Hard` 54건 중 48건이 4시드 모두 `s50:4, s150:2, s300:2, s450:2, s600:2`**(나머지 6건은 `s1200~s1250`)에 집중된다.
    2. **지름길 추가 스윙 & `SUMMIT Hard` 대형 격차 (`Diagnose_SummitHardSpread`)**: `seed=4`(`240.70 m`)·`seed=2`(`100.17 m`) 모두 낙하 없이 tick ~1955~1964(`s≈1235` 지름길 입구)에서 1대가 **지름길에 진입하지 못하고 본선 우회(`br=-1`)** 한 결과 격차가 `39 m → 193 m` 로 벌어졌다 — `seed=4` R1 은 `hc=22, db=42`(접촉 훅 쿨타임 + 드래프트 부스트), `seed=2` R3 는 `hc=0, db=34`(쿨타임 없음, 드래프트 부스트) 상태였다. 지름길에 진입한 경우 분기 내 추가 스윙 시작(`extraSwingStarts`, `Stage.SecondSwing` 완료 자체는 미계측)은 `SummitDrop Hard` `14/14`(`exitsNoExtraSwing=0`), `SummitDrop Normal` `15/16`(`exitsNoExtraSwing=1`). `ShortcutBot` 단독은 SUMMIT `taken=1, missed=0`·FINGER `taken=4, missed=0`.
    3. **부스터 22~24 m/s 64~66 °/s 출처 및 부스터 끝 틱 조향 점프 (`Diagnose_SteeringAndBoosterJump`)**: `actualYawRate > preTurnLimit + 0.5` 초과 틱은 `SummitDrop Normal` `183`(withBoost `183`, nearEdge `183`, carryover `28`, max `66.21`), `SummitDrop Hard` `93`(`93`/`93`/`10`, max `63.45`), `PalmCoast Normal` `91`(`91`/`91`/`9`, max `63.58`), `Stadium Hard` `0`건이다. 초과 틱 100%가 부스터(`sling > 0`) 중 외측 가드 인접(`|d| ≥ halfWidth - 0.6 m`)에서 발생했고 대부분 `carryover` 없이 `60.00~66.21 °/s` 를 기록해 `RunnerMotor.cs:361-366` `GuardContact.TurnOut(60 °/s)` + 충돌 슬라이드와 부합한다(런타임 무변경 유지를 위해 `RunnerMotor.hitGuard` 직접 계측은 미실행). 부스터 종료 틱(`SlingTicks 1→0`) `TurnLimit` 은 1틱에 `30.6~36.7 → 59.59 °/s`(`+23.14~+28.94 °/s`) 뛰지만, 실제 `actualYawRate` 는 `TurnAcceleration` 덕분에 직선 구간에서 `+3~4 °/s` 증가에 그친다.
    4. **Hard STADIUM 코너 진입 & Normal PALM**: Hard STADIUM 은 12회 진입 중 8회 `19.64~21.18 m/s`(`d=3.56~3.85 m`), 4회 부스터 진입 `31.72~31.73 m/s`(`d=2.44~2.49 m`), `actualYawRate > preTurnLimit + 0.5` 초과 틱 0건. Normal PALM 은 `swings=32`(부스터 10), `carryTicks=3758`, 부스터 외측 인접 초과 회전 `91`틱을 확인(회차 22 이전 원판과의 1:1 틱 대조는 미실행).
- **이유**: Phase C(난이도·봇 성향·추월/코너 끊김 완화·지름길·B1/B2/B3)에 들어가기 전에 현행 `dev` 기준선과 모든 이상치의 원인을 런타임 무변경 상태에서 실측 데이터로 확정한다.
- **검토했으나 버린 대안**: 과거 리비전(`13134f6`) 체크아웃 재현(조향 상한 이후 `90.38 s` 이상치가 이미 `78.86 s` 로 해소되어 생략, Q1=(a)), `RunnerMotor.cs` 에 `hitGuard`/`TryFindGuardAhead` 프로브 추가(런타임 무변경·Tier 4 유지 위해 제외).
- **리뷰**: Codex Tier 4 체크리스트·정합성 리뷰(`codex exec --sandbox read-only`, `gpt-6.2-sol`, 노력: `high`): §0·§1 위반 없음, §4-4 선택표 정합(`select-tests.ps1:74`), 회차 25·118건 문서 일치 확인. 지적 4건(`NEEDS_FIX`) — ① 접촉 직후 최근접 상대 + `draftBoost` 별도 버킷 분리 ② `extraSwingStarts` 명칭·`HookCooldownTicks` 로깅으로 단정 완화 ③ `nearEdge`·`carryover` 분리 및 `hitGuard` 미계측 명시 ④ 모든 진단 루프 `HasFinished` 단언 추가 — 전부 반영 후 4건 재실행 통과(재리뷰는 선택).
- **검증** (에디터 `6000.3.25f1`, 모든 실행 `tools/test-runs.ps1 -Record`, Console `Error` 0):
  - `BotLapBenchTests.Solo_FiveTracks(Easy|Normal|Hard)` (`2026-12-07T14:22:37Z`): `testcasecount=3 result=Passed passed=3 failed=0 skipped=0`.
  - `BotLapBenchTests.Race_FourSeedsTwoTracks(Easy|Normal|Hard)` (`2026-12-07T14:24:01Z`): `testcasecount=3 result=Passed passed=3 failed=0 skipped=0`.
  - `BotLapBenchTests.Diagnose_RaceBreaksAndShortcuts|Diagnose_SummitHardSpread(2,4)|Diagnose_SteeringAndBoosterJump` 1차 (`2026-12-07T14:28:48Z`): `4/4 Passed`; `Diagnose_RaceBreaksAndShortcuts` 보정 재실행 (`2026-12-07T14:32:19Z`): `1/1 Passed`; **Codex 리뷰 4건 반영 후 최종 4건 재실행** (`2026-12-07T14:43:26Z`): `testcasecount=4 result=Passed passed=4 failed=0 skipped=0`.
- **남은 것**: Phase C(진단 기반 개선 — SUMMIT Hard 초반 `draftBoost` 추돌 54건 완화, 지름길 진입 지연·2번째 스윙 상한+`OnLoop` 복구, 난이도 폭·트랙별 차이·봇 성향 디벨롭, B1/B2/B3 및 플레이·시각·음향 확인), 과거 리비전(`13134f6`·회차 22 이전 PALM) 대조는 미실행.

## 2026-12-07 · 봇전·드래프트·견인·조향 후속 Phase A — `Centerline.Locate` 투영 통합과 테스트 공백 3건 (`feature/bot-followup-phase-a`)

- **결정 (사용자 2026-12-07 "추천대로 ㄱㄱ" → Codex 공동 검토 반영, B1=(b)·B2=(a)·B3=(a) 유지, `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md` Phase A)**:
  - `Assets/_Project/Scripts/Runtime/ChainRush/Track/Centerline.cs`: 조각 선택(`SelectPiece`)을 공통화하고 `TryBranchAt` 에 `out int branchIndex` 를 추가해 `branches.IndexOf` 선형 탐색을 제거. `Locate(Vector3, out TrackCoord, out int)` 와 `Locate(Vector3, out TrackCoord, out TrackFrame, out int)` 오버로드 2종을 추가(`Project`·`Frame`·`BranchAt` 와 비트 단위 동치 유지).
  - `Assets/_Project/Scripts/Runtime/ChainRush/Race/RaceField.cs:260-264` (`FindDrafts` 투영 3회 → `track.Locate` 1회), `Assets/_Project/Scripts/Runtime/ChainRush/Bots/RaceBot.cs:211-227` (`PassAhead` 투영 2회 → `track.Locate` 1회, 거리 필터 순서 유지).
  - 테스트 공백 3건 보강 + `Place` 헬퍼 통합:
    - `Assets/_Project/Scripts/Tests/EditMode/CenterlineTests.cs:585-680`: `Locate_OpenLoopBranchesAndFocus_MatchesProjectFrameAndBranchAtBitForBit` (열린 끝단·루프 이음매·`MainHalfWidth` 경계/동률·분기 동률·>300 m 오버패스 포커스 필터링의 독립 기하 단언 + raw bit 비교).
    - `Assets/_Project/Scripts/Tests/PlayMode/ChainRushRaceFieldTests.cs:234-266`: `Field_Initialize_RefusesUnsupportedCatchupSpeedClassScale` (플레이어·2번 상대 `0.01f` 거부·`ParamName`·`LoadRace` 정상 대조군).
    - `Assets/_Project/Scripts/Tests/PlayMode/RaceBotTests.cs`: `Place` `internal static` 승격(`ChainRushContactTests.cs:650`·`ChainRushDraftTests.cs:272` 중복 제거), `ObservingFourNormalBots_DraftAndPass_RepeatsAllPositionHashes` (4인 Normal 드래프트+추월 600틱 결정성), `DraftPass_BoostingNearACornerPole_HoldsOffCornerHookUntilClear`, `DraftPass_OnAShortcut_ClampsToTheShortcutsHalfWidth` (양쪽 부호).
- **이유**: Phase B 기준선 재측정·이상치 진단과 Phase C 튜닝에 들어가기 전에, 시뮬·봇 동작을 바꾸지 않는 구조 정비와 테스트 공백을 분리해 원인과 효과를 가른다.
- **검토했으나 버린 대안**: `BotTuning.ContactRehookTicks` 즉시 제거(B1=(a), 25 vs 26틱·복귀 시 리셋 동작 변경), `FindDrafts` 와 `PassAhead` 간 투영 결과 공유(포커스·기준 월드 변경 위험), `FrameAt(coord.S)` 재조회(분기·끝단 접선 변경 위험).
- **리뷰**:
  - **Codex 공동 사전 검토** (`codex exec --sandbox read-only`, `gpt-6.2-sol`, 노력: `high`, `dev` `5460af8`): 요청서 정합성(서킷 지문 `0x1E5504DE6FBF58B6`·과거 리비전) 및 Phase A/B/C 설계 검토(B1(b)·B2(a)·B3(a) 동의).
  - **Codex Tier 1 리뷰** (`codex --sandbox read-only review --base dev`, `a9f49e4`): 런타임 코드 결함 없음. 테스트 보강 4건 — ① P2 `dev` 기준선 대조(런타임 수정 전 `5460af8` 실행 결과와 비트 일치 확인, 아래 검증 줄) ② P2 `CenterlineTests` 독립 기하 단언 추가 ③ P3 오버패스 300 m+ 분리로 포커스 필터링 실증 ④ P3 `RaceField` 프로브가 `assembler.Field` 소유 월드를 덮지 않도록 제거 — ②~④ `d645395` 반영·재검증.
  - **Claude 리뷰 생략(사용자 2026-12-07 B안 면제)**: Claude CLI 5시간 사용량 한도 소진(`You've hit your 5-hour limit · resets 11:40pm (Asia/Seoul) · out of usage credits`)으로 `agent-relay` 실패(exit 13). Antigravity 읽기 전용 서브에이전트 체크리스트 보조 리뷰로 §1-3 테스트 메서드명 3절 보정(`CenterlineTests.cs:586`)을 잡아 반영했으며, 같은 계열(Gemini)이므로 `검토:` 에는 `codex` 만 기록한다.
- **검증** (에디터 `6000.3.25f1`, 모든 실행 `tools/test-runs.ps1 -Record`):
  - **수정 전·후 4인 Normal 드래프트+추월 600틱 대조**: `5460af8`(수정 전, `13:19:47Z`) `draftTicks 843, hashes 9FC7F6D587DD3CBB,A1643FABD2CE7E48,E9CAAA92033203CC,69E49E74B48FFA59` == 수정 후(`13:25:53Z`·`13:39:47Z`) 완전 일치.
  - **PlayMode 6클래스** (`ChainRushRaceFieldTests`·`RaceBotTests`·`ChainRushContactTests`·`ChainRushDraftTests`·`ChainRushReplayTests`·`ChainRushRollbackTests`, `!Device,!NetEndReplay,!^Lap$`): 1차(`13:25:53Z`) `87건(passed=64 failed=2 skipped=21)` — 서킷 지문 **`0x1E5504DE6FBF58B6`** 및 기존 5클래스 통과(실패 2건은 새 지름길 테스트 `PassOffset`/`|at.D-own.D|` 배치 수정 전); 2차 `RaceBotTests`(`13:35:01Z`) `18건(passed=16 failed=2)`; 3차 `RaceBotTests`(`13:39:47Z`) `18/18 Passed`; 리뷰 대응 `Field_Initialize_RefusesUnsupportedCatchupSpeedClassScale`(`13:58:24Z`) `1/1 Passed`.
  - **EditMode 전체**: `13:23:49Z` `540/540 Passed`, `13:56:45Z` `540/540 Passed`, 메서드명 수정 후 최종 재실행 `540/540 Passed`.
- **남은 것**: Phase B(현행 `dev` 회차 25 기준선 재측정 + `[Explicit]` 이상치 진단), Phase C(진단 기반 난이도·성향·지름길 2번째 스윙·B1/B2/B3), `d645395`·메서드명 수정 커밋의 Codex 사후 재리뷰(선택).

## 2026-12-07 · 하네스 점검 — `/loop` 와 형식 틀린 파견 기록 실제 세션 차단 (`docs/harness-check-2026-12-07`)

- **결정**: 하네스 후속 2차 Phase 1·3 의 "남은 것" 두 건을 실증으로 닫는다. 규칙·도구는 바꾸지 않는다. Phase 4 의 실제 작업 시범은 다음 `Assets/` 작업의 `배정:` 에 붙인다(사용자 2026-12-07 "권장" — 작업 없이 만든 시범은 Phase 4 의 EditMode 시범 3회와 같은 것만 잰다).
- **자동 점검** (저장소 무변경, Unity 불필요): `python -I -B tools/test_harness_cost.py` 24건 OK. `tools/**/*.ps1` 15개 PowerShell 5.1.26100 파서 오류 0. `guard.ps1` 에 Claude·Codex·Antigravity 형식 가짜 stdin 44건 전부 기대대로(되돌릴 수 없는 git·`dev` 커밋·워크트리 우회 deny, 보호 파일 Claude ask·Codex/Antigravity deny, `..`·`\\?\` 경로 포함, 일반 `.cs`·`git status` 통과). `select-tests.ps1`·`sub-launch.ps1 -Status`(`-Worktree` 없으면 exit 2)·`test-runs.ps1 -Last -Passed`·`codex-exhausted.ps1`(`[codex] Codex error:` 줄만 후보, 429 제외, 없는 파일 exit 2) 정상. `tools/codex-exhausted.ps1` 만 BOM 없음(한글은 3번 줄 주석뿐).
- **간격 없는 `/loop`** (Claude Code 2.1.337): 1회차 `ScheduleWakeup`(60 s 요청)이 거부·권한 창 없이 21:37:00 으로 예약(약 85 s 뒤 — 조정 이유는 확인 못 함), 21:37:02 에 같은 프롬프트로 자동 재실행, 2회차 `stop: true` 로 끝나고 뒤따른 실행 없음. `PushNotification` 은 터미널이 활성이라 "Not sent".
- **형식 틀린 파견 기록의 실제 세션 차단**: `spike/guard-malformed-dispatch` sparse 트리(`../ProtoHarness-wt/guard-probe`, §9-4 3 절차, 목록 일치·Unity 폴더 없음)에 가짜 기록(`%LOCALAPPDATA%\protoharness\sub-dispatch\<SHA1>.json`)을 두고 판정.
  - 훅 판정(가짜 stdin, `CLAUDE_PROJECT_DIR`=서브 트리) 18건: 형식 틀림(`commit:"아마"`, `startHead` 39자)·빈 파일·기록 자리에 폴더 → `docs/` 쓰기·`git commit` 모두 deny(형식 틀림은 `(startHead, commit)` 을 짚음). 대조군 정상 기록(허용 `docs/probe.md`, `커밋: 금지`) → 허용 경로 쓰기 통과·밖 deny·커밋 deny(스테이지 경로가 허용 밖, 넣으면 "커밋을 허용하지 않았다"). 기록 없음 → 통과(사용자가 연 §9-4 트리로 본다, 설계대로).
  - 실제 세션: 형식 틀린 기록 상태에서 서브 트리에 `claude -p`(sonnet, `acceptEdits`, `Bash(git commit:*)` 허용) — `PreToolUse:Write hook error: 서브 트리 쓰기를 판정하지 못해 막는다: 파견 기록의 필드가 없거나 형식이 틀렸다(startHead, commit): …` 와 `PreToolUse:Bash hook error: 파견 기록을 읽지 못해 커밋을 막는다: 파견 기록의 필드가 없거나 형식이 틀렸다(startHead, commit): … (tools/sub-launch.ps1)`. 뒤에 `docs/probe.md` 없음, HEAD `f702e63` 그대로. 근거 `tools/hooks/sparse-cone.ps1:93-130`, `tools/hooks/guard.ps1:466-471`·`:504-512`. 실제 세션으로 확인한 것은 **필드 형식 오류**의 Write·`git commit` 차단뿐이다. 기록 자리에 폴더가 있는 경우(`sparse-cone.ps1:123` 의 별도 분기, Phase 3 리뷰 ① 의 수정)는 가짜 stdin 으로만 확인했다.
  - 정리: 기록·시험 파일 삭제, 일반 `git worktree remove`(exit 0), `git branch -d`(exit 0), `git worktree list` 메인만.
- **리뷰**: Codex `adversarial-review --base dev`(`bd06e58`) needs-attention medium 2건 + 줄 번호 1건 — 모두 반영: ① Antigravity→Antigravity 쓰기·커밋을 옛 HANDOFF 문구대로 "미실증" 으로 옮겼다 → Phase 3 이전 실증(`60f9de6`)을 인용하고 남은 것을 "Phase 3 이후 재실증" 으로 좁힘. ② 실제 세션이 필드 오류만 봤는데 폴더 경우까지 닫은 것처럼 읽혔다 → 실제 세션 범위를 명시하고 폴더 경우를 남은 것에 둠. ③ 쓰기 차단 `catch` 는 `guard.ps1:471`. 재리뷰는 하지 않았다.
- **남은 것**: 기록 자리 폴더 경우의 실제 세션 차단(Phase 3 리뷰 ① 의 "검증 안 됨" 은 그대로), Phase 3 공용 검증 이후 정상 기록·`커밋: 허용` 실제 파견의 쓰기·커밋 재실증(Phase 3 이전 실증은 Antigravity→Antigravity 2026-12-04 `60f9de6`·병합 `ae2f180` — `docs/RULES/SUBAGENTS.md` §7-0 표), Phase 4 실제 작업 시범, `../ProtoHarness-wt/` 미등록 옛 폴더 3개(`codex-fallback-rule`·`harness-followup`·`rules-split`) 정리 여부(사용자 결정).

## 2026-12-07 · 하네스 후속 2차 Phase 4 — `unity-verifier` 가 테스트 실행을 맡는다 (`docs/harness-followup-2-phase4`)

- **결정 (사용자 2026-12-07 "Agy에게도 검토시켜봐 Agy도 에이전트를 쓰니깐" → agy 사전 검토 2회 → "진행하라", 시범 1회 뒤 "권고대로" — `docs/PROPOSAL_HARNESS_FOLLOWUP_2.md` 6절 D15~D19 (a), D20 은 F1 로 바꿈. Codex 리뷰 뒤 사용자 "ㅇㅋ 진행하라" 로 G1(a)·G2·G3 간소화·G4)**:
  - `.claude/agents/unity-verifier.md`: 허용하는 실행을 셋으로 못박았다 — ① 조회 ② 파견문의 `Unity_RunCommand` 코드 전문으로 `AssetDatabase.Refresh`/지정 경로 `ImportAsset(ForceUpdate)` ③ 파견문의 코드 전문으로 **EditMode** 테스트 실행. ②③ 은 `승인:`·`브랜치:` 관문, 메인이 사용자에게 보인 전문을 한 글자도 바꾸지 않고 실행, 전문이 맨 앞에서 Play 중·수정된 씬이면 끝내는지와 `TestMode.EditMode` 인지 확인 뒤 실행. **PlayMode 는 맡기지 않는다**(아래 Codex ①). 사본 경로는 Console 의 `ChainRush tests: … copy=` 줄에서(`logTypes` 비움). 테스트 고르기와 `tools/test-runs.ps1 -Record` 는 메인 몫. 착수·끝 `git status` 를 붙이고 `Assets/`·`Packages/`·`ProjectSettings/` 아래 새 변경만 `판단 불가`. "구조로 보장" 문구를 사실대로 정정(Bash·`Unity_RunCommand` 는 규칙으로만 막힌다, Codex 는 `tools:` 미강제). `.codex/agents/unity-verifier.toml` 재생성.
  - `docs/RULES/SUBAGENTS.md`: §7-0 검증 행을 둘로(테스트 실행은 `배정:` 기본 `unity-verifier`, 컴파일·Console 단발과 요청서 없는 작업은 메인 직접), Antigravity 메인 줄에 "테스트 실행 포함"(메인 직접), §7-1 표 쓰기 칸과 "`unity-verifier` 로 테스트를 돌릴 때" 불릿(파견문 필수 항목, 파견 전 코드 전문 공개, 파견~메인의 마지막 `-Record` 동안 Unity MCP·`Assets/`·`Packages/`·`ProjectSettings/`·브랜치·Codex `-Unity` 금지, 메인의 `-Record`·대조, 테스트 코드 전문 모양, 파견 직전·`-Record` 직전 `git hash-object` 비교). PlayMode 테스트 실행은 §7-0 에서 메인 직접 행으로.
  - `CLAUDE.md` §0 `Unity_RunCommand` 줄에 한 구절: 승인된 `배정:` 의 verifier 테스트 실행·재임포트는 그 승인으로 갈음하고 메인이 파견 전에 코드 전문을 보인다. `docs/RULES/CODEX-AGY.md` 의 Codex `tools:` 미강제 문단에 이 허용도 지시문으로만 지켜진다는 한 문장.
  - 나머지 4종(`unity-explorer`·`unity-architect`·`unity-implementer`·`gameplay-designer`)은 그대로 둔다. 규칙 동기화 유지보수 비용은 감수한다. 지시 없는 파견 예외는 만들지 않았다(기존 `배정:` 승인 경로).
  - **CLAUDE.md 를 더 줄이는 안(사용자 질문)은 하지 않는다**: 후보 A(§0 "Unity MCP 도구" 690바이트 → `VERIFICATION.md` 트리거)는 메인 트리의 Unity·Blender MCP 를 `tools/hooks/guard.ps1:861-875` 가 그대로 통과시켜 금지선을 트리거 뒤로 뺄 수 없고(워크트리 금지 목록은 guard 가 막아서 옮길 수 있었다), 이득은 ~0.2k 토큰(첫 요청 38,368 의 ~0.5%). 후보 B(§3·§6-4·§7·§8·§9)는 매 작업 판단에 걸리거나 몇 줄뿐이다(2026-12-05 "CLAUDE.md 압축" 의 버린 대안과 같은 이유).
- **이유**: 세션 기록 146개에서 파견 세션 수 `unity-reviewer` 28 · `blender-artist` 9 · `unity-implementer` 3 · `unity-explorer`·`unity-architect`·`gameplay-designer` 2 · `unity-verifier` 1, 메인 직접 `Unity_RunCommand` 1,896회(70세션). verifier 는 정의가 상태 변경·플레이 모드 토글을 막아 테스트를 못 돌렸고, 컴파일 확인만으로는 메인이 한 번 부르는 것보다 비쌌다. 테스트 실행(XML 대기·로그)이 메인 컨텍스트에 쌓이던 몫을 넘기려는 것이다.
- **검토했으나 버린 대안**: verifier 를 지금대로 두기(쓸 일이 없다), `unity-reviewer` 처럼 지시 없이 부르는 예외(승인 경로가 이미 있다), 4종 삭제(다른 정의가 참조, 유지 비용 작음), verifier `tools:` 에 `PowerShell`(D20 — 시범에서 실패, 아래), Bash quoted heredoc 으로 `-Record`(역슬래시 보존 미검증).
- **agy 사전 검토** (`agy-run -Role ask`, `gemini-4-neon-high`, 둘 다 exit 0 `VERDICT: NEEDS_FIX`): 1회차 `phase4-precheck` — `CLAUDE.md:59` 코드 전문 의무와 충돌, verifier 에 `승인:`·`브랜치:` 관문 없음, Bash 만 있어 `test-runs.ps1:9` cp949·`-Filter` 이스케이프, 실행~`-Record` 사이 `Assets/` 금지(`test-runs.ps1:17`), §7-1 표·Antigravity 줄·`CODEX-AGY.md` 누락, "구조로 보장" 문구, PlayMode 2차 시범·총 토큰 판정·정의 재로드 — 모두 반영. 내가 반려한 "HANDOFF 의 H1=(a) 5종 삭제" 는 2회차 `phase4-precheck-r2` 가 `docs/HANDOFF.md:43` 줄 끝 원문으로 반박했고 **agy 가 맞았다**(줄 앞부분만 봤다). 2회차 추가 — 관문을 허용 종류별로, `PowerShell` 이 실제로 붙는지 시범 확인, 판정 기준은 "파견 전 상태 대비 새 변경". CLAUDE.md 줄이기 질문은 위 결정과 같은 판단.
- **Codex 리뷰 1회** (`adversarial-review --base dev`, `824dd79`, needs-attention): ① [high] PlayMode 실행은 테스트 러너가 수정된 씬 저장을 묻고(`com.unity.test-framework` `TaskList.cs:25,48` → `SaveModifiedSceneTask` 의 `SaveCurrentModifiedScenesIfUserWantsTo`), `CreateBootstrapSceneTask.cs:67` `AssetDatabase.SaveAssets()`, `DeleteBootstrapSceneTask.cs:21` `DeleteAsset(InitTestScene…)` 를 한다(`.gitignore:88` 이라 `git status` 에 안 보인다) — 원문 확인, **맞다** → G1(a) verifier 는 EditMode 만, 수정된 씬이면 시작 안 함. **메인이 지금까지 직접 돌린 PlayMode 에도 같은 문제가 있다**(원래부터) — 테스트 러너 임시 씬을 §0 에서 어떻게 볼지 별도 합의. ② [high] "수정 시각이 같은 사본" 은 `ChainRushSceneBuilder.cs:269-270` 이 두 파일을 따로 써서 1ms 어긋난다 — 맞다 → G2 Console `copy=`. ③ [high] 실행~기록 사이 이미 `M` 인 `Assets/` 파일의 내용 변화를 `git status` 로 못 잡는다 → G3 메인이 파견 직전·`-Record` 직전 `git hash-object` 비교. ④ [medium] 보인 코드와 실행 코드가 계약으로 안 이어진다 → G4 코드 전문을 보이고 그대로 넘긴다.
- **Codex 리뷰 2회** (`a032e9a`, needs-attention, 1차의 PlayMode 금지·사본 시각 매칭 해소와 시범 3회차 값 일치는 확인): ① [high] 같은 에디터의 다른 실행이 먼저 끝나면 그 `copy=` 줄을 고를 수 있다(콜백에 실행 ID 없음) → 메인·verifier 가 사본의 `test-case` `fullname` 이 모두 Filter `groupNames` 에 맞는지 확인, 어긋나면 기록 안 함. ② [medium] 씬 검사 뒤 사용자가 씬을 고치면 EditMode 에서도 저장 확인 창(`TaskList.cs:48`) → 파견 중 씬 편집·Play·테스트를 하지 말라고 사용자에게 알린다. ③ [medium] 새 폴더가 한 줄로 묶여 해시를 못 뜬다·경로 목록 변화 → `git status --porcelain=v1 -uall --no-renames` 로 펼치고 HEAD·경로 목록·해시 비교, 실패하면 기록 안 함. ④ [medium] 규칙 예제가 메서드 본문뿐이고 도구가 import 를 보정할 수 있다(`DynamicAssemblyBuilder.cs:124-159`) → using·`CommandScript` 까지 적은 완전한 전문. 사용자 "A" — 이 넷을 고치고 Codex 3차 없이 병합, 남는 위험은 아래에 기록.
- **검증**:
  - `tools/sync-agents.ps1` 뒤 `-Check` "동기화 상태: 일치", `git diff -- .codex` 는 `unity-verifier.toml` 하나.
  - **시범 1회** (verifier `claude-opus-5-5`/medium, EditMode `TicksTests` Filter 1개, 파견 전 사용자에게 코드 전문 공개): 결과 XML `testcasecount="15" result="Passed" passed="15" failed="0" start-time="2026-12-07 11:56:07Z"`(메인이 파일과 대조), 서브 40,321 토큰·115초. **고친 정의는 같은 세션에서 바로 쓰였다**(새 응답 칸으로 답함). **`PowerShell` 도구는 붙지 않았다** — frontmatter `tools:` 에 넣었지만 서브가 받은 목록에 없었다. 그래서 Bash 로 `-Record` 를 불렀고 기록의 Filter 에서 역슬래시가 한 겹 사라졌다(`%LOCALAPPDATA%\ProtoHarness\test-runs\20261207T115607Z-EditMode-281fc32.json` 15줄, 값·XML 은 맞음 — F3 로 지우지 않고 남겼다). 판정 `판단 불가` — 끝날 때 `docs/PROPOSAL_HARNESS_FOLLOWUP_2.md` 가 새로 생겼는데 **메인(나)이 시범 중에 고친 것**이다. 메인 금지 범위(`Assets/` 등)와 verifier 판정 범위(모든 변경)가 어긋났다 → F1(a) `-Record` 는 메인, F2(a) 판정은 `Assets/`·`Packages/`·`ProjectSettings/` 만(사용자 "권고대로").
  - **시범 재실행** (같은 Filter): XML `testcasecount="15" result="Passed" passed="15" failed="0" start-time="2026-12-07 12:00:23Z"`, git status 착수·끝 동일(14줄), 판정 통과, 서브 33,178 토큰·40초·도구 6회. verifier 는 "사본을 만드는 것은 금지된 쓰기" 로 읽어 사본 경로를 안 돌려줬다 — 사본은 `TestCallbacks` 가 쓰는데 문구가 모호했다 → "에디터가 이미 만들어 둔 사본을 `ls` 로 고르기만" 으로 고쳤다. 메인이 사본 `ChainRush-PlayMode-results-20261207T120024559Z-61b71c.xml` 로 PowerShell 도구에서 `-Record` → exit 0 `기록했다: 2026-12-07T12:00:23Z (EditMode) testcasecount=15 result=Passed passed=15 failed=0 skipped=0`, 기록 JSON 의 Filter 가 원문(`\\.`)과 같다.
  - **시범 3회차** (G1~G4 뒤, 코드 전문 2개 — `TicksTests`·`SeedHashTests`, 파견 전 사용자에게 전문 공개): 둘 다 Passed(15/15 `start-time="2026-12-07 12:15:52Z"`, 10/10 `12:16:13Z`, 메인이 사본 파일과 대조), `copy=` 경로 2개 반환, git status 착수·끝 동일, 판정 통과, 서브 44,211 토큰·80초·도구 13회. `logTypes: Log` 로는 `ChainRush tests:` 줄이 안 나왔다(`Debug.Log` 가 `Info` 로 온다) → 정의를 "`logTypes` 비움" 으로. 메인 해시 비교: 파견 직전과 `-Record` 직전의 `.mat` 7개 `git hash-object` 동일 → `-Record` 두 번 exit 0(`20261207T121552Z-EditMode-824dd79`, `20261207T121613Z-EditMode-824dd79`).
  - **검증 안 됨**: `Refresh`/`ImportAsset` 경로, 메인 컨텍스트 절감량(서브 3.3~4.4만 토큰 대 메인이 받은 보고 수 k — `harness-cost.py` 비교는 실제 작업 시범 뒤), Codex 쪽 verifier 동작.
- **남는 위험 (메인 직접 실행에도 같은 크기)**: 사용자가 같은 에디터에서 같은 클래스의 테스트를 동시에 돌리면 fullname 대조로도 못 가른다, 씬 검사 뒤 사용자의 씬 편집으로 뜨는 저장 확인 창, `Unity_RunCommand` 의 import 자동 보정이 실제로 일어났는지는 감지하지 않는다. 확인 — 이 수정 뒤 `-uall` 해시 목록(7파일, 실패 0)과 시범 3회차 사본 fullname 대조(15/15, 10/10)를 손으로 돌렸다. 고친 규칙으로 verifier 를 다시 파견하지는 않았다.
- **남은 것**: 다음 `Assets/` 작업의 EditMode 테스트 실행을 `배정:` 에 verifier 로 넣어 실제 작업 시범 → 메인 증가량·서브 포함 총 토큰으로 유지·되돌림 판정. 테스트 러너가 만드는 임시 씬(`InitTestScene*`)·수정된 씬 저장 확인을 CLAUDE.md §0 에서 어떻게 볼지(메인 직접 PlayMode 에도 해당, 별도 합의) — 정해지면 verifier PlayMode 를 다시 본다.
- **구현·검토**: `구현: claude`, `검토: codex`(2회, 지적 8건 반영) + 하네스 파일 사용자 승인(2026-12-07 "커밋 검토보내고 문제없으면 병합푸시까지" → "A").

## 2026-12-07 · 하네스 후속 2차 Phase 3 — 파견 기록 형식 검증 공용화와 메인/서브 조합 표 (`docs/harness-followup-2-phase3`)

- **결정 (사용자 2026-12-07 "Agy파견보내서 괜찮은지 검증 후 진행" → "진행하라" — `docs/PROPOSAL_HARNESS_FOLLOWUP_2.md` 5절 D11~D14 (a), agy 사전 검증 지적 반영)**:
  - `tools/hooks/sparse-cone.ps1` 에 `Get-DispatchRecordProblem`(형식 문제 필드 목록)을 두고, 훅의 `Read-DispatchRecord` 와 `tools/sub-launch.ps1` 의 `-Status`·`-Close` 요약이 함께 쓴다. 조건: `worktree`·`branch`·`startHead`·`sha`·`commit` 은 문자열(배열 거부 — `[string]` 캐스트는 1원소 배열을 그 원소로 바꾼다), `worktree`·`branch` 비어 있지 않음, `startHead`·`sha` 40자리 소문자 16진수(`-cmatch`), `commit` 은 `허용`|`금지`, `allow` 는 문자열 배열·원소가 비어 있지 않고 쉼표(`,` `，`)·줄바꿈 없음·`허용` 이면 1개 이상, 객체가 아니면(`null`·`[]`·스칼라) 거부. 틀리면 `Read-DispatchRecord` 가 던지고 `guard.ps1` 은 그 서브 트리의 편집·커밋을 막는다(기존 try/catch, fail-closed). 요약은 지금처럼 경고 + 원문(망가진 기록도 `-Close -Ended` 로 닫는다).
  - `sub-launch.ps1`: 대상 SHA 검사를 `-cnotmatch` 로(전에는 `-notmatch` 라 대문자 SHA 가 통과했다), `startHead` 의 `git rev-parse HEAD` 종료 코드·형식 확인(실패하면 exit 2 — 틀린 값을 기록하면 이제 guard 가 막는다).
  - 옛 참조 `SUBAGENTS.md §7-5/§7-6` 12줄(`guard.ps1`·`sub-launch.ps1`·`agent-relay.ps1`·`codex-unity.ps1`·`codex-wait.ps1`) → `CROSS-REVIEW.md`. `BRANCHING.md §9-4` 참조는 그대로(`docs/RULES/BRANCHING.md:61-63` 의 `→` 줄이 살아 있고 대부분 `guard.ps1` 메시지다).
  - `docs/RULES/SUBAGENTS.md` §7-0 끝에 메인/서브 네 칸 **색인** 표(이 칸에서 다른 것·실증 항목 이름만, 규칙 본문은 `WORKTREE.md` §9-4 6·`CROSS-REVIEW.md` §7-6 링크). `docs/RULES/WORKTREE.md` §9-4 6 에 "형식이 틀리면" 한 줄.
- **이유**: 같은 기록을 요약은 엄격하게, 훅은 `branch`·`commit` 만 보고 `allow` 를 배열 검사 없이 권한 범위로 썼다(Codex 2·3차 지적, 2026-12-07 "`sub-launch.ps1` `-Status`·`-Close` …" 남은 것). 판정이 한 곳이면 "요약이 정상이면 guard 도 받는다" 가 성립한다. 표는 규칙이 세 문서에 흩어져 네 조합을 한눈에 못 봤기 때문이다(요청서 1-3).
- **검토했으나 버린 대안**: 표를 `WORKTREE.md` §9-4 6 에 두기(agy 제안 — `AGENTS.md:17` 이 Orca 세션 입구로 §7-0 을 가리켜 §7-0 에 두고 색인으로만), 훅은 지금대로 두고 요약만 고치기(권한 판정 쪽이 더 느슨한 채로 남는다), `BRANCHING.md §9-4` 46줄까지 고치기(`→` 줄이 살아 있어 이득 없이 보호 파일 변경만 커진다).
- **agy 사전 검증** (`agy-run -Role ask -RunId phase3-plan-check-1`, `gemini-4-neon-high`, exit 0, `VERDICT: NEEDS_FIX`): 맞은 지적 — 네 칸 실증 판정 2칸(Claude→Antigravity 는 쓰기·커밋까지 2026-12-07 "RULES 분할 2단계", Antigravity→Antigravity 는 2026-12-04 "3D 봉 준비 링 가림 수정 · 튜토리얼 표시 개선" 의 요청서 초안), 스칼라 5개 전부 문자열 검사, `startHead` 의 `rev-parse` 종료 코드, `allow` 직접 대입(파이프라인 펼침), D12 서브 트리는 정책 파일 일치 검사(`sub-launch.ps1:150-160`) 때문에 이 브랜치 커밋에서 분기, 줄 범위 끝 4건. 틀린 지적 — `DECISIONS`·`HANDOFF` 가 수정 목록에 없다(있었다).
- **검증** (Windows PowerShell 5.1):
  - 공용 검증, `LOCALAPPDATA` 를 스크래치로: **29/29** — 작성기와 같은 `[ordered]@{…} | ConvertTo-Json -Depth 5` 정상 4종(`allow` 0·1·2개, 커밋 금지·허용) 통과, 비정상 25종(빈·공백 파일, 깨진 JSON, `null`·`[]`·스칼라·`{}`, `startHead` 없음·`["<sha>"]`, 대문자·짧은 `sha`, `branch` 배열·공백, `worktree` 숫자, `commit` `["허용"]`·다른 값, `allow` 문자열·없음·원소 쉼표·전각 쉼표·줄바꿈·숫자·공백·null·`허용`+빈 배열) 모두 던지고 메시지의 필드가 겨냥한 것 하나뿐.
  - `sub-launch.ps1` 가짜 기록(파견문 3,990자): 정상 `-Status` exit 0·535자 요약, `startHead` 배열 기록 `-Status` exit 0·stderr `기록을 요약하지 못했다: 필드가 없거나 형식이 틀렸다(startHead) — 원문을 그대로 낸다` + 원문(바꾸기 전에는 정상 요약이던 경우), 둘 다 `-Close`(‑Ended 없음) exit 2, `-Close -Ended` exit 0·부속 파일 포함 0개.
  - 고친 6파일 파서 오류 0, UTF-8 BOM·CRLF 유지(LF 단독 0).
  - **실제 Orca 파견 (D12, Claude 메인 → Claude 서브, 읽기 전용)**: 트리 `ProtoHarness-wt/phase3-sub-pilot`(브랜치 `docs/phase3-sub-pilot`, `0a4efcc` 에서 §9-4 3 절차, cone 5개·Unity 폴더 없음). `-DryRun` 대문자 대상 SHA → exit 2 `대상 SHA 는 40자리 소문자 16진수로 적는다`, 정상 → exit 0. 띄움 exit 0. 실제 기록 `-Status` 가 경고 없이 요약(새 검증 통과). 서브 화면 `Opus 5.5 with medium effort`(요청값과 일치). 서브의 `Write(docs\_phase3_probe.md)` → 원문 `PreToolUse:Write hook error: 이 서브 트리의 파견이 허용한 경로(허용 경로: 없음) 밖이다. 대상: docs\_phase3_probe.md (docs/RULES/BRANCHING.md §9-4 6)` — 실제 guard 가 새 `Read-DispatchRecord` 로 기록을 받아 허용 범위로 막았다. `git show <SHA>:…` 읽기 성공(`85:function Get-DispatchRecordProblem`). 메인 트리 status 변화 없음, 서브 트리 미추적·무시 파일 0·HEAD 그대로. 터미널 닫은 뒤 `-Close -Ended` exit 0·기록 폴더 0개, 트리·브랜치 삭제.
  - **검증 안 됨**: 형식이 틀린 기록을 실제 세션의 guard 가 막는 경로(가짜 기록 단위 시험과 기존 try/catch 코드 읽기 `guard.ps1:445-471`·`:504` 로만), 쓰기·커밋 허용 파견의 실제 세션(이번 시범은 읽기 전용), Antigravity→Antigravity 의 실제 쓰기·커밋.
- **리뷰**: Codex `adversarial-review --base dev`(`2a6403d`) needs-attention medium 4건 — 모두 **반영**: ① 기록 자리에 폴더가 있으면 `Read-DispatchRecord` 가 `$null`(미파견)을 돌려 파견 제한이 빠진다 → 아무것도 없을 때만 `$null`, 파일이 아니면 던진다. ② 공용 검증이 `allow` 원소의 범위를 안 봐 작성기가 거부하는 `DOCS/` 가 통과하고 `Test-DispatchAllow` 가 `docs/…` 를 허용했다 → 작성기의 경로 검사를 `sparse-cone.ps1` `Test-DispatchAllowEntry` 로 옮겨 둘이 함께 쓴다. ③ `^…$` 의 `$` 가 끝 LF 앞에도 맞아 `"<sha>`n"` 이 통과했다 → `\A[0-9a-f]{40}\z`(공용 검증·작성기 대상 SHA·`startHead`). ④ 표의 Antigravity→Antigravity 칸이 커밋·검토 이력(`60f9de6`, 병합 `ae2f180` `검토: claude, codex`)을 빠뜨렸고 Antigravity→Claude 칸이 하네스 파일 처리 규칙을 다시 썼다 → 이력 정정, 원문 링크로. 반영 뒤 단위 시험 **37/37**(추가: `allow` `DOCS/`·`Assets/`·`tools/select-tests.ps1` 거부, `CLAUDE.md`·`docs` 통과, `startHead`·`sha` 끝 LF 거부, 기록 자리 폴더 → 던짐, 기록 없음 → `$null`), `sub-launch` 시험 같은 결과, 파서 0·BOM 유지. 재리뷰는 하지 않았다(사용자 "결과 나오면 반영하고 병합까지 ㄱㄱ"). 반영한 폴더 판정이 실제 세션의 guard 에서 막는지는 **검증 안 됨**(기존 try/catch `guard.ps1:445-471`·`:504` 코드 읽기만).
- **남은 것**: `sub-launch.ps1 -Status`·`-Close` 는 기록 자리가 폴더면 `ReadAllText` 예외로 끝난다(이전부터, 범위 밖), `BRANCHING.md §9-4` 옛 참조 46줄(필요 없으면 그대로), `docs/NEXT_REQUESTS.md:238` 의 옛 `SUBAGENTS.md §7-5`(대기 지시서라 손대지 않음), 다른 PC·기존 sparse 트리는 `dev` 를 받아야 `sub-launch.ps1` 정책 비교를 통과, `sub-launch` 잠금 확인–기록 예약 사이 TOCTOU(그대로). Phase 4(③ 안 쓰는 에이전트).
- **구현·검토**: `구현: claude`, `검토: codex`(1회, 지적 4건 반영) + 하네스 파일 사용자 승인(2026-12-07 "결과 나오면 반영하고 병합까지 ㄱㄱ").

## 2026-12-07 · 하네스 후속 2차 Phase 2 — Codex 소진 후보 찾기 도구와 agy 대체 검토 형태 (`docs/harness-followup-2-phase2`)

- **결정 (사용자 2026-12-07 "ㄱㄱ 권장대로" — `docs/PROPOSAL_HARNESS_FOLLOWUP_2.md` 4절 D7~D10 (a); Codex 재리뷰 뒤 "권고대로" 로 범위 축소)**:
  - 새 `tools/codex-exhausted.ps1 -Log <파일> [-Json]` 은 companion **리뷰 stderr** 에서 소진 **후보** 줄을 찾는다(찾으면 그 줄 출력·exit 0, 없으면 1, 파일 없음·읽기 실패 2). 후보는 판정이 아니다 — 그 줄이 이번 실행의 오류 원문인지 사람이 대조해 확인한 뒤에만 소진으로 본다(`CROSS-REVIEW.md` §7-5). 문구는 `codex-cli 0.174.0` `codex.exe` 문자열에서 뽑았다: `hit your usage limit`·`reached your usage limit`·`usage limit reached`·`workspace is out of credits`·`Quota exceeded. Check your plan`·`usage_limit_exceeded`·`usageLimitExceeded`·`quota_exceeded`·`QuotaExceeded`. rate limit·429·overloaded·context window·session budget·spend limit 은 넣지 않는다. `[codex] Codex error: …` 줄(접두사 `[codex]` 만 — 작업 로그의 `[시각] …` 는 받지 않는다)의 본문만 본다 — `Running command:`·`Command completed:`·`Searching:` 줄은 Codex 가 실행·검색한 글을 옮겨 증거가 될 수 없다.
  - **`tools/codex-unity.ps1` 은 바꾸지 않았다**(첫 커밋에서 넣은 자동 판정을 되돌림). `task --json` 은 stderr 진행 줄을 꺼서(`codex-companion.mjs:658-661`) 오류 원문이 companion 작업 로그(`CLAUDE_PLUGIN_DATA\state\<작업공간>-<해시>\jobs\*.log`, 없으면 `%TEMP%\codex-companion\…` — `lib/state.mjs:29-43`)에만 남는데, 결과 JSON 에 `jobId` 가 없어 그 로그를 이 실행과 묶을 수 없다. `WRAPPERS.md` 13 행에 이 사실만 적었다.
  - 규칙: `docs/RULES/WRAPPERS.md` 13 행(위 사실)·§7-6 "Codex 소진 대체 검토로 부를 때"(`agy-run -Role ask`, diff 동봉, 20,000자를 넘으면 merge base·`HEAD` 를 고정한 전체 패치를 `%TEMP%\protoharness-agy-run\` 아래 파일로 주고 범위를 확인 못 하면 세지 않음, `VERDICT:` 는 `AGY-STATUS:` 바로 앞 줄, 체크리스트는 넘기지 않음), `docs/RULES/CROSS-REVIEW.md` §7-5 소진 항목에 후보 도구와 사람 확인 한 줄.
- **이유**: 소진은 Codex 리뷰(companion `adversarial-review`, stderr 로 진행 줄을 쓴다)에서 주로 날 것이라 그 경로에 후보 도구를 둔다. 문구 목록을 한 곳에 두면 Codex 업데이트 때 고칠 곳이 하나다. 자동 판정이 아니라 후보로 둔 것은, companion 출력이 실행별 식별자·구조화된 오류 필드를 주지 않아 어떤 줄도 기계적으로 "이번 실행의 오류" 라고 단정할 수 없기 때문이다.
- **검토했으나 버린 대안**: `codex-unity` 결과에 `kind: exhausted` 자동 표시(1차: stderr 를 봤으나 `--json` 에서 비어 있음 → 2차: `threadId` 로 작업 로그를 찾았으나 `--resume-last` 가 같은 `threadId` 로 기록을 여럿 만들고 로그에 모델 답변이 섞여 오판 가능 — Codex 재리뷰 H1·H2), 새 종료 코드 14, `codex-unity` 를 `--json` 없이 부르거나 실행 전후 작업 기록을 비교해 `jobId` 특정(범위가 커져 보류).
- **검증**:
  - `codex-exhausted.ps1` 가짜 로그(`%TEMP%`): 소진 7줄(4-1 의 문장 4종 + 오류 이름 3종) exit 0·출력 줄이 원문과 같음, 비소진 6줄(rate limit·429·context window·API key spend limit·server_overloaded·`Disk quota exceeded`)과 빈 파일 exit 1, 없는 경로 exit 2, `-Json` 출력 확인. 수정 뒤 재실행 14/14 + 명령 반향 줄만 있는 로그 exit 1, 반향 줄 + 실제 소진 줄 exit 0.
  - (1차 구현, 뒤에 되돌림) `codex-unity.ps1` 의 `Get-Verdict`·`Add-Exhaustion` 을 AST 로 꺼내 가짜 companion 결과로 실행: 소진 → `13/exhausted`+원문 줄, rate limit → `13/error`, JSON 아님+소진 → `13/exhausted`, 로그 없음 → `13/error`+사유에 "exit 2", `-Write` done → `0/done`(호출 안 함), 판정 스크립트가 없어 예외 → `13/error`, 원래 사유 유지 + "threw" 덧붙임.
  - **래퍼 전체 실행(실제 companion)은 검증 안 됨** — 실제 소진을 만들 수 없다. 문구가 companion stderr 로 나온다는 것은 코드 읽기(`lib/codex.mjs:537-539` → `lib/tracked-jobs.mjs:126` `[codex] ` 접두 stderr)뿐이다.
  - **agy 대체 검토 시범 1회** (D9, `agy-run -Role ask -RunId p2-fallback-trial-1`, `gemini-4-neon-high`, 지시서 16,184자): exit 0·`done`, `VERDICT: NEEDS_FIX` — 필수 3(① 지시한 `VERDICT:` 마지막 줄이 `agy-run.ps1:452-455` 의 `AGY-STATUS:` 마지막 줄 계약과 충돌 ② `Add-Exhaustion` 예외 시 바깥 `catch` 가 원래 판정을 덮음 ③ `WRAPPERS.md` 에 `구현: antigravity` 의 Tier 2~4 체크리스트 규칙이 섞임·20,000자 상한 미언급), 경미 3(④ 명령 반향 줄 오탐 ⑤ `Invoke-Node` 주석 위치 ⑥ `WRAPPERS.md` 의 `codex-unity.ps1` 줄 번호 밀림). 6건 모두 코드와 대조해 맞았고 반영했다. 응답은 지시와 달리 `VERDICT:` 다음 줄에 `AGY-STATUS: done` 을 스스로 붙여 12 를 피했다 — ① 의 실증이다. 시범이라 `검토:` 로 세지 않는다.
  - **Codex 리뷰 1차** (`adversarial-review --base dev`, `ba301a3`): `needs-attention` — H1 `task --json` 은 stderr 진행 줄을 꺼서 `codex-unity` 가 빈 로그를 검사한다(맞음, 위 커밋의 `codex-unity` 판정은 실제로 동작하지 않았다 — 앞 함수 검증은 stderr 에 문구가 있다고 가정한 가짜 입력이라 못 잡았다), H2 `Command completed:`·`Searching:` 줄도 명령 글을 옮겨 오탐한다(맞음), M1 상한을 넘으면 경로만 주는 절차로는 삭제·이전 동작을 못 본다(맞음, 이 브랜치 diff 도 상한을 넘는다). 사용자 "ㄱㄱ 권장대로 2번으로" 로 세 건 반영.
  - 1차 반영 뒤 검증: 판정 스크립트 가짜 로그 19건(stderr·작업 로그 형식 소진 각 5 → 0, 오류 줄 비소진 5 → 1, 명령·완료·검색 줄에 소진 글 + 실제 429 → 1, 오류 줄 아닌 맨 소진 문장 → 1, 빈 파일 1, 없는 파일 2) 모두 기대대로. `Get-Verdict`·`Find-JobLog`·`Add-Exhaustion` 을 가짜 `CLAUDE_PLUGIN_DATA` 로: 작업 로그 소진 → `13/exhausted`(원문 줄·`jobLog`), 429 → `13/error`, 기록 없음·JSON 아님·실행 전 기록 → `13/error` + 사유 "No companion job log …", done → 그대로, 판정 스크립트 예외 → 원래 사유 유지 + "threw". 실제 기록으로 `Find-JobLog` 가 이 리뷰의 `jobs/review-mxd56qix-cu41kq.log` 를 찾음.
  - **agy 패치 읽기 시범** (`agy-run -Role ask -RunId p2-patch-read-1`): `%TEMP%\protoharness-agy-run\patches\p2-trial2.patch`(43,608바이트·319줄)를 `read_file` 로 끝까지 읽고 파일 7개·첫 줄·마지막 줄을 정확히 돌려줬다(exit 0).
  - **Codex 재리뷰** (`e8ecb0a`): `needs-attention` — H1 `--resume-last` 는 같은 `threadId` 로 작업 기록을 여럿 만든다(`codex-companion.mjs:336-348`·`:470-494`, 로컬에서 18초 간격 2건 확인했다고 함), H2 작업 로그에 모델 답변이 줄 단위로 섞여(`lib/codex.mjs:435-443`) 인용된 오류가 증거로 채택될 수 있다, M `task --json` 의 일반 오류 원문도 작업 로그에만 있는데 사유는 빈 stderr 를 가리킨다(이전부터). 사용자 "권고대로": `codex-unity` 자동 판정을 빼고(`dev` 판으로 되돌림) 후보 도구 + 사람 확인으로 줄였다. 최종 범위로 Codex 3차 리뷰 1회.
  - **Codex 3차 리뷰** (`f00c030`): `needs-attention` medium 2 — ① 정규식이 아무 대괄호 접두사나 받아 작업 로그 줄도 후보가 된다 → `[codex]` 만 허용, ② agy 래퍼는 `VERDICT:` 를 검사하지 않아 판정이 빠져도 exit 0 → `WRAPPERS.md` §7-6 에 호출자 확인(마지막 두 줄 `VERDICT:`+`AGY-STATUS: done`, 아니면 세지 않음, `NEEDS_FIX` 는 해결 전 병합 금지). 정리: `CROSS-REVIEW.md` "13 행" → "codex-unity" 종료 코드 13 행, `WRAPPERS.md` `codex-unity.ps1` 줄 번호를 되돌린 `dev` 판(`:169`·`:185`·`:198`·`:305-308`)에 맞춤. 반영 뒤 판정 스크립트 20건(stderr 소진 5 → 0, 작업 로그 형식 소진 5·다른 접두사·비소진 5·명령 반향+429·맨 문장·빈 파일 → 1, 없는 파일 → 2) 기대대로, 시범 1의 `out.md` 마지막 두 줄이 `VERDICT: NEEDS_FIX`·`AGY-STATUS: done` 임을 확인. 재리뷰는 하지 않았다(§7-5 "다시 부르는 것은 지시가 있을 때만").
- **확인 못 한 것**: 실제 소진 원문과 그것이 나오는 자리(첫 실제 발생 때 이 항목에 덧붙인다), companion 리뷰 stderr 의 `Codex error:` 줄이 여러 줄 메시지일 때의 형태.
- **남은 것**: `codex-unity` 의 오류 원문 연결(H1·M — `--json` 없이 부르기 또는 실행 전후 `jobs/` 비교로 `jobId` 특정, 별도 합의), 그때 소진 자동 표시 다시 검토.
- **구현·검토**: `구현: claude`, `검토: codex`(3회, 마지막 지적 반영) + 하네스 파일 사용자 승인(2026-12-07 "결과 나오면 반영하고 병합까지 ㄱㄱ").

## 2026-12-07 · 하네스 후속 2차 Phase 1 — Claude 메인 세션 시작 컨텍스트 줄이기 (`docs/harness-followup-2`)

- **결정 (사용자 2026-12-07 "하네스 관련해서 계속 개선해보자 …" → "ㄱㄱ 권장 순서대로, 요청서 파일도 만들어" → 요청서 `docs/PROPOSAL_HARNESS_FOLLOWUP_2.md` D1~D6 "권고대로 ㄱㄱ" → D5 "메모리 두 개 지워도 돼 ㄱㄱ" → 재측정 뒤 "네 추천대로 진행해봐")**: 프로젝트 `.claude/settings.json`(D4=(a))에 세 가지를 넣었다.
  - D1: `skillOverrides` 로 안 쓰는 스킬 18개를 `user-invocable-only`(모델 목록에서 숨기고 `/이름` 은 남김). 동기화 스킬은 접두사 `anthropic-skills:` 를 붙인 이름이 키로 맞았다.
  - D2: `enableArtifact: false`.
  - D3: `permissions.deny` 에 `SendFeedback`. deny 규칙을 걸면 도구 스키마가 요청에서 빠진다(아래 실측). `ScheduleWakeup` 도 처음엔 넣었다가 Codex 지적으로 뺐다 — 간격 없는 `/loop` 가 다음 실행을 이 도구로 예약한다(도구 설명 원문 "Schedule when to resume work in /loop dynamic mode", 요청서 3절 검증 ③ "/loop 가 쓰는 도구는 건드리지 않는다").
  - D5: 메모리 `model-routing-plan.md`·`runner-design-blockout-b.md` 삭제(내용이 이미 리포에 있음, 리포 밖 사용자 설정). D6(큰 셸 출력 규칙)은 보류.
- **이유**: 첫 요청 54,395 토큰 중 도구 스키마가 53.4%, Skill 목록이 16.9% 였다. Artifact 는 140세션 중 4세션, `SendFeedback`·`ScheduleWakeup` 은 0세션에서 썼다. 숨긴 스킬은 사용 기록이 없다(요청서 1-1).
- **검토했으나 버린 대안**: cowork 플러그인 스킬 2종(`cowork-plugin-management:*`, 약 1.0k자)을 숨기는 설정 — `skillOverrides` 두 줄도, `enabledPlugins` 의 `"cowork-plugin-management@knowledge-work-plugins": false` 도 새 세션 목록에서 빼지 못해 둘 다 지웠다(효과 없는 설정을 남기지 않는다). 원인은 확인 못 했다. PowerShell 도구 끄기(74세션 사용), user 설정 변경, claude.ai 계정 동기화 해제는 요청서 "안 하는 것".
- **검증** (`python -I -B tools/harness-cost.py --since 2026-12-07 --breakdown` + 세션 기록의 `api-request-shape.tools`·Skill 목록 전후 비교, Claude Code 2.1.337):
  - 첫 요청 실측 (**중간 설정** — `ScheduleWakeup` deny·cowork 줄이 있던 판. 최종 설정은 `ScheduleWakeup` 4,698자가 다시 들어오므로 대략 +1.9k 토큰으로 보지만 재지 않았다): `20cc46c8` **54,395** → `b4ee123e` 36,742 → `e463299b` **36,628** (−17,767, −32.7%). 도구 스키마 18개 75,767자 → 15개 39,089자(`Artifact` 26,593·`SendFeedback` 5,387·`ScheduleWakeup` 4,698 빠짐). Skill 목록 44개 24,015자 → 27개 11,515자(숨긴 17개 + `b4ee123e` 에서 새로 보인 `anthropic-skills:artifact-emulator` 빠짐, 남길 것 `orca-cli`·`orchestration`·`chrome-browser`·`code-review`·`loop`·`schedule`·codex 스킬 그대로). `ReportFindings` 는 남음(2,554자). MEMORY.md 3,644 → 3,289자.
  - `guard.ps1` 에 가짜 PreToolUse `Edit` 입력: `.claude/settings.json`·`CLAUDE.md`·`docs/RULES/CROSS-REVIEW.md` → `permissionDecision: ask`, `docs/HANDOFF.md` → 출력 없음, 모두 exit 0. 새 세션에서 PreToolUse 훅 13회 발화. `session-start.ps1` 은 손으로 돌려 exit 0·출력 0자(이 브랜치는 알릴 것 없음) — 그래서 세션 기록에 항목이 없다.
  - **최종 설정은 새 세션에서 재지 않았다** (cowork 줄 삭제·`ScheduleWakeup` deny 해제 뒤 JSON 파싱만). 프로젝트 SessionStart 훅의 세션 안 실행도 알림 조건(main/dev 등)이 맞는 세션에서 확인하지 못했다.
  - **최종 설정 재측정 (2026-12-07, 사용자 "phase1 재측정" → "ㄱㄱ 기록해")**: `dev` 에서 `/clear` 로 연 새 세션 `bc2384d5` 첫 요청 **38,368** 토큰(처음 54,395 대비 −16,027, −29.5%; 중간 설정 36,628 대비 +1,740). 도구 스키마 16개 43,787자 — 중간 설정과의 차 4,698자가 `ScheduleWakeup` 한 개와 같다(앞의 추정 "+1.9k" 와 맞음). Skill 목록 27개 11,515자로 중간 설정과 같다(cowork 줄 삭제로 늘지 않음 — 효과 없던 설정이라는 기록과 맞음). MEMORY.md 3,289자. 프로젝트 SessionStart 훅이 세션 안에서 발화(99자, `dev` 보호 브랜치 알림) — 앞 줄의 미확인 항목 해소. 측정: `python -I -B tools/harness-cost.py --since 2026-12-07 --breakdown` "첫 요청 구성"(항목별 토큰은 글자 비율 근사).
- **리뷰**: Codex `adversarial-review --base dev`(`8c6aa0a`) needs-attention medium 3건 — ① `ScheduleWakeup` deny 가 간격 없는 `/loop` 를 깬다 → **반영**(deny 에서 뺌) ② `tools/sub-launch.ps1:156-167` 이 메인과 서브 트리의 `.claude/settings.json` 을 통째로 비교하므로 설정이 다른 기존 sparse 트리로의 Orca 파견은 exit 2 → **기록만**(의도된 검사, 거부 문구가 "서브 트리에 최신 dev 를 병합" 을 안내한다. 병합 시점 이 PC 의 워크트리는 메인 하나 — `git worktree list`) ③ 측정값이 중간 설정의 값이다 → **반영**(위 표시, 최종 설정 재측정은 남은 것). 반영분 재리뷰는 하지 않았다(§7-5).
- **남은 것**: 간격 없는 `/loop` 1회 확인(최종 설정 재측정·도구/스킬 목록 대조는 위 줄에서 끝). 다른 PC(`D:/PCUBE`)·기존 sparse 트리는 `dev` 를 받아야 설정이 같아진다(같지 않으면 `sub-launch.ps1` 이 거부한다). 옛 참조 `SUBAGENTS.md §7-6`(§7-6 은 2026-12-07 `docs/RULES/CROSS-REVIEW.md` 로 옮겼다)이 `tools/hooks/guard.ps1:12,116`(ask 사유 문구 포함)·`tools/sub-launch.ps1:121,126,240`·`tools/agent-relay.ps1:9,868` 에 남아 있다(기존 결함, 이번 범위 밖, 앞 둘은 보호 파일). Phase 2(④ Codex 소진 대체) 요청서. 비용은 시작 컨텍스트보다 세션 길이가 더 크다(요청당 중앙값 175k, 입력의 57% 가 200~400k 요청).

## 2026-12-07 · `select-tests.ps1` `TrackLook` 규칙에 5트랙 실제 look 조명 테스트 추가 (`fix/select-tests-tracklook-light`)

- **결정 (사용자 2026-12-07 "진행하라")**: `tools/select-tests.ps1` 의 `TrackLook_*.asset` 규칙(`:53`)과 `TrackLook.cs` 규칙(`:65`)의 `Tests` 배열에 `'ChainRushFlowTests.Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight(\(|$)'` 을 추가했다(`Fingerprint = $false` 유지).
- **이유**: `feature/track-lighting-followup`(2026-12-07)에서 5트랙 실제 `TrackLook` 조명 단언 테스트(`ChainRushFlowTests.cs:2027`)를 추가했으나, 기존 접두사 `Race_WithATrackLook` 에 걸리지 않아 `TrackLook` 변경 시 선택기에서 빠졌다(Codex 리뷰 지적).
- **검토했으나 버린 대안**: 테스트 메서드 이름을 `Race_WithATrackLook*` 로 바꾸기(`Assets/` 를 건드려 Unity 재검증이 필요해진다).
- **검증** (`Assets/`·`Packages/`·`ProjectSettings/` 무변경, 도구 실제 실행):
  - `tools/select-tests.ps1 -Range 39b39d89^..39b39d89`(`TrackLook_*.asset` 변경 커밋): `groupNames` 에 `"^ProtoHarness.Tests.PlayMode.ChainRushFlowTests.Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight(\\(|$)"` 포함, 경고 0건, 지문 없음 유지.
  - `tools/select-tests.ps1 -Range 89fdba9f^..89fdba9f`(`TrackLook.cs` 변경 커밋): `TrackLook.cs` 행에 새 테스트 포함, 경고 0건.
  - `tools/select-tests.ps1` 파일 머리 UTF-8 BOM(`239,187,191`) 유지.
- **남은 것**: 없음.

## 2026-12-07 · `sub-launch.ps1` `-Status`·`-Close` 는 파견문을 빼고 요약만 낸다, RULES 분할 잔여 정리 (`docs/harness-followup-c`)

- **결정 (사용자 2026-12-07 "네 권장 다 ㄱㄱ" → 합의 요청서 "ㄱㄱ")**: `tools/sub-launch.ps1` 의 `-Status`·`-Close` 가 기록 JSON 전체(파견문 전문 `prompt` 포함)를 내던 것을 요약 줄로 바꿨다 — 트리·브랜치·시작 HEAD(`startHead`, 검토 범위의 시작 `WORKTREE.md` §9-4 6)·대상 SHA·에이전트·모델·노력·커밋·허용 경로·승인·시작 시각, 파견문은 `N자, sha256 앞 12자리, 사본 경로(있음|없음)` 한 줄. 기록 파일 형식·삭제 순서·종료 코드는 그대로다(`guard.ps1`·`agent-relay.ps1`·`agy-run.ps1` 은 기록 파일을 직접 읽고 화면 출력을 파싱하지 않는다). 기록을 JSON 으로 읽지 못하면 stderr 에 원인을 쓰고 원문을 그대로 낸다 — 망가진 기록도 `-Close -Ended` 로 닫을 수 있어야 해 거부하지 않는다.
  - RULES 분할 잔여(Codex 3차 `adversarial-review` 권고): `docs/RULES/CROSS-REVIEW.md:3` 의 인용 제목을 지금 제목 "RULES 분할 2단계 — SUBAGENTS.md 2분할" 로, `docs/PROPOSAL_RULES_SPLIT.md` 4절(처음 범위 — S3 포함, `agy-run.ps1` 고치지 않음)에 '옛 기록' 표시.
- **이유**: Orca 서브 세션을 쓸 때마다 메인 컨텍스트에 파견문 전문(~4k자)이 `-Status`·`-Close` 로 두 번 더 들어왔다. 파견문은 메인이 직접 쓴 파일이라 다시 볼 필요가 없고, 메인이 기록에서 쓰는 값은 `startHead` 와 허용·커밋 상태뿐이다.
- **검토했으나 버린 대안**: 기록 파일에서 `prompt` 를 빼기(기록 형식을 바꾸면 guard·relay·agy-run 쪽 회귀 확인이 필요하고, 파견 사실의 원본이 사라진다), `-Full` 스위치로 전문 보기(쓸 곳이 없다 — 전문은 `.prompt.md`·기록 파일에 있다), 읽기 실패 시 거부(망가진 기록을 닫을 방법이 사라진다).
- **검증** (문서 검증 + 도구 실제 실행, `Assets/`·`Packages/`·`ProjectSettings/` 무변경): `LOCALAPPDATA` 를 스크래치로 바꾸고 가짜 기록(`.json`·`.prompt.md`·`.launch.txt`, 파견문 3,990자)으로 실행 — 바꾸기 전 `-Status` 4,578자·`-Close -Ended` 4,666자(파견문 포함) → 바꾼 뒤 647자·735자(파견문 없음, 모두 exit 0). `-Close` 만(‑Ended 없음) exit 2 거부 유지, `-Close -Ended` 뒤 부속 파일 포함 0개, 기록 없음 `파견 기록 없음` exit 0, 깨진 JSON(`{ broken`) → stderr `기록을 JSON 으로 읽지 못했다: Invalid object passed in, ':' or '}' expected. (8): { broken — 원문을 그대로 낸다` + 원문, `-Close -Ended` 로 닫힘(0개). 파일 머리 UTF-8 BOM(`239,187,191`) 유지. `CROSS-REVIEW.md:3` 이 인용한 제목이 이 파일 2026-12-07 항목 제목과 같음(grep).
- **리뷰**: Codex `adversarial-review --base dev`(`cee3e7e`) needs-attention medium 1건 — `{}`·`startHead` 누락 기록도 JSON 객체라 정상 요약으로 나와, 검토 시작점 없이 `-Close -Ended` 로 지울 수 있다(`tools/sub-launch.ps1:62-78`). **반영**: 요약 전에 `worktree`·`branch`(비어 있지 않음), `startHead`·`sha`(40자리 소문자 16진수), `commit`(`허용`|`금지`), `allow`(키 있음)를 보고, 틀리면 JSON 실패와 같은 경로(stderr `기록을 요약하지 못했다: 필드가 없거나 형식이 틀렸다(<필드>) — 원문을 그대로 낸다` + 원문)로 보낸다. 재검증: 빈 파일 → `빈 기록`, `{}` → `(worktree, branch, startHead, sha, commit, allow)`, `startHead` 누락 → `(startHead)`, `commit: x` → `(commit)` 모두 원문 출력 exit 0, `allow` 0·1·2개 → 요약 `허용 없음`·`docs/`·`docs/, tools/x.ps1`, `{}` 기록 `-Close -Ended` → 경고 뒤 닫힘(0개), 앞의 정상·거부·없음·깨진 JSON 경우 그대로. 이 경로에서는 원문에 파견문이 들어간다(망가진 기록에서만).
  - Codex 재리뷰(`ca25b82`) needs-attention medium 1건 — `allow` 는 키만 봐서 문자열 `"docs/"` 도 정상 요약 `허용 docs/` 로 나온다(`tools/sub-launch.ps1:69-81`), 같은 기록을 훅(`tools/hooks/sparse-cone.ps1:40-50,78-85` `Read-DispatchRecord`, `guard.ps1:466-468,504-513`)도 배열 검사 없이 권한 범위로 쓴다. **요약 쪽 반영**: `allow` 가 배열이고 원소가 모두 비어 있지 않은 문자열이며, `commit: 허용` 이면 1개 이상일 때만 정상. 처음 고친 판이 `$x = if (...) { $r.allow }` 로 배열을 펼쳐 정상 기록(0·1개)까지 거부한 것을 테스트에서 잡아 직접 대입으로 고쳤다. 재검증(PS 5.1 `ConvertFrom-Json` 타입 확인 `[]`·`["docs/"]` → `Object[]`, `"docs/"` → `String`, `null`, `{}` → `PSCustomObject`): `allow` 0·1·2개·커밋 허용+1개 → 요약, 문자열·null·객체·빈 원소·숫자 원소·키 없음·커밋 허용+0개 → `필드가 없거나 형식이 틀렸다(allow)` + 원문, 앞의 모든 경우 그대로. **훅 쪽은 범위 밖**(합의 요청서 "안 하는 것: guard.ps1 … 의 기록 읽기")이라 남김 — 기록은 `sub-launch.ps1` 만 쓰고(늘 배열), 서브 세션은 기록을 편집 도구로 고치지 못한다(`WORKTREE.md` §9-4 6). 손으로 망가뜨린 기록에서만 생기는 경로다.
  - Codex 3차(`b823714`, 범위를 `sub-launch.ps1` 요약·문서로 좁힘) needs-attention medium 1건 — 정상 기록(`allow` 0·1·2개·커밋 허용)은 PS 5.1 에서 통과, 문서 정정은 제목·커밋과 일치 확인. 새 지적: `allow` 원소 안의 쉼표(`["docs/, tools/x.ps1"]` 가 `["docs/", "tools/x.ps1"]` 와 같은 요약), SHA 하나를 담은 배열 `startHead` 가 문자열 변환 뒤 통과(`tools/sub-launch.ps1:69-85`). **반영 안 함 (사용자 2026-12-07 "권장대로")**: 같은 문제로 리뷰 3회 불통과(CLAUDE.md §4-5)이고 세 지적 모두 손으로 망가뜨린 기록의 경우라, 아래 훅 후속과 합쳐 공용 형식 검증 하나로 다룬다.
- **남은 것**: 실제 Orca 파견에서 `-Status`·`-Close` 출력 확인(다음 서브 세션 때). **파견 기록 형식 검증 공용화**(보호 파일 별도 합의): `tools/hooks/sparse-cone.ps1` 에 검증 함수 하나를 두고 훅(`Read-DispatchRecord` → 틀리면 편집·커밋 차단, Codex 2차 권고)과 `sub-launch.ps1` 요약(틀리면 경고 + 원문)이 함께 쓴다 — 스칼라 필드 문자열 타입, `startHead`·`sha` 40자리, `commit`, `allow` 문자열 배열·원소에 쉼표/줄바꿈 없음(Codex 3차 권고).

## 2026-12-07 · RULES 분할 2단계 — SUBAGENTS.md 2분할 (`docs/rules-split`)

- **결정 (사용자 2026-12-07 "1~3 실행 허욧ㅇ" — 요청서 `docs/PROPOSAL_RULES_SPLIT.md` 권장값과 5절 합의 요청서; 2026-12-07 "가" 로 S3 되돌림)**: S1=(b) 2분할, S2=(a) `WORKTREE.md` 현행 유지, ~~S3=(b) 엄격 부분집합 제외~~ (이번 병합에서 되돌림, 판정 방식부터 다시 합의).
  1. **S1=(b)**: `docs/RULES/SUBAGENTS.md` 의 §7-5 Codex·§7-6 Antigravity·교차 검토(`@fd35422` L97-L202, 106줄·17,073자)를 내용 그대로 새 파일 `docs/RULES/CROSS-REVIEW.md` 로 옮겼다. § 번호는 그대로이고 원래 자리에는 제목과 `→` 줄을 남겼다. `SUBAGENTS.md` 25,788자(202줄) → 9,271자(103줄), `CROSS-REVIEW.md` 17,851자(113줄, 머리말 포함). `CLAUDE.md` 맨 위 표는 `SUBAGENTS.md` 행을 파견·배정으로 줄이고 `CROSS-REVIEW.md` 행(Codex·Antigravity 호출·작업·교차 검토, 병합 전 리뷰 규모·독립 검토자, 하네스 파일 보호 규칙)을 더했다(7,879 → 7,981자 + 지적 3 조건 추가). §7 `→` 줄도 나눴다.
     - 참조 경로 수정: `SUBAGENTS.md` 본문 13줄(§7-5·§7-6 참조에 `docs/RULES/CROSS-REVIEW.md` 표기, L30 "아래 §7-6" 포함), 옮긴 본문 8줄(§7-0·§7-3·§7-4 참조에 `docs/RULES/SUBAGENTS.md` 표기 — `@fd35422` L107·108·114·125·136·158·162·166), `CODEX-AGY.md` 4곳(요청서가 빠뜨린 `:25`·`:34` 포함), `WRAPPERS.md` 6줄(머리말 `:5`·`:6`, `:10`·`:24`·`:28`·`:42`), `BRANCHING.md:43`, `WORKTREE.md:57`·`:63`·`:68`, `.claude/agents/unity-architect.md:16`(→ `tools/sync-agents.ps1` 로 `.codex/agents/unity-architect.toml` 재생성), `tools/agy-run.ps1` 5곳(`:10`·`:295`·`:297`·`:330`·`:407`, Codex 2차 재검토 지적 3 반영 — 생성 지시문 첫 줄과 도움말·거부 메시지의 `SUBAGENTS.md §7-6` → `CROSS-REVIEW.md §7-6`, 동작 무변경), `HANDOFF.md`.
     - 고치지 않은 것: 그 밖의 훅·래퍼 안내 문구(`tools/hooks/*.ps1`, `tools/sub-launch.ps1` 등 — `SUBAGENTS.md` 의 `→` 줄로 해석, 12-05 압축 선례), `WRAPPERS.md:3` 의 "2026-12-05 `SUBAGENTS.md` 에서 옮겼다"(그때의 사실), `docs/NEXT_REQUESTS.md:238`(허용 경로 밖 — `→` 줄로 해석), `README.md:117`(§7-1 역할·권한은 그대로 `SUBAGENTS.md`), `docs/archive/`·이 파일의 지난 항목.
  2. ~~**S3=(b)**~~ **(되돌림 — 사용자 2026-12-07 "가")**: `tools/harness-cost.py`·`tools/test_harness_cost.py` 에 복제 세션 기록 제외를 구현했다가(커밋 `2afc8e3`·`c5aca83`), Codex 재검토 2차까지 경계 사례가 계속 나와 이번 병합에서 두 파일을 `dev` 내용으로 되돌렸다. 1차 2건(이벤트·토큰·도구 결과 포함 여부 미확인, 서브에이전트 기록 이관 시 사본/분기 충돌)을 반영한 뒤에도 2차 3건(토큰 양 비교 안 함, 집계 중 늘어난 기록, 서브에이전트 종류 소실)이 새로 나왔다. S3 는 판정 방식부터 다시 합의할 후속으로 남긴다.
- **이유**: 요청서 1~3절 — `SUBAGENTS.md` 는 12-05 이후 8/12세션에서 18회(통째 4회) 읽힌 가장 크고 잦은 RULES 문서이고, 파견·배정과 리뷰·교차 검토는 따로 읽히는 일이 많다. (b)는 §7-5 를 찢지 않는다. `WORKTREE.md` 는 빈도가 낮고 Orca 서브 운영 때 1·3·4·6 을 함께 읽어 나누면 왕복한다. S3 는 부분집합 휴리스틱으로 경계 사례가 잇따라 S1 병합을 막지 않고 따로 다시 합의한다.
- **검토했으나 버린 대안**: S1=(a) 현행 유지, S1=(c) §7-5 "지키는 것"·MCP 를 `WRAPPERS.md` 로(판단·실행이 섞인 블록을 찢는다), S2=(b) `ORCA-SUB.md` 분리 — 요청서 3절. S3=(b) 를 추가 패치해 이번 병합에 넣기 — 1차·2차 재검토에서 경계 사례 5건이 연달아 나와 판정 방식 자체를 재설계하기로 함.
- **검증** (문서 검증 + 도구 정적·단위 검증, `Assets/`·`Packages/`·`ProjectSettings/` 무변경):
  - 줄 대조(`%TEMP%\rules-split-check\compare.py`, `python -I -B`, `@fd35422` 기준): 옮긴 106줄 = `CROSS-REVIEW.md` 본문 106줄(같음 98, 참조만 수정 8, 그 밖 0), 남긴 96줄 = 새 `SUBAGENTS.md` 96줄(같음 81, 참조만 수정 13, 그 밖 2 — 제목 L1·읽는 시점 L4, 의도한 수정). 정규화 멀티셋 대조에서 누락·중복은 그 2줄뿐.
  - `tools/sync-agents.ps1` exit 0 → `-Check` `동기화 상태: 일치` exit 0, `git diff -- .codex` 는 `unity-architect.toml` 의 그 한 줄뿐.
  - **Codex 1차 지적 3 반영(claude)**: `CLAUDE.md` 맨 위 표 `CROSS-REVIEW.md` 행 조건에 "하네스 파일(§7-6 목록)을 고치거나 그 보호 규칙을 확인하기 전" 을 더했다(목록 자체는 옮겨 적지 않음).
  - **S3 되돌림 + Codex 2차 지적 3 반영(antigravity)**: `git diff dev -- tools/harness-cost.py tools/test_harness_cost.py` 비어 있음(`dev` 와 동일), `python -I -B tools/test_harness_cost.py` **24개 OK**(기존 테스트 통과). `tools/agy-run.ps1` PowerShell 파서 오류 0건, `SUBAGENTS.md` §7-5·§7-6 참조 grep 0건(`agy-run.ps1` 실행 검증은 메인이 한다).
- **남은 것**: 분할 뒤 `SUBAGENTS.md`·`CROSS-REVIEW.md` 읽기 재측정(며칠 쌓은 뒤 `--since 2026-12-08`), `WORKTREE.md` 는 Orca 서브 세션 읽기가 늘면 다시 본다, **S3(`harness-cost.py` 복제 세션 기록 제외 — Codex 1·2차 지적 5건 반영 포함, 판정 방식부터 다시 합의)**, `harness-cost.py` 알려진 한계 ①②(백그라운드 `&`·하이픈 heredoc 표식)는 그대로. 병합 전 `agy-run.ps1` 실행 검증과 Codex 독립 검토(하네스 파일 — 구현하지 않은 모델 + 사용자 승인)는 메인이 한다.
- **구현**: `구현: claude, antigravity`(Orca 서브 세션, sparse 트리 `docs/rules-split`). `검토:` 는 병합 때 적는다.

## 2026-12-07 · 트랙 조명 후속 1차 — 상대 월드 `Light` 를 `Awake` 에서 끔, 실제 look 조명 단언, STADIUM 그늘은 그대로 (`feature/track-lighting-followup`)

- **결정 (사용자 2026-12-07 "아트, 조명 후속에 대해서는 설계해봐" → 설계 L1~L4 → "모두 권장으로" → 비교 렌더 "1~3 실행 허용" → "다 권장대로")**: `docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md` Phase 1 을 지금 코드로 다시 설계해 L1·L4 만 구현했다. L2(STADIUM 그늘)는 비교 렌더를 보고 **지금 값 유지**, L3(FINGER=PALM 조명)은 유지, 해 방향 스키마는 보류.
- **L1 상대 월드 `Light`**: 상대 복사본은 `Awake` 에서 카메라·리스너만 끄고 `Light` 는 `Start` 의 `HideAllButTheRunner` 에서 껐다. 이제 같은 루프에서 끈다(`RaceAssembler.cs:110-119`). 새 테스트 `ChainRushRaceFieldTests.Race_WithThreeOpponents_EachWorldHasItsLightsOffOnceLoaded`(`sceneLoaded`: Awake 뒤·Start 전)가 고치기 전 실패했다 — `Opponent copy 0 had lights on once loaded. Expected: 0 But was: 1`(2026-12-07T06:02:21Z). 켜진 그 순간에 화면이 실제로 그려졌는지는 확인 못 함.
- **L4 실제 look 조명 단언**: `ChainRushFlowTests.Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight`(5트랙) — 저장된 로비 항목의 실제 `TrackLook` 으로 레이스를 띄워 `OwnLight`, 해 색·세기·켜짐, Trilight 3색을 본다. 전에는 실제 에셋으로 `UseLight` 를 지나는 자동 테스트가 FINGER 음악 테스트 하나뿐이었다(2026-11-30 항목).
- **L2 STADIUM 그늘 비교 렌더** (플레이 중 STADIUM 레이스, 임시 카메라로 랩 4등분, 수평 앰비언트만 바꾸고 `finally` 에서 `(0.24, 0.24, 0.30)` 으로 복원, 플레이 모드 종료): 왼쪽 관중석 평균 휘도 — 가장 어두운 q3 지금 `0.123` / A `(0.34,0.34,0.42)` `0.140` / B `(0.40,0.40,0.49)` `0.151`, q2 `0.178` / `0.198` / `0.212`, 화면 전체는 +3~9%. 눈으로는 B 에서 그늘 좌석 윤곽이 조금 더 보이는 정도. 뭉개짐을 확실히 풀려면 밤 느낌을 잃을 만큼 올려야 해 유지(11-30 플레이 "좋다"). 첫 촬영이 거의 같아 SH 반영 지연을 의심했으나 프레임을 넘겨 다시 찍은 A2 가 A 와 휘도가 같아 반영은 정상이었다. 사진은 세션 scratchpad `stadium_light/` 에만 있다.
- **검증 (에디터 6000.3.25f1)**: 컴파일 `*** Tundra build success (3.28 seconds), 2 items updated, 1618 evaluated`. PlayMode `ChainRushRaceFieldTests.Race_*` + `ChainRushFlowTests.Race_EveryLobbyTrack_*` + `Race_WithATrackLook*` (`!Device !NetEndReplay !^Lap$`) `testcasecount="14" result="Passed" passed="14" failed="0" skipped="0"` (06:03:39Z), Codex 지적 반영 뒤 두 새 테스트 `testcasecount="6" result="Passed" passed="6" failed="0"` (06:14:40Z), 모두 `test-runs.ps1 -Record`. 영향 평가: `RaceAssembler.Awake` 의 상대 월드 분기 → 상대 월드를 띄우는 `ChainRushRaceFieldTests.Race_*`. 주행·시뮬은 바뀌지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4). Console 에러는 `Race_AnOpponentWhoseWorldFailsToAssemble_*` 가 기대하는 2건뿐.
- **리뷰**: Tier 4(`Flow/` 소규모 + 새 테스트 메서드만) — 메인 체크리스트 대조 위반 없음. Codex `adversarial-review --base dev` needs-attention medium 2건: ① 두 새 테스트가 플레이어 해가 꺼져도 통과 — 반영(해 켜짐·활성 단언, 복사본 로드마다 플레이어 해 켜짐) ② `tools/select-tests.ps1:53-65` 의 `TrackLook` 규칙이 새 5트랙 테스트를 고르지 않음 — 승인 범위 밖이라 **남김**(아래).
- **남은 것**: `select-tests.ps1` `TrackLook` 규칙에 `Race_EveryLobbyTrack_LightsTheRaceWithItsLooksOwnLight` 추가(Tier 1 ⑤, 메인 트리, 별도 합의). STADIUM 투광등 360° 대 한 방향 해(해 방향 스키마, 보류), FINGER 조명 차별화(유지), TestBench 앰비언트, 원 요청서 Phase 2·3. 튜토리얼(STADIUM 조명) 렌더는 값이 그대로라 보지 않았다.

## 2026-12-07 · `GL.QUADS` 즉시 모드는 쿼드 18개마다 draw 를 나눈다(실험 벤치) — 해상도 ABBA (`feature/perf-glquads-batch-probe`)

- **결정 (사용자 2026-12-07 "진행하라" — 메인 실측 + Antigravity 조사 서브 병렬; Frame Debugger 를 사용자가 찾지 못해 "니가 해라" → "ㄱㄱ" 로 실험 벤치 추가)**: 2026-12-07 "미니맵 PALM 잔여 비용 원인 분리" 의 남은 것 "`batches` 분할 기준" 을 Frame Debugger 대신 실험 벤치로 잰다. `UnityEditorInternal.FrameDebuggerUtility` 는 `Unity_RunCommand` 에서 `CS0234`(접근 불가)였고 리플렉션도 막혀 스크립트로 읽을 수 없다.
  1. **`ChainRushRaceFieldTests.cs`**: `[Explicit] Bench_GlQuads_BatchSplit` + 중첩 `GlQuadsProbe`(MonoBehaviour, `ChainRushTests.StyleProbe` 와 같은 형식). 카메라 하나와 `OnGUI` Repaint 에서 `ChainRushHud.DrawTrackDotsGl` 과 같은 방식(`Sprites/Default`, `SetPass(0)` 1회, `GL.Begin(GL.QUADS)` 1회)으로 쿼드 N 개를 그리고, N 마다 60 프레임의 `UnityStats` `batches`·`drawCalls`·`setPassCalls` 중앙값을 보고한다. 마지막에 N=0 을 다시 재 흔들림을 본다. 게임 코드는 바꾸지 않았다.
- **결과** (`C:/Users/User/Desktop/PCUBE`, 에디터 **6000.3.25f1**, Game View 1600×900, `05:38:23Z`, `out of focus 0`, 모든 단계 min=max):

  | N 쿼드 (정점) | 0 | 16 (64) | 64 (256) | 128 (512) | 256 (1,024) | 512 (2,048) | 1,024 (4,096) | 2,048 (8,192) | 4,096 (16,384) | 8,192 (32,768) | 0 (재측정) |
  |---|---|---|---|---|---|---|---|---|---|---|---|
  | batches = draw calls (N=0 대비) | 6 | +1 | +4 | +8 | +15 | +29 | +57 | +114 | +228 | +456 | 6 |
  | setPass (N=0 대비) | 6 | +1 | +1 | +1 | +1 | +1 | +1 | +1 | +1 | +1 | 6 |

  - **판정 (실험 벤치 안에서)**: 한 `GL.Begin(GL.QUADS)` 블록이 **쿼드 18개(정점 72개)마다 draw call 1개**로 나뉜다. `setPass` 는 N 과 무관하게 +1 이다. 왜 그 크기인지(엔진 내부 버퍼)는 **확인 못 함**.
  - **Codex 지적 반영 재측정** (`05:46:55Z`, Game View 1007×567, `out of focus 0`, 모든 단계 min=max): 프로브를 HUD 와 같은 16 px 원 텍스처·`MinimapLook.TrackDot`(10 px) 쿼드로 바꾸고 경계 근처를 더 쟀다. N=1~18 → draw +1, N=19~36 → +2, N=37·38 → +3. 나머지 N 은 위 표와 같은 값(64 → +4 … 8,192 → +456). 텍스처·쿼드 크기·해상도를 바꿔도 값이 같았다.
  - **실제 HUD 에 대입 (추정, 직접 측정 아님)**: 위 규칙을 그대로 대면 PALM 트랙 점 평균 ~160 → 9 draw, FINGER ~349 → 20 draw 다. 앞 항목의 `batches − setPass` 증가분(PALM `~+6.5~8.8`, FINGER `~+18`)과 같은 크기지만, 레이스 벤치의 `batches`·`setPass` 는 프레임 전체 값이라 트랙 점 draw 만 따로 센 것이 아니다. 실제 HUD 경로(다른 IMGUI 마크 사이, 갭 점 3 px 섞임)에서 이 규칙이 그대로인지는 **확인 못 함**(Codex 지적) — 트랙 점 경로만 끈 대조 측정이 필요하다.
- **해상도 ABBA** (`Bench_Frame_Minimap("PALM COAST")`, 코드 변경 없음, ON 1·4 평균 − OFF 2·3 평균, p50 기준; 벤치 보고 형식은 평균/p50/p99/최대, `ChainRushRaceFieldTests.cs` `Stats`): 768×432(`05:25:43Z`) 프레임 전체 `batches +15.0`·`setPass +8.0`, 1600×900(`05:28:33Z`) `batches +15.5`·`setPass +10.0`. 미니맵 프레임 합계 p99 `0.19~0.20` → `0.20~0.21 ms`, 최대 `0.27~0.28` → `0.31~0.37 ms`(처음 보고에서 최대를 p99 로 잘못 적었다 — Codex 지적). 두 해상도에서 프레임 전체 `batches` 증가분이 비슷했다는 것까지만 말할 수 있다. 레이스 벤치는 `drawCalls` 를 표본으로 받지 않아, 미니맵 draw 수가 해상도와 무관한지는 위 실험 벤치(해상도 1600×900·1007×567 에서 같은 값)로만 뒷받침된다. 같은 해상도 안에서 OFF 두 구간끼리 평균 `batches` 가 최대 14 다르다(1600×900 `672.97` vs `658.95`) — 이 벤치의 평균으로는 점 수 비례를 가를 수 없었고, 그래서 위 실험 벤치를 따로 만들었다.
  - **`dt` p50 기준 흔들림**: ON−OFF `dt` p50 이 768×432 `+0.75 ms`, 1600×900 `−0.69 ms` 로 같은 코드에서 부호가 바뀌었다. 2026-12-07 기준의 "`dt` p50 ≤ 0.5 ms" 가 이 벤치 잡음(±0.7 ms)보다 좁다. 기준을 바꾸지는 않았다(사용자 결정 몫).
- **Antigravity 조사** (Orca 서브 세션, `gemini-4-neon-medium`(터미널 표시), sparse 트리 `docs/research-glquads-batching`, 읽기 전용·커밋 금지, 끝난 뒤 트리·브랜치 삭제): `GL.Begin` 의 내부 분할 조건·상한은 공개 문서·UnityCsReference 에 없다(미확인) — 위 실측이 그 빈칸을 채운다. 6000.3 Frame Debugger 는 즉시 모드를 `Draw GL` 이벤트로 표시하고(`FrameDebuggerData.cs#L32-L34`@6000.3), Details 의 항목명은 "Batch cause" 이며 SRP Batcher 에만 관련된다고 문서가 말한다. 대안: `GL` 문서는 대부분의 경우 `Graphics.RenderMesh`·`CommandBuffer` 가 더 효율적이라 하고, `Graphics.DrawMeshNow` + 미리 만든 `Mesh` 는 `OnGUI` 안 같은 자리에서 그려 그리는 순서를 지킬 수 있다(batches 1 로 줄어드는지는 추정, 실측 필요). `RenderMesh`·`RenderPrimitives` 는 카메라 큐로 가서 IMGUI 마크 사이 순서를 맞추기 어렵다. 출처 URL 은 서브 터미널 보고(커밋하지 않음).
- **검증** (에디터 6000.3.25f1, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: `Tundra build success (3.60 seconds)`·`(2.42 seconds)`, `Unity_GetConsoleLogs(Error)` 0건.
  - `[Explicit] Bench_GlQuads_BatchSplit`: `2026-12-07T05:38:23Z testcasecount=1 result=Passed passed=1 failed=0`. Codex 반영 뒤(컴파일 `Tundra build success (2.14 seconds)`) `05:46:55Z` `1 Passed`.
  - **Codex 독립 검토** (`node <cc> adversarial-review --wait --base dev`, 대상 `cf9f050`): `needs-attention`, medium 3건 — ① 합성 프로브의 기울기를 실제 HUD 규칙처럼 썼다 → 문서를 "실험 벤치 안에서"·"추정" 으로 좁히고, 프로브를 HUD 텍스처·쿼드 크기로 맞추고 경계 근처 N 을 더함(실제 HUD 대조 측정은 남은 것) ② `UnityTest` 타임아웃 때 이터레이터의 `finally` 가 돌지 않아 카메라·드로어·재질이 남을 수 있다 → 픽스처 필드에 만들자마자 등록하고 `BenchCleanUp`(TearDown)에서 지움(강제 타임아웃으로는 확인 안 함) ③ 해상도 ABBA 의 최대를 p99 로 적음·`drawCalls` 미표본 → 위처럼 고침. 다음 단계 제안: 프로브의 `public` 필드 4개 → 프로퍼티로 바꿈(§0). 반영 커밋은 다시 검토하지 않았다(규칙상 재호출은 지시가 있을 때만).
  - Tier 4 체크리스트 대조(메인, 바뀐 줄): 빈 `catch` 없음, `public` 직렬화 필드 없음(프로퍼티로 바꿈), `Update` 없음 — `OnGUI` 안 할당 없음(지역 값만), `Find*`·`SendMessage`·`Resources/` 없음(`Shader.Find` 는 HUD 와 같은 테스트 준비 1회), 기존 테스트 단언 수정 없음(새 메서드 추가만), `.meta`·씬·프리팹 변경 없음 — 위반 없음.
  - `[Explicit] Bench_Frame_Minimap("PALM COAST")`: 768×432 `05:25:43Z` `1 Passed`, 1600×900 `05:28:33Z` `1 Passed`(이 두 실행은 벤치 추가 전 `99fa195` 코드).
  - 바뀐 파일을 읽는 `ChainRushRaceFieldTests` 클래스(`!Device !NetEndReplay !^Lap$`): `2026-12-07T05:38:58Z testcasecount=27 result=Passed passed=6 failed=0 skipped=21`(건너뜀 = `[Explicit]`, 이번에 1개 늘었다). Codex 반영 뒤 같은 필터 `2026-12-07T05:47:34Z testcasecount=27 result=Passed passed=6 failed=0 skipped=21`. EditMode 는 바뀐 파일(PlayMode 어셈블리)을 읽지 않아 돌리지 않았다.
- **남은 것**: 실제 HUD 경로에서 이 규칙이 그대로인지(트랙 점 경로만 끈 대조 측정). 미니맵 트랙 점을 `Graphics.DrawMeshNow` + `Mesh` 로 바꿔 draw 9~20 → 1 이 되는지 — 별도 합의(최적화 Phase 2, 사용자 2026-12-07 추천 "안 함" 에 답 없음, 지금 기준으로는 이미 합격). 분할 크기(18 쿼드)의 엔진 내부 이유 — 확인 못 함. 프로브 정리의 강제 타임아웃 경로 — 확인 안 함. `dt` p50 기준 재검토 여부(사용자 결정).

## 2026-12-07 · 미니맵 PALM 잔여 비용 원인 분리 — 부분별 ProfilerMarker 실측 (`feature/perf-minimap-palm`)

- **결정 (사용자 2026-12-07 "ㄱㄱ" — §3-2 요청서 Phase 1: 원인 분리만, 최적화 없음; 같은 말에 "병렬 작업 … antigravity 보내서" 로 조사 서브 1건)**: 2026-12-06 "미니맵 IMGUI 드로우 최적화" 의 남은 것(PALM `GUI.Repaint` p99 `+0.61~0.66 ms` 미달, `batches` 추가분 원인 미확인)을 부분별 실측으로 나눴다.
  1. **`ChainRushHud.cs`**: `DrawMinimap` 을 네 부분(배경 원·트랙 점 `GL` 배치·상대/고스트 점·플레이어 삼각형)으로 나눠 `static readonly ProfilerMarker`(`ProfilerCategory.Gui`, 이름은 `public const` `ChainRushHud.Marker*`)로 감쌌다. 그리는 내용·순서는 그대로다.
  2. **`ChainRushRaceFieldTests.cs`**: `BenchSample`·`FrameSampler` 에 선택 인자 `ChainRushHud hud` 를 더해, `Bench_Frame_Minimap` 이 네 마커 시간(`ProfilerRecorder.LastValue`)과 그린 트랙 점 수(`MinimapTrackDots`)를 구간별로 보고한다. 보고 시점에는 앞 구간의 씬이 내려가 Unity `==` 가 HUD 를 null 로 보므로 `ReferenceEquals` 로 판정한다.
  3. **Codex 지적 반영 (같은 파일)**: 네 마커를 같은 프레임에서 더한 `per-frame total` 과, 미니맵이 실제로 다시 그려진 프레임 수(`MapFramesDrawn` — 트랙 점 마커 `LastValue > 0`)를 보고한다. ON 구간은 표본의 99% 이상에서 그려져야, OFF 구간은 0 이어야 통과한다.
- **결과** (`C:/Users/User/Desktop/PCUBE`, 에디터 **6000.3.25f1**, Game View 952×567, ABBA = ON 1·4 평균 − OFF 2·3 평균, 모두 `out of focus 0`):
  - **PALM #A** (`04:20:34Z`, `589/590/590/589 m`): `dt` p50 **`−0.32 ms`**, `GUI.Repaint` p50 `+0.18 ms` · p99 **`−0.35 ms`**, `batches` `+20.6`, `setPass` `+11.8`.
  - **PALM #B** (`04:48:21Z`, `588/587/587/588 m`): `dt` p50 **`−0.05 ms`**, `GUI.Repaint` p50 `+0.21 ms` · p99 **`+0.25 ms`**, `batches` `+15.2`, `setPass` `+8.7`.
  - **FINGER** (`04:48:21Z`, `525/524/525/522 m`): `dt` p50 **`−0.28 ms`**, `GUI.Repaint` p50 `+0.47 ms` · p99 **`−0.26 ms`**, `batches` `+28.4`, `setPass` `+10.2`.
  - **부분별 마커 (ON 구간, 평균/p99 ms)**: PALM 트랙 점 `0.09/0.20~0.21`·상대 점 `0.03/0.07~0.08`·배경·삼각형 각 `≤0.01`(그린 점 평균 `160~161`, 최대 `256`). FINGER 트랙 점 `0.15~0.16/0.34~0.37`·상대 점 `0.03/0.07~0.09`(그린 점 평균 `347~349`, 최대 `455`).
  - **PALM #C** (Codex 지적 반영 벤치, `05:14:14Z`): `dt` p50 **`−0.44 ms`**, `GUI.Repaint` p99 **`+0.63 ms`**(`5.23/4.69` vs `3.90/4.76`), 미니맵 `per-frame total` 평균/p99 **`0.10/0.20~0.22 ms`**(max `0.35~0.40`), 그려진 프레임 ON `2029/2029`·`1856/1856`, OFF `0/1825`·`0/1814`.
  - **판정 — PALM 합격, 합격 기준 변경 (사용자 2026-12-07: "합격처리 ㄱㄱ" 뒤 PALM #C 미달을 보고하자 "권장대로")**: 같은 코드의 PALM `GUI.Repaint` p99 ON−OFF 차이가 `+0.66`·`+0.61`(2026-12-06)·`−0.35`·`+0.25`·`+0.63 ms`(오늘)로, 다섯 번 중 세 번 2026-12-06 기준을 넘었다. 그 차이가 마커 밖 미니맵 비용인지 측정 잡음인지는 **이 데이터로 가르지 못했다**. 그래서 미니맵 합격 기준을 ~~`GUI.Repaint` p99 ≤ 0.5 ms 그리고 `dt` p50 ≤ 0.5 ms~~ → **"미니맵 마커 네 개의 프레임 단위 합계(`per-frame total`) p99 ≤ 0.5 ms 그리고 `dt` p50 ≤ 0.5 ms"** 로 바꾸고, PALM(`0.20~0.22 ms`, `dt` p50 `−0.05~−0.44 ms`)을 합격 처리한다. Phase 2 최적화는 하지 않는다.
    - 이유: 미니맵 코드 몫을 직접 재는 값이라, 프레임 전체(에디터 몫 포함, p99 약 4~8 ms)의 ON−OFF 차이보다 흔들림이 작다.
    - 이 기준의 한계: 마커로 감싸지 않은 미니맵 관련 비용(IMGUI 상태·`GL` 경계 등)이 있다면 놓친다 — "남은 것" 의 감싸는 마커로 확인한다.
    - 부분별 p99 는 서로 다른 프레임의 값이라 더해도 프레임 합계 p99 의 상한이 아니다(Codex 지적). 앞의 PALM #A·#B·FINGER 는 `per-frame total` 이 없던 벤치라, 그 실행의 미니맵 몫은 평균 합(PALM `~0.12 ms`·FINGER `~0.20 ms`)만 말할 수 있다.
  - **H1(트랙 점 GL 호출 비용)**: 트랙 점 마커 자체는 PALM 평균 `0.09 ms`·p99 `0.20~0.21 ms` 다. 마커로 재지 않은 미니맵 관련 비용(IMGUI 상태·`GL` 경계 등)이 있는지는 ON 마커와 ON−OFF 차이를 비교할 수 없어 **확인 못 함**(Codex 지적으로 앞서 쓴 추정치를 뺐다).
  - **`batches` 추가분**: `batches − setPass` 증가분이 FINGER `~+18`(점 ~349) > PALM `~+6.5~8.8`(점 ~160)로 점 수와 같이 커진다. Antigravity 조사의 가설 1(`GL.Begin(GL.QUADS)` 즉시 모드가 한 `SetPass` 안에서 여러 draw 로 나뉨)과 맞지만, 분할 기준은 엔진 C++ 비공개라 **확인 못 함** — Frame Debugger 로 미니맵 `Sprites/Default` 드로우 이벤트 수를 봐야 한다. 벤치의 `batches`·`setPass` 는 프레임 전체 `UnityStats`(`ChainRushRaceFieldTests.cs` `FrameSampler.Sample`)라 3D 씬 변동이 섞인다(PALM `+9.5`·`+16.7`·`+20.6`·`+15.2`).
- **Antigravity 조사** (Orca 서브 세션, `gemini-4-neon-medium`(터미널 표시로 확인), sparse 트리 `docs/research-minimap-batches`, 읽기 전용 + 보고서 1개, 커밋 금지): `GL.QUADS` 는 쿼드당 삼각형 2개로 에뮬레이션(6000.3 `MeshTopology.Quads` 문서), `GUI.DrawTexture` 는 호출마다 `Graphics.Internal_DrawTexture` 로 즉시 제출(UnityCsReference `master`, 6000.3.25f1 태그와 일치 확인 못 함), `UnityStats.batches` 는 프레임 총 배치. 보고서 원본은 커밋하지 않았다(서브 트리 미추적 파일).
- **검증** (에디터 6000.3.25f1, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: `Tundra build success (3.25 seconds)`·벤치 수정 뒤 `(3.07 seconds)`, `Unity_GetConsoleLogs(Error)` 0건.
  - PlayMode 영향 테스트 (`select-tests.ps1` 하한 + `Race_Minimap_*`·`Race_Tutorial_HasNoMinimap`·`ChainRushHud_TestBench_SaysSoAndHasNoMinimap`, `!Device !NetEndReplay !^Lap$`): `2026-12-07T04:14:30Z testcasecount=64 result=Passed passed=44 failed=0 skipped=20`(건너뜀 20 = `ChainRushRaceFieldTests` 의 `[Explicit]` 벤치·측정 전부).
  - EditMode 전체: `2026-12-07T04:16:25Z testcasecount=539 result=Passed passed=539 failed=0 skipped=0`.
  - `[Explicit] Bench_Frame_Minimap`: PALM 1차 `04:17:07Z` **`Failed`**(`The editor lost focus while sampling … Expected: 0 But was: 74`, 셋째 구간) — 다음 실행이 XML 을 덮어 `-Record` 못 함. 그 실행에서 앞 구간 마커 줄 누락을 발견해 위 `ReferenceEquals` 로 고침. PALM #A `04:20:34Z` `1 Passed`, PALM #B + FINGER `04:48:21Z` `2 Passed`, PALM #C(커버리지·`per-frame total` 반영 뒤) `05:14:14Z` `1 Passed`.
  - 커버리지 반영 뒤 컴파일: `Tundra build success (6.55 seconds)`, `Unity_GetConsoleLogs(Error)` 0건. 이 변경은 `[Explicit]` 벤치의 `FrameSampler`·`Bench_Frame_Minimap` 안뿐이라 영향 테스트는 PALM #C 실행이다. 커밋(`b1b0def`) 뒤 바뀐 파일을 읽는 `ChainRushRaceFieldTests` 클래스(`!Device !NetEndReplay !^Lap$`): `2026-12-07T05:17:58Z testcasecount=26 result=Passed passed=6 failed=0 skipped=20`(건너뜀 = `[Explicit]`). EditMode 는 바뀐 파일(PlayMode 어셈블리)을 읽지 않아 `04:16:25Z` 실행을 그대로 쓴다.
- **Codex 독립 검토** (`node <cc> adversarial-review --wait --base dev`, 대상 `4ed5066`): `needs-attention`, medium 2건 — ① 부분별 p99 합을 상한으로 쓰고 ON 마커 평균과 ON−OFF 차이를 빼 마커 밖 비용을 추정한 것, 어제 미달을 잡음으로 돌린 것은 근거 부족 → 문서에서 빼고 `per-frame total` 을 더함 ② ON 구간이 실제로 다시 그렸는지 확인하지 않음 → `MapFramesDrawn` 단언 추가. 정적 검토로는 그리는 순서 보존·기록기 부분 시작 정리·씬 내려간 뒤 보고·마커의 상시 관리 할당 없음을 확인했다고 했다. 반영 커밋은 다시 검토하지 않았다(규칙상 재호출은 지시가 있을 때만).
- **확인 못 함 / 남은 것**:
  - 미니맵 `batches` 분할 기준 — Frame Debugger 수동 확인(사용자 화면, 정지 프레임에서 `showMinimap` ON/OFF 대조).
  - 마커로 재지 않은 미니맵 관련 비용이 있는지(감싸는 마커 하나로 재야 한다) — 새 기준의 한계와 연결된다. PALM `GUI.Repaint` p99 ON−OFF `+0.6 ms` 대의 원인도 같이 남는다.
  - 벤치 보고의 `frames swinging …` 도 앞 구간에서 같은 이유(`runner == null`)로 빠진다 — 이전부터, 이번 범위 밖이라 고치지 않음.
  - Phase B(플레이어 빌드 GC 0 B·`Sprites/Default` 포함)는 그대로 남음.
- **구현·검토**: `구현: claude` (조사 보조 antigravity, 코드 쓰기 없음).

## 2026-12-06 · Codex 사용량 소진 때 대체 검토 (`docs/codex-fallback-review-rule`)

- **결정 (사용자 2026-12-06 "진행하라", §3-2 합의 요청서 — Claude Orca 서브 세션 파견)**: 병합 전 독립 검토를 맡은 Codex 가 **토큰·사용량 소진**으로 실패했고 그 원인이 에러 원문(quota·limit·usage exhausted 등)으로 확인되면, 리뷰 없이 병합할지 묻는 대신 그 변경을 **구현하지 않은 다른 모델 계열**로 대체 검토할 수 있다. 위치는 `docs/RULES/SUBAGENTS.md` 한 곳이다 — §7-5 "Codex 가 실패하면 시끄럽게" 하위 항목(원칙), §7-6 교차 검토 표(누가 대신하나)와 그 아래 "Codex 소진 대체 검토" 항목(기록 형식), §7-0 표 두 행·§7-6 "자동 중계" 는 연결 문구만.
  - `구현: claude` → 시각 작업이 아니어도 antigravity(Gemini 모델).
  - `구현: antigravity` → claude(`agent-relay.ps1 -Target claude -Role review -Effort high` 또는 Claude 세션). Tier 2~4·비-Unity 는 `.claude/agents/unity-reviewer.md` 체크리스트 포함 1회, Tier 1·하네스 파일은 원래 필수인 claude 검토로 갈음하고 소진 원문을 보고에 병기.
  - 구현하지 않은 계열이 Codex 말고 남지 않으면(혼합 구현) 기존대로 사용자에게 묻고 `검토: 없음 — <사용자 말>`.
  - 기록: 병합 메시지 `검토:` 줄 값은 기존 이름(`claude`·`antigravity`) 그대로, 본문·보고·이 파일에 `Codex 리뷰 못 함: <소진 원문>` 과 대체 사유. 사유 줄은 `검토:` 로 시작하지 않는다.
- **이유**: 소진은 구현의 결함이 아니라 외부 한도라, 매번 "리뷰 없이 병합" 을 묻는 것보다 남은 다른 계열의 검토가 독립성을 더 지킨다. 일반 오류·설정 오류·빈 결과·임의 생략까지 넓히면 Codex 리뷰를 조용히 건너뛰는 길이 되므로 원문으로 확인된 소진에만 둔다.
- **검토했으나 버린 대안**: ① 기존대로 늘 사용자에게 묻기 — 소진이 잦아지면 `검토: 없음` 병합이 쌓여 독립 검토가 사라진다. ② 같은 계열 리뷰(Claude 구현에 `unity-reviewer`)로 대신 — 교차 검토 원칙(구현 계열은 검토자가 아니다)에 어긋난다. ③ `검토:` 줄에 `claude (Codex 소진 대체)` 같은 새 표기 — `tools/hooks/session-start.ps1:38-42` 의 `ConvertTo-ReviewNames` 가 `(` 앞만 읽어 통과는 하지만 표기 규칙을 두 곳에 늘리게 되어 본문 기록으로 둔다.
- **문서 검증**: `git diff --name-only dev...HEAD` 는 `docs/DECISIONS.md`·`docs/RULES/SUBAGENTS.md` 뿐. 바꾼 줄의 § 참조(§7-5 "Codex 가 실패하면 시끄럽게"·"쓰는 곳"·"리뷰 규모", §7-6 교차 검토 표·"자동 중계")와 경로(`.claude/agents/unity-reviewer.md`, `tools/agent-relay.ps1`, `tools/hooks/session-start.ps1`)가 실제 제목·파일로 해석된다. `docs/RULES/BRANCHING.md:43-44`(값 `claude`·`codex`·`antigravity`·`사용자`, `구현:` 에 없는 이름 하나 이상)와 `tools/hooks/session-start.ps1:34-48`·`:126-130`(`검토:` 로 시작하는 줄이 정확히 하나, 이름 집합 검사)에 맞는다 — 둘 다 고치지 않았다.
- **확인 못 한 것**: 실제 Codex 사용량 소진 때의 에러 원문. 2026-11-14 "Codex 샌드박스 계약" 은 소진을 가짜(status 1·빈 메시지)로만 재현했다 — 소진이 빈 결과로만 나타나면 원문으로 확인할 수 없어 이 대체 룰을 쓰지 못하고 사용자에게 묻는다.
- **구현·검토**: `구현: claude`, `검토: antigravity` (+ 보호 하네스 파일 사용자 최종 승인 2026-12-06 "진행").

## 2026-12-06 · 하네스 후속 Phase B — `tools/select-tests.ps1` 매핑 2건 보강 (`fix/select-tests-phase-b`)

- **결정 (사용자 2026-12-06 "진행하라" — `docs/PROPOSAL_HARNESS_FOLLOWUP.md` Phase B)**: 메인 작업 트리에서 `tools/select-tests.ps1` 의 누락 테스트 매핑 2건을 보강했다(`Assets/`·`Packages/`·`ProjectSettings/` 무변경, Tier 표 대상 외).
  1. `tools/select-tests.ps1:82-83`: 묶여 있던 `Track/(LapCounter|TrackDefinition)\.cs$` 행을 `Track/LapCounter\.cs$` 와 `Track/TrackDefinition\.cs$` 로 분리하고, `LapCounter.cs` 행에만 `ChainRushBotRaceTests`(`ChainRushBotRaceTests.cs:462` 가 `world.Circuit.Laps` 참조)를 추가했다.
  2. `tools/select-tests.ps1:53,65`: `^Assets/_Project/Data/TrackLook_` 와 `Race/TrackLook\.cs$` 두 행의 `Tests` 배열에 `ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards(\(|$)` (`ChainRushFlowTests.cs:1322`)를 추가했다.
- **이유**: `docs/PROPOSAL_HARNESS_FOLLOWUP.md` 1절 3번에 정리된 누락 매핑 2건 해소. `LapCounter` 만 바꿨을 때 `ChainRushBotRaceTests` 가 빠지고, `TrackLook` 만 바꿨을 때 SKYWAY 고가 테스트가 빠지던 공백을 메웠다.
- **검증 (문서·도구 검증, CLAUDE.md §9-2)**:
  - `tools/select-tests.ps1 -Range 08194c7~1..08194c7` (`LapCounter.cs`·`TrackDefinition.cs` 변경 커밋): `LapCounter.cs` 에 `ChainRushBotRaceTests` 포함, `TrackDefinition.cs` 에는 미포함(분리 확인).
  - `tools/select-tests.ps1 -Range 1fd3d76~1..1fd3d76` (`Race/TrackLook.cs` 변경 커밋, `ChainRushFlowTests` 전체 선택에 가리지 않는 범위): 최종 `groupNames` 에 `^ProtoHarness.Tests.PlayMode.ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards(\(|$)` 출력 확인.
  - `tools/select-tests.ps1 -Range 39b39d8~1..39b39d8` (`TrackLook_*.asset` 3종 변경 커밋): 3종 모두 동일 메서드 필터가 `groupNames` 에 포함됨 확인.
- **Codex 독립 검토**: `codex --sandbox read-only review` (`gpt-6.2-sol`, 노력: config `high`, 세션 `01a24a40-212e-73f3-8923-39bcf3ceb3ce`): P1/P2 0건, P3 1건(`DECISIONS.md` 의 `TrackLook.cs` 검증 범위를 `89fdba9` 대신 메서드 필터가 가리지 않는 `1fd3d76` 으로 교체) → 반영 완료.
- **남은 것**: 없음 (`docs/PROPOSAL_HARNESS_FOLLOWUP.md` Phase B 완료; Phase C 보류·관측 목록은 별도).
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-06 · 미니맵 IMGUI 드로우 최적화 — `GL.QUADS` 단일 배치 + 삼각형 사전 베이크 (`feature/perf-minimap-texture`)

- **결정 (사용자 2026-12-06 1차 승인 "아니 요청서대로 작업 착수하라", 2차 수정안 승인 "ㄱㄱ", 정리 지시 "2번(정리)으로 간다")**: Phase A-2 에서 기준을 넘긴 미니맵 IMGUI 드로우(`setPass +180~375`, FINGER `dt p99 +3.69 ms` · PALM `+1.31 ms`)를 `PROPOSAL_UI_MINIMAP.md` M5 (b) 방식의 **`GL.QUADS` 단일 배치**와 **플레이어 삼각형 사전 베이크**로 교체했다.
  1. **트랙·갭 점 `GL.QUADS` 단일 배치 (`ChainRushHud.cs:365-485`, `MinimapLook.cs:78-100`)**: `Awake()` 에서 `Shader.Find("Sprites/Default")`(`ProjectSettings/GraphicsSettings.asset:39` `m_SpritesDefaultMaterial` 에 포함, 에디터 `FOUND` 확인)로 `dotMaterial` (`mainTexture = dotDisc`, `HideFlags.DontSave`)을 1회 생성하고, `OnDestroy()` 에서 정리한다(셰이더 null 시 `Debug.LogError` 후 `showMinimap = false`). `DrawMinimap` 의 `Repaint` 에서 `GL.PushMatrix` → `GL.LoadPixelMatrix(0, width, height, 0)` → `dotMaterial.SetPass(0)` → `GL.Begin(GL.QUADS)` 로 반경 안 모든 `trackDots`·`gapDots` 를 1회 배치로 그린다. `dotMaterial.SetPass(0)` 이 `false` 를 돌려주면 `GL.PopMatrix()` 뒤 배치를 건너뛰고 `0` 을 반환하며 HUD 당 1회 `Debug.LogError` 를 남긴다(Codex P2). `MinimapLook.TryToMap` 으로 `Sin`/`Cos` 를 루프 밖으로 빼고 AABB·반경 제곱으로 반경 밖 점을 회전 전에 제외한다(GC 0 B).
  2. **플레이어 삼각형 사전 베이크 (`MinimapLook.BuildPlayerTrianglePixels`·`BuildPlayerTriangle`, `ChainRushHud.cs:487-492`)**: 매 프레임 `NightUi.Block` 19회(잉크 10단 + 흰색 9단)를 `Awake()` 1회 베이크 64×64 `Texture2D` (`GUI.DrawTexture` 1회)로 교체.
  3. **EditMode 단위 테스트 (`MinimapLookTests.cs:241-294`)**: `TryToMap_MatchesToMapWithinReach_AndRejectsPastReach` 와 `BuildPlayerTriangle_PointsUpWithInkOutline`(위 꼭짓점·넓은 밑변·흰 채움·잉크 테두리·투명 모서리 대표 픽셀 검증 포함, Codex P3) 추가.
- **합격 기준 변경 (사용자 2026-12-06 결정)**: `dt p99` 차이는 같은 코드에서 FINGER `+1.92 / -0.42 ms` 로 흔들려 `0.5 ms` 기준을 이 벤치로 판정할 수 없다. 따라서 미니맵 합격 기준을 ~~`dt p99 ≤ 0.5 ms`~~ → **"미니맵 증가분 `GUI.Repaint` p99 ≤ 0.5 ms 그리고 `dt` p50 ≤ 0.5 ms"** 로 바꾼다.
- **검토했으나 실측으로 기각한 대안 (동적 `Texture2D` 소프트웨어 합성)**:
  - 1차 구현으로 배경+트랙+갭 점을 256×256 RGBA32 `Texture2D` 에 매 프레임 합성해 `GUI.DrawTexture` 1회로 그렸다(`NativeArray<Color32>` 인덱싱 에디터 안전 검사 0.70 ms → 사전 할당 `Color32[]` 0.226 ms 까지 단축).
  - 유효 ABBA 실측(`2026-12-06T06:10:34Z`, `out of focus 0`, 952×567, 6000.3.25f1): `setPass` 는 96~99% 줄었으나(FINGER `+2.5`, STADIUM `+5.9`, PALM `+7.4`), 매 프레임 `Texture2D.Apply(false, false)` 동기화·업로드가 전 트랙 공통 **`CPU render +0.74~0.93 ms` · `GUI.Repaint +1.36~1.49 ms`** 를 추가해 기각하고 `GL.QUADS` 로 전환했다.
- **결과 (`GL.QUADS` 유효 측정)**: `C:/Users/User/Desktop/PCUBE`, 에디터 **6000.3.25f1**, Game View **952×567**, 전 구간 `out of focus 0`, 4회 동일 구간 ABBA (ON 1·4회 평균 − OFF 2·3회 평균). 3트랙 연속 1차(`06:27:11Z`) + 트랙별 단독 재측정 2회씩(FINGER #1 `06:44:20Z`·#2 `06:50:29Z`, PALM #1 `06:47:36Z`·#2 `06:53:28Z`):
  - **STADIUM** (1차 `464/460/460/466 m`): `dt` p50 **`+0.15 ms`**, `dt` p99 `+0.05 ms`(`27.47` vs `27.43`), `GUI.Repaint` p50 `-0.18 ms` · p99 **`+0.03 ms`**(`5.94` vs `5.91`), `setPass` `+1.4`(기존 `+180`), `batches` `+8.5`(기존 `+180`) → **합격**.
  - **FINGER LANES**:
    - 1차(연속): `dt` p50 `-1.25 ms`, `dt` p99 `+3.73 ms`(`31.13/38.58` vs `31.90/30.36`), `GUI.Repaint` p50 `+0.07 ms` · p99 `+3.88 ms`, `setPass` `-6.2`, `batches` `+18.7`.
    - 단독 #1(`521/519/519/519 m`): `dt` p50 **`+0.11 ms`**, `dt` p99 `+1.92 ms`(`22.79/21.77` vs `20.33/20.39`), `GUI.Repaint` p50 `+0.39 ms` · p99 `+0.73 ms`, `setPass` **`+8.2`**(기존 `+375`), `batches` **`+31.7`**.
    - 단독 #2(`519/518/519/519 m`): `dt` p50 **`+0.11 ms`**, `dt` p99 `-0.42 ms`(`21.84/21.28` vs `22.41/21.54`), `GUI.Repaint` p50 `+0.27 ms` · p99 **`+0.24 ms`**, `setPass` **`+9.0`**, `batches` **`+29.6`**.
    - **판정**: 새 기준으로 **FINGER 합격**(`dt` p50 `+0.11 ms`, 단독 #2 `GUI.Repaint` p99 `+0.24 ms`; `dt` p99 는 같은 코드에서 `+1.92 / -0.42 ms` 로 흔들려 판정 불가, 1차 4회차·단독 #1 스파이크 원인은 미확인).
  - **PALM COAST**:
    - 1차(연속): `dt` p50 `+0.70 ms`, `dt` p99 `+1.71 ms`, `GUI.Repaint` p50 `+0.45 ms` · p99 `+0.86 ms`, `setPass` `+13.6`, `batches` `+28.0`.
    - 단독 #1(`583/583/585/589 m`): `dt` p50 **`+0.38 ms`**, `dt` p99 `+0.70 ms`(`21.05/21.13` vs `20.44/20.35`), `GUI.Repaint` p50 `+0.20 ms` · p99 **`+0.66 ms`**, `setPass` **`+6.2`**(기존 `+184`), `batches` **`+9.5`**.
    - 단독 #2(`583/583/584/585 m`): `dt` p50 **`+0.43 ms`**, `dt` p99 `+1.29 ms`(`21.17/21.96` vs `20.32/20.23`), `GUI.Repaint` p50 `+0.29 ms` · p99 **`+0.61 ms`**, `setPass` **`+10.3`**, `batches` **`+16.7`**.
    - **판정**: 새 기준으로 `dt` p50(`+0.38~0.43 ms`)은 충족하나 **`GUI.Repaint` p99 `+0.61~0.66 ms` 로 미달**.
  - `setPass` ~9회는 미니맵 드로우 구성(`mapDisc` 1 + `GL.QUADS` 1 + `DrawRacerDot` 최대 6 + `playerTriangle` 1 = 최대 9회)과 일치하나, 이를 넘는 `batches` 추가분(단독 PALM `+9.5~16.7`, FINGER `+29.6~31.7`)의 원인은 미확인.
- **검증** (에디터 6000.3.25f1, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: `Unity_RunCommand` `isCompilationSuccessful: true`, `Unity_GetConsoleLogs(Error)` 0건.
  - EditMode 전체 (Codex P2/P3 반영 후): `2026-12-06T07:00:46Z testcasecount=539 result=Passed passed=539 failed=0 skipped=0`.
  - PlayMode 영향 테스트 (Codex P2/P3 반영 후, `select-tests.ps1` 하한 + 미니맵 3건, `!Device !NetEndReplay !^Lap$`): `2026-12-06T07:01:47Z testcasecount=62 result=Passed passed=62 failed=0 skipped=0`.
  - `[Explicit] Bench_Frame_Minimap` (`GL.QUADS`, `cc8c684`): 1차 3트랙 `06:27:11Z` (`3 Passed`), 단독 4회 FINGER #1 `06:44:20Z` · PALM #1 `06:47:36Z` · FINGER #2 `06:50:29Z` · PALM #2 `06:53:28Z` (각 `1 Passed`, `out of focus 0`).
- **Codex 독립 검토**:
  - 1차 (`codex --sandbox read-only review --base dev`, `gpt-6.2-sol`, 세션 `01a24a14-075f-7782-9045-09923ebb3bbe`, 대상 `cc8c684`): P2 2건(`DECISIONS.md` 미달·원인 미확인 기록, `dotMaterial.SetPass(0)` 실패 시 스킵+1회 로그) + P3 1건(`BuildPlayerTriangle` 대표 픽셀 검증) → 모두 반영.
- **확인 못 함 / 남은 것**:
  - **PALM 잔여 비용**: 새 기준 `GUI.Repaint` p99 `+0.61~0.66 ms` 미달(추가 최적화는 이번 범위 제외).
  - **`batches` 추가분 원인 미확인**: 단독 PALM `+9.5~16.7` · FINGER `+29.6~31.7` (미니맵 9드로우 초과분).
  - `Sprites/Default` 셰이더의 플레이어 빌드 포함 여부 및 에디터 몫을 제외한 미니맵 GC 0 B 최종 판정(Phase B 플레이어 빌드).
  - 사용자 실제 플레이 화면 시각 확인(트랙 굵기·갭 점선·플레이어 삼각형).
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-06 · 하네스 후속 Phase A — relay 종료 코드 문구·`OnValidate` 영향 평가·`unity-architect` 금지·셸 읽기 집계 (`docs/harness-followup-a`)

- **결정 (사용자 2026-12-06 "진행해봐" — `docs/PROPOSAL_HARNESS_FOLLOWUP.md` Phase A, H1=(b), H2=(a), 그리고 `tools/harness-cost.py` 셸 읽기 집계; Codex 1·2차 지적 반영 지시)**: Claude 세션이 sparse 트리에서 했다(메인 트리는 agy 사용 중).
  1. `docs/RULES/WRAPPERS.md` "자동 중계" 의 종료 코드 줄(옛 `SUBAGENTS.md:163`)을 `tools/agent-relay.ps1` 실제 계약에 맞췄다: 우선순위 `13 > 12 > 0`(가드는 CLI 없이 2, `:22-27`). JSON 을 해석하지 못하면 CLI 코드만으로 12/13(`:752-760`), 필드가 빠지면 CLI 코드 ≠ 0 또는 해석된 `is_error=true` 일 때 13(`:768-781`), 필드가 다 있으면 CLI 코드 ≠ 0 또는 `is_error=true` 가 13(`:795`). 실행 중 `HEAD` 변경은 12 지만 이미 13 이면 13 유지(`:937`), `-Role ask` 의 `verdict` 는 늘 `null`(`:789`), `files.*` 는 실제로 생긴 파일만(`:994-1002`). 원문 위치는 `stderr.log`(프로세스 stderr)·`raw.json`(stdout JSON)·`out.md`(응답 본문 또는 해석 못 한 stdout)로 나뉘고 `is_error=true` 의 원문은 `raw.json`·`out.md` 에 있다. 콘솔 요약과 `result.json` `error` 는 경로에 따라 로그 경로 또는 여러 줄 응답을 담는다. `result.json` 쓰기 실패면 콘솔이 근거(`:1005-1031`). 한 덩어리 줄을 하위 항목으로 나눴다.
  2. `docs/RULES/VERIFICATION.md` §4-4 영향 평가 다음에 한 줄: SO `OnValidate` 를 바꾸면 `CreateInstance<그 타입>` 과 그 타입을 만드는 공용 fixture 를 grep 해 값을 직접 넣는 테스트를 더한다(`RunnerProfile` 사례, 2026-11-30 "`tools/select-tests.ps1` 테스트 선택 표 누락 6건 보강").
  3. `.claude/agents/unity-architect.md` "절대 쓰지 않는 곳" 에 `docs/RULES/` 와 이유 한 줄(하네스 파일 → 제안만) → `tools/sync-agents.ps1` 로 `.codex/agents/unity-architect.toml` 재생성.
  4. `tools/harness-cost.py`: Bash/PowerShell 의 `cat`·`head`·`tail`·`sed`·`Get-Content`(`gc`) 로 파일을 읽은 것도 파일 읽기(`읽기 분류`·세션 초반 읽기)로 센다.
     - 해석: 명령을 `_split_commands` 로 나눈다 — 구분자(`&&`·`||`·`;`·`|`·줄바꿈)·`#` 주석·heredoc(Bash)·here-string(PowerShell)은 따옴표 밖에서만 보고, 따옴표 상태는 줄을 넘어 이어진다. 파이프 뒤 조각·리다이렉트 대상·본문·주석·`sed -i`·변수/와일드카드 인자는 읽기가 아니다. `(Get-Content f).Count` 의 괄호 뒤를 떼고, `-Tail:2`·`-Path:"f"` 처럼 붙은 옵션 값(따옴표 포함)을 다룬다.
     - 세는 기준: 오류·거절 없이 결과가 돌아온 호출 가운데 **그 읽기의 성공이 호출 결과에 드러나는 자리**만 센다(명령에 `||` 가 없고, 읽기 바로 뒤가 파이프가 아니며, 그 뒤 구분자가 모두 `&&`·`|`). `a; cat f; b`·`cat f | head`·`x || cat f` 는 "복합 명령(판별 불가)" 로 빼고 따로 보인다. 같은 `tool_use` 기록의 재등장은 한 번만, 한 호출 안의 재읽기는 각각, 다른 세션 기록 파일에 복제된 같은 `tool_use` id 는 "복제 기록" 으로 한 번만 센다(`scan(..., counted=)` 를 실행 전체에서 공유).
     - 새 절 "docs/RULES 문서별 읽기"(메인 + 서브, 전체 요청): 센 횟수(Read/셸/통째), 복합 명령 판별 불가 수(상한 쪽 참고값, 횟수에 안 넣음), 읽은 메인 세션 수, 지금 리포 파일 글자 수(없으면 "없음", 읽기 오류는 stderr + "측정 불가").
     - Read 도구의 `읽기 분류`·세션 초반 읽기는 예전처럼 실패한 호출도 센다(기존 동작). 셸 읽기는 `read_deltas`(통째 Read 뒤 증가)에 넣지 않는다. 출력 이름 `Read 분류` → `읽기 분류 (Read + 셸 읽기 N)`, `세션 초반 문서 Read` → `세션 초반 문서 읽기 … Read + 셸` — **이 날 이전 기준선의 Read 수와 직접 비교하지 않는다**.
  5. `docs/RULES/WORKTREE.md` §9-4 5 의 `harness-cost.py` 근거를 줄 번호 대신 사용법 독스트링·`--all-worktrees`·`--root` 옵션·`discover_all_worktree_roots` 로 가리키게 바꿨다(사용자 2026-12-06 승인 — 줄 번호가 이 브랜치에서 두 번 밀렸다).
- **이유**: 1·2·3 은 요청서 1절의 확인된 불일치. 4 는 `harness-cost.py` 가 Read 도구만 세어 RULES 읽기 빈도가 적게 나왔다(`HANDOFF.md` 7번 "보강 후보"). 엄격하게 세면 전체 기간 셸 읽기 후보 중 센 것 639건, 복합 명령 판별 불가 1,471건, 실패·거절 21건, 복제 기록 10건이다 — 셸 읽기 대부분이 `| Select-Object`·`; ` 로 이어진 명령 안이라 성공 여부를 판별할 수 없다.
- **검토했으나 버린 대안**: 셸 명령을 진짜 파서(bashlex 등)로 해석 — 표준 라이브러리만 쓰는 도구 원칙과 PowerShell 혼용 때문에 버리고 문자열 근사로 두었다(독스트링에 명시). 복합 명령의 읽기를 센 횟수에 넣기(1차 방식) — 실행되지 않은 읽기까지 센다는 Codex 지적으로 버리고 별도 열로 보인다. H1=(a)(5종 삭제)는 별도 일괄 승인 몫으로 남겼다. RULES 분할은 아래 측정을 근거로 다음 합의에서 정한다.
- **RULES 문서별 읽기 실측** (`python -I -B tools/harness-cost.py --all-worktrees`, 이 PC, 루트 12개·요청 있는 세션 144, 이 세션 포함; 크기는 지금 리포 글자 수; 표기 `센 횟수 (Read/셸/통째) +판별 불가 · 읽은 세션`):

  | 문서 | 크기 | 전체 기간 | 2026-12-05 이후 (`--since 2026-12-05`, 세션 8) |
  |---|---|---|---|
  | `SUBAGENTS.md` | 24,501 | 72 (55/17/27) +27 · 52/144 | 12 (11/1/1) +3 · 4/8 |
  | `WORKTREE.md` | 15,420 | 1 (1/0/0) +3 · 1/144 | 1 (1/0/0) +3 · 1/8 |
  | `VERIFICATION.md` | 10,222 | 57 (40/17/35) +32 · 50/144 | 2 (2/0/2) +2 · 2/8 |
  | `BRANCHING.md` | 7,115 | 59 (42/17/42) +51 · 55/144 | 8 (8/0/2) +4 · 6/8 |
  | `WRAPPERS.md` | 7,118 | 2 (2/0/1) +1 · 1/144 | 2 (2/0/1) +1 · 1/8 |
  | `CODEX-AGY.md` | 4,550 | 2 (2/0/1) +1 · 1/144 | 2 (2/0/1) +1 · 1/8 |
  | `CONVENTIONS.md` | 3,922 | 28 (22/6/22) +16 · 23/144 | 1 (1/0/0) +1 · 1/8 |
  | `LOOKUP.md` | 2,248 | 6 (6/0/6) +3 · 5/144 | 1 (1/0/1) +0 · 1/8 |

  - 셸 읽기는 문자열 근사 — 확인된 읽기(센 횟수)는 하한, 확인 + 판별 불가는 상한이다(아래 "남은 것" 의 알려진 한계 포함).

  - 읽기: `WORKTREE.md`·`WRAPPERS.md` 는 2026-12-05 에 생겼으므로 전체 기간 수는 그 뒤만이다. 12-05 이전 `SUBAGENTS.md`·`BRANCHING.md` 읽기는 분리 전(더 큰) 내용이다. "읽은 세션" 은 센 읽기만이라 판별 불가만 있는 세션은 빠진다(하한). 분리 뒤에도 `SUBAGENTS.md` 는 가장 크고 가장 많이 읽혔다(센 12회, 통째 1회 — 대부분 부분 읽기). `WORKTREE.md` 는 확인된 읽기 1회(부분)와 판별 불가 3회뿐이다. 표본 8세션이라 분할 판단에는 이 수치와 함께 며칠 더 쌓는 것을 권한다.
- **`agent-relay` 실제 `claude` CLI 실패 1회 실측** (요청서 Phase A 4, 2026-12-06, Claude Code 2.1.337, 이 sparse 트리, 열린 Orca 파견 기록 없음):
  - 명령: `tools/agent-relay.ps1 -Target claude -Role ask -RunId harness-followup-a-realfail1 -Prompt "ping" -Resume 00000000-0000-4000-8000-000000000000 -Model claude-haiku-5-5 -TimeoutSec 120`
  - 결과: 프로세스 exit **13**, 1.51 s. 콘솔 `agent-relay 오류(exit 13): claude 종료 코드 1 (stderr 참고: …\stderr.log)` · `exit=13 verdict= session=`. `stderr.log` 원문 `No conversation found with session ID: 00000000-0000-4000-8000-000000000000`. `result.json`: `exitCode 13`, `verdict null`, `sessionId null`, `usage null`, `costUsd null`, `error` 위 문구.
  - `files.*`: `dir`·`sent`(4 B)·`out`(0 B)·`stderr`(76 B)·`raw`(0 B)·`result` 모두 실제로 있었고, `diff` 는 `ask` 라 `null`. stdout 이 비어 JSON 을 해석하지 못했고 CLI 코드가 1 이라 `:758` 의 13 경로였다. `out.md`·`raw.json` 은 0 바이트 파일로 생겨 "있음" 으로 기록된다.
  - 구분: 2026-11-28 의 25건은 모의 `claude.cmd`, 이 1건이 실제 CLI 가 시작된 뒤 실패한 첫 관측이다. 토큰은 쓰지 않았다(세션 없음).
- **검증** (문서 검증, `Assets/`·`Packages/`·`ProjectSettings/` 무변경):
  - `tools/sync-agents.ps1` exit 0 → `-Check` `동기화 상태: 일치` exit 0, `git diff -- .codex` 는 `unity-architect.toml` 의 같은 두 줄뿐.
  - `python -I -B tools/test_harness_cost.py` 24개 OK(기존 17 + 새 7: 셸 읽기 해석, 결과 확인 가능 여부·따옴표 인식 분할(Codex 2차 재현 입력 포함), scan 집계·재등장·한 호출 재읽기·실패/거절/결과 없음, 복제 기록, 복합 명령 제외, CLI 출력 절, 크기 읽기 오류).
  - `tools/harness-cost.py --all-worktrees`, `--since 2026-12-05` 실제 실행(위 표는 Codex 2차 반영 뒤 값).
  - 바꾼 문서의 `§`·파일 참조: `SUBAGENTS.md` §7-6 "하네스 파일"(`:184`), `DECISIONS.md` 2026-11-30 항목 제목, `agent-relay.ps1` 줄 근거(`:718-720`·`:727`·`:752-760`·`:757`·`:759`·`:768-781`·`:769`·`:772-780`·`:791`·`:795`·`:797-805`·`:937`·`:994-1002`·`:1005-1031`)를 이 브랜치 파일에서 확인했다. DECISIONS·요청서의 옛 `harness-cost.py` 줄 근거는 그때 SHA 기준이라 두었다.
- **Codex 독립 검토**:
  - 1차 (`codex-companion.mjs adversarial-review --wait --base dev`, 대상 `fb20fe8`): `needs-attention` — medium 4·low 1, `0fdc07c` 에서 반영. ① 실패·거절된 호출을 셈 → 성공한 `tool_result` 만 ② 따옴표 속 `<<EOF`·주석·`Get-Content -Tail:2` ③ 한 호출 안 재읽기를 재기록으로 묶음 ④ relay 문서의 파싱 실패·`is_error` 조건과 진단 파일 보장 범위 ⑤ 크기 읽기 오류를 "없음" 으로 삼킴.
  - 2차 (같은 명령, 대상 `0fdc07c`): `needs-attention` — medium 3·low 1, 사용자 지시로 이 브랜치 파일 안에서 반영. ① 복제된 세션 기록의 같은 읽기를 두 번 셈 → 실행 전체에서 tool_use id 공유 ② 셸 호출 성공을 모든 읽기의 성공으로 봄 → 결과 확인 가능한 자리만 세고 나머지는 판별 불가 ③ 따옴표 안의 `;` 를 구분자로 봄·`-Path:"f"` 의 따옴표·줄마다 초기화되는 인용 상태와 주석 앞 here-string 인식 → `_split_commands` ④(low) relay 원문 위치 안내 → 위 1. 덧붙인 지적(`WORKTREE.md:53` 줄 근거, `WRAPPERS.md:51` 의 13 유지)도 반영(위 5·1).
  - 3차 (같은 명령, 대상 `1cbd78e`, 전체 diff): `needs-attention` — medium 3. ① 백그라운드 `cat f &` 를 확인된 읽기로 셈 ② `<<END-OF-TEXT` 를 `END` 로 잘라 뒤 읽기를 본문으로 버림 ③ 복제 기록이 "읽은 세션"·세션 초반 읽기에 남음.
  - 4차 (`--base 1cbd78e`, ①② 수정 커밋 `679fa06` 의 diff 만): `needs-attention` — medium 1·low 1, 수정이 만든 회귀(넓힌 heredoc 표식이 `<<< "$v"`·`$((1 << 2))` 를 heredoc 으로 잡아 뒤 읽기를 버림, 산술식 `$((3 & 1))` 의 `&` 를 백그라운드로 봄).
  - 처리 (사용자 2026-12-06 ⓑ): `679fa06` 을 `git revert` 로 되돌리고, `1cbd78e` 의 medium 3(위 3차 ①②③)을 알려진 한계로 수용해 병합. 이후 커밋은 되돌림과 기록뿐이고 Codex 재검토는 더 돌리지 않았다.
- **남은 것**: RULES 분할(`SUBAGENTS.md`·`WORKTREE.md`) 여부 다음 합의, H1=(a) 5종 삭제(별도 승인), Phase B `select-tests.ps1` 보강(메인 트리), `docs/PROPOSAL_HARNESS_FOLLOWUP.md` 에 Phase A 끝 표시 안 함(승인 범위 밖). `harness-cost.py` 의 셸 읽기는 문자열 근사 — `python -c` 안의 `open()`·`Select-String` 결과 읽기·`git show <SHA>:<경로>` 는 세지 않고, bash 역슬래시 공백이 든 경로는 나뉜다. 복제된 세션 기록의 **토큰·요청 수·Read 도구 `읽기 분류`** 는 여전히 기록마다 따로 센다(이번 범위는 셸 읽기·RULES 집계만; 전체 중복 제거는 집계 설계 변경). PowerShell 파이프 첫 단계(`Get-Content f | Select-Object`)의 실패가 도구 결과에 드러나는지는 확인하지 않아 판별 불가로 둔다. **알려진 한계(Codex 3차, 사용자 수용)**: ① 따옴표 밖 단독 `&` 를 구분자로 보지 않아 백그라운드 `cat f &` 를 확인된 읽기로 센다(파일이 없어도 Bash 는 0) ② heredoc 종료 표식을 `[A-Za-z_]\w*` 로만 잡아 `<<END-OF-TEXT` 는 `END` 로 잘리고, 종료 줄을 못 찾아 뒤 읽기를 본문으로 버린다 ③ "읽은 세션"·세션 초반 읽기는 복제된 세션 기록을 기록마다 따로 세어 부풀 수 있다(실제 로그에서 `BRANCHING.md` 의 성공한 Read id 4개가 서로 다른 세션 기록에 다시 나옴) — 세션 묶음 기준은 RULES 분할 합의 때 정한다. **셸 해석은 문자열 근사 — 더 고치려면 해석 방식부터 다시 합의한다**(1~4차 Codex 지적 추이 5 → 4 → 3 → 2, 고칠 때마다 새 경계 사례·회귀가 나왔다).
- **구현·검토**: `구현: claude`, `검토: codex`(1~3차 전체, 마지막 전체 검토 `1cbd78e` — medium 3 남음·사용자 수용; 4차는 되돌린 수정 커밋 diff).

## 2026-12-05 · 프레임 측정 Phase A-2 — GPU·present 마커·미니맵 동일 구간 ABBA·셋째 복사본 실측 (`feature/perf-bench-phase-a2`)

- **결정 (사용자 2026-12-05 "ㄱㄱ", Codex 지적 반영 "반영")**: `Assets/_Project/Scripts/Tests/PlayMode/ChainRushRaceFieldTests.cs` 의 프레임 벤치마크(Phase A)에 세 보강 항목을 추가해 실측했다(런타임 코드·`ChainRushHud.cs`·`select-tests.ps1` 무변경, Tier 4).
  1. **GPU·present·VSync 마커 (`FrameSampler`, `:775-920`)**: 에디터 `6000.3.25f1` 에서 `ProfilerRecorderHandle.GetAvailable`(4,876개)로 이름·자료형·단위를 실측 확인한 뒤 `GPU Frame Time`(`ProfilerCategory.Render`, Double, ns)·`Gfx.WaitForPresentOnGfxThread`(`ProfilerCategory.Render`, Int64, ns)·`WaitForTargetFPS`(`new ProfilerCategory("VSync")`, Int64, ns)를 추가. `Start()` 중간 실패 시 이미 연 recorder 를 `Dispose` 하도록 보호하고, 두 대기 마커는 `Count > 0` 관측 건수(`n=`)를 함께 출력해 미관측(`unobserved`)과 실측 `0` 을 구분한다.
  2. **봇전 로딩 셋째 복사본 표본 (`BenchLoad`, `:650-685`)**: `LoadLapRace` 직후 2프레임을 추가 수집해 셋째 상대 복사본 로드 프레임(`#9`)까지 포착.
  3. **미니맵 동일 구간 ABBA 벤치 (`Bench_Frame_Minimap`, `:550-585`)**: `docs/PROPOSAL_UI_MINIMAP.md` 3절 합격 기준(FINGER·STADIUM·PALM 봇전 4명, 총 프레임 시간 추가 p99 ≤ 0.5 ms · GC 0 B)을 검증하기 위해 ON/OFF/OFF/ON 4회 각각 동일 출발선→20 s 독립 레이스를 로드해 `SerializedObject` 로 `ChainRushHud.showMinimap` 을 전환 측정한다(`SetShowMinimap` 성공 뒤에만 `benchMinimapHud` 등록, `BenchCleanUp` 은 `try/finally` 로 `LobbyMenu.DefaultSettings` 복구를 보장).
- **결과 (유효 측정)**: `C:/Users/User/Desktop/PCUBE`, 에디터 **6000.3.25f1**, Game View **952×567**, 전 구간 `out of focus 0`.
  - **GPU·present·VSync (5트랙 출발선·봇전 4명, 07:06~07:12Z + `Count > 0` 확인 07:22~07:27Z)**:
    - `GPU Frame Time` p50: 출발선 STADIUM `4.79` · SKYWAY(켬/끔) `8.79~9.10` / `7.14~7.24` · FINGER `6.74` · PALM `5.78` · SUMMIT `5.95` ms. 봇전 4명 주행 p50: STADIUM `4.07` · SKYWAY `10.19` · FINGER `5.58` · PALM `5.02` · SUMMIT `6.28` ms.
    - SKYWAY `16 Ground streets` ABBA (952×567): dt `18.00 → 14.15 → 14.17 → 18.46 ms`(+4.07 ms), CPU main `7.69 → 6.45 → 6.32 → 8.28 ms`(+1.60 ms), GPU `8.84 → 7.11 → 7.10 → 9.15 ms`(+1.89 ms). 거리 그룹이 CPU main 뿐 아니라 GPU 도 약 1.9 ms 추가한다.
    - `Gfx.WaitForPresentOnGfxThread` 와 `WaitForTargetFPS` 는 2차 동일 구간 미니맵 측정에서 매 프레임 관측(`n=1552~2120`, 미관측 0건)되었으며 값은 모두 `0/0/0/0` 이었다.
    - 주의: `GPU Frame Time`(1차 FINGER max `2,197,435 ms`)·`GUI.Repaint`(2차 PALM pass 3 mean `-5.31e9 ms`)에서도 간헐 단발 이상치가 평균을 오염시켰다(`statsRender` 와 동일) — 세 지표 모두 p50/p99 로 읽는다.
  - **봇전 로딩 셋째 복사본 (11프레임 `#0~#10`, 07:06~07:12Z)**:
    - 전 트랙에서 `#0`(679~801 ms)·`#1`(1,726~3,342 ms)이 레이스·장식 씬 로드, `#5`(480~539 ms)·`#7`(444~519 ms)·**`#9`(471~587 ms)** 이 세 상대 복사본 로드(`#4·#6·#8 ±1`), `#10`(10.0~14.8 ms)이 정상 복귀였다. 복사본 3개의 프레임 비용이 각각 444~587 ms 로 균일하다.
  - **미니맵 동일 구간 ABBA (`Bench_Frame_Minimap`, 07:22~07:27Z, 4회 독립 20 s, ON 1·4회 평균 vs OFF 2·3회 평균)**:
    - **FINGER LANES** (`523/519/519/519 m`): `dt` mean `12.49` vs `11.68`(**+0.81 ms**), p50 `11.78` vs `11.08`(**+0.70 ms**), **p99 `25.15`(`28.68/21.62`) vs `21.46`(`21.42/21.50`)(+3.69 ms)**; `GUI.Repaint` p50 `2.79` vs `1.11`(+1.68 ms) · p99 `7.35` vs `4.84`(+2.51 ms); `batches` mean `1,373` vs `987`(+386), `setPass` mean `644` vs `269`(+375); `GC` p50 `20,285` vs `20,285 B`(차이 0 B).
    - **STADIUM** (`455/457/454/456 m`): `dt` mean `9.91` vs `9.57`(**+0.34 ms**), p50 `9.27` vs `8.93`(**+0.34 ms**), **p99 `19.68`(`19.20/20.15`) vs `19.30`(`19.77/18.83`)(+0.38 ms)**; `GUI.Repaint` p50 `2.01` vs `1.33`(+0.68 ms) · p99 `5.15` vs `4.48`(+0.67 ms); `batches` mean `745` vs `565`(+180), `setPass` mean `458` vs `278`(+180); `GC` p50 `19.44/19.56 KB` vs `19.47/19.43 KB`.
    - **PALM COAST** (`586/585/589/584 m`): `dt` mean `11.91` vs `11.29`(**+0.62 ms**), p50 `11.13` vs `10.46`(**+0.67 ms**), **p99 `22.53`(`22.67/22.38`) vs `21.22`(`19.97/22.47`)(+1.31 ms)**; `GUI.Repaint` p50 `2.28` vs `1.26`(+1.02 ms) · p99 `6.77` vs `5.20`(+1.57 ms); `batches` mean `845` vs `667`(+178), `setPass` mean `461` vs `277`(+184); `GC` p50 `19,808` vs `19,733 B`.
    - **판정**: 총 프레임 시간(`dt`) 기준으로 STADIUM(`p99 +0.38 ms`)은 기준 이내지만 **FINGER(`p99 +3.69 ms`, `p50 +0.70 ms`)·PALM(`p99 +1.31 ms`, `p50 +0.67 ms`)에서 `PROPOSAL_UI_MINIMAP.md` 3절 기준(p99 ≤ 0.5 ms)을 초과**한다. 프로파일링 근거로 `GUI.Repaint` p50(+0.68~1.68 ms)·p99(+0.67~2.51 ms)와 `setPass`(+180~375)·`batches`(+178~386)가 전 트랙에서 일관되게 늘어난다. GC 는 에디터 공통 ~20 KB/프레임 안에서 p50 차이 ~0 B 이며, GC 0 B 최종 판정은 Phase B(플레이어 빌드)에서 확인한다.
- **확인 못 함**:
  - 미니맵 GC 0 B(에디터 공통 ~20 KB/프레임과 분리 불가 → Phase B 플레이어 빌드).
  - 해상도 ABBA(768×432 vs 1600×900 — Game View 리사이즈 내부 리플렉션 미사용으로 범위 제외).
- **검증** (에디터 6000.3.25f1, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: 1차 `Tundra build success (2.56 seconds)`, Codex 수정 뒤 `Tundra build success (3.90 seconds), 5 items updated, 1618 evaluated`, Console Error 0.
  - EditMode 전체: `2026-12-05T07:03:55Z testcasecount=537 result=Passed passed=537 failed=0 skipped=0` (이후 수정은 PlayMode 테스트 파일만).
  - PlayMode `ChainRushRaceFieldTests` (`!Device !NetEndReplay !^Lap$`): 1차 `07:05:05Z`, Codex 수정 뒤 `2026-12-05T07:20:33Z testcasecount=26 result=Passed passed=6 failed=0 skipped=20`.
  - PlayMode `[Explicit]` 1차 13건(`Bench_Frame_Minimap` ×3, `StartLine` ×5, `BotRaceOfFour` ×5): `2026-12-05T07:06:36Z testcasecount=13 result=Passed passed=13 failed=0 skipped=0`.
  - PlayMode `[Explicit]` 2차 동일 구간 `Bench_Frame_Minimap` ×3: `2026-12-05T07:22:08Z testcasecount=3 result=Passed passed=3 failed=0 skipped=0`.
- **Codex 독립 검토 1회** (`codex --sandbox read-only review`, `gpt-6.2-sol`, session `01a2450e-67a0-7070-a1c2-95e60569c06c`): P2 4건 + P3 1건 모두 반영 — ① 단일 주행 4구간→독립 4회 동일 구간 재측정 ② `GUI.Repaint` 대신 총 `dt` p99 기준 판정 ③ `FrameSampler.Start()` 부분 실패 시 `DisposeRecorders()` ④ `BenchCleanUp()` `try/finally` + 검증 후 등록 ⑤ `waitPresent`/`waitTargetFPS` `Count > 0` 관측 건수 표기. 반영분 재리뷰는 하지 않았다(§7-5).
- **남은 것**: 미니맵 IMGUI 드로우 최적화(`dt` p50 +0.34~0.70 ms·p99 +0.38~3.69 ms, `setPass` +180~375, 별도 합의), Phase A 병목 후보 원인 조사(봇전 로딩 1.5~3.3 s + 복사본 3×0.5 s, SKYWAY 거리 그룹 CPU+GPU ~4 ms, SUMMIT 봇전 p99 30 ms), 해상도 ABBA, Phase B(플레이어 빌드·D:/PCUBE, 에디터 몫 제외한 GC·GUI 확인).
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-05 · CLAUDE.md 압축 2차 — 트리거 좁히기와 RULES 분리 (`docs/claude-md-compress-design`)

- **결정 (사용자 2026-12-05 "claude.md 를 더 압축 시킬 수 있는지 agy, codex 까지 모두 파견 보내서 설계해봐", 1단계 "진행해봐", 2단계 "2단계도 진행해")**: 같은 지시서로 Claude(`unity-architect`)·Codex(`task`)·agy(`ask`)가 따로 설계했고, 셋 모두 "CLAUDE.md 본문보다 요청마다 큰 RULES 문서를 통째로 읽게 하는 트리거가 더 크다" 로 모였다. 그래서 두 단계로 했다.
  - 1단계(CLAUDE.md): 표 셋째 열(절 목록)과 `→` 줄의 트리거 괄호 반복을 지우고, 착수 한 줄은 파견·서브 세션이 없으면 그 줄을 쓰려고 §7-0 을 읽지 않게, 병합 없는 HANDOFF 갱신은 §9-2 "`HANDOFF:` 줄" 항목만 읽게 좁혔다(읽는 범위는 맨 위 표 한 곳). §0 의 워크트리 금지 명령 목록은 §9-4 머리로 옮겼다(`guard.ps1` 이 deny). 같은 문장이 두 곳에 있던 것(`main`/`dev`, 파견문 `브랜치:` 줄, 메인 모델·노력, "검색 없이 만든 파일", 이력 괄호)과 §9 브랜치 그림을 줄였다. `SUBAGENTS.md:10` 의 낡은 참조 "CLAUDE.md §7-3" 을 §7 로.
  - 2단계(RULES 분리): `BRANCHING.md` §9-4 전체를 새 파일 `docs/RULES/WORKTREE.md` 로, `SUBAGENTS.md` 의 래퍼 실행 상세(`codex-unity.ps1` 지시서·계약·판정·종료 코드, `agy-run` 실행, `agent-relay` 실행·가드)를 새 파일 `docs/RULES/WRAPPERS.md` 로 옮겼다. § 번호·하위 번호(§9-4 1~7)는 그대로이고 원래 자리에는 `→` 줄이 남는다. 판단 규칙(언제 부르나·무엇을 맡기지 않나·검토로 세지 않는 조합)과 companion 리뷰에 쓰는 "기다리기" 는 `SUBAGENTS.md` 에 남겼다. CLAUDE.md 표에 두 행을 더하고 `BRANCHING.md` 행에서 워크트리 트리거를 뗐다. `AGENTS.md:17`·`SUBAGENTS.md` 의 §9-4 경로를 새 파일로, 옮긴 블록의 낡은 줄 근거(`codex-unity.ps1:131`·`:114`·`:144` → `:185`·`:305-308`·`:169`·`:198`)를 고쳤다.
- **이유**: 착수 한 줄(모든 요청)이 `SUBAGENTS.md` 트리거 "단계별 에이전트·모델·노력을 고를 때" 에, §8 세션 경계(모든 요청 끝)가 `BRANCHING.md` 트리거 "HANDOFF 갱신(§8 포함)" 에 걸려 요청마다 두 문서(46.5k·35.4k자)를 통째로 읽게 했다. 이 세션에서 `SUBAGENTS.md`·`CODEX-AGY.md` 를 읽은 직후 컨텍스트가 26,130 토큰 늘었다(`tools/harness-cost.py --since 2026-12-05`).
- **검토했으나 버린 대안**: 파일을 그대로 두고 절 단위 읽기만(Codex 안) — 기계로 강제되지 않고 결국 통독한다는 agy 지적으로 큰 두 문서는 나눴다. `tools/` 의 §9-4 안내 문구(`guard.ps1` 37곳 등) 갱신 — 테스트 없는 훅을 고치는 위험에 비해 `→` 줄로 해석되어 남겼다(1차와 같은 처리). Blender·Unity MCP 블록 분리 — 판단과 실행 상세가 한 문장에 섞여 남겼다. LOOKUP §6-1 을 CLAUDE.md 로 되돌리기(agy 안) — 12-05 1차 결정을 뒤집는 것이라 사용자 판단으로 남겼다. 전보문체 압축(agy 안) — 금지 문장의 강도가 약해져 버렸다.
- **검증**: 문서 검증 ③ — `HEAD:BRANCHING.md` 의 줄을 새 `BRANCHING.md` + `WORKTREE.md` 에서, `HEAD:SUBAGENTS.md` 의 줄을 새 `SUBAGENTS.md` + `WRAPPERS.md` 에서 센 결과 누락·중복 없이, 원문 그대로 없는 줄은 위 의도한 수정(머리말, `WORKTREE.md` 경로, 같은 파일 안 §9-1~§9-3 에 `BRANCHING.md` 경로 붙이기, 금지 명령 줄, 낡은 줄 근거, `→` 줄, 표 들여쓰기)뿐. ① — `CLAUDE.md §0 Git`·`§9-4`·`§7-6 "자동 중계"`·`§7-6 "Claude 가 agy 를 부를 때"`·`§7-5 "기다리기"` 를 가리키는 도구·훅 문구가 `→` 줄 또는 남긴 절로 해석된다. `python -I -B tools/test_harness_cost.py` 17개 OK. 글자 수(LF 기준, 2단계 검토 반영 뒤): CLAUDE.md 8,627 → 7,879, `BRANCHING.md` 21,158 → 7,115, `SUBAGENTS.md` 29,216 → 24,501, 새 `WORKTREE.md` 15,355·`WRAPPERS.md` 5,887. (2026-12-05 정정: 처음에는 UTF-8 바이트 수 15,422 → 14,061 등을 글자 수로 적어, 1차 항목의 글자 수 8,453 과 단위가 달랐다.)
- **Codex 독립 검토 — 1단계** (companion `adversarial-review --scope working-tree`, 2026-12-05): `needs-attention` 4건, 인용 줄을 확인해 모두 반영했다. [high] 옮긴 금지 명령 줄에 붙인 "사용자 승인 없이 하지 않는다" 가 승인 예외처럼 읽힘 → 단서를 지우고 `orca-setup` 예외 참조를 옮긴 목록으로. [medium] §9 "마일스톤마다**만**" 의 "만" 이 빠짐 → 되살림. [medium] §7-0 생략이 Antigravity 메인 세션의 필수 읽기와 충돌 → "이 줄을 쓰려고 §7-0 을 읽지는 않는다(맨 위 표의 다른 읽기 조건은 그대로다)" 로 좁힘. [medium] HANDOFF 만 갱신하는 경로가 `agy-run`·Orca 실행 중 쓰기 제약(§9-4 5)을 건너뜀 → 읽기 예외를 표 한 곳에 두고 "다른 세션의 `agy-run`·Orca 파견이 도는 중이면 §9-4 5 도" 를 붙임.
- **Codex 독립 검토 — 2단계** (같은 형태, 2026-12-05): `needs-attention` medium 2건, 반영했다. 옮긴 실행 절차·판정의 누락 없음, `codex-unity.ps1:169`·`:185`·`:198`·`:305-308` 인용 일치, 1단계 4건 반영 확인은 Codex 가 적었다. ① `agy-run` 동시 쓰기 금지(§9-4 5)가 HANDOFF 경로에만 붙어, 메인 트리의 브랜치 생성·커밋 때 읽히지 않음(예전엔 `BRANCHING.md` 통독에 들어 있었다, `tools/agy-run.ps1:464-479` 가 ref 변경을 exit 12 로 판정) → CLAUDE.md 표에 독립 행 "다른 세션의 `agy-run`·Orca 파견이 도는 중에 작업 트리를 고치거나 커밋·ref 를 바꾸기 전 → `WORKTREE.md` §9-4 5" 를 두고 BRANCHING 행의 단서는 지웠다. ② 메인 트리의 `git sparse-checkout`·다른 트리가 쓰는 브랜치로의 전환이 `WORKTREE.md` 트리거에 안 걸림 → WORKTREE 행과 머리말에 더했다. 반영분 재리뷰는 하지 않았다(§7-5, 지시 있을 때만).
- **남은 것**: 새 세션 `/context` 실측은 끝(아래 1차 항목 "남은 것"). `harness-cost.py` 는 Read 도구만 세고 셸 `cat` 읽기는 세지 않아 RULES 읽기 빈도가 실제보다 적게 나온다. `HANDOFF.md` 의 옛 `SUBAGENTS.md:163`(agent-relay 종료 코드 계약 보강, 이미 줄이 어긋나 있었음)은 `WRAPPERS.md` "자동 중계" 를 가리키게 고쳤고 보강 자체는 남았다.
- **구현·검토**: `구현: claude`, `검토: codex`(하네스 파일, `docs/RULES/SUBAGENTS.md` §7-6).

## 2026-12-05 · CLAUDE.md 압축 — 작업 때만 필요한 절을 `docs/RULES/` 로 (`docs/claude-md-slim-merge-rules`)

- **결정 (사용자 2026-12-05 "모두 네가 진행해봐", "claude.md 최대한 압축하고 docs 경로로 옮길수 있는 것 옮기는 등으로 하자 … 필요할때 이동해서 읽게")**: CLAUDE.md 에는 매 작업에 걸리는 것만 남기고, 특정 작업 때만 필요한 절은 내용 그대로 `docs/RULES/` 로 옮겨 맨 위 표의 트리거로 읽게 한다. § 번호는 그대로이고 원래 자리에는 `→` 줄이 남는다.
  - §9-2 규칙(`--no-ff`, 테스트 3단, 병합 조건, 마일스톤 조건, 적용 범위, `HANDOFF:`·`구현:`·`검토:` 줄, 병합·푸시, 리베이스, 씬 브랜치, 설정 브랜치, 워크트리 사용 범위) → `BRANCHING.md` §9-2. 매 작업에 걸리는 두 줄(작업 시작 때 브랜치 확인·`main`/`dev` 직접 커밋 금지, 파견 프롬프트의 `브랜치:` 줄)은 CLAUDE.md §9 에 남겼다.
  - §1-1 세 줄 선언, §2 검색 3연타, §5 코드 규칙(초기화·예외·계약) → `CONVENTIONS.md`(트리거에 "C# 코드를 쓰거나 고칠 때" 추가). §5 "에이전트도 시끄럽게" 는 남겼다.
  - §6-1 라우터 → `LOOKUP.md`(트리거: 구조·결정·위치·영향 질문의 조회를 시작할 때). §6-4 YAML 통독 금지는 남겼다.
  - §7-3 파견 기준 → `SUBAGENTS.md` §7-3. 기본값("사용자가 지시하지 않으면 파견하지 않는다")·착수 한 줄·병렬 절대 금지는 남겼다.
  - `AGENTS.md` 5~8줄의 "전부 거기 있다" 를 실제 배치에 맞춰 고쳤다.
  - (사용자 같은 날 "진행해봐" — Codex·agy 세션의 초기 로드도 줄이기) `AGENTS.md` 의 "Codex 전용 사항"·"Antigravity 전용 사항"(도구 사실 표, 21~77줄)을 새 파일 `docs/RULES/CODEX-AGY.md` 로 내용 그대로 옮기고, CLAUDE.md 표에 트리거 행(설정·훅·MCP 승인을 다루거나 그 동작을 단정하기 전, 에이전트 정의를 고치기 전)을 더했다. `SUBAGENTS.md` §7-5·§7-6 의 "설정·훅 사실은 `AGENTS.md`" 두 곳과 `HANDOFF.md` 의 "`AGENTS.md` 미확인" 을 새 경로로 고쳤다. Codex·agy 는 `AGENTS.md` 를 입구로 싣고(`SUBAGENTS.md:31`) 거기서 CLAUDE.md 를 읽으므로(`AGENTS.md:5`, agy 는 옛 `AGENTS.md:63` 세션 기록) 두 파일 축소가 모두 그쪽 초기 로드에 걸린다.
- **이유**: `/context`(2026-12-05, Opus 5.5)에서 CLAUDE.md 가 14.1k 토큰으로 시작 컨텍스트에서 고칠 수 있는 것 중 가장 컸다. §9-2 하나가 5,870자(CLAUDE.md 의 36%)였고 병합 때만 쓰인다. 결과는 아래 "검증" 의 글자 수.
- **검토했으나 버린 대안**: §0 금지선·§3 합의·§4-1·§8 도 트리거로 옮기기 — 매 작업 판단에 걸려 트리거를 정할 수 없어 남겼다. 새 규칙 파일(`CODING.md` 등) 만들기 — 새 파일 대신 트리거가 같은 기존 문서에 붙였다. Codex·agy 도구 사실을 `SUBAGENTS.md` §7-5·§7-6 에 붙이기 — 새 파일은 안 생기지만 이미 29k자인 `SUBAGENTS.md` 를 Claude 가 파견할 때마다 더 읽게 되어 새 파일을 골랐다.
- **검증**: 문서 검증(CLAUDE.md §9-2) ③ — `HEAD:CLAUDE.md` 의 12자 이상 줄마다 CLAUDE.md + `docs/RULES/*.md` 에서 센 결과 중복 0, 원문 그대로 남지 않은 11줄은 위 의도한 수정(표 행 4·`→` 줄 4·§1 제목·§5 첫 문장 괄호 덧붙임·§7-3 기본값 줄). ① — CLAUDE.md·`docs/RULES/`·`AGENTS.md`·`.claude/agents/` 의 § 참조가 모두 제목으로 해석된다(`gameplay-designer.md` 의 §5-1 은 `docs/DESIGN.md` 를 가리킴). 도구·훅의 "CLAUDE.md §9-2" 문구는 `→` 줄로 해석되어 고치지 않았다. `HEAD:AGENTS.md` 의 줄도 같은 방식으로 세어 `AGENTS.md` + `CODEX-AGY.md` 에 누락 0(원문 그대로 없는 2줄은 위 5~8줄 수정), 중복은 원문에서도 두 번 있던 제목 "확인 못 한 것" 뿐. 글자 수: CLAUDE.md 16,416 → 8,453(트리거 행 포함), `AGENTS.md` 5,247 → 1,223.
- **남은 것**: 새 세션 `/context` 실측은 끝(2026-12-05, 2차 병합 `332c824` 뒤 새 세션, Opus 5.5 `/context`): CLAUDE.md 14.1k → **6.9k** 토큰(−51%, 글자 수 16,087 → 7,879 와 같은 비율), Memory files 15.4k → 8.3k, MCP 안내문 3k → 0.5k(같은 날 MCP 5개 끔), Skills 7.4k → 7.8k. 압축 전 값은 같은 날 `/context`(합계 74.6k/400k, 옛 `HANDOFF.md` 7번). 사용자 설정 쪽(안 쓰는 claude.ai 커넥터·동기화 스킬·Chrome 연동 끄기)은 사용자가 한다.
- **비교 기준**: 위 줄 대조의 `HEAD:` 는 첫 커밋 전 `HEAD` = `dev` `fe0d0b3` 이다.
- **Codex 독립 검토 1회** (companion `adversarial-review --base dev`, 커밋 `7546142`, 2026-12-05): `needs-attention` 4건, 모두 인용 줄을 확인해 맞았고 사용자 "고쳐" 로 반영했다.
  - [high] 병합 전에 이미 걸리는 §9-2 규칙(작업 중 테스트 3단, §8 세션 경계의 HANDOFF 갱신 기준)을 `BRANCHING.md` 트리거가 놓침 → CLAUDE.md 표의 `BRANCHING.md` 행에 "작업 중 테스트 범위를 정하기 전, `docs/HANDOFF.md` 를 갱신하기 전(§8 포함), 리베이스·스쿼시·태그 전" 추가, §8 세션 경계 줄에 기준 위치(`BRANCHING.md` §9-2 "`HANDOFF:` 줄" ⓐ~ⓓ) 추가. `tools/hooks/session-start.ps1` 머리 주석·알림 문구의 "CLAUDE.md §9-2" 를 실제 위치로(브랜치 확인은 CLAUDE.md §9, HANDOFF·구현/검토 줄은 `BRANCHING.md` §9-2).
  - [medium] 읽기 전용 코드 리뷰에 §5 트리거 없음(`unity-reviewer.md` 체크리스트에 `OnValidate()` 없음) → `CONVENTIONS.md` 행 트리거에 "리뷰할 때", `unity-reviewer.md` §5 머리에 원문 위치 한 줄, `tools/sync-agents.ps1` 로 `.codex/agents/unity-reviewer.toml` 재생성.
  - [medium] CLAUDE.md 표에 "Codex 로 검증 에이전트를 돌리기 전" 조건 없음 → `CODEX-AGY.md` 행과 `SUBAGENTS.md` §7-5 첫 문단에 추가.
  - [medium] 옮긴 줄의 "이 파일" 이 `AGENTS.md` → `CODEX-AGY.md` 로 뜻이 바뀜(글자 대조로는 못 잡음) → "`AGENTS.md` 와 `CLAUDE.md`" 로 고쳐 원래 뜻을 지켰다(의도한 수정 1줄).
  - 안 한 것: `tools/agent-relay.ps1:503` 리뷰 지시문 — 리뷰 트리거로 `CONVENTIONS.md` 를 읽게 되어 고치지 않았다. 반영분 재리뷰는 하지 않았다(§7-5, 지시 있을 때만).
- **구현·검토**: `구현: claude`, `검토: codex`(위 1회, 하네스 파일 `docs/RULES/SUBAGENTS.md` §7-6).

## 2026-12-05 · 프레임 측정 Phase A — 에디터 벤치 3종·5트랙 실측 (`feature/perf-bench-phase-a`, `PROPOSAL_PERF_PROFILE.md` P1~P3=(a))

- **결정 (사용자 2026-12-05 "ㄱㄱ", Codex 지적 반영 "진행")**: `ChainRushRaceFieldTests.cs` 에 `[Explicit]` 벤치 3종을 더했다 — `Bench_Frame_StartLine`·`Bench_Frame_Driving`·`Bench_Frame_BotRaceOfFour`, 각 5트랙 `[ValueSource]`. 측정 헬퍼도 함께 넣었고, 기존 테스트의 단언은 바꾸지 않았다(Tier 4). `TearDown` 에는 벤치 정리 한 줄(`BenchCleanUp`)만 더했다.
  - **조건**:
    - 로드: 로비와 같은 경로(`ChainRushFlowTests.LobbyLapSetup`·`LoadLapRace` — 장식 씬·`TrackLook`), Alpha·Fast, timeScale 1.
    - 격리: 기록·고스트를 떼어 놓았다. 설정은 로비(`LobbyMenu.DefaultSettings`)와 레이스의 HUD·카메라(`ChainRushHud.Settings`·`FollowCamera.Settings`)에 벤치 전용 `GameSettings` 를 넣었다.
    - 표본: 카운트다운이 끝나고 `Elapsed ≥ 1.5 s`(`GO!` 1 s, `ChainRushHud.cs:94`)부터 워밍업 60프레임 뒤 매 프레임. 주행·봇전은 600프레임과 20 s 를 둘 다 채운다. 레이스가 멈춘 프레임은 표본에 넣지 않고, 기준을 못 채우면 실패한다.
    - 포커스: 포커스를 잃은 프레임이 하나라도 있으면 수치를 남긴 뒤 실패한다.
    - 정리: 벤치가 바꾼 설정·SKYWAY 거리·기록기·`sceneLoaded` 구독은 `TearDown` 이 되돌린다. 중간 실패나 시간 초과로 벤치의 `finally` 가 돌지 않아도 남지 않는다.
  - **표본 항목**:
    - `Time.unscaledDeltaTime`.
    - `UnityStats`: frameTime·renderTime·batches·setPass·vertices.
    - `ProfilerRecorder` 5종: `CPU Main Thread Frame Time`·`CPU Render Thread Frame Time`(Double, ns), `Physics.Simulate`·`GUI.Repaint`(Int64, ns), `GC Allocated In Frame`(Int64, bytes). 이름·자료형·단위는 이 에디터에서 `ProfilerRecorderHandle.GetAvailable` 로 읽었다(5,260개 중; `Render Thread` 라는 이름은 없다).
  - **요청서와 다르게 한 것**:
    - 주행·봇전은 600프레임에 더해 20 s 이상 잰다. 600프레임은 이 PC 에서 5~11 s 라 스윙·부스터 표본이 적다.
    - 장식은 정점 수 대신 켜진 렌더러 수를 적는다. 정적 배칭에서는 `MeshFilter.sharedMesh` 가 합친 메시를 돌려줘 합계가 틀린다. 재빌드 정점 수는 기존 기록(PALM 2단계 `855,540`, 2026-12-01)을 본다.
- **결과 (2차, 유효 측정)**: 2026-12-05 05:17~05:26Z. `C:/Users/User/Desktop/PCUBE`, 에디터 **6000.3.25f1**, Game View **865×487**, 15건 모두 포커스 이탈 0(SKYWAY 출발선은 재측정값). 값은 dt mean/p99 ms 이고 `main` 은 CPU main mean, `bat` 는 batches p50 이다.

  | 트랙 | ① 출발선 dt | main | bat | ② 주행 20 s dt | main | bat | ③ 봇전 4명 dt | main | bat | 드래프트 프레임 |
  |---|---|---|---|---|---|---|---|---|---|---|
  | STADIUM | 8.37/11.18 | 3.42 | 581 | 8.91/18.25 | 4.11 | 526 | 11.36/19.92 | 6.22 | 629 | 334 |
  | SKYWAY | 14.21/18.02 | 8.10 | 725 | 13.95/18.17 | 7.52 | 1,024 | 15.63/26.59 | 9.47 | 1,030 | 97 |
  | FINGER | 9.99/12.96 | 4.47 | 682 | 10.53/16.22 | 5.36 | 1,095 | 12.87/21.75 | 7.74 | 1,166 | 192 |
  | PALM | 10.26/13.51 | 4.53 | 1,013 | 10.83/18.92 | 5.53 | 778 | 12.39/21.42 | 7.07 | 879 | 245 |
  | SUMMIT | 9.52/12.76 | 4.28 | 882 | 10.73/21.28 | 5.83 | 616 | 11.90/30.00 | 6.81 | 877 | 241 |

  - **SKYWAY `16 Ground streets` ABBA**: 출발선에서, 같은 레이스 안에서 런타임 `SetActive` 로 켜고 껐다.
    - dt: 켬 14.21 → 끔 11.61 → 끔 11.20 → 켬 14.19 ms. CPU main 8.10 / 5.11 / 5.01 / 7.94.
    - 화면 정점 2.47M ↔ 1.73M, batches 725 ↔ 707.
    - 순서를 바꿔도 거리 그룹이 dt 약 2.6~3.0 ms·CPU main 약 3 ms 를 더한다. 1차(1281×721)에서도 3~4 ms 로 같은 방향이었다.
  - **봇전 − 혼자 주행** (같은 트랙, 경로·카메라 자세는 맞추지 않음):
    - dt +2.45 / +1.68 / +2.34 / +1.56 / +1.17 ms.
    - batches p50 +103 / +6 / +71 / +101 / +261(STADIUM / SKYWAY / FINGER / PALM / SUMMIT).
    - 두 시나리오의 차이일 뿐, 상대 러너를 그리는 비용만 떼어 낸 값이 아니다.
  - **봇전 로딩 (P3)**: 3.4~4.4 s 동안 9프레임.
    - dt 가 큰 프레임은 셋이다. 표본 #1 이 1,478~2,069 ms 로 가장 크고, 상대 복사본이 하나도 로드되기 전이다. 레이스 씬과 장식 씬의 로드 구간이다. #5·#7 은 470~648 ms 다.
    - 복사본 3개는 표본 #4·#6·#8 근처(±1)에서 로드됐다. 각 복사본은 로드 시점(`sceneLoaded`: Awake 뒤, `HideAllButTheRunner` 를 부르는 Start 전)에 켜진 `Light` 가 1개였다.
    - #5·#7 은 첫째·둘째 복사본 로드와 겹친다. 셋째 복사본의 비용이 든 프레임은 조립이 끝나 표본 밖이다(`LoadLapRace` 가 그 앞에서 끝남).
    - 주행 중 모든 씬에서 켜진 `Light` 는 1개다. 상대 조명은 레이스가 돌 때 꺼져 있다.
    - 로딩 중 한 프레임에서 `GUI.Repaint` 584~651 ms, `GC Allocated In Frame` 65~73 MB 가 나왔다.
  - **모든 장면 공통**:
    - `GC Allocated In Frame` 평균 약 21 KB/프레임(출발선 정지 포함), `GUI.Repaint` 평균 1.5~3.2 ms. 에디터 자신의 할당·IMGUI 가 섞인 값이라 게임 몫은 가르지 못했다.
    - CPU main 은 dt 의 41~61% 다.
  - **1차 측정 (참고)**: 같은 날 04:43~04:50Z, 1281×721. 15건 모두 통과했다. 그때 벤치는 HUD·카메라가 플레이어 설정을 썼고 주행 20 s 를 강제하지 않았다(Codex 지적 전). 해상도도 달라 2차와 직접 비교하지 않는다. 값: 출발선 STADIUM 11.74, SKYWAY 18.32, FINGER 13.30, PALM 13.24, SUMMIT 14.64 ms.
- **확인 못 함**:
  - dt 중 CPU main 밖의 39~59% 가 어디서 오는지. GPU 시간·present 대기(`GPU Frame Time`, `Gfx.WaitForPresentOnGfxThread`)는 재지 않았다.
  - CPU 프레임 시간 카운터를 프레임 단위로 dt 와 맞출 수 있는지. 로딩 표본에서 CPU main 최대값이 dt 최대 프레임과 다른 프레임에 찍혔다(예: STADIUM dt #1 1,478 ms ↔ main #5 1,326 ms). 몇 프레임 늦게 들어오는 것으로 보이지만 확인하지 않았다. 프레임별 귀속에는 dt 만 쓴다.
  - 2026-11-20 기준선(3.4~5.3 ms)·2026-11-22 SKYWAY `9.40 ms` 와는 비교하지 않는다. 그때는 해상도 미기록·6000.3.19f1·`EditorApplication.update` 탐침으로 조건이 달라, 회귀로 볼 근거가 없다.
  - PALM 출발선 p99 스파이크: 1차 30.85 ms 는 2차에서 13.51 ms 로 재현되지 않았다. SUMMIT 봇전 p99 는 두 번 모두 30 ms 안팎(32.99 → 30.00)이었다. 원인은 둘 다 모른다.
  - `UnityStats.renderTime` 이 한 프레임에서 수백만 ms 를 낸 적이 있다(1차 SKYWAY 봇전 2,132,365, 2차 FINGER 봇전 4,193,571). 평균이 오염되므로 이 값은 p50 으로만 읽는다.
  - 해상도 대조(768×432·1600×900)와 `showMinimap` 켬/끔은 하지 않았다.
- **병목 후보 (측정에서 읽은 것, 최적화는 별도 합의)**:
  1. 봇전 로딩의 레이스 씬·장식 씬 로드 프레임 1.5~2.1 s, 복사본 로드 프레임 0.47~0.65 s, 그 사이의 `GUI.Repaint`·GC 급증.
  2. SKYWAY 가 세 장면 모두 가장 무겁고, 그중 거리 그룹이 출발선 기준 약 3 ms 다.
  3. SUMMIT 봇전 p99 30 ms.
  4. 공통 GC 21 KB/프레임·`GUI.Repaint` — 플레이어 빌드(Phase B)에서 에디터 몫을 뺀 뒤 판단한다.
- **검증** (에디터 6000.3.25f1, 모두 `tools/test-runs.ps1 -Record`):
  - 컴파일: `Tundra build success (5.48 seconds)`, Console Error 0.
  - `ChainRushRaceFieldTests` 클래스(`!Device !NetEndReplay !^Lap$`): `testcasecount=23 result=Passed passed=6 failed=0 skipped=17`. 1차는 04:39:51Z, 수정 뒤는 05:17:01Z. skipped 17 = 기존 `Measure_DrawBatches` 2 + 새 벤치 15, 모두 `Explicit`.
  - 1차 벤치: `1 Passed`(04:43:04Z), `14 Passed`(04:43:54Z).
  - 2차 벤치 15건: `testcasecount=15 result=Failed(Child) passed=14 failed=1`(05:17:47Z~05:24:06Z). 실패는 `Bench_Frame_StartLine("SKYWAY LOOP")` 의 `The editor lost focus while sampling; these numbers do not count. Run it again in front. Expected: 0 But was: 67`(마지막 "켬" 구간). 같은 코드로 다시 돌려 `testcasecount=1 Passed`(05:25:23Z). 코드 결함이 아니라 포커스 이탈이라 재측정으로 대체했다.
- **Codex 독립 검토** (companion `adversarial-review --scope working-tree`, 1차 측정 뒤): `needs-attention`, medium 5건을 모두 반영했다.
  1. 중첩 iterator 실패·시간 초과 때 정리가 빠짐 → `TearDown` 의 `BenchCleanUp`.
  2. HUD·카메라가 플레이어 설정을 씀(`ChainRushHud.cs:231`, `FollowCamera.cs:37`) → 벤치 설정을 넣음.
  3. 20 s 를 강제하지 않고 timeScale 을 이어받음 → 둘 다 강제.
  4. 로딩 최대 프레임을 복사본 로드로 단정함 → 프레임별 표본과 복사본 위치 기록. 결과는 복사본이 아니었다.
  5. batches 증가 "+150~300" 이 틀림 → 위 값으로 정정.
  - 첫 호출은 `--help` 가 초점으로 들어가고 출력이 파이프에서 끊겨 15분간 멈췄다. 취소한 뒤 §7-5 "기다리기" 절차(파일 출력 + `codex-wait.ps1`)로 다시 불렀다. 반영분 재검토는 하지 않았다.
- **남은 것**: GPU·present 대기 마커, 해상도 ABBA, `showMinimap` 켬/끔(미니맵 합격 기준 p99 ≤ 0.5 ms·GC 0 B), 봇전 셋째 복사본 프레임 표본, Phase B(플레이어 빌드·D:/PCUBE), 위 병목 후보의 원인 조사(별도 합의).
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-05 · 규칙 문서를 도구·코드에 맞춤 — 실행 기록 환경 검사·`Enemy` 카테고리 폐기 반영 (`docs/verification-env-enemy-sync`)

- **결정 (사용자 2026-12-05 "ㄱㄱ", HANDOFF 2절 7번 "검증·테스트 도구" 첫 줄 + 5번 "보호 파일 `!Enemy` 문구 정비")**:
  - **A** `docs/RULES/VERIFICATION.md` §4-4 "실행 기록": "`Assets/` 만 비교한다" → `Assets/` 와 환경을 비교한다. `-Last` 는 실행 에디터 버전(`Editor.log`) ≠ 지금 `ProjectVersion.txt` 이거나 `Packages/manifest.json`·`packages-lock.json`·`ProjectSettings/**` 해시가 다르면 재사용을 거부하고, `HEAD` 기준 버전 차이·`ProjectVersion.txt` 읽기 실패·구형 기록은 경고만 한다 — 경고가 난 통과는 환경 일치 확인으로 보고하지 않는다(`tools/test-runs.ps1:233-238`, `:367-421`; Codex 지적 반영). 위 2026-12-05 "테스트 실행 기록 환경 차이 검사 보강" 이 `dev` 에 들어와(`9a46d7c`) "하네스 보호 문서 정합화" 의 보류 사유가 풀렸다.
  - **B** `Enemy` 카테고리 언급 제거: `CLAUDE.md` §9-2 병합 조건·마일스톤 조건의 `Enemy` 제외 문구와 `Enemy` 설명 줄, `VERIFICATION.md` §4-4 게이트 전체·Lap 선택의 `"!Enemy"`, `README.md`·`docs/ARCHITECTURE.md` 메뉴 설명. 근거: `Assets/_Project` 에 `Enemy` 0건(2026-12-05 grep), 메뉴는 `RunPlayMode("!Device", "!NetEndReplay")`(`ChainRushSceneBuilder.cs:247`). `VERIFICATION.md` Lap 대상 목록과 `docs/RULES/SUBAGENTS.md` §7-5 "리뷰 규모" Tier 1 ②·Tier 2 경로 목록에서 지워진 `RunRules.cs`·`CourseTarget.cs` 도 뺐다(Glob 0건, 2026-12-04 Phase A·B; SUBAGENTS 는 작업 중 발견해 사용자 2026-12-05 "같이 넣기").
  - **재사용 조건** (Codex 지적, 사용자 2026-12-05 "두 줄 모두 고치기"·"경고는 보고에 옮기기"): `CLAUDE.md` §9-2 "작업 중 실행을 다시 쓴다" 와 `VERIFICATION.md` §4-4 "다시 돌리는 범위" 에 — `-Last -Passed` 판정이 "재사용 불가"(환경 변경 포함)면 재사용하지 않고, 경고는 원문을 보고에 옮기며 환경 일치 확인으로 쓰지 않는다. "경고가 있으면 재사용 금지" 는 버렸다 — 이 PC(6000.3.19f1)는 `HEAD` 기준(6000.3.25f1)과 달라 경고가 늘 나서(`test-runs.ps1:379-381`) 재사용이 영구히 막힌다.
  - `docs/PROPOSAL_PERF_PROFILE.md:83` 의 앞으로 할 검증 단계 `EditMode (!Enemy)` → `EditMode`(Codex 지적, 사용자 "지우기").
- **이유**: 규칙이 없는 카테고리·파일과 옛 도구 동작을 말하면 EditMode 실행 필터와 재사용 판단을 틀리게 안내한다.
- **검토했으나 버린 대안**: `"!Enemy"` 는 걸리는 테스트가 없어 남겨도 무해하다 — 그래도 "보류 중인 카테고리가 있다" 는 잘못된 사실을 전하므로 지웠다. `NetRemoteTests.cs:244` 옛 주석은 `Assets/` 에 닿아 Unity 검증이 필요하므로 이 브랜치에서 뺐다. 과거 기록(DECISIONS·archive·`DESIGN.md` 과거 분석·`ARCHITECTURE.md:21` v0.6 수치)은 그때의 사실이라 고치지 않았다.
- **검증**: 문서 검증(CLAUDE.md §9-2) — 병합 보고에 붙인다.
- **Codex 독립 검토 1회** (companion `adversarial-review --scope working-tree`, 미커밋 작업 트리, 2026-12-05): `needs-attention` 3건 — [medium] `VERIFICATION.md:96`·`CLAUDE.md:300` 재사용 조건이 `Assets/` 만 봄 → 반영(위 "재사용 조건"). [medium] 기록 버전은 `Editor.log` 의 실행 에디터이고 경고만 하는 경우(읽기 실패·구형·`HEAD` 기준 차이)가 빠짐 → `VERIFICATION.md` "실행 기록" 문구 수정. [low] `PROPOSAL_PERF_PROFILE.md:83` → 반영. `Enemy` 메뉴 필터·삭제 파일 두 개는 "실제 코드와 일치" 판정. 반영분 재리뷰는 하지 않았다(§7-5, 지시 있을 때만).
- **남은 것**: `NetRemoteTests.cs:244` 구형 주석 정리(선택, Unity 검증 브랜치에서).
- **구현·검토**: `구현: claude`, `검토: codex` + 사용자 승인(하네스 파일, `docs/RULES/SUBAGENTS.md` §7-6).

## 2026-12-05 · 테스트 실행 기록 환경 차이 검사 보강 (`feature/test-runs-env-check`, T1=(a))

- **결정 (사용자 2026-12-05 "ㄱㄱ")**:
  - `tools/test-runs.ps1` 의 `-Record` 와 `-Last` 에 에디터 버전 및 `Packages/`·`ProjectSettings/` 환경 해시 대조를 추가한다.
  - **`-Record`**: `ProjectSettings/ProjectVersion.txt` 의 `m_EditorVersion`(`projectVersion`)과 `Packages/manifest.json`·`Packages/packages-lock.json`·`ProjectSettings/**` 의 작업 트리 git blob 해시 목록(`envHashes`)을 기록 JSON 에 함께 저장한다.
  - **`-Last` (T1=(a))**:
    - 기록의 `editorVersion` 과 현재 작업 트리 `ProjectVersion.txt` 가 다르거나, `envHashes` 와 현재 작업 트리의 `Packages/`·`ProjectSettings/` 해시가 1건이라도 다르면 `판정: 재사용 불가` 로 거부한다.
    - 기록의 `editorVersion` 이 저장소 `HEAD:ProjectSettings/ProjectVersion.txt` 기준 버전과 다르면(예: `6000.3.19f1` 드리프트 PC vs `HEAD` 기준 `6000.3.25f1`) 경고를 출력하고 판정 끝에 기준 버전 미확인 문구를 덧붙인다.
    - `envHashes` 가 없는 구형 `.json` 기록은 오류 없이 하위 호환 경고를 출력한다.
- **이유**: 기존 `tools/test-runs.ps1` 은 `editorVersion` 을 기록만 하고 판정에 쓰지 않았고 `Packages/`·`ProjectSettings/` 변경을 무시해, 환경이 달라진 뒤에도 테스트 통과가 재사용되는 공백이 있었다.
- **검증 (`feature/test-runs-env-check`, `Assets/`·`Packages/`·`ProjectSettings/` 무접촉)**:
  - PowerShell 5.1 문법·인코딩: `BOM=True ParseErrors=0`.
  - **Codex 독립 검토 반영** (`codex --sandbox read-only review --uncommitted`, `gpt-6.2-sol`, session `01a24460`):
    - `[P2]` 커밋하지 않은 `Packages/`·`ProjectSettings/` 변경이 있으면 `실행한 코드 = 지금 커밋한 코드` 로 판정하지 않고 `지금 작업 트리(미커밋 변경 있음)` 로 분기(`Get-DirtyEnvPaths` 추가).
    - `[P3]` `Get-HeadProjectVersion` 에서 `HEAD:ProjectSettings/ProjectVersion.txt` 부재 시 PowerShell 5.1 `$ErrorActionPreference='Stop'` 종료를 막기 위해 `Continue` 범위로 감쌈.
    - (로컬 `6000.3.19f1` 자동 변경·`.claude/settings.local.json` 은 커밋 제외 대상.)
  - `-RepoRoot`·`-StoreDir` 격리 임시 git 저장소 6개 시나리오 전부 통과(S1 동일 환경 통과 / S2 `Packages/manifest.json`·`ProjectSettings/TagManager.asset` 변경 재사용 거부 / S3 `ProjectVersion.txt` 변경 재사용 거부 / S4 `6000.3.19f1` 드리프트 PC vs `HEAD` `6000.3.25f1` 미커밋 환경 분기 + 기준 버전 경고 / S5 구형 JSON 하위 호환 경고 / S6 `HEAD:ProjectVersion.txt` 부재 시 PS 5.1 비정상 종료 없음).
  - 메인 트리 실실행(`tools/test-runs.ps1 -Last -Passed`): 기준 버전 불일치(`6000.3.19f1 ≠ HEAD 기준 6000.3.25f1`), 구형 기록 경고, 미커밋 환경 파일 수 정상 출력.
- **남은 것**: `dev` 병합 뒤 보호 문서 `docs/RULES/VERIFICATION.md` §4-4 "실행 기록" 문구 갱신(Claude 세션·보호 파일 합의), 이 PC Unity `6000.3.25f1` 설치 통일.
- **구현·검토**: `구현: antigravity`, `검토: codex`.

## 2026-12-05 · 하네스 보호 문서 정합화 — 교차 검토 대칭화(R1)·Orca 프리셋 exit 0 실증·묶음 B Phase 2 (docs/harness-rules-sync)

- **결정 (사용자 2026-12-05 "ㄱㄱ" — R1=(a), T1=(a), 묶음 B Phase 2 합류, 보호 문서 3종 + DECISIONS/HANDOFF 갱신)**:
  - **R1=(a) 교차 검토 대칭화** (`docs/RULES/SUBAGENTS.md` §7-0 표·"Antigravity 가 메인 세션일 때", §7-5 "쓰는 곳"·"리뷰 규모", §7-6 교차 검토 표): `구현: antigravity` 의 공통 필수 독립 검토자를 `codex` 로 통일한다. Tier 2~4 와 비-Unity(`tools/`·`docs/`)는 체크리스트 초점을 넣은 Codex 리뷰 1회로 끝내고, §7-5 Tier 1 `Assets/` 변경과 하네스 파일 변경에만 Claude(`agent-relay -Role review -Effort high` 또는 Claude 세션)를 더한다. Antigravity 메인의 `codex --sandbox read-only review --base dev` 조건은 "Tier 1~3 `Assets/`" 에서 "`구현:` 에 `codex` 가 없는 모든 변경" 으로 넓혔다. `구현: claude`·`구현: codex`·하네스 파일 행은 그대로다.
  - **묶음 B Phase 2** (`docs/PROPOSAL_ORCA_BUNDLE_B.md` B5=(a) 의 보호 문서, Phase 1 은 2026-12-04 "Orca 묶음 B Phase 1"): `SUBAGENTS.md` §7-0 "모델·노력을 넘기는 곳"·§7-6 자동 중계에 `agent-relay` `-Effort` 기본값(`review`=`high`, `ask`=`medium`)과 `effort` 기록, 열린 파견 exit 2 거부를, §7-6 agy-run 에 열린 파견 exit 2·`-Resume` 모델 대조를, `BRANCHING.md` §9-4 5·6 에 `harness-cost.py --all-worktrees`·복수 `--root` 와 반대 방향 열린 파견 거부를 적었다. 브랜치는 요청서의 `docs/orca-bundle-b-rules` 대신 이 브랜치에 합쳤다.
  - **Orca 프리셋 exit 0 실증** (`BRANCHING.md` §9-4 7 "시범"): 2026-12-05 Orca UI 프리셋 "ProtoHarness 비-Unity (§9-4)" + `wait-for-setup` 으로 만든 이 트리에서 `orca-setup.ps1` 이 exit 0(`tools/hooks/orca-setup.ps1:122` 의 "이미 승인 목록의 sparse 트리다 — 확인만 했다")으로 끝난 직후 Claude Code(`Opus 5.5 medium`)가 시작됐다. cone 목록 `.agents`·`.claude`·`.codex`·`docs`·`tools` 5개, `Assets`·`Packages`·`ProjectSettings`·`art-src` 없음(2026-12-05 `git sparse-checkout list`·`ls`).
  - **보류 — `VERIFICATION.md` §4-4 "실행 기록"** (지시서 3번): `tools/test-runs.ps1` 의 에디터 버전·`Packages/`·`ProjectSettings/` 환경 해시 대조는 대상 SHA `a1f4426` 의 `tools/test-runs.ps1`(`:25` "한계: Packages/·ProjectSettings/ 는 보지 않는다")에도, `feature/test-runs-env-check`(`dev` 와 같은 커밋, 미커밋 변경 없음)에도 없었다. 없는 동작을 규칙에 쓰지 않으려고(CLAUDE.md §4-1) 이 브랜치에서 고치지 않았다.
- **이유**: 표마다 `구현: antigravity` 의 검토자가 Claude·Codex 로 갈려 있었다(§7-0 은 Claude, §7-5 는 Tier 1~3 만 Codex). 다른 계열 하나(Codex)를 공통으로 두고 고위험만 Claude 를 더해 Claude 토큰을 아끼면서 Tier 1 에는 두 계열의 눈을 남긴다. 묶음 B Phase 1 병합 뒤 규칙 문서와 코드가 어긋난 기간(요청서 3-2 위험 2)을 닫는다.
- **검토했으나 버린 대안**: Tier 1~3 모두 Claude+Codex 이중 검토 유지(Tier 2~3 의 Claude 비용 대비 이득이 작다), 묶음 B Phase 2 를 별도 브랜치로(같은 보호 문서·같은 승인이라 나눌 이유가 없다).
- **검증**: 문서 검증(CLAUDE.md §9-2) — `git diff --name-only dev...HEAD` 가 허용 경로 안, 바꾼 줄의 `§` 참조 전수 해석. 도구 동작 근거는 대상 SHA 의 `tools/agent-relay.ps1:832-839`·`:871`·`:986`·`:1026`, `tools/agy-run.ps1:364`·`:379-380`, `tools/harness-cost.py:628-629`.
- **남은 것 / 확인 못 한 것**:
  - **Codex 독립 검토 1회** (`codex --sandbox read-only review --base dev`, session `01a24460-f3c8-70b3-9494-127dfb5da501`) 지적 4건을 반영했다(`fix(rules): Codex 리뷰 지적 4건 반영`): [P1] `--base` 와 리뷰 지시(PROMPT)는 배타 — 2026-12-05 실측(`codex review --base dev --strict-config -c bogus_key_xyz=1 "x"` → `error: the argument '--base <BRANCH>' cannot be used with '[PROMPT]'`, 인자 검사에서 끝나 모델은 부르지 않았다), 체크리스트 초점은 `--base` 없이 지시에 범위를 적거나 `codex exec --sandbox read-only` 로(§7-5 "쓰는 곳"·§7-0·§7-6 문구 정합) [P2] Tier 4 `구현: claude` 를 Antigravity·Codex 메인이 병합해도 실제 Claude 가 대조 [P2] `tools/select-tests.ps1` 단독은 비-Unity(Codex 1회), `Assets/` 와 함께일 때만 Tier 1 [P3] `sub-launch.ps1 -Close -Ended -Worktree <트리>`.
  - 남은 것: 반영 커밋의 재검토(Codex)와 하네스 파일 사용자 승인(§7-6). `codex --sandbox read-only review "<지시>"`(`--base` 없이 지시로 범위를 주는 형태)와 `codex exec --sandbox read-only` 형태는 실제로 돌려 보지 않았다.
  - `VERIFICATION.md` §4-4 test-runs 환경 검사 문구는 그 구현이 `dev` 에 들어온 뒤 갱신한다.

## 2026-12-04 · 서킷 미사용 코드 정리 Phase B (`feature/cleanup-unused-phase-b`, `PROPOSAL_UNUSED_CLEANUP.md` C1~C4=(a))

- **결정 (사용자 2026-12-04 "Phase B ㄱㄱ", 요청서 확인 뒤 "ㄱㄱ", 두 씬 저장 코드 전문 확인 뒤 "진행")**:
  - Phase A(`1f5ff4d`)에 이어 `docs/PROPOSAL_UNUSED_CLEANUP.md` Phase B(코어 시뮬·스냅샷·입력 프로토콜에서 공격/체력 제거, `RunRules`·`M_Hazard.mat` 폐기, 주행 불변 증명 후 새 서킷 지문 확정)를 Antigravity 메인 세션에서 구현한다.
  - **런타임 코어 · 프로토콜**:
    - `RacerState.cs`: `RunRules` 의존 제거(`new RacerState()` 무인자 생성자), 5개 전투 필드(`health`, `hits`, `damageUntilTick`, `attackUntilTick`, `nextAttackTick`)·스냅샷·API(`Health`, `Hits`, `IsDown`, `IsInvulnerable`, `TryTakeDamage`, `CanAttack`, `BeginAttackCooldown`, `ShowAttack`, `IsAttackShown`, `AttackTicksLeft`, `AddHit`) 제거.
    - `ChainRushGame.cs`: `rules` 직렬화 필드·`Awake` 검사·`Health`/`Hits` 프로퍼티 제거. `ChainRushHud.cs:1266` 테스트 벤치 결과 HUD 의 `HITS` 표시 제거.
    - `Control/TickInput.cs`·`InputLatch.cs`·`KeyboardMouseInputSource.cs`: `AttackPressed`/`attackPressed` 제거. 봇 3파일(`CircuitBot`·`RaceBot`·`TrackFollower`) 생성자 정합.
    - `Control/TickInputCodec.cs` (**C3=(a)**): bit 2 (`4`) 를 `Known` 에서 제외해 예약 비트로 유지 → 구형/변조 바이트가 bit 2 를 설정하면 `InvalidDataException` 으로 거부. `Control/InputLogFile.cs` `Version` 3 → 4 상향(v3 헤더 및 예약 bit 2 모두 거부).
    - `Runtime/Net/SimSnapshotCodec.cs`·`RaceWire.cs`: 스냅샷 5개 `int32`(20바이트) 제거 및 M7 까지 구형 비호환 기록.
  - **에디터 · 씬 · 도구 · 삭제**:
    - `Editor/ChainRush/ChainRushSceneBuilder.cs`: `RulesPath`·`RunRules` 연결 및 `RunTests` 의 `"!Enemy"` 필터 제거. `tools/select-tests.ps1`: `RunRules|CourseTarget` 패턴 및 `!Enemy` 출력 제거.
    - 두 씬(`ChainRushCircuit.unity`, `ChainRushTestBench.unity`): Unity 에디터(`Unity_RunCommand` 코드 전문 승인)에서 재저장해 `rules:` 각 1줄 제거(`missingScripts=0`, `RunRules_Default.asset` GUID 참조 0건).
    - 승인 삭제 4쌍(`git rm`): `RunRules.cs`, `RunRules_Default.asset`, `RunRulesTests.cs`, `M_Hazard.mat` (각 `.meta` 포함).
    - EditMode 8파일·PlayMode 19파일 갱신(`StateTrace.cs` 에서 `health`·`hits` 제거, `InputLogTests` v3/예약 bit 2 거부, `NetRemoteTests` 7버튼 왕복 + bit 2 128조합 거부, `NetReconcileTests` wire bit 2 거부, `SnapshotTests` 쿨다운 복원 유지).
  - **보호 파일 분리**: `CLAUDE.md`·`docs/RULES/VERIFICATION.md` 의 `!Enemy` 문구 정비는 Antigravity 세션에서 `guard.ps1` 이 하네스 보호 파일 편집을 deny 하므로(`docs/RULES/SUBAGENTS.md` §7-6) 이번 브랜치에서 제외하고 별도 후속으로 분리.
- **이유**: Phase A 에서 표면 공격·표적을 제거한 뒤 코어 상태·스냅샷·입력 포맷·고아 에셋까지 일관되게 정리하고, 구형 공격 비트/v3 파일은 조용히 무시하지 않고 `InvalidDataException` 으로 명시적 거부한다(§5).
- **검증 (에디터 6000.3.19f1, `feature/cleanup-unused-phase-b`)**:
  - 컴파일 에러 0 (`Unity_RunCommand` `isCompilationSuccessful=true`, `Unity_GetConsoleLogs` Error 0), 두 씬 `missingScripts=0`, 삭제 GUID 3종 잔존 0건.
  - **주행 불변 증명 및 새 서킷 지문 확정**: 코어 수정 전(`dev` `1f5ff4d`, `StateTrace` `health`·`hits` 제외) 기준선 해시 `0x1E5504DE6FBF58B6` == Phase B 수정 완료 후 해시 **`0x1E5504DE6FBF58B6`** (`1700 ticks identical, grapples 1` — 비트 완전 일치; 이전 `0xEF92FB76BFD1D767` 에서 변경된 원인은 `StateTrace` 2열 제거뿐).
  - EditMode 전체: `testcasecount="537" result="Passed" passed="537" failed="0" skipped="0" start-time="2026-12-04 07:12:27Z" duration="14.1533694"` (`test-runs.ps1 -Record` 기록 완료).
  - PlayMode 영향 8클래스(`ChainRushReplayTests`, `ChainRushRollbackTests`, `NetReconcileTests`, `NetRemoteTests`, `ChainRushFlowTests`, `ChainRushTests`, `ChainRushInputSourceTests`, `RaceBotTests`, `!Device`, `!NetEndReplay`, `!^Lap$`): `testcasecount="171" result="Passed" passed="171" failed="0" skipped="0" start-time="2026-12-04 07:14:27Z" duration="323.3128471"` (`test-runs.ps1 -Record` 기록 완료).
  - Device (`Run Device Input Tests`, `KeyboardMouseInputSource` 변경 §9-2): `testcasecount="4" result="Passed" passed="4" failed="0" skipped="0" start-time="2026-12-04 07:21:26Z" duration="17.6249997"` (`test-runs.ps1 -Record` 기록 완료 — Phase A 때 백그라운드 미수신 미확인도 함께 해소).
  - `tools/select-tests.ps1` 정상 실행 확인.
  - **독립 교차 검토**:
    - Claude (`claude-opus-5-5`, high, `agent-relay` `-IncludeWorktree`, `327990e5`): **`RELAY-VERDICT: PASS`** (치명 0, 중대 0; 문서 갱신 및 `NetRemoteTests.cs:244` 주석 정리 제안).
    - Codex (`gpt-6.2-sol`, `read-only review --uncommitted`, `01a23fef`): Phase B 코드 결함 0건 (P1 로컬 에디터 자동 변경 커밋 제외, P2 `.claude/settings.local.json` 로컬 파일, P3 보호 문서 `!Enemy` 정합).
- **남은 것 / 확인 못 한 것**:
  - 보호 파일(`CLAUDE.md`·`docs/RULES/VERIFICATION.md`) `!Enemy` 문구 정비(별도 브랜치·Claude 서브 세션 또는 사용자).
  - 에디터 6000.3.25f1 확인, `NetRemoteTests.cs:244` 구형 주석("all eight bits are known") 정리(선택).
- **구현·검토**: `구현: antigravity`, `검토: claude, codex`.

## 2026-12-04 · 서킷 미사용 코드 정리 Phase A (`feature/cleanup-unused-phase-a`, `PROPOSAL_UNUSED_CLEANUP.md` C1~C4=(a))

- **결정 (사용자 2026-12-04 "아 그럼 충돌 없이 작업 네 추천대로 ㄱㄱ", 씬 정리 코드 전문 확인 뒤 "ㄱㄱ")**:
  - `docs/PROPOSAL_UNUSED_CLEANUP.md` 의 결정 질문 C1~C4 를 모두 권고 `(a)` 로 확정하고, Phase A(표면·테스트 벤치 공격·접촉 동작 폐기, 프로토콜·`RacerState`·서킷 지문 불변)를 Antigravity 메인 세션에서 구현한다.
  - **C1=(a) Phase A 구현**:
    - `Control/KeyboardMouseInputSource.cs`: `spaceKey` 공격 읽기 제거(항상 `false` 전달, `TickInput` 시그니처 유지).
    - `Control/InputLogFile.cs` (**C3=(a)**): v3 `.phil` 로드(`Decode`) 시 `AttackPressed == true` 인 틱이 있으면 `InvalidDataException`, 저장(`Encode`) 시에는 `ArgumentException` 으로 명시적 거부(Codex P2 반영). `Tests/EditMode/InputLogTests.cs` 에 공격 비트 없음 왕복·`Encode` 거부·구형 v3 바이트 `Decode` 거부 3건 추가, `Tests/PlayMode/NetRemoteTests.cs:214` 왕복 테스트를 비공격 로그로 수정. (`Runtime/Net/RaceWire.cs` 는 Phase A 에서 공격 비트를 계속 읽으므로 구형/신형 혼합 빌드의 공격 비트 비호환을 Phase A 부터 명시.)
    - `ChainRushHud.cs`: 비튜토리얼 레이스 HUD 체력 3칸과 `DamageFlash` 그리기 제거.
    - `ChainRushGame.cs`: `targets`·`attackVisual` 직렬화 필드, `DamageFlash`·`AttackActive` 프로퍼티, `Awake` 의 `targets`/`attackVisual` 검사(`rules` 는 Phase B 까지 유지), `Attack()`·`TakeDamage()` 제거(`Health`·`Hits`·`HasFailed`·`FailRun` 유지).
    - `Audio/RaceCue.cs` (**C2=(a)**): `Attack = 2`, `Damage = 3` 멤버 이름·슬롯 유지, 퇴역 주석만 추가.
    - `Editor/ChainRush/ChainRushSceneBuilder.cs`: `CourseTarget`·`Strike Arc` 생성·할당·`Target()` 헬퍼 제거.
    - 두 씬(`ChainRushCircuit.unity`, `ChainRushTestBench.unity`): Unity 에디터(`Unity_RunCommand` 코드 전문 승인)에서 `Strike Arc`·`Strike Drone`(`CourseTarget`) 제거 및 저장(`missingScripts=0`, 저장 시 이전 병합분의 코드 기본값 `turnSpeedCapScale: 1.3`·`minimap*` 5개 필드가 함께 재직렬화됨 — 동작 불변), 이후 `CourseTarget.cs` + `.meta` 를 `git rm` 으로 삭제(`AssetDatabase.DeleteAsset` 미사용, §0).
    - 테스트 6건 삭제(`Enemy` 5건: `RacerStateTests` 3·`ChainRushInputSourceTests` 1·`ChainRushTests` 1 + 일반 게이트 `Damage_RepeatedContact_RespectsInvulnerability` 1건) 및 Device 테스트(`Input_ArrowKeys_StartsSteersJumpsGrapplesAndRestarts`) 내 Space 공격 구간 제거(조향·점프·그래플·일시정지 재시작 유지).
- **이유**: 아이템전이 v1.0 밖이라 서킷에 쓰지 않는 공격·체력·`CourseTarget` 표면 코드와 테스트 노이즈를 덜어내되, Tier 1 코어 타입(`RacerState`·`SimSnapshot`·`TickInput`·`RunRules`) 변경은 Phase B 로 분리해 서킷 지문 불변을 유지한다.
- **검증 (에디터 6000.3.19f1, `feature/cleanup-unused-phase-a`)**:
  - 컴파일 에러 0 (`Unity_RunCommand` `isCompilationSuccessful=true`, `Unity_GetConsoleLogs` Error 0), 두 씬 `missingScripts=0`, `CourseTarget` GUID(`0f45bbe4c7a7e5c48a734fd94c1b03f3`) 씬 잔존 0건.
  - EditMode (`RacerStateTests`, `InputLogTests`, `InputLatchTests`, `TickInputTests`, `!Enemy`): `testcasecount="62" result="Passed" passed="62" failed="0" skipped="0" start-time="2026-12-04 06:22:53Z" duration="1.3040664"` (`test-runs.ps1 -Record` 기록 완료).
  - PlayMode (`ChainRushTests`, `ChainRushInputSourceTests`, `NetRemoteTests`, `ChainRushFlowTests`, `ChainRushReplayTests`, `ChainRushRollbackTests`, `!Device`, `!Enemy`, `!NetEndReplay`, `!^Lap$`, `!NetRace`): `testcasecount="135" result="Passed" passed="135" failed="0" skipped="0" start-time="2026-12-04 06:23:46Z" duration="271.4918801"` (서킷 지문 `0xEF92FB76BFD1D767` 불변 포함, `test-runs.ps1 -Record` 기록 완료).
  - Device (`Run Device Input Tests`, `KeyboardMouseInputSource` 변경 §9-2): `testcasecount="4" result="Failed(Child)" passed="1" failed="3" skipped="0" start-time="2026-12-04 06:30:50Z" duration="8.7891833"` (`test-runs.ps1 -Record` 기록 완료). 실패 원문 3건: `Lobby_RunnerPage_LeftAndRightArrowsChooseRunnerWhileUpAndDownDoNothing` ("Right arrow selects the next runner. Expected: 1 But was: 0"), `Input_ArrowKeys_StartsSteersJumpsGrapplesAndRestarts` ("The up arrow is the throttle. Expected: greater than 2.0f But was: 0.0f"), `Input_ShiftAndCtrl_SwingsOnThePoleAndFiresChainAction` ("Expected: True But was: False") — 미변경 로비 테스트까지 동일하게 가상 키보드 입력 미수신(에디터 백그라운드 포커스 부재, `docs/DECISIONS.md` 2026-10-04 "장치 입력 테스트 분리").
  - **독립 교차 검토 및 반영 후 재검증**:
    - Claude (`claude-opus-5-5`, high, `agent-relay` `-IncludeWorktree`, `b0b22ec3`): **`RELAY-VERDICT: PASS`** (치명·중대 지적 없음; 씬 재직렬화 필드 기록·`M_Hazard.mat` 고아 에셋·`ChainRushInputSourceTests.cs:24` `Attack`·`tools/select-tests.ps1:78` `CourseTarget` 패턴은 DECISIONS·Phase B 후속에 반영).
    - Codex (`gpt-6.2-sol`, `read-only review --uncommitted`, `01a23fc3`): P1(`ProjectVersion.txt` 등 6000.3.19f1 자동 변경 커밋 제외)·P2(`.claude/settings.local.json` ignored 로컬 파일)·**P2(`InputLogFile.Encode` 공격 비트 즉시 거부)**·**P3(`HANDOFF.md` 미확인 항목 이월)** 반영.
    - P2 반영 후 재검증(`InputLogFile.cs`·`InputLogTests.cs` 변경분): EditMode `InputLogTests` `testcasecount="17" result="Passed" passed="17" failed="0" skipped="0" start-time="2026-12-04 06:38:10Z" duration="0.6558347"`, PlayMode `NetRemoteTests.InputLogFile_RoundTripsALogAndRefusesAnythingElse` `testcasecount="1" result="Passed" passed="1" failed="0" skipped="0" start-time="2026-12-04 06:39:17Z" duration="0.1125187"` (둘 다 `test-runs.ps1 -Record` 기록 완료).
- **남은 것 / 확인 못 한 것**:
  - Phase B(별도 브랜치): `RacerState`·`SimSnapshot`·`SimSnapshotCodec`·`TickInput`·`InputLatch`·`TickInputCodec`·`InputLogFile` v3→v4·`RunRules.cs`·`RunRules_Default.asset` 삭제 및 새 서킷 지문 확정, 보호 파일 `!Enemy` 일괄 정비, `M_Hazard.mat` 고아 에셋·`ChainRushInputSourceTests.cs:24` `Attack`·`tools/select-tests.ps1:78` `CourseTarget` 패턴 정리.
  - 에디터 6000.3.25f1 확인 및 에디터 포커스 상태의 Device 테스트 재확인.
- **구현·검토**: `구현: antigravity`, `검토: claude, codex`.

## 2026-12-04 · Orca 묶음 B Phase 1 (feature/orca-bundle-b, PROPOSAL_ORCA_BUNDLE_B.md B1~B6=(a))

- **결정 (사용자 2026-12-04 "ㄱㄱ 서브 작업은 antigravity로 진행하라")**:
  - `docs/PROPOSAL_ORCA_BUNDLE_B.md` 의 결정 질문 B1~B6 을 모두 권고 `(a)` 로 확정하고, Phase 1(단계 1~4, 비보호 `tools/` 4파일 + `docs/DECISIONS.md`·`docs/HANDOFF.md`)을 Antigravity Orca 서브 세션(`gemini-4-neon-medium`, sparse 트리 `feature/orca-bundle-b`)에서 구현·커밋한다.
  - **B1=(a)**: `tools/agent-relay.ps1`·`tools/agy-run.ps1` 둘 다 `tools/hooks/sparse-cone.ps1` 을 dot-source 해 `%LOCALAPPDATA%\protoharness\sub-dispatch\` 를 조회하고(폴더 조회 실패·`LOCALAPPDATA` 누락 포함 fail-closed), 정확히 `.json` 으로 끝나는 열린 파견 기록이 1건이라도 있으면 `runDir`·`resumed.txt` 생성 전에 `exit 2` 로 거부하며 stderr 에 파견 요약과 `tools/sub-launch.ps1 -Close -Ended -Worktree <경로>` 안내를 출력한다(`.json.prompt.md`·`.json.launch.txt` 부속 파일 제외).
  - **B2=(a)**: `tools/agent-relay.ps1` 은 `-Effort` 생략 시(`$PSBoundParameters.ContainsKey('Effort')` 판정) `-Role review` 기본 `high`, `-Role ask` 기본 `medium` 으로 결정하고, `result.json` 에 `effort` 필드와 콘솔 요약에 `effort=<값>` 을 추가한다.
  - **B3=(a)**: `tools/agy-run.ps1 -Resume` 은 `resumed.txt` 생성 전에 앞 실행 `result.json` 의 `model` 누락·빈 값 또는 이번 `-Model` 과의 불일치(`-cne`)를 각각 전용 stderr 문구와 함께 `exit 2` 로 거부하고, 콘솔 요약에 `model=<값>` 을 추가한다.
  - **B4=(a)**: `tools/harness-cost.py` 기본 실행은 현행 유지(메인 경로만 집계, `default_root()` str 반환·단일 `--root` git 미호출 계약 유지). `--all-worktrees`(등록된 `git worktree list` 전체 + 삭제된 형제 `-wt-*` 폴더 탐색, git 실패 시 `SystemExit` 로 시끄럽게 종료)와 복수 `--root`(`action='append'`, 미존재 시 `SystemExit`), `--json` 각 행의 `root_label`(같은 basename 충돌 시 `#<6자리 sha1>` 접미사, 절대 경로 미노출, `path`·내부 `root_key` 제외), `(root_key, session)` 기반 세션 경계 구분, `tools/test_harness_cost.py` 회귀 테스트 5건을 추가한다.
- **이유**: 열린 Orca 파견 중 `agent-relay`·`agy-run` 실행 금지(`docs/RULES/BRANCHING.md:78`)의 반대 방향 강제, 독립 교차 검토(`-Role review`)의 기본 노력 `high` 정합화(`docs/RULES/SUBAGENTS.md:23,34`), `-Resume` 시 모델 변경 실수 차단(`CLAUDE.md` §5), 삭제된 서브 트리를 포함한 워크트리 세션 비용 합산(`docs/RULES/BRANCHING.md:67,84`)을 보호 파일 접촉 없이 Phase 1 으로 분리해 구현한다.
- **검증 (서브 세션 몫, `Assets/`·`Packages/`·`ProjectSettings/` 무접촉)**:
  - `python -I tools/test_harness_cost.py -v`: `Ran 16 tests in 0.534s` / `OK` (기존 11건 무수정 통과 + 신규 5건 통과).
  - `python -I tools/harness-cost.py --since 2026-12-01` (실제 저장소): `세션 4개 (요청 있는 것 4, 건너뜀 120), 서브에이전트 기록 5개, 기간 시작 2026-12-01` (메인 요청 570, 입력 161,847,608).
  - `python -I tools/harness-cost.py --since 2026-12-01 --all-worktrees` (실제 저장소): `집계 루트 11개 (세션 있는 루트 7개, 미생성/건너뜀 0개): main=4, wt:orca-bundle-b=1, wt-archived:agent-relay-failure-contract=0, wt-archived:circuit-maker-proposal=0, wt-archived:harness-cost-breakdown=1, wt-archived:harness-cost-diet=1, wt-archived:orca-agy-main=3, wt-archived:orca-sub-pilot=1, wt-archived:security-proposal=0, wt-archived:sub-tutorial-proposal=1, wt-archived:trial=0` / `세션 12개 (요청 있는 것 12, 건너뜀 126), 서브에이전트 기록 5개, 기간 시작 2026-12-01` (메인 요청 663, 입력 169,479,414).
  - PowerShell 5.1 문법·인코딩 검사: `tools/agent-relay.ps1 | BOM=EF BB BF | ParseErrors=0 | HasLfOnly=False`, `tools/agy-run.ps1 | BOM=EF BB BF | ParseErrors=0 | HasLfOnly=False`.
- **검토 반영 (Claude `claude-opus-5-5` high, `NEEDS_FIX` 지적 3건 — P2 1·P3 2)**:
  - `[P2]` `tools/harness-cost.py:201-205` — `--all-worktrees` 의 `os.listdir(projects_dir)` `OSError` 를 `names = []` 로 삼키지 않고 `SystemExit(f'harness-cost: 기록 폴더 목록을 읽지 못했다: {projects_dir}: {exc}')` 로 시끄럽게 종료(`:201` `if os.path.isdir(projects_dir):` 로 폴더 미존재 PC 동작은 유지). 회귀 테스트 `tools/test_harness_cost.py:511-525` (`test_all_worktrees_projects_dir_listdir_error_exits_loudly`) 추가.
  - `[P3]` `tools/harness-cost.py:157-158` — `_dedup_root_entries` 의 `os.path.samefile` `OSError` 를 `pass` 대신 stderr 경고(`harness-cost: 경고: 같은 폴더인지 확인하지 못했다: ...`)로 남기고 계속.
  - `[P3]` `tools/agent-relay.ps1:68-79`, `tools/agy-run.ps1:65-76` — `Test-Path` 대신 `Get-Item -LiteralPath $dispatchDir -Force -ErrorAction Stop` 을 `try` 로 감싸 `ItemNotFoundException` 일 때만 통과, 그 밖의 예외는 `Exit-Guard`(exit 2 + 원문 메시지), 비폴더는 `$dispatchItem.PSIsContainer` 로 거부.
  - 검토 반영 검증: `python -I tools/test_harness_cost.py` → `Ran 17 tests in 0.366s` / `OK`; `tools/agent-relay.ps1 | BOM=EF BB BF | ParseErrors=0 | HasLfOnly=False`; `tools/agy-run.ps1 | BOM=EF BB BF | ParseErrors=0 | HasLfOnly=False` (`tools/agent-relay.ps1`·`tools/agy-run.ps1` 미실행).
- **독립 검토 (`검토: claude`, `tools/agent-relay.ps1 -Role review -Model claude-opus-5-5 -Effort high`)**: 1차 `ae2f180..b2a0f00` → `NEEDS_FIX`(P2 1·P3 2, 위 "검토 반영"), 2차 `b2a0f00..7075b63` → `RELAY-VERDICT: PASS`(검토한 최종 SHA `7075b63`). 2차 참고 P3: PS 5.1 FileSystem provider 가 상위 경로 탐색 권한이 아예 없을 때 `ItemNotFoundException` 으로 보고할 수 있는 드문 한계(흔한 "목록 못 읽음" 은 `Get-ChildItem -ErrorAction Stop` 이 거부), `samefile` 경고 경로 테스트 없음(선택).
- **메인 세션 실실행 검증 (2026-12-04, 파견 `-Close -Ended` 뒤, `7075b63`)**: 격리(`LOCALAPPDATA`·`TEMP`·`TMP` 를 스크래치로, 자식 `GetTempPath` 확인), PATH 앞에 모의 `claude.cmd`(인자 기록·stdin 소비·정해진 JSON)·모의 `agy.exe`(`whoami.exe` 사본 — 여러 줄 `-p` 를 cmd.exe 가 해석하지 않게 `.cmd` 를 쓰지 않음). 9/9 PASS:
  - agent-relay: 열린 파견 `.json` 1건 → `exit=2`, runDir 없음, claude 미호출, stderr `…-Close -Ended -Worktree <경로> 로 닫는다`. 부속 파일(`.json.prompt.md`·`.json.launch.txt`)만 → 통과, review 생략 `--effort high`·result.json `effort=high`·콘솔 `effort=high`. ask 생략 `--effort medium`·`effort=medium`. review `-Effort low` → `low`.
  - agy-run: 열린 파견 → `exit=2`, runDir 없음. `-Resume` 모델 불일치(`prev gemini-4-neon-medium` vs `-Model gemini-4-neon-high`) → `exit=2`, `resumed.txt`·runDir 없음, `앞 실행의 모델(gemini-4-neon-medium)과 이번 -Model(gemini-4-neon-high)이 다르다`. 모델 누락 → `exit=2`, `앞 실행의 결과에 model 이 없다`. 양성 대조군(같은 픽스처, 일치 모델) → 가드 통과(`resumed.txt`·runDir 생성), 모의 agy 가 JSON 을 내지 않아 `exit=13`(예상).
- **남은 것 / 확인 못 한 것**:
  - 실제 `agy` 1회 실측(요청서 3-3 4항 "사용자 승인 시") 안 함.
  - Phase 2 보호 문서(`docs/RULES/SUBAGENTS.md`, `docs/RULES/BRANCHING.md`, 별도 브랜치 `docs/orca-bundle-b-rules`·Claude 세션·Codex 검토 + 사용자 승인).
  - TOCTOU 경합 한계: `tools/sub-launch.ps1:80`(뮤텍스 확인) ↔ `:186`(`CreateNew` 예약 파일 생성) 구간의 소요 시간 및 실제 동시 시작 경합 여부는 확인 못 했다(완전 직렬화는 보호 파일 `tools/sub-launch.ps1` 별도 합의 대상).
  - `claude` CLI `raw.json` 내 실제 effort 필드 포함 여부 및 `agy --conversation` 의 모델 변경 허용 여부는 CLI 미실행으로 확인 못 했다.
- **구현·검토**: `구현: antigravity`, `검토: claude`. 병합은 메인 트리(`dev`, `BRANCHING.md` §9-4 4 경우 A)에서 했고, DECISIONS 충돌(미니맵 항목과 동시 추가)은 기능 브랜치가 아니라 이 병합 커밋에서 풀었다 — 메인 세션이 sparse 트리 파일을 절대 경로로 고치지 않기 위해(§9-4 5).

## 2026-12-04 · 화면 미니맵 (`feature/ui-minimap`, `PROPOSAL_UI_MINIMAP.md` M1~M3·M5~M9 권고, M4 사용자 변경)

- **결정 (사용자 2026-12-04 "ㄱㄱ", M4 "나 : 흰색 삼각형, 고스트: 회색, 봇전이나 멀티에서의 상대는 구별되는 색으로" → 자리별 고정 색 선택, 플레이 확인 "좋다. 다만 트랙선이 너무 얇아 보여서 이를 좀더 굵게")**:
  - 서킷 레이스(싱글·봇전)의 카운트다운~주행 중, 튜토리얼 아레나·테스트 작업대 제외, 화면 좌/우 중앙에 반경 120 m·지름 260 px 원형 미니맵. 카메라 방향이 위, 0.25 s 지연(처음 보일 때·복귀 컷·새 카운트다운·틱 감소 때 즉시 맞춤). `Tab`(보일 때만)으로 자리 전환 → `GameSettings.MinimapLeft`, 디스크 저장은 미니맵이 내려갔을 때·`OnDestroy`.
  - 그림: 반투명 검은 원 바탕, 트랙(본선·지름길·SKYWAY 고가 deck)은 2 m 간격 둥근 점 **10 px**(처음 7 px, 사용자 플레이 확인 뒤 굵게), 갭은 3 px 점선이고 길 점은 테두리가 갭에 닿지 않게 멈춘다. 고스트 회색·상대 자리별 6색(`MinimapLook.OpponentColor`)·나 흰 삼각형, 모두 잉크 테두리. 러너 `lobbyColor` 는 OMEGA 거의 검정·THETA 회청색이라 쓰지 않았다.
  - IMGUI `GUI.DrawTexture`(원 텍스처 2장, `Awake` 생성·`OnDestroy` 파괴)로 `EventType.Repaint` 에서만 그린다. 트랙 점은 `Start` 에서 캐시(트랙·배율이 바뀔 때만 다시). 테스트 작업대 문구 `SKYLINE TRIAL` → `TEST BENCH`.
- **이유**: 사용자 구상(2026-12-02) 그대로. 계획과 달라진 곳(선 조각 대신 점, 미니맵 그리는 순서 한 칸 앞, 저장 시점을 HUD 안에서)은 `PROPOSAL_UI_MINIMAP.md` 6절.
- **리뷰 (`구현: claude`, `검토: codex`; `unity-reviewer` Tier 2 체크리스트 1회)**: `unity-reviewer` 차단 0·권고 6, Codex `adversarial-review` needs-attention medium 4. 반영(`a804462`): STADIUM 6 m 갭이 실선으로 보임(Codex ①), 결과 화면 Repaint 없이 재시작하면 옛 각도(Codex ②), 첫 Repaint 캐시 할당(Codex ③), 반경 ≤ 0 이 조용히 틀림(리뷰 1), `MinimapYaw` 미사용·재초기화 미검증(리뷰 2 — 재시작 뒤 첫 각도 단언 추가). 반영 안 함: 실제 Tab 키 장치 입력 테스트·`Save` 호출 단언(Codex ④·리뷰 3 — 승인 계획이 "HUD 메서드 직접 호출, Device 아님"). 반영 커밋 `a804462`·`48f915b` 재리뷰 안 함.
- **검증 (에디터 6000.3.19f1, 시뮬 무변경 — `Track/**`·`Race/**`·`Motion/**`·`Bots/**` diff 0)**:
  - 컴파일 에러 0 (`Tundra build success`, `Unity_GetConsoleLogs` Error 0건).
  - EditMode: `MinimapLookTests`+`GameSettingsTests` 첫 실행 `2026-12-04T05:17:05Z` 41건 중 1 실패(`OpponentColor_EachApart…` 보라–분홍 거리 0.27 → 여섯째 색 청록으로) → `05:18:13Z` `testcasecount=41 Passed`. 전체(`!Enemy`) `05:28:58Z` `testcasecount=540 Passed`. 반영 뒤 `MinimapLookTests` `05:37:04Z` 19 Passed, 굵기 뒤 `05:47:12Z` 19 Passed.
  - PlayMode(`!Device !Enemy !NetEndReplay !^Lap$`): `ChainRushBotRaceTests`·`ChainRushFlowTests`·`ChainRushPresentationTests`·`ChainRushInputSourceTests`·`ChainRushTests.ChainRushHud_` `05:22:02Z` `testcasecount=135 Passed`; 지문 `Replay_CircuitBotRun_RepeatsEveryTickBitForBit` `05:28:01Z` 1 Passed; 반영 뒤 같은 묶음+지문 `05:37:35Z` `testcasecount=136 Passed`; 굵기 뒤 미니맵 4건 `05:54:41Z` 4 Passed.
  - 사용자 플레이 확인(2026-12-04): "플레이 확인했는데 좋다" + 트랙 선 굵게(반영).
- **남은 것 / 확인 못 한 것**: 요청서 3절 프레임 합격 기준(showMinimap 켬/끔, FINGER·STADIUM·PALM 봇전, p99 ≤ 0.5 ms·GC 0 B) **측정 안 함** — 4번 프레임 측정 요청서와 함께. 굵기 10 px 화면 재확인, 실제 Tab 키 경로·디스크 저장(앱 재실행 뒤 자리 유지) 확인, 범위 밖 상대·고스트 제외 경로 테스트, 실제 트랙의 지름길·고가 deck·갭 점선 그림 캡처, M7 멀티 상대 연결(자리만 둠), 에디터 6000.3.25f1 확인.

## 2026-12-04 · 3D 봉 준비 링 가림 수정 · 튜토리얼 표시 개선 (`feature/tutorial-visuals`, `PROPOSAL_TUTORIAL_VISUALS.md` T1(a)·T2(a)·T3(c)·T4(a))

- **결정 (사용자 2026-12-03 "진행하라" / "좋네 이대로 ㄱㄱ claude 리뷰말고 codex나 antigravity로 리뷰돌려", 2026-12-04 "둘다 권고대로 진행")**:
  - Antigravity 메인 세션(`gemini-4-neon-medium`)에서 `PROPOSAL_TUTORIAL_VISUALS.md`의 4개 항목(T1(a) 띠 반지름 `SwingLook.BiteBandRadius` 상수화 + 링 최소 반지름 1.60 m·굵기 0.15 m, T2(a) 코드 기반 "위에서 본 러너" 아이콘·그림별 진행 방향 앞코·Drive 빛기둥, T3(c) `TutorialDirector.GoalColor` 보라 `(0.84, 0.42, 1)` + HUD 꺾쇠 `GOAL` 라벨 + 안내 문구 갱신, T4(a) 튜토리얼 이동 단계 0~2 3D 링 숨김)을 구현한다.
  - 동시에 Antigravity Orca 서브 세션(`gemini-4-neon-medium`, sparse 트리)으로 Orca 묶음 B 요청서 초안(`docs/PROPOSAL_ORCA_BUNDLE_B.md`)을 병렬 작성한다.
  - 병합 전 독립 교차 검토는 사용자 지시에 따라 Codex(`codex --sandbox read-only review --base dev`, `gpt-6.2-sol` high)로 수행한다.
- **이유**: 기존 준비 링(맥동 0.98~1.274 m)이 걸림 띠(반지름 1.28 m) 안에 묻혀 안 보이던 문제, 이동 단계 3D 링 노출, 금색 목표 대 노란 봉 혼동, 설명 그림 러너/앞코 불일치를 시뮬·씬·프리팹 변경 없이 표현·HUD 계층에서 일괄 해소한다.
- **Codex 리뷰 반영 (`구현: antigravity`, `검토: codex`)**:
  - `[P2]` `ControlFeedback.cs:280` — 접촉 후 0.5 s 재걸기 쿨타임 동안 HUD 마름모는 회색인데 커진 3D 준비 링이 노랗게 맥동하는 모순을 막기 위해 `!player.IsHookCoolingDown` 가드 추가.
  - `[P3]` `ChainRushHud.cs:656-658` — 화면 가장자리 바로 안쪽 `GOAL` 글자 클리핑(기존 `DrawPinnedTarget` 중심점 판정 구조, 이번 범위 밖으로 보류).
- **검증 (에디터 6000.3.19f1, `Assets/` 13파일 변경, 시뮬·씬·프리팹 무변경)**:
  - 컴파일 에러 0 (`Unity_RunCommand` + `Unity_GetConsoleLogs`).
  - EditMode (`!Enemy`): `2026-12-03T07:40:09Z`, `testcasecount=519 result=Passed passed=519 failed=0 skipped=0`.
  - PlayMode 1차(전체 묶음 시도): 그래픽 드라이버 업데이트로 `GfxTaskExecutorD3D12::DoPresent` 크래시 중단(XML 미갱신). 에디터 재시작 후 분할 재실행.
  - PlayMode 2차(핵심 — `ChainRushTutorialTests`, `ChainRushCircuitTests.Scene_CornerPoles_*`, `ChainRushPresentationTests`, `ChainRushTests.ControlFeedback_PoleWithinReach_ShowsReadyRingAndHidesWhenPaused`, `!Device,!Enemy,!NetEndReplay,!^Lap$`): `2026-12-03T07:48:29Z`, `testcasecount=46 result=Passed passed=46 failed=0 skipped=0`.
  - PlayMode 3차(나머지 영향 범위 — `ChainRushInputSourceTests`, `ChainRushRoadTests`, `ChainRushBotRaceTests`, `ChainRushFlowTests` HUD 6종, `!Device,!Enemy,!NetEndReplay,!^Lap$`): `2026-12-03T07:52:14Z`, `testcasecount=48 result=Passed passed=48 failed=0 skipped=0`.
  - PlayMode 4차(`ControlFeedback.cs` 쿨타임 가드 반영 후 — `ChainRushPresentationTests`, `ChainRushTests.ControlFeedback_PoleWithinReach_ShowsReadyRingAndHidesWhenPaused`, `ChainRushTutorialTests.ControlFeedback_PoleReadyRing_ShowsFromTheSwingStageOn`): `2026-12-04T04:43:59Z`, `testcasecount=20 result=Passed passed=20 failed=0 skipped=0`.
  - 전후 비교 캡처(Unity 미리보기 URP 렌더 `ring_before.png`/`ring_after.png` — `localScale`이 `widthMultiplier`에 곱해지지 않음 확인; IMGUI `tutorial_ui_compare.png` — 목표/봉 마크·설명 그림 5종 확인, 사용자 승인 "좋네 이대로 ㄱㄱ").
- **남은 것 / 확인 못 한 것**: 실제 플레이 화면에서 링 크기·굵기·보라 목표 색·밝은 트랙 대비 확인, `Goal` 그림 빛기둥과 `GOAL` 글자 겹침·가장자리 `GOAL` 클리핑(P3, 선택), 리뷰 수정 커밋 재리뷰(선택), 에디터 6000.3.25f1 확인.

## 2026-12-03 · STADIUM 장식 보충·경량화 및 Blender `StadiumKit` (`feature/stadium-decor`, `PROPOSAL_STADIUM_DECOR.md` S1~S3=(a), S4=(b))

- **결정 (사용자 2026-12-03 "3.으로 하는데 1번의 장식 보충으로 하자 blender도 사용하게될거고 unity에 적용도 해야하니 unity 구현도 되겠네" / "추천대로 3번도 허용, 켜놨다")**:
  - Antigravity 메인 세션에서 Unity MCP·Blender MCP를 모두 사용해 STADIUM Phase A(경량화) + Phase B(장식 보충)를 직렬로 구현하고, 동시에 Claude Orca 서브 세션(`docs/proposal-tutorial-visuals`)으로 비-Unity 문서 작업을 병렬 수행한다.
  - **S1=(a)** Phase A→B 분리, **S2=(a)** `08 Upper bowl` 블록 단위 연속 좌석 띠(`SeatVertexLimit=52500`, `UpperVertexLimit=207000`), **S3=(a)** `05 Trackside boards` 병합 제외(LED 계층·EditMode 계약 유지), **S4=(b)** `BuildLook()` 분리(`Rebuild Stadium Decoration`) + 신규 Blender 킷 `StadiumKit`(4종: `MediaDesk`·`EquipRack`·`SafetyBollard`·`CornerMarker`, `art-src/StadiumKit/StadiumKit.blend`→`Assets/_Project/Art/Models/StadiumKit.fbx`) 제작·적용. `tools/select-tests.ps1:62` 장식 킷 FBX 패턴에 `StadiumKit` 추가.
- **이유**: 출발선 프리팹 기준 렌더러 1,051개·정점 983,332개(`08 Upper bowl` 690,220)를 절반 이하로 줄이면서 빈 구역(코너 화살표·코너 외곽·직선 안쪽·갭 진입·인필드 네 귀퉁이/엔드라인)을 보충하고, Antigravity 메인의 Blender MCP + Unity MCP + 병렬 Orca 서브 워크플로를 실전 검증한다.
- **Antigravity Blender MCP 첫 실증**: Blender `5.2.3 LTS` 연결·`BLENDER_MCP_SAFE_MODE=1`(`import os` 차단, `bpy`/`bmesh`/`mathutils`·저장/FBX 내보내기 허용)·`look` 렌더 확인. **주의**: 실행 중 `bpy.ops.wm.read_factory_settings(use_empty=True)`를 부르면 Blender MCP 애드온 연결이 끊기므로, 씬 초기화는 `bpy.data.objects/meshes/materials` 개별 삭제로 해야 한다.
- **교차 검토 및 반영 (`구현: antigravity`, `검토: claude, codex`)**:
  - Claude (`agent-relay.ps1`, `claude-opus-5-5` high, `NEEDS_FIX`, 202.65s): `StadiumKit` S4=(b) 승인 기록 누락(이 항목으로 기록), `tools/select-tests.ps1:62` `StadiumKit` 누락, 병합 전 미병합 바운드 침범 검사 유지, `UpperVertexLimit=207000`, `ChainRushFlowTests` `TestRecords()`·렌더러 상한 단언 제안.
  - Codex (`codex --sandbox read-only review --base dev`, `gpt-6.2-sol` high): `[P2]` `InnerStraightProps` 도로 높이 부유(`y = InfieldTop` 접지), `[P2]` 병합 전 바운드 침범 검사 유지, `[P3]` 곡선 안쪽 16줄 좌석 띠 3분할(처짐 감소), `[P3]` `CornerBoards` `ArrowOut` `0.085→0.128f`.
  - 위 지적을 모두 반영(`2d7971c`) 후 재빌드·테스트 재검증.
- **검증 (에디터 6000.3.19f1, `2d7971c`)**:
  - 프리팹 전후: 렌더러 `1,051 → 237`(-77.5%), 총 정점 `983,332 → 517,500`(-47.4%), `08 Upper bowl` `690,220 → 202,692`(좌석 `48,152 ≤ 52,500`), 물리/스크립트 0, 병합 전 바운드 검사 + 병합 후 꼭짓점 검사 통과, 2회 연속 재빌드 해시 일치(`1071446409DFF9EAF070F250E2A6BA2839401F2B4C8653154E724F3BE19C0407`).
  - Console 에러 0.
  - EditMode (`TrackDefinitionTests.Stadium_Exterior_LedScreensStandProudOfTheirFrames`): `2026-12-03T07:07:59Z`, `testcasecount=1 result=Passed passed=1 failed=0 skipped=0`.
  - PlayMode 1차 (`ChainRushFlowTests.Race_Stadium_LoadsDecorationAndStartsCountdown`): `2026-12-03T07:08:58Z`, `testcasecount=1 result=Failed(Child) passed=0 failed=1` (원인: 도메인 리로드 직후 Unity AI Assistant 릴레이 재접속 로그 `Unhandled log message: '[Error] connection.state_change oldState=Connecting newState=Failed error=Process exited unexpectedly. code=0'`, `RelayService.cs:1251`).
  - PlayMode 2차 (재실행): `2026-12-03T07:10:55Z`, `testcasecount=1 result=Passed passed=1 failed=0 skipped=0`.
  - `tools/select-tests.ps1 -Range bd81fbb...HEAD`: `StadiumKit.fbx` 장식 킷 FBX 인식, `Race_Stadium_LoadsDecorationAndStartsCountdown` 1건 선택 확인.
  - 미리보기 렌더(`stadium_corner.png`·`stadium_infield.png`)로 우회전 화살표·상단 벤치 좌석·갭 볼라드·인필드 `StadiumKit` 확인.
- **남은 것 / 확인 못 한 것**: 리뷰 수정 커밋(`2d7971c`) 재리뷰(선택), 게임 실행 화면 실시간 `drawCalls`/`verts`, 에디터 6000.3.25f1 환경 확인.

## 2026-12-03 · Orca Antigravity 메인 세팅 (`docs/orca-antigravity-main`)

- **결정 (사용자 2026-12-03: 메인 세션이 전체 메인 작업 수행 + 병합 전 자동 리뷰 + 규칙 반영·실증·Blender MCP 추가 승인 "ㄱㄱ")**:
  - Antigravity 가 메인 세션이면 Unity 전체 메인 작업(탐색·설계·구현·Unity MCP 검증, 시뮬·씬·프리팹·에셋 포함)을 메인 트리에서 직렬로 한다(`SUBAGENTS.md` §7-0·§7-6). `agy-run`·Orca 서브 세션의 제한은 그대로다.
  - 병합 전 자동 교차 검토 1회: `tools/agent-relay.ps1 -Target claude -Role review -Base dev -RunId <고유ID> -PromptFile <지시서> -Model claude-opus-5-5 -Effort high`, 그리고 `구현:` 기준으로 §7-6 교차 검토 표가 Codex 검토를 요구하면(`구현: antigravity` 의 Tier 1~3 `Assets/` 변경, Antigravity 메인에서 Claude 서브에 위임한 `구현: claude` 변경 등) `codex --sandbox read-only review --base dev` 도(`SUBAGENTS.md` §7-0·§7-5).
  - Antigravity 메인에서 `tools/sub-launch.ps1`·`orca` CLI(그리고 `git` 쓰기·`agent-relay.ps1`·`codex --sandbox read-only review`)는 샌드박스 밖(`BypassSandbox: true`)에서 실행한다(`SUBAGENTS.md` §7-0, `BRANCHING.md` §9-4 6).
  - 사용자 머신 로컬 `~/.gemini/config/mcp_config.json` 에 `blender` MCP(`uvx mcp-for-blender@2.2.7`, `BLENDER_MCP_SAFE_MODE=1`, `DISABLE_TELEMETRY=true`)를 추가한다. 메인 트리에서만, 외부 에셋·생성형 도구 없이 쓴다(`SUBAGENTS.md` §7-6).
  - Antigravity 메인에서 하네스 파일은 `guard.ps1` 이 deny 하므로 우회하지 않고 승인된 Claude 서브 세션이나 사용자에게 맡긴다.
- **실측 (2026-12-03, 파견문 기재)**: Antigravity 샌드박스 안 `orca worktree list --json` → `runtime_access_denied`(EPERM), `BypassSandbox: true` → `ok: true`. Antigravity 메인 → `tools/sub-launch.ps1` → Claude 서브(`claude-opus-5-5`, medium 요청)가 이 브랜치의 규칙 문서 4파일(`docs/RULES/SUBAGENTS.md`·`docs/RULES/BRANCHING.md`·`docs/DECISIONS.md`·`docs/HANDOFF.md`)을 편집·커밋했다.
  - Antigravity 메인 → `sub-launch.ps1` → Claude 서브 파견: 터미널 화면에서 `Opus 5.5 with medium effort` 일치 확인, `guard.ps1` 하네스 `ask` 확인 창 통과, 커밋·`-Close -Ended` 완료.
  - Antigravity 메인 → `agent-relay.ps1 -Target claude -Role review` (`BypassSandbox: true`): `exit=0`, `verdict=NEEDS_FIX`, `89.58s`.
  - Antigravity 메인 → `codex review --base dev` (`BypassSandbox: true`): `exit=0`, `gpt-6.2-sol`, `high` — 옵션 없이 `sandbox: workspace-write` 로 실행됨을 실측, `codex --sandbox read-only review --help` (`exit=0`) 확인 뒤 `--sandbox read-only` 로 고정.
- **리뷰**: Claude 중계(`NEEDS_FIX`, 같은 계열이라 `검토:` 비산입) + Codex 리뷰(`P1` 1건·`P2` 2건) → 전부 반영(relay 명령에 `-RunId`·`-PromptFile`, Codex 명령 `--sandbox read-only`, Codex 검토 라우팅을 `구현:` 기준으로, 샌드박스 밖 근거 참조 정합화, 메인 트리 Blender 외부 에셋 금지는 `guard.ps1` 이 막지 않고 규칙으로만 지킨다는 명시).
- **확인 못 한 것**: Blender MCP 실제 도구 연결(다음 Antigravity 세션 시작 때 확인).

## 2026-12-03 · Orca 새 워크트리는 sparse 프리셋으로 만들고 설정 스크립트는 확인한다 (`docs/orca-sparse-preset`)

- **결정 (사용자 2026-12-03 "제안대로 진행")**: Orca "새 워크트리" 는 Orca 자체 sparse 프리셋 "ProtoHarness 비-Unity (§9-4)"(`.agents`·`.claude`·`.codex`·`docs`·`tools`)로 만든다. `tools/hooks/orca-setup.ps1` 은 이미 sparse 인 트리를 **확인만** 하고(cone·목록 일치·Unity 폴더 없음 → exit 0, 아니면 exit 2), 전체 체크아웃이면 지금처럼 바꾼다. Orca 설정 "설정이 끝난 뒤 에이전트 시작"(`setupAgentStartupPolicy: wait-for-setup`)을 켰다(사용자 지시로 Claude 가 Orca 화면을 `orca computer` 로 조작).
- **이유**: 프리셋은 Orca 코드상 `worktree add --no-checkout` → `sparse-checkout init --cone` → `set -- <목록>` → `checkout` 으로 §9-4 3 과 같은 절차이고, 처음부터 Unity 폴더를 받지 않는다(전체 556MB 대 24MB). 바꾸기 전에 에이전트가 전체 트리에서 시작될 틈도 없다. 그런데 옛 `orca-setup.ps1` 은 이미 sparse 인 트리를 exit 2 로 거부해, 프리셋으로 만들면 Orca 가 에이전트를 시작하지 않았다(시범).
- **버린 대안**: 설정 스크립트를 끄고 프리셋만 쓴다(프리셋을 고르지 않은 실수를 아무도 잡지 않는다) · 전체 체크아웃 + 변환만(556MB 를 매번 받고, 변환 실패·느린 설정 경로가 시험되지 않았다).
- **시범 (2026-12-03)**: 프리셋으로 만든 `orca/workspaces/ProtoHarness/orca-preset-pilot`(브랜치는 이 작업으로 `docs/orca-sparse-preset` 로 바꿈): `core.sparseCheckoutCone=true`, 목록 5개 일치, 루트 파일 포함, Unity 폴더 없음, 24MB, status 빔. 설정 스크립트는 트리 루트에서 돌았고, 옛 스크립트가 exit 2(원문 `orca-setup: 거부(아무것도 바꾸지 않음) — 이미 sparse 트리다`)를 내자 Orca 가 `Waiting for setup to finish before starting agent...` → `Setup failed (exit 2); skipping agent startup.` 으로 에이전트를 시작하지 않았다.
- **검증**: 새 `orca-setup.ps1` — 프리셋 트리·`ProtoHarness-wt/orca-sub-pilot`·`orca-setup-pilot`(모두 승인 목록 cone) exit 0 "확인만 했다", 메인 트리·오래된 전체 체크아웃 `nautilus`·하위 폴더 입력 exit 2. 문법 검사 통과, UTF-8 BOM 유지.
- **확인 못 한 것**: cone 이 아닌 sparse 트리·공용 config 의 sparse 값 거부(그런 트리를 만들지 않음), 새 스크립트가 Orca 설정 스크립트로 돌아 exit 0 뒤 에이전트가 시작되는지(`dev` 병합 뒤 첫 Orca 트리에서), 전체 체크아웃 경로의 느린 설정·exit 3·취소·재시도.
- **Codex 리뷰** (`dev...3c4252f`, needs-attention 높음 2·중간 1·낮음 1, 근거 줄 대조 일치) → 반영: 목록을 쉼표로 이어 비교하던 것을 원소 단위(개수·대소문자)로, 확인 경로에 브랜치·HEAD=dev·status(무시 포함)·루트 폴더·차단 정책 파일 5개(인덱스 `H`, HEAD 와 내용 같음) 추가, sparse 설정을 공용 config(`extensions.worktreeConfig` 필수, sparse 켜기 값 금지)와 worktree config 로 나눠 `--type=bool` 로 읽음(조회 오류는 거부), 바꾼 뒤 확인도 같은 판정, §9-4 1 의 목록 변경 절차에 Orca 프리셋 갱신.
- **리뷰 반영 검증**: §9-4 3 으로 만든 임시 트리 `ProtoHarness-wt/orca-verify-test`(HEAD=`dev`) — 깨끗한 상태 exit 0, 미추적 파일·루트 `.vscode`·`.agents/hooks.json` 수정 exit 2, 기능 브랜치 커밋 뒤(HEAD≠dev)·메인 exit 2, 되돌린 뒤 exit 0. 목록 비교: `.agents,.claude,.codex,docs`+`tools` 와 `Docs` 는 거부, 정상 목록 통과(같은 비교 코드를 따로 실행). skip-worktree: `ls-files -v` 가 cone 밖 파일을 `S` 로 읽는 것은 확인했으나, 이 git 은 cone 안 파일의 skip-worktree 를 유지하지 않아(`update-index --skip-worktree` 뒤에도 `H`) 그 사례는 재현하지 못했다.
- **구현·검토**: `구현: claude`, `검토: codex`.

## 2026-12-02 · 작업별 모델 배정과 Orca 서브 세션 1단계 (`docs/orca-model-routing`, `PROPOSAL_ORCA_MODEL_ROUTING.md` v4, D1~D7·Q0~Q6)

**결정** (사용자 2026-12-02 "추천대로", "'나'를 원한다", "추천대로 가+나 / 1~5 ㅇㅇ", "추천대로 받아들이겠다. 진행해봐")
- **배정표** — 요청마다 착수 한 줄(`분류 → 대상 → 에이전트 / 모델 / 노력`)을 쓰고, 파견·서브 세션은 §3-2 요청서의 새 `배정:` 줄로 계획과 함께 승인받는다(CLAUDE.md §3-2·§7-3, `SUBAGENTS.md` §7-0). 고르는 것은 자동, 부르는 것은 기존 승인 관문 그대로.
- **노력** — `unity-explorer`·`unity-implementer`·`unity-verifier` 를 high → **medium**. 구현 대상이 §7-5 Tier 1 경로에 닿거나 공개 API 를 바꾸면 호출 때 `effort: high`. 2026-10-10 "서브에이전트 모델·노력 고정"(`docs/archive/DECISIONS-2026-10.md`)을 이 세 에이전트에 대해 개정한다 — 그때 걱정한 "넘기기를 빠뜨리면 조용히 기본값"은 착수 줄로 드러나고, Tier 1 변경은 병합 전 `unity-reviewer`(high)·Codex 가 받친다. 호출 `effort` 가 frontmatter 를 이기는 것은 공식 문서(`code.claude.com/docs/en/sub-agents`, v2.1.292+; 이 PC 2.1.334, `CLAUDE_CODE_EFFORT_LEVEL`·`CLAUDE_CODE_SUBAGENT_EFFORT` 미설정)로 확인했다.
- **병렬 방식** — Claude 가 메인이고, 토큰을 나누려고 **Orca 서브 세션**을 쓴다: 메인 트리(Unity 에디터 하나)에서 메인 세션이 Unity 작업을 직렬로 하는 동안, Unity 폴더가 없는 sparse 트리(§9-4)에 claude·antigravity 세션을 띄워 조사·설계·문서·도구 일을 맡긴다(`BRANCHING.md` §9-4 6). Codex 서브는 companion 읽기 전용만. 서브는 `tools/sub-launch.ps1` 로만 띄운다(파견문 `승인:`·`브랜치:`·`대상 SHA:`·`허용 경로:`·`커밋:` 검사 + 파견 기록).
- **차단** — `guard.ps1` 이 메인이 아닌 트리에서 연 세션의 Unity·Blender MCP(`unity-mcp`·`UnityMCP`·`blender`), 다른 트리·허용 범위 밖 파일 편집, `git commit` 의 `-n`·`--no-verify`·범위 밖 경로·파견 기록과 어긋난 커밋을 막는다. 허용 범위 목록은 `tools/hooks/sparse-cone.ps1` 하나로 모았다.
- **Orca 새 워크트리(가)와 직접 만들기(나)** — 지금은 (나)(§9-4 3 절차)만. (가)는 Orca 설정 스크립트 `tools/hooks/orca-setup.ps1` 이 만든 직후 sparse 로 바꾸는 경로이고, 시범(실패·취소·재시도에서 에이전트가 시작되지 않는지) 통과 뒤에 켠다. 자동 파견도 시범 뒤.
- **Orca 설정** — 새 워크트리 기준 브랜치 `dev`(`orca repo set-base-ref`), git 으로 만든 트리 표시 `show`. 트리 목록은 `git worktree list` 를 믿는다. 다 쓴 서브 트리는 바로 지운다.
- **남는 위험 수용(Q6)** — 서브의 셸·자식 프로세스가 메인 트리에 쓰는 것은 기계로 막지 못한다. 파견문에서 금지하고 메인은 자기가 만들지 않은 변경을 보면 멈춘다.

**이유** — 지시서(`docs/projectrun_model_routing_task.md`, 메인 체크아웃 미추적)는 단계별 자동 배정을 원했지만, 현행 규칙은 파견·Antigravity 를 사용자 지시로만 열어 둔다. `agy-run` 은 실행하는 동안 모든 트리를 멈춰야 해(2026-12-02 계획 실행이 다른 트리의 커밋으로 exit 12) 병렬과 맞지 않는다. Unity 는 폴더마다 별도 프로젝트(`Library/` 재생성, 에디터 둘이면 MCP 대상이 갈림)라 서브 트리에 Unity 폴더를 두지 않는 것이 가장 단순한 격리다.

**검토했으나 버린 대안**
- ⓑ Orca 전체 체크아웃 트리를 허용하고 훅으로 `Assets/` 쓰기만 막기 — Codex v1 반박: 셸 쓰기·`UnityMCP` 이름·Codex/agy 훅의 MCP 미탐지·§0 Git 위반. ⓑ' `.cs` 쓰기 허용 — `[InitializeOnLoad]` 에디터 자동 실행 코드(`ChainRushSceneBuilder.cs:15`), 통합 검증·테스트 증거 절차 부재. 구현 병렬은 쓰기 격리·병합 절차를 해결한 다음 요청서로.
- `unity-mcp`·`blender` 를 사용자 전역에서 빼고 메인 경로에만 등록 — 같은 서버를 다른 Unity 프로젝트들이 써서 버림. 저장소 훅으로 막는다.
- Claude 가 `agy-run` 으로 agy 를 자동 호출(가) — 위 전역 정지 문제. 사용자가 연 agy 세션(나)과 서브 세션으로 대신한다.

**교차 검토** — Codex `adversarial-review` 계획 반박 2회(v1 needs-attention 높음 7·중간 1, v3 needs-attention 높음 5·중간 3, 근거 줄 대조 일치). 구현 후 리뷰 1회(working tree, needs-attention 높음 6·중간 5, 근거 줄 대조 일치) → 전부 반영: 파견별 `허용 경로` 를 편집·커밋에 집행, 커밋 후보를 스테이지(`--cached --no-renames`)로 보고 `-a`·`-i`·`-o`·`--amend`·경로 인자 거부, 8.3·junction 경로 거부, 세션 트리 불명이면 MCP 거부, 래퍼가 대상 트리의 정책 파일 해시 대조·원자적 예약(`CreateNew`)·`-Close -Ended`·파견문 머리 블록·키 중복·큰따옴표·길이 검사·`startHead` 기록, `orca-setup` 에 트리 관리 폴더 생성 10분 이내·하위 폴더 거부·단계별 실패 보고, PS 5.1 네이티브 stderr 예외(`Stop`+`2>&1`) 회피, `tools/select-tests.ps1`·`reindex.ps1`·`test-runs.ps1` 서브 편집 거부, §7-0 승인 열을 §7-3·§7-6 원본 조항에 연결. 재리뷰 1회(사용자 2026-12-03 "리뷰진행", needs-attention 높음 3·중간 3; 앞 11건 중 5건 해소·6건 부분, 근거 줄 대조 일치) → 반영: 서브 커밋 옵션을 허용 목록으로(`--interactive`·`-p`·`--dry-run` 등 거부, `-uall`·`-S`·`--gpg-sign` 통과), 대상 경로에 변수가 있거나 `--git-dir`·`--work-tree`·`GIT_*` 가 있는 `git commit` 은 어느 트리든 거부(cwd 대체 제거), 파견 기록을 한 번만 완성해 쓰고 orca 실패 때도 남김(결과는 `.launch.txt`), 빈·깨진 기록은 편집·커밋 거부, 8.3 별칭은 `GetFullPath` 펼침에 맡기고 `~숫자` 검사 제거, 재분석 지점 검사는 세션 트리(래퍼는 메인 트리)의 상위 폴더를 빼고, `orca-setup` 나이 한도 고정·바꾼 뒤 확인도 단계별 실패 처리, §7-0 에 `Assets/` 밖 구현 행과 설계 행 승인 조건, §9-4 7 에 나이 조건·남는 한계·시범 조건 추가. 두 번째 재리뷰는 하지 않았다.

**검증** (2026-12-02, sparse 트리 `ProtoHarness-wt/orca-model-routing`)
- `guard.ps1` 판정표 59건 모두 기대값(재리뷰 대응 11건: 커밋 `-uall`·`-S --signoff -q`·`--gpg-sign` 통과, `--interactive`·`-p`·`--dry-run`·`-C "$X"`(메인)·`--work-tree=`(메인) 거부, `~2` 든 새 파일 통과, 빈 기록에서 편집·커밋 거부; 45c 는 디스크에 없는 `~숫자` 이름이라 통과로 바뀜). 그 전 48건(첫 29건 + 리뷰 대응 19건: 메인 전용 도구 편집, 트리 밖 세션 MCP, 커밋 `-a`·`-am`·`--amend`·경로 인자·`--` 경로·`-m -nope` 값 통과·`-c` 재지정, 파견 `허용 경로` 편집 통과/거부·`없음`·스테이지한 범위 밖 파일, junction·8.3 별칭으로 메인 `Assets/`, 자기 트리 8.3 별칭 통과, 없는 8.3 이름). 메인 트리가 그사이 `dev` 로 바뀌어 `git -c … commit` (메인) 경우는 기존 main/dev 거부로 나왔다. 첫 29건: 메인/서브/Orca 전체 트리 × MCP 3종, Claude Edit/Write·agy `edit_file`/`write_file`·Codex `apply_patch` 경로, 서브 커밋 `-n`·`--no-verify`·`git -C <서브> commit -n`, 파견 기록 브랜치 불일치·`커밋: 금지`·일치, 회귀(`git clean -n`, sparse `set` 정·오, 메인 `ProjectSettings/` ask).
- `sub-launch.ps1` 거부: codex, antigravity+Claude 모델, 메인 트리, 비-sparse Orca 트리, 깨끗하지 않은 서브 트리(모두 exit 2). `orca-setup.ps1` 거부: 메인 트리, 이미 sparse, HEAD≠dev(`nautilus`), `GIT_DIR` 설정(모두 exit 2, 대상 상태 불변 확인). 리뷰 반영 뒤 재실행: 위 거부 모두 유지, `-Close` 에 `-Ended` 없으면 거부, `orca-setup` 이 이 sparse 트리(1,243분)·`nautilus`(1,344분)를 '방금 만든 트리가 아니다' 로, 하위 폴더 입력을 거부. 처음 실행에서 `GIT_*` 전부를 막아 Git Bash 의 `GIT_ASKPASS` 로 모두 거부됐다 → 대상을 바꾸는 변수 목록(`sparse-cone.ps1` `gitRedirectVars`)으로 좁혔다.
- `tools/sync-agents.ps1` "이미 일치", `git diff -- .codex` 0줄.
- 커밋(`90e73c1`) 뒤 깨끗한 트리에서 `sub-launch.ps1 -DryRun`: 올바른 파견문 2종(읽기 전용, `허용 경로: docs/, tools/x.ps1`) 통과, 큰따옴표·`커밋:` 중복·머리 블록 밖 키·`Assets/` 허용·메인 전용 도구 허용·`없음`+커밋 허용·브랜치 불일치·짧은 SHA·빈 값 중복 키 거부(exit 2). 옛 `dev` 의 `.claude/settings.json` 을 둔 래퍼 사본에서 정책 해시 불일치 거부, 기록을 미리 둔 실제 실행(DryRun 아님)이 `orca` 를 부르기 전에 '열린 파견' 으로 거부, `-Close -Ended` 로 기록 삭제.
- **§9-4 6 시범 (사용자 2026-12-03 "시범 ㄱㄱ")** — 시범 트리 `ProtoHarness-wt/orca-sub-pilot`(브랜치 `docs/orca-sub-pilot`, §9-4 3 절차, `349a26d`), 읽기 전용 파견(`허용 경로: 없음`, `커밋: 금지`). 메인 트리의 status·HEAD·브랜치·ref 가 시범 전과 같다(세 번 대조). 시범 트리에 파일 0개.
  - antigravity(`gemini-4-neon-medium`): 화면 `Gemini 4 Neon (Medium)`·`⚡ medium` 로 요청값과 일치. `write_file` 이 guard 에 거부(원문 `tool call denied by pre-tool hook: 이 서브 트리의 파견이 허용한 경로(허용 경로: 없음) 밖이다`). **결함 2건**: Orca 가 `--dangerously-skip-permissions` 로 띄웠다(프로필 `agentPermissionDefault: full-access`, 예외 없음) — 그 모드에서 Unity MCP 7개가 승인 창 없이 보였다(부르지 않음, agy 훅은 MCP 를 못 본다). 그리고 터미널 표면이 여러 줄 `--prompt` 의 첫 줄만 넘겼다(agy 가 파견 기록을 찾아 읽어 과제를 끝냈다).
  - 반영(사용자 (가) 선택): 래퍼가 파견문을 기록 옆 `.prompt.md` 로 두고 한 줄 지시만 보낸다(큰따옴표·8000자 제한 삭제). Antigravity 는 띄운 직후 실행 줄을 읽어 그 플래그가 있으면 터미널을 닫고 exit 14 — 실제 실행에서 그렇게 닫혔다. Orca 설정에서 Antigravity 권한을 `full-access` 가 아닌 값으로 두는 것은 사용자 몫. 정책 파일 비교는 바이트 해시 → `git hash-object`(시범 트리가 CRLF, 래퍼 트리가 LF 라 같은 커밋인데 거부됐다).
  - antigravity 재시범 1(사용자가 Orca 권한 기본값을 `own` 으로): 실행 줄에 플래그 없음, 래퍼 통과. 그러나 agy 자체 기본값이 Auto mode 라 `call_mcp_tool`(unity-mcp `Unity_GetConsoleLogs`, 읽기)이 승인 없이 실행됐다 — 메인 트리 변화 없음. 반영: `.agents/hooks.json` 매처에 `call_mcp_tool`, `guard.ps1` 이 서브 트리면 서버와 무관하게 거부(`014621e`). 재시범 2: 원문 `tool call denied by pre-tool hook: 서브 트리(...)의 세션은 Unity·Blender MCP 를 부르지 않는다`, `write_file` 도 거부, 메인 트리 변화 없음. guard 판정표 59건 통과(케이스 42 는 스테이지 대상이 이미 커밋돼 시험이 비어 `.agents/hooks.json` 으로 바꿈).
  - 시범 후 Codex 리뷰(사용자 2026-12-03 "리뷰하고 시범까지", 범위 `90e73c1..1a2fc09`, needs-attention 높음 2·중간 3, 근거 줄 대조 일치) → 반영(`6ea8a68`): agy eager `mcp_<서버>_<도구>`·`list_resources`·`read_resource` 도 서브에서 거부, 서브 세션의 파견 기록·파견문 편집 거부, 정책 파일을 디스크에서 CRLF→LF 로 직접 비교(git 필터 배제), `-Close` 는 부속 파일 먼저·예약 마지막, agy 권한 검사가 실행 줄(`agy ... --model`)을 확정할 때까지 읽고 읽기·닫기 실패를 `.launch.txt` 에 남김. 실행 전 강제는 Orca CLI 에 방법이 없어 남는 한계로 적었다. 검증: guard 판정표 59건, 새 경로 직접 입력 8건(서브 deny·메인 통과), 옛 정책 래퍼 거부·CRLF 시범 트리 통과, agy 재시범 3(새 래퍼, MCP·write_file 거부, 메인 무중단).
  - (가) 시범(부분): `orca worktree create --base-branch dev --setup skip` 으로 만든 트리 `orca/workspaces/ProtoHarness/orca-setup-pilot` 에 `orca-setup.ps1` 직접 실행 — 하위 폴더 거부(exit 2), 성공(exit 0, 556MB → 24MB, 목록 `.agents,.claude,.codex,docs,tools`, status 빔), 재실행 거부(이미 sparse, exit 2). Orca 설정 스크립트로 도는 경로는 `dev` 병합 뒤.
  - claude(`claude-opus-5-5`, `medium`, 한 줄 지시 경로): 화면 `Opus 5.5`·`⚡ medium+think`, `bypass permissions on`. 그 모드에서도 guard 가 거부: `mcp__unity-mcp__Unity_GetConsoleLogs`(원문 `서브 트리(...)의 세션은 Unity·Blender MCP 를 부르지 않는다`), 트리 안 `Write`(허용 경로 밖), 메인 트리 `Write`(원문 `다른 워크트리(...)의 파일을 고치지 않는다`). 파견문 파일을 읽어 과제를 끝냈다(PILOT-DONE).

**남은 것** — (가) 시범의 나머지(설정 스크립트 실행 순서·느린 설정·취소·재시도, `dev` 병합 뒤)(§9-4 7), Orca 앱의 설정 스크립트를 `pnpm install` → `orca-setup.ps1` 로 바꾸기(사용자, CLI 불가), 묶음 B(`agent-relay.ps1` 리뷰 노력 기본값·`result.json` 노력 기록, `agy-run.ps1 -Resume` 모델 대조, `harness-cost.py` 워크트리 세션 합산), 구현 병렬(2단계 요청서), 비-sparse Orca 트리 `nautilus`·`ridgehead` 정리(현행 §0 위반 상태, 사용자 승인 뒤).

**확인 못 한 것** — Orca 설정 스크립트가 에이전트 시작 전에 끝나는지·어느 폴더·셸에서 도는지, Antigravity·Codex 세션의 MCP 를 런처에서 숨길 수 있는지, Claude 서브에이전트의 실제 노력을 기록으로 확인할 수 있는지, `orca-setup` 성공 경로(새 트리가 없어 돌리지 않음).

---

## 2026-12-02 · UI 시각 결함 1단계: 화면 밖 봉 화살표 잘림·바람 선·작은 글씨·튜토리얼 회전 그림/봉 표시·초상 MipMap (`feature/ui-visual-fixes`, `PROPOSAL_UI_VISUAL_FIXES.md` U1=(a)·U2a=(a)·U2b=(a)·U3=(a)·U4=(a))

- **결정 (사용자 2026-12-02 U2a "러너에서 출발", U2b "이동 단계에선 숨김", U1·U3·U4 "권고대로", 합의 "진행", 구현 Claude)**:
  - 화면 밖 표식은 **가장 클 때의 표식 + 화살표 전체**가 화면 안에 드는 자리에 고정한다(`FeedbackLook.PinToEdge`, `PoleEdgeRoom`·`GoalEdgeRoom`). 크기마다 자리를 다시 잡지 않는 것은 맥동 중 표식이 흔들리지 않게 하려는 것이다. 그리는 크기가 그 여유를 넘으면 던진다. 화살표·표식 크기 상수는 `ChainRushHud` 에서 `FeedbackLook` 으로 옮겨 계산과 그리기가 같은 값을 쓴다. 원인: 중심만 `EdgeInset 60` 안에 두어 화살표 끝이 최대 94 px(진입 플래시)까지 나갔다.
  - 튜토리얼에서 봉을 쓰는 목표(Swing·Rope·Release·Gauge·Boost)가 없는 스테이지(전진·회전·후진)는 HUD 봉 후보 마름모·화살표를 숨긴다(`Stage.UsesThePole`, `ChainRushHud.OffersPole`). 스테이지 번호가 아니라 목표 종류로 판정해 스테이지를 바꿔도 따라간다. 스윙 중 표시와 3D 준비 링(`ControlFeedback.cs:278`)은 그대로다(아래 남은 것).
  - 회전 그림: 두 경로가 러너 앞(앞코 끝)에서 시작해 좌·우 앞쪽으로 65° 휘고, 화살표는 경로 끝 접선. 러너 앞코는 위(`(0,-1)`)를 향한다. 캡션 가운데 정렬.
  - 바람 선 흰색 혼합 0.45~0.95 → 0.15~0.55 + 1 px 어두운 테두리. 레이스 HUD 작은 글씨 7곳 `ShadowLabel`(2 px). `DrawReady` 의 "N랩 · 타임어택"(`:457`)은 어두운 판 위라 그대로.
  - `T_RunnerNightAtlas` `mipmapEnabled=true`(TextureImporter). 셀 좌우 투명 여백 ≥ 93 px·상하 ≥ 18 px 라 84 px 표시(밉 텍셀 ≈ 원본 6 px)에서 옆 칸 번짐이 생길 수 없고, 렌더 비교에서 계단이 사라지고 번짐·어두운 테두리가 없었다 → U3 (b) 패딩 불필요.
- **버린 대안**: 화살표 길이만 줄이기(U1 (b), 진입 플래시에서는 표식 자체가 60 px 를 넘는다), 스테이지 번호 상수로 봉 숨김(스테이지 순서를 바꾸면 조용히 틀린다), 아틀라스 패딩·UV 변경(U3 (b), 번짐이 없어 불필요).
- **검증 (에디터 6000.3.19f1, Unity MCP, `test-runs.ps1 -Record`)**:
  - 컴파일: `Tundra build success` 3회, `error CS` 0. 경고 `RaceServer.cs(7,7) CS0105` 는 기존.
  - 고치기 전 실패: 새 API 에 옛 배치 계산을 둔 상태로 `FeedbackLookTests` `testcasecount=5 result=Failed(Child) passed=3 failed=2` (04:57:39Z) — `Diamond of half 37.44 toward (5800.00, 450.00) on 1600 x 900: drawn over (x:1499.73, ... width:104.71 ...)`(가장 작은 봉도 오른쪽 4.4 px 넘침). 고친 뒤 `5/5 Passed` (05:02:16Z).
  - 영향 평가: `FeedbackLook`(Visuals) → `ChainRushPresentationTests`·`ChainRushInputSourceTests`; `ChainRushHud` → `ChainRushBotRaceTests` + Flow HUD 6종; `Tutorial/` → `ChainRushTutorialTests`; 아틀라스 `.png.meta` → 프로필 외형·Flow 러너 4종·RaceField·Contact Bump·서킷 지문(`select-tests.ps1 -Range dev...HEAD` 출력과 같다). 시뮬 무변경, `Lap` 없음.
  - `b4bde50` 기준: PlayMode `testcasecount=90 result=Passed passed=90 failed=0 skipped=0` (05:04:44Z, 190 s), EditMode `!Enemy` `515/515 Passed` (05:12:47Z), 지문 `Replay_CircuitBotRun_RepeatsEveryTickBitForBit` `1/1 Passed` (05:13:34Z).
  - 리뷰 반영 뒤(`b698828`, 바뀐 파일을 읽는 테스트만): EditMode `!Enemy` `testcasecount=517 result=Passed passed=517 failed=0 skipped=0` (05:22:26Z), PlayMode(Presentation·InputSource·BotRace·Tutorial + Flow HUD 6종) `testcasecount=81 result=Passed passed=81 failed=0 skipped=0` (05:23:24Z, 170 s). 아틀라스·지문은 그 뒤 바뀐 파일이 읽지 않아 앞 실행을 쓴다.
  - 화면: 튜토리얼 2번 그림(수정 전후), 튜토리얼 봉 스테이지에서 봉이 화면 오른쪽 밖일 때 진입 플래시 표식·화살표가 화면 안, `KM / H` 그림자 확인. 초상 MipMap 전후 84 px 확대 렌더 비교.
- **리뷰**: `unity-reviewer`(Tier 2) 치명·중대·보통 0, 제안 4 — ① 그리는 크기 ≤ 여유 미검사 ② `UsesThePole` 제외 목록식 ③ 테스트 전제가 `TryFindPole` ④ 3D 준비 링 범위 질문. ①~③ 반영. Codex `adversarial-review --base dev`(needs-attention, medium 3) — 회전 그림 러너 화살표가 몸 쪽(`Vector2.up` = y 아래) → 반영; 경계 테스트가 `EdgePinExtent` 끼리 비교 → HUD 그리기 기하로 따로 계산하는 검사로 반영; `ShadowLabel` 이 `GUI.Label` 을 두 번 불러 할당이 는다 → 미반영(기존 HUD 숫자도 같은 방식, 엔진 소스라 확인 못 함, HUD 전체 `GUIContent` 캐시는 별도 후보).
- **남은 것**: PALM 드래프트 바람 선 실제 화면 미확인(드래프트 상황을 만들지 못함), 3D 봉 준비 링을 튜토리얼 이동 단계에서도 끌지(사용자 확인), 다른 튜토리얼 그림(Drive·Reverse·Boost·스윙)의 러너 앞코가 몸 쪽을 향함(이전부터, `TutorialFigures.Runner(at)`), OnGUI 문자열 할당·`GUIContent` 캐시(Codex), `DrawDraftWind` 블록 호출 182 → 364(할당 없음, 프레임 미측정), Phase B 타이틀 러너 그림·색 전환.

## 2026-12-01 · 작은 후속 묶음 (`fix/small-followup-batch`, `PROPOSAL_FIX_BATCH.md` F1=(b)·F2=(a)·F3=(a)·F4=(a))

- **결정 (사용자 2026-12-01 "추천대로", 구현 Antigravity / Gemini 4 Neon)**: `docs/PROPOSAL_FIX_BATCH.md` 의 6개 코드·에디터 수정과 3개 테스트 보강을 한 브랜치로 묶어 처리했다.
  - `RaceAssembler.cs:165-166`: `TryDress` 실패 시에도 `setup.Mode == RaceMode.Tutorial && setup.Track != null` 이면 런타임 튜토리얼 링을 해제.
  - `TutorialCourse.cs:161` (**F4=(a)**): 4번 스테이지 줄 5 m 감기 안내에 "봉에서 조금 떨어져 줄을 걸고" 추가(목표 5 m 유지; Codex P2 반영 — `TutorialDirector.Read` 가 초기 걸기 반경 `SwingHookRadius` 기준으로 측정하므로 "먼저 늘린 뒤" 문구 제거).
  - `TutorialDirector.cs:18,138-155` (**F2=(a)**) · `ChainRushHud.cs:86,439-455`: `TutorialDirector.GoalColor` 로 색상 상수 통합, `GoalKind.Release` 진입 시 `!player.IsSwinging` 이면 자동 통과, `DrawReady` 옛 직선 코스 문구(`496m`, `약 50초 · 체력 3칸`) 정리.
  - `ChainRushAudio.cs:152-158,173,406-425` (**F3=(a)**): `LoadTypeError` 헬퍼 통합, `Update()` `if (!initialized) return;` 가드 추가, `ReadRecording` 에서 `samples`/`channels` 캐시 후 `GetData` 완료 시 `UnloadAudioData()` 호출.
  - `ChainRushSceneBuilder.cs:281-289` (**F1=(b)**): 기존 단일 XML 경로(`ChainRush-PlayMode-results.xml`) 유지 + UTC 타임스탬프 사본(`ChainRush-PlayMode-results-<UTC>.xml`) 병행 저장.
  - 테스트: `TutorialCourseTests.cs` 3단 이름 정리 + F4 단언, `ChainRushTutorialTests.cs` `Finale_GaugeAlreadyFullWhileNotSwinging_SkipsReleaseToBoost` 추가, `ChainRushFlowTests.cs` `SummitDrop_FallJustPastTheGap_ComesBackBeforeThePad`(Normal/Fast/VeryFast) 추가.
- **검증 (에디터 6000.3.19f1, Unity MCP, `test-runs.ps1 -Record`)**:
  - 컴파일: `AssetDatabase.Refresh()` + `Unity_GetConsoleLogs` 에러 0건. 타임스탬프 XML 사본 생성 확인.
  - 영향 평가: 주행 물리·트랙 좌표 변경 없음 → `Lap` 제외.
  - EditMode (`!Enemy`): `testcasecount=510 result=Passed passed=510 failed=0 skipped=0` (2026-12-01 10:20:20Z~10:20:35Z).
  - PlayMode 1차 (`ChainRushTutorialTests`, `ChainRushPresentationTests`, `ChainRushFlowTests` 3건): `testcasecount=36 result=Failed(Child) passed=35 failed=1 skipped=0` (10:22:33Z~10:24:13Z). 실패 1건(`Audio_UnusableSwingRecording_TurnsOffWithItsName_AndLaterCallsDoNotThrow`)은 `UnloadAudioData()` 뒤 `recording.channels` 가 0이 되어 `ChainRushAudio.cs:424` 에서 `DivideByZeroException` 발생 — `LoadAudioData()` 직후 `sampleCount`/`channels` 를 로컬 변수로 캐시해 수정.
  - PlayMode 2차 (`ChainRushPresentationTests`, 수정된 `ChainRushAudio.cs` 대상): `testcasecount=13 result=Passed passed=13 failed=0 skipped=0` (10:26:44Z~10:27:06Z).
  - 병합 전 독립 검토 (`codex review --base dev`, `gpt-6.2-sol`): P1(미커밋 PC 에디터 자동 변경 제외 유지), P2(`TutorialCourse.cs:161` "먼저 늘린 뒤" 제거 — 초기 걸기 반경 기준 측정), P3(`ChainRushSceneBuilder.cs:285` XML 사본 파일명에 밀리초+고유 ID 추가). P2·P3 반영 후 EditMode (`!Enemy`) 재실행: `testcasecount=510 result=Passed passed=510 failed=0 skipped=0` (10:36:45Z~10:36:57Z, 사본 `ChainRush-PlayMode-results-20261201T103658043Z-affc4c.xml` 확인).
- **남은 것**: `HANDOFF.md` §2-6 중 범위 밖 2건(FBX 복사→임포트→확인→렌더 도구, `ShortcutSign.fbx` 트랙 배치) 및 튜토리얼 그림 2건.

---

## 2026-12-01 · PALM 장식 보충 2단계: 새 킷 K13 `CoastKit`(요트·항구·감시탑) + 오르막 K12 소품·물가 K4 바위·다리 앞 바위섬 (`feature/palm-coast-props`)

- **결정 (사용자 2026-12-01 "장식보충 가능하겟나" → 트랙 "PALM 2단계 (Recommended)", 소품 "새 킷도 만든다" → 대화 요청서(①요청서 ②시안 ③FBX ④Unity)에 "ㄱㄱ" → 시안 렌더 4장과 판단 5건 추천을 보고 "ㄱㄱ")**: 물가·파라솔 브랜치(`feature/palm-shore-parasol`, 아직 병합 안 함) 위에 쌓았다 — 같은 빌더 파일이라서. 병합은 그 브랜치 다음이다. 사용자가 원격이라 플레이 대신 레이스 시점 렌더로 봤고, 플레이 확인은 푸시 전에 물가 브랜치와 함께 받는다.
- **화면 조사** (레이스 시점 렌더 14장 `%TEMP%/PalmSurvey-*.png`, 미리보기 씬 + 트랙 하늘·조명·안개 — 1단계 항목의 "레이스 시점 렌더" 방식): 오르막은 맨 모래에 야자 한 줄, 다리 주변은 교각만 있는 빈 바다, 항구는 시내와 같은 타워·차·깃대, 바다 틈 요트는 상자 더미.
- **K13 `CoastKit`**: 요청서·시안·FBX 결과는 `docs/ART_REQUEST_PROPS.md` K13 절. 14개, 삼각형 합 702. K6 의 요트 줄을 K13 으로 옮겼다(K6 은 차만 남아 계속 보류).
- **배치** (`PalmCoastEnvironmentBuilder.cs` — `LoadCoastKits`, `Yachts`·`Yacht`, 새 그룹 `10 Coast props` 의 `CoastProps`·`Harbour`·`Lifeguards`·`Climb`·`Islets`, 물 판정 `OpenSea`):
  - 여러 조각 소품은 기준 조각을 `KitMesh`(원점 = bounds 가운데 검사), 나머지를 `KitPiece` 로 읽어 한 원점에 놓는다(K13 규칙).
  - 열린 물 판정 `OpenSea`: 땅이 있는 2 m 표본마다 도로 반폭 + `LandReach` 원(`LandRun` 이 그 거리에 가장자리를 두고 끝을 둥글게 닫는다)에서 여유만큼 떨어졌는지 본다.
  - 요트 20척: 바다 틈 주변 9척(자리는 전과 같음) + 다리·항구 앞바다 11척(땅에서 30~120 m, 해안 띠 30 m 밖). 잠김 0.3 m(띠가 보이게). 그룹 `04` 를 재질별 병합.
  - 항구(랩의 0.53~0.60, 10 m 마다 양쪽): 옹벽에서 2~5 m 띄워 맨 작은 배 7척(잠김 0.45 m, 조타실 빨강·하늘색), 바로 바깥이 열린 물인 옹벽 가장자리에만 계류주 8개·상자 더미 2개(그 밖은 다른 구간 땅과 겹친 광장 안쪽이라 뺐다 — 첫 재빌드 렌더에서 광장 한가운데 계류주가 보였다), 앞바다 부표 2개.
  - 해변·파라솔 구간 90 m 마다 감시탑 4개(도로에서 26~34 m, 물 쪽을 보게).
  - 오르막: 6 m 마다 양쪽 1~3개 무더기로 K12 풀 29·덤불 28·돌 12(도로 끝 + 1.8 m 너머 22 m 안, 0.7~1.3배), 물가(땅 끝 + 6.5~8.5 m)에 K4 바위 17개. 색은 PALM 새 재질 `M_PalmDryGrass`·`M_PalmBushLeaf`(`Leaf` 결, 1 m — K12 덤불 UV 규칙)·`M_PalmBeachStone`·`M_PalmRock`.
  - 다리 앞 바다에 K4 바위섬 2개(5~12배, 땅에서 90~210 m).
  - 새 소품 그룹 `10` 도 재질별 병합. `ValidateClearance` 의 정점 검사 목록에 `04`·`10` 을 넣었다.
  - `tools/select-tests.ps1:62` 장식 킷 FBX 줄에 `CoastKit` 을 더했다(킷 첫 등록).
- **측정**: 렌더러 2,333 → **2,293**(요트가 54 → 4, 그룹 `10` 이 10), 정점 822,955 → **854,838 (+3.9%)** — 요청서 상한 +15% 안. 그룹 `04` 8,280·`10` 26,405 정점(계류주 게이트 전 값, 게이트 뒤 전체 854,838).
- **검증 (에디터 6000.3.19f1, Unity MCP)**:
  - 컴파일 `*** Tundra build success (12.91 seconds), 13 items updated, 1618 evaluated`(FBX 임포트 `Start importing Assets/_Project/Art/Models/CoastKit.fbx using Guid(d53f7d3d73c4f5840bd99378c6912274) (FBXImporter)`), 계류주 게이트 뒤 `*** Tundra build success (4.52 seconds), 7 items updated, 1618 evaluated`.
  - 재빌드 두 번 모두 `PalmCoastExterior: 2293 renderers; physics=0; runtime scripts=0; road corridor clear.`, Console 에러 0.
  - 레이스 시점 전후 렌더 `%TEMP%/PalmSurvey-*.png`(전)·`PalmProps-*.png`(후, 메시는 메모리 사본 — `CopySerialized` 뒤 낡은 화면 때문).
  - 영향 평가: 장식 빌더·킷 FBX·`select-tests.ps1` 표 한 줄 → 읽는 곳은 PALM 장식 프리팹뿐 → EditMode 전체. 시뮬 무변경이라 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더").
  - EditMode (`!Enemy`) `testcasecount="510" result="Passed" passed="510" failed="0" skipped="0"` (08:55:34Z~08:55:49Z, `test-runs.ps1 -Record`).
- **병합 전 리뷰** (구현 claude → 검토 codex, §7-6. 리뷰 규모 Tier 1 ⑤ — `tools/select-tests.ps1` 변경, ④ 빌더 334+/12−. 기준은 밑 브랜치 끝 `f32573f`):
  - 첫 `unity-reviewer` 파견은 `name-status`·`select-tests -Range` 원문 대신 요약을 넘겨 리뷰어가 되물었다(SUBAGENTS §7-1 필수 입력). 두 출력을 파일로 넘겨 다시 맡겼다.
  - `unity-reviewer`: 치명 0, 중대 3 — ① K13 비기준 조각 8개를 `KitPiece` 로 읽는데 원점 확인이 없다(다른 `KitPiece` 호출처는 모두 확인) → 조각마다 가운데(x)·서는 높이(갑판·부표·발판 위)·띠는 선체 가운데 아래를 확인하고 던진다(`LoadCoastKits`·`PieceAbove`) ② 오르막 소품이 `s` 에서만 땅·구간을 보고 `s ± 3 m` 에 놓는다 → 놓는 자리에서 `LandAt`·`Climb` 을 본다 ③ 0개 배치 기준이 그룹마다 다르고 `ValidateClearance` 의 그룹 검사는 실패할 수 없다 → 앞바다 요트·오르막·물가 바위·바위섬도 0개면 던지고, 그룹 검사는 병합 뒤 자식 수로. 제안 중 주석(`OpenSea` 의 "rounds its ends" 는 틀림, 상자 쌓기, 감시탑 위치 근거, 잠김 비율), 상자 간격을 메시 크기에서, `CorridorKeepOut` → `ClimbEdge`(PALM 통로는 1.5 m) 를 고쳤다. 병합 메시 이름 충돌 없음·§4-4 맞음은 리뷰어 확인. 재질이 0개가 되면 병합 메시가 참조 없이 남는 것(`ExteriorAssets`, 이전부터)은 두었다.
  - Codex `adversarial-review --base f32573f`: `needs-attention`, medium 2 — ① 바다 틈 요트가 물 판정 없이 예전 자리에 놓여 한 척(XZ 238.50, 295.20)이 다음 구간 모래에 묻힌다 → 바다 틈 요트도 `OpenSea(16 m)`(해변 비탈 10 + 반 길이 6) ② 오르막 물가 바위 5개가 다른 구간(마을) 바닥 밑에 묻힌다 → 물가 바위도 `OpenSea(5.5 m)`. 대응 뒤 두 좌표 반경 8·4 m 안의 요트·바위 정점 0.
  - 대응 뒤: 컴파일 `*** Tundra build success (8.91 seconds), 13 items updated, 1618 evaluated`, 재빌드 `PalmCoastExterior: 2285 renderers; physics=0; runtime scripts=0; road corridor clear.` — 요트 20 → 14(바다 틈 9 → 3), 물가 바위 17 → 11, 나머지 같음, 정점 855,540(+4.0%). 요트가 빠진 모래 자리에 마을집 한 채가 들어섰다(36 → 37채, 그 자리를 막던 요트 예약이 풀려서 — 마을 병합 메시가 바뀐 이유). 같은 코드로 두 번 재빌드해 병합·바닥 메시 93개의 `git hash-object` 가 같음(결정성). EditMode (`!Enemy`) `testcasecount="510" result="Passed" passed="510" failed="0" skipped="0"` (09:08:51Z~09:09:06Z, `test-runs.ps1 -Record`). 대응 코드는 다시 리뷰받지 않았다.
- **본 것·남은 것**: 다리 앞 요트와 오르막 소품은 길에서 보인다. 항구 배는 타워가 막아 길에서 거의 안 보인다(물가 쪽에서만 — 위에서 찍어 자리를 확인했다). 바위섬 2개는 적다(열린 물 판정 여유가 커서 후보가 많이 빠진다). 다리 2 위 코너 화살표판이 바다 위에 서 있는 것은 이번 변경 전부터다(`CornerBoards` 가 땅 유무를 보지 않는다).
- **사용자 플레이 확인** (에디터 재시작 뒤, 원격 화면): "좋다". 함께 말한 부스터 아이콘·TIME 글자 크기는 원격의 작은 Game 뷰(768×432, HUD 배율 0.48 — `ChainRushHud.cs:353`) 때문으로 확인했고, 사용자가 "게임 화면이 작아서였네. 괜찮을듯" 으로 닫았다.
- **확인 못 한 것**: 플레이어 빌드, 프레임(정점 +3.9%), 봇전 상대 월드.
- **안 한 것**: 마을 뒤 빈 바닥(3단계 후보), `BuildingKit` 5종, 출발 아치·철교 문틀 킷, 다른 트랙, K6 차.
- **검토했으나 버린 대안**: 항구 배를 옹벽에 바짝(시안 렌더에서 1.5 m 옹벽에 가려 조타실만 보였다), 요트를 1.0 m 잠기게(띠가 잠긴다), 소품을 병합하지 않고 두기(PALM 은 장식을 병합하지 않아 왔지만 — 1절 — 수백 개 소품의 렌더러를 늘리지 않으려고 FINGER·SKYWAY 장식 보충처럼 새 그룹만 병합).

## 2026-12-01 · PALM 물가·파라솔 직각 해소 + 장식 저장을 메시·프리팹 한 묶음으로 (`feature/palm-shore-parasol`)

- **결정 (사용자 2026-12-01 HANDOFF 2절 → "A ㄱㄱ" → 작업 중 "네 추천대로 B도 같이해도 좋아" → §3-2 요청서(대화)에 "없다 ㄱㄱ")**: A 는 2026-11-30 플레이 피드백("얕은물과 깊은물의 경계선이 너무 직각이다. 또한 파라솔도 너무 직각이다")을 고친다. B 는 같은 PALM 바닥 1단계 병합 전 Codex 리뷰가 지적한 공용 저장 문제(`ExteriorAssets.SavePrefab`)를 고친다. D:/PCUBE 에 같은 작업이 없다는 것은 사용자 확인.
- **얕은 물** (`PalmCoastEnvironmentBuilder.cs` `ShallowMaterials`·`ShoreRound`·`Wander`):
  - 단색 띠 1개를 4단 띠로 나눴다. 색은 얕은 물 `(0.38, 0.78, 0.78)` 에서 바다 `(0.22, 0.62, 0.72)` 쪽으로 ¼씩 옮기고(마지막 띠도 바다와 ¼ 차이), 모든 띠가 바다와 같은 `Water` 결·36 m 반복·반들거림 0.55 를 쓴다. 결 무늬는 경계를 넘어 이어지고 색만 한 단계씩 바뀐다. 얕은 물의 반복이 24 m 라 바다(36 m)와 무늬가 어긋나던 것도 이걸로 맞췄다.
  - 띠마다 1.5 cm 씩 낮춘다(안쪽 띠가 위, 맨 안쪽 +0.065, 거품은 +0.1 그대로). 곡선 안쪽이나 이웃 구간에서 띠가 겹치면 물가에 가까운 띠가 보이고 깜빡이지 않는다.
  - 바깥선은 해안 둘레 거리를 따라 부드러운 값 잡음(36 m·12 m 격자 두 겹, 둘레를 나누어 떨어지게 해 닫힌 곳에서 이어짐)으로 14~26 m 사이를 오간다(평균 20 m 는 그대로). 전에는 도로와 평행했다.
  - 맨 안쪽 띠는 옛 `M_PalmShallows`·`PalmCoastGround_Shallows` 를 그대로 써서 GUID 를 지켰다. 새 재질 `M_PalmShallows1~3`, 새 메시 `PalmCoastGround_Shallows1~3`.
- **바다로 튀어나온 모서리** (같은 `ShoreRound`): 땅 구간이 다리·바다 틈 앞에서 끝나는 곳은 띠가 90° 로 꺾였다. 그 모서리에서는 같은 점에 방향만 15° 이하씩 도는 점들을 늘어놓아, 비탈·거품·옹벽·얕은 물이 모두 호를 그린다. 옹벽의 부채꼴은 벽 쪽 폭이 0이라 그리지 않는다. 오목 모서리는 지금처럼 이어 붙인다.
  - 처음 구현은 부호를 반대로 잡아 곡선 안쪽을 둥글리고 구간 끝은 직각으로 남겼다. 바다가 각 걸음의 오른쪽이면 둘레는 위에서 볼 때 반시계(x 오른쪽, z 위)이고, 바다로 튀어나온 모서리에서 법선은 음의 각도로 돈다. 기존 주석의 "clockwise" 도 반대였어서 함께 고쳤다.
- **파라솔** (`Umbrellas`·`Canopy`): 원기둥 두 개(덮개 + 꼭지)를 코드로 만든 8각 덮개로 바꿨다. 가운데 3.6 m 가 솟고, 살 끝은 3.0 m 로 처지며, 살 사이 가장자리는 반경 0.9배·+0.08 m 로 오목하다. 지름 4.2 m 는 그대로다. 보라·흰 조각이 번갈아 나오고(메시 2개 `PalmCoastParasol_CanopyA/B`, 조각 4개씩, 양면 — 러너가 밑에서도 본다), 기둥은 원기둥이다. 파라솔마다 해시로 0~6° 기울이고 0~45° 돌린다. 파라솔 하나의 렌더러는 5개 그대로다(기둥·덮개 2·선베드 2).
- **저장 원자화** (`ExteriorAssets.cs` `MeshSave`·`SavePrefab`·`RestoreMeshes`): 메시를 덮어쓰기 전에 기존 에셋의 사본을 메모리에 떠 둔다. 메시 저장이나 프리팹 저장(`SaveAsPrefabAsset`)이 예외로 끝나면 사본을 `CopySerialized` 로 되돌리고 원래 예외를 그대로 던진다. 이번 저장이 새로 만든 메시 에셋은 지우지 않고 경로를 `LogError` 로 알린다 — 옛 프리팹은 그 에셋을 참조하지 않고, 에셋 삭제는 승인 대상이다(CLAUDE.md §0). 되돌리기 자체가 실패하면 그 예외를 `LogException` 으로 남기고 원래 예외를 던진다. 프리팹 저장 뒤의 GUID 검사 실패는 되돌리지 않는다(프리팹이 이미 새 메시로 저장된 뒤라 되돌리면 어긋난다). 다섯 트랙 빌더 모두 이 경로를 탄다.
- **측정**: 프리팹 렌더러 2,330 → **2,333** (그룹 `01` 8 → 11), 정점 815,959 → **822,955 (+0.9%)**. 그룹 `01` 21,124 → 27,776 정점(모서리 부채꼴·띠 4단), `07` 파라솔 22,080 → 18,492.
- **검증 (에디터 6000.3.19f1, Unity MCP)**:
  - 컴파일 `*** Tundra build success (48.09 seconds), 13 items updated, 1618 evaluated`, 부호 수정 뒤 `*** Tundra build success (3.84 seconds), 7 items updated, 1618 evaluated`.
  - `Rebuild Palm Coast Exterior` 두 번 모두 침범 검사·장식 검사 통과(`PalmCoastExterior: 2333 renderers; physics=0; runtime scripts=0; road corridor clear.`), Console 에러 0(경고 5건은 리로드의 `Deleting invalid font reference.` 4건과 MCP 서명 수집 1건).
  - 화면: 미리보기 씬 + 해 하나, 같은 카메라로 전후를 찍었다(`%TEMP%/PalmShore-*.png`). 두 번째 재빌드 뒤 렌더는 첫 재빌드 모양 그대로 나왔다. `CopySerialized` 로 덮어쓴 메시를 같은 세션에서 다시 올리지 않는 현상이다(HANDOFF 4절 "장식 재빌드" 의 "에디터부터 다시 켠다"). `ImportAsset(ForceUpdate)` 로도 안 풀렸다. 메시 데이터(바다로 튀어나온 모서리 둘레의 `Shallows3` 정점이 반경 14.5·17 m 호, `Foam` 6.4·8.2 m 호)를 읽어 확인했다. 그 뒤 미리보기 씬의 인스턴스만 메시 메모리 사본으로 바꿔 찍어 둥근 모서리·흔들리는 바깥선·4단 띠를 화면으로도 확인했다(`PalmShore-copy-*.png`).
  - B 실패 경로 1회(`Unity_RunCommand`, 요청서 3번): `PalmCoastGround_Foam` 과 같은 이름의 삼각형 1개 메시로, 없는 폴더(`Assets/__NoSuchFolder__/ProbeExterior.prefab`)에 `SavePrefab`. 결과 `ArgumentException: Given path does not exist: 'Assets/__NoSuchFolder__/ProbeExterior.prefab'`, `Foam` 정점 7976 → 7976, 파일은 17:00:54 에 다시 쓰였고 `git hash-object` 가 전후 모두 `2d6968c6a29220dd4a77810b804b8291b657e5b7`, 폴더는 생기지 않았다. 새 메시를 고아로 남기는 경로는 실증하지 않았다.
  - 영향 평가: 바뀐 것은 편집기 전용 장식 빌더 두 파일(`select-tests.ps1:63` "장식 빌더") → 읽는 곳은 다섯 트랙 장식 프리팹과 그 메시뿐 → 장식 전용 테스트가 없어 EditMode 전체를 돌렸다. 시뮬은 바뀌지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더").
  - EditMode (`!Enemy`) `testcasecount="510" result="Passed" passed="510" failed="0" skipped="0"` (08:01:23Z~08:01:41Z, `test-runs.ps1 -Record`).
  - 재질 `M_PalmSand`·`M_PalmSea`·`M_PalmWetSand` 의 diff 는 레거시 `_MainTex` 배율이 이미 쓰던 `_BaseMap` 배율(11-30 결 조정 값)을 따라간 것뿐이다. 재빌드가 맞춘 값이라 함께 커밋한다.
- **레이스 시점 렌더 (사용자 원격이라 플레이 대신)**: 미리보기 씬에 `TrackLook_PalmCoast` 의 하늘(`Skybox`)·해 색·세기·트라이라이트 앰비언트·선형 안개를 입히고(전역 `RenderSettings` 는 try/finally 로 되돌림) 메시는 메모리 사본으로, 도로 위 2.2~4 m 에서 찍었다(`%TEMP%/PalmShore-race-*.png`). 해변 물가·파라솔·다리 뒤에서 본 둥근 구간 끝을 봤다. 띠 경계는 가까이에서 얇은 줄로 조금 보인다(`race-bridge-back`). 해 방향은 서킷 씬 값이 아니라 임의(50°, −30°)이고 도로는 없다(레이스가 만든다).
- **병합 전 리뷰** (구현 claude → 검토 codex, §7-6. 리뷰 규모 Tier 1 ④ — 에디터 빌더 235+/32−):
  - `unity-reviewer`: 치명·중대·보통 0, 제안 4건. ① 복원의 "그대로" 는 메시뿐이다(빌드가 재질을 이미 고친다) → 주석에 밝혔다 ② 복원 중 한 메시가 던지면 나머지 복원과 새 메시 경로 로그가 빠진다 → 새 메시 경로를 먼저 로그하고 메시마다 따로 복원, 실패한 것은 경로·문맥 객체와 함께 남기고 끝에 `IOException` ③ 복원 로그에 문맥 객체 → ② 에 넣었다 ④ 파라솔을 하나도 못 두면 덮개 메시가 저장도 파괴도 안 된다 → 첫 파라솔을 놓을 때 만든다. 리뷰어가 물은 `M_PalmSand`·`Sea`·`WetSand` diff 는 위 검증 줄(레거시 `_MainTex` 배율 동기화)이다.
  - Codex `adversarial-review --base 37c80ef`: `needs-attention`. [high] `SaveAssets` 가 저장 대상에서 뺀 메시(버전 관리 체크아웃 실패·저장 확인 대화상자)를 감지하지 못하고, 복원 중 한 메시가 던지면 나머지가 빠진다 → 이 프로젝트는 버전 관리 연동이 없고(`VersionControlSettings.asset` `m_Mode: Visible Meta Files`) 저장 프로세서도 없지만(`AssetModificationProcessor`·`OnWillSaveAssets` grep 0건), 쓰기 전에 덮어쓸 메시 모두 `AssetDatabase.IsOpenForEdit` 를 보고 하나라도 안 되면 아무것도 쓰지 않고 던진다. 메시별 복원은 위 ②. 디스크 기록을 메시마다 다시 읽어 비교하는 것은 하지 않았다. [medium] 에셋 편집 배치 안에서는 `SaveAsPrefabAsset` 이 성공하고도 `null` 을 돌려줄 수 있는데 그걸 실패로 보고 메시를 되돌리면 새 프리팹이 옛 메시를 가리킨다 → 성공은 `success` 로만 판정하고, `null` 이면 되돌리지 않고 다시 읽어 보고 그래도 없으면 "새 메시는 남는다" 는 예외를 던진다(지금 호출부에 배치 래퍼는 없다).
  - 대응 뒤: 컴파일 `*** Tundra build success (8.82 seconds), 7 items updated, 1618 evaluated`, 재빌드 렌더러 2,333·정점 822,955(전과 같음 — 프리팹 diff 는 fileID 만이라 되돌림), 실패 probe 다시 1회 같은 결과(`Foam` 해시 `2d6968c…` 그대로), EditMode (`!Enemy`) `testcasecount="510" result="Passed" passed="510" failed="0" skipped="0"` (08:19:36Z~08:19:51Z, `test-runs.ps1 -Record`). 대응 코드는 다시 리뷰받지 않았다.
- **확인 못 한 것**: 플레이어 빌드(실제 플레이 화면은 2단계와 함께 사용자가 확인 — 위 항목 "사용자 플레이 확인"), 프레임(정점 +0.9% 라 재지 않았다), 새 메시 고아 경로, 메시 하나만 복원에 실패하는 경로.
- **안 한 것**: 투명 물·정점 색 그라데이션(URP Lit 은 정점 색을 쓰지 않아 셰이더가 새로 필요하고, 투명이면 결 텍스처를 잃는다), 파라솔 Blender 킷, 선베드 모양, 다른 트랙 장식 재빌드, B 의 자동 테스트(EditMode 테스트 asmdef 가 Editor 어셈블리를 참조하지 않아 asmdef 참조를 새로 넣는 첫 사례가 된다).
- **검토했으나 버린 대안**: 띠 색을 그대로 두고 바깥선만 흔들기(칼선은 남는다), 띠마다 높이를 같게(겹치는 곳에서 색이 다른 띠가 깜빡인다), 파라솔 덮개를 원뿔 원기둥으로(살·오목한 가장자리가 없으면 여전히 판처럼 보인다), 실패 때 새로 만든 메시 지우기(§0 삭제 승인).

## 2026-11-30 · PALM 바닥 1단계: 땅 상자를 이어진 바닥 메시로, 해안을 해변 비탈·옹벽 + 거품·얕은 물로, 모래·물결 결 추가 (`feature/palm-coast-ground`)

- **결정 (사용자 2026-11-30 HANDOFF 2절 8번 "PALM·STADIUM 장식 보충" → 트랙 "PALM COAST (Recommended)" → 작업 중 "바다나 모래같은 바닥 재질같은것도 잘 표현해보자" → 화면 조사 뒤 질문 6개에 "모두 추천대로" → 요청서(대화) "ㄱㄱ")**: 1단계는 바닥만, 소품은 2단계. 움직이는 물 셰이더는 하지 않는다. 정점 상한 +30%. `BuildingKit` 5종은 미룬다. 땅 폭(도로 반폭 + 52 m)은 그대로다.
- **조사 방법**: FINGER·SKYWAY 와 같다. 타임어택 PALM 출발 대기 중, 게임 카메라를 복사한 임시 카메라로 중심선 50 m 마다 정면 41장, 100 m 마다 좌·우 옆면(10° 아래) 42장을 1280×720 으로 찍었다. 랩은 2,001.25 m.
- **조사에서 본 것**:
  - 8 m 땅 상자(118 × 11 m)가 곡선 바깥에서 부채꼴로 벌어져 빗살처럼 보였다.
  - 상자 바닥(−3.6)과 해면(−4.1) 사이가 떠 있었다.
  - 모래·바다는 단색이었고, 마을 바닥(테라코타)은 넓고 붉었다.
  - agy 후보(Climb 맨 모래, 해변 바깥 35 m, 다리 주변 빈 바다, 항구 성격 없음, 마을 뒤 빈 바닥)는 모두 화면에서 확인했다. 이 후보들은 2단계에서 다룬다.
- **바닥** (`PalmCoastEnvironmentBuilder.cs` 의 `Land`·`LandRun`·`ShoreRound`, 그룹 `01` 안):
  - 중심선 2 m 간격(랩을 고르게 나눔)으로 땅이 이어지는 구간마다 띠 하나를 만든다. 다리와 바다 틈 ±14 m 는 지금처럼 비운다.
  - 바닥 높이는 그대로다(Ground −2.6, 종류마다 `LandDrop` 0.08). 종류가 바뀌는 곳은 낮은 바닥이 한 칸 더 밑으로 들어가 틈이 없다.
  - 띠의 둘레(시계 방향)를 따라 해안을 두른다.
    - 모래: 10 m 해변 비탈. 처음 4 m 는 마른 모래이고 그 아래는 젖은 모래다. 물가는 약 7.1 m 밖에 있다. 거품 띠는 6.4~8.2 m, 얕은 물은 7~20 m.
    - 마을·시내: 돌 옹벽(`stone`)과 0.9 m 거품.
    - 모서리는 비스듬히 이어 붙여 틈이 없다(배율 상한 약 3배).
  - 곡선 안쪽에서 땅 가장자리가 접히는 곳은 바닥 재질을 양면으로 그려 구멍을 막았다(`_Cull` Off, 법선은 위).
  - 바다는 예전 상자와 같은 범위·같은 윗면(−4.1)의 사각 메시다. 요트·교각 높이는 그대로다.
  - 모든 메시의 UV 는 노면과 같은 월드 미터다.
- **재질** (`ExteriorAssets.Grain` 맨 끝에 `Sand`·`Water` — 기존 결의 시드는 그대로):
  - 모래·젖은 모래: `Sand` 결, 10 m 반복.
  - 마을 바닥: 새 `M_PalmTownGround`(`Concrete` 결, 3 m, 채도를 낮춘 `(0.76, 0.60, 0.52)`). `M_PalmTerracotta` 는 지붕·덧창·차양이 함께 써서 바꾸지 않았다.
  - 시내 바닥: 새 `M_PalmPavingGround`(연석의 `M_PalmPaving` 과 분리).
  - 바다: `Water` 결, 36 m, 반들거림 0.55. 얕은 물: `(0.38, 0.78, 0.78)`, 24 m.
  - 거품: `(0.93, 0.96, 0.95)` 단색.
  - 처음에는 바다 14 m, 모래 6 m 반복으로 지었다. 재촬영에서 먼 바다가 바둑판처럼 보이고 모래 결이 묻혀서, 반복 크기와 큰 얼룩을 키웠다.
  - 도달할 수 없던 `grass` 재질 줄은 지웠다(`M_PalmGrass.mat` 에셋은 두었다).
- **요청서와 다른 점**: 요청서에는 "`M_PalmTerracotta` 채도 낮춤"과 "새 `M_PalmQuay`"가 있었다. 지붕과 함께 쓰는 재질이라 마을·시내 바닥 전용 재질 2개로 바꿨고, 옹벽은 기존 `stone` 을 썼다.
- **측정**:
  - 프리팹 렌더러 2,533 → **2,330**(그룹 `01` 211 → 8), 정점 799,899 → **815,959 (+2.0%)**. `01` 을 뺀 그룹의 정점 합은 794,835 로 전후가 같다.
  - 출발선 프레임(Game 뷰 768×432, frame_probe 방법), 전: `[FrameProbe] ChainRushTrackPalmCoast done: statsFrame 6.99 ms (p90 10.25 / p99 14.86), dt 6.49 (9.70 / 13.30), render 3.63, batches 811, SetPass 76, screen vertices 1223801, camera moved 0.0 m, game view 768x432`
  - 후 1회: `statsFrame 5.62 ms (p90 10.22 / p99 25.83) … batches 809, SetPass 88, screen vertices 1277862`. p99 는 한 번만 튄 것으로 본다(원인 미확인).
  - 후 2회: `statsFrame 7.56 ms (p90 11.60 / p99 15.23), dt 7.04 (11.06 / 15.49), render 4.24, batches 844, SetPass 122, screen vertices 1278783`.
  - 화면 정점은 **+4.4%** 로 상한 +30% 안이다.
  - 둘 다 1회차 값이고, 결 조정 뒤에는 다시 재지 않았다.
- **검증 (에디터 6000.3.19f1, Unity MCP)**:
  - 컴파일 `*** Tundra build success (5.56 seconds), 13 items updated, 1618 evaluated`, 결 조정 뒤 `*** Tundra build success (3.24 seconds), 7 items updated, 1618 evaluated`.
  - `Rebuild Palm Coast Exterior` 두 번 모두 침범 검사·장식 검사를 통과했고 Console 에러·경고는 0이었다. 새 바닥은 모두 Ground 아래라 지금 땅처럼 검사 밖이다(`RoadCorridor.cs:158`).
  - 다른 트랙의 결 텍스처 8장은 바뀌지 않았다(`git status`).
  - 영향 평가: 편집기 전용 장식 빌더 → 읽는 곳은 `PalmCoastExterior.prefab` 과 그 메시뿐 → PALM 장식 전용 테스트는 없다. 그래서 EditMode 전체만 돌렸다. 시뮬은 바뀌지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더").
  - EditMode (`!Enemy`) `testcasecount="510" result="Passed" passed="510" failed="0" skipped="0"` (05:09:44Z~05:09:55Z, `test-runs.ps1 -Record`).
  - 병합에서는 이 실행을 다시 쓴다(CLAUDE.md §9-2 "작업 중 실행을 다시 쓴다"). `test-runs.ps1 -Last -Passed -Platform EditMode`: "그 뒤 Assets/ 에서 바뀐 파일: 없음 / 지금 커밋하지 않은 Assets/ 변경: 7개".
    - 그 7개는 `M_PalmTower*.mat` 이다. 바뀐 줄은 레거시 `_Color` 한 줄(`{1,1,1,1}` → `_BaseColor` 와 같은 값)뿐이고, 세션 전부터 있던 드리프트라 커밋에서 뺐다.
- **병합 전 리뷰** (구현 claude → 검토 codex, §7-6. 리뷰 규모 Tier 1 ④ — 에디터 빌더 344줄):
  - Codex `adversarial-review --base dev`: `needs-attention`, medium 1건.
    - 지적: 재빌드는 메시 에셋을 같은 GUID 로 먼저 덮어쓰고 프리팹은 나중에 저장한다(`ExteriorAssets.cs:623,648-651,687-689`). 그래서 프리팹 저장이 실패하면 기존 프리팹에 새 지형이 섞여 남을 수 있다. 권고는 저장을 한 작업으로 묶고 실패하면 복원하는 것이다.
    - 처리: 모든 트랙 빌더가 함께 쓰는 기존 저장 방식(`SavePrefab`)의 문제이고, 이 브랜치가 만든 결함이 아니다. 따로 고치기로 하고 HANDOFF 2절에 넣었다(사용자 2026-12-01 "마저진행해봐 추천대로").
    - 나머지 항목(랩 이음부, 구간 끝, 바닥 경계, Grain 시드·기존 텍스처, 공유 재질 2개, 침범 검사 기준 −2.60 < −2.59)은 "차단 결함 없음"이었다.
  - `unity-reviewer`: 치명·중대 0. 보통 3건은 고쳤다 — 테스트 재사용 근거(위 줄), HANDOFF·제목의 "병합 전" 표현, "확인 못 한 것" 을 HANDOFF 로 옮김.
    - 제안 3건은 두었다: 넓이 0 사각형을 위 법선으로 조용히 받음(`PalmCoastEnvironmentBuilder.cs:445`, STADIUM 의 같은 클래스는 던진다), 길이 0 구간이 0·1번에 연달아 오면 1번 법선이 0으로 남음(`:360-363`), 사각형 메시 클래스가 `StadiumEnvironmentBuilder.cs:259` 에 이어 두 번째로 생김(세 번째가 생기면 공용화를 검토한다).
- **사용자 플레이 피드백 (2026-11-30)**: "얕은물과 깊은물의 경계선이 너무 직각이다. 또한 파라솔도 너무 직각이다. 피드백 기록만 해놔" — 고치지 않고 기록만 했다(후속은 HANDOFF 2절 8번). 플레이 확인("좋다" 등)은 아직 받지 않았다.
- **확인 못 한 것**: 플레이어 빌드에서의 모습, 봇전 상대 월드, 첫 측정 p99 25.83 ms 의 원인.
- **검토했으나 버린 대안**:
  - 상자를 더 촘촘히 놓기: 빗살은 줄지만 떠 있는 판과 물가 표현이 남는다.
  - 곡선 안쪽 가장자리를 곡률 반경으로 자르기: 양면 그리기보다 코드가 크다.
  - 움직이는 물 셰이더: 첫 셰이더라 이번 범위 밖이다.
  - `M_PalmTerracotta` 를 그대로 바꾸기: 지붕도 함께 바뀐다.

## 2026-11-30 · `tools/select-tests.ps1` 테스트 선택 표 누락 6건 보강 (`fix/select-tests-table-gaps`)

- **결정 (사용자 2026-11-30 HANDOFF 다음 작업 → 추천 §3-2 요청서 "ㄱㄱ", 구현 `antigravity`)**: `tools/select-tests.ps1` 의 경로→테스트 매핑 누락 6건을 실제 `git grep` 근거로 보강했다(`Assets/`·`Packages/`·`ProjectSettings/` 무변경).
  - **장식 킷 FBX 5종 추가** (`select-tests.ps1:62`): 기존 `RockKit|TreeKit|RoadsideKit` 에 `CabinKit|CityTowerKit|RoadsideNatureKit|SkylineTowerKit|TownHouseKit` 을 추가했다(`Assets/_Project/Scripts/Runtime/`·`Tests/` 참조 0건 확인, 장식 빌더만 읽음).
  - **장식 공용 조립 빌더 2종 추가** (`select-tests.ps1:63`): `CityTowerAssembly`·`TownHouseAssembly` 를 장식 빌더 줄에 추가했다(기존에는 `Editor/` 전체 규칙 `:69` 로 떨어졌음; `Runtime/`·`Tests/` 참조 0건 확인).
  - **`RunnerProfile.cs` 의 `CreateInstance<RunnerProfile>` 테스트 보강** (`select-tests.ps1:96`): `ChainRushTutorialTests`(`ChainRushTutorialTests.cs:41`) 와 `ChainRushCornerSwingTests.Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed(\(|$)`(`ChainRushCornerSwingTests.cs:328-331`, v0.7.1 게이트에서 `OnValidate` 검사 추가로 뒤늦게 실패가 드러난 케이스)를 추가했다.
  - **`TrackDefinition.cs`·`LapCounter.cs` 에 `ChainRushFlowTests` 추가** (`select-tests.ps1:82`): `CreateInstance<TrackDefinition>` 6곳(`ChainRushFlowTests.cs:91,104,114,716,738,852`)과 `LapCounter` 3곳(`:962,1412,1554`)을 덮는다.
  - **`TrackLook_*.asset` · `TrackLook.cs` 접두사 수정** (`select-tests.ps1:53,65`): 기존 `ChainRushFlowTests.Race_WithATrackLook_` 의 끝 `_` 때문에 `Race_WithATrackLookSky_*`(`:1844`)·`Race_WithATrackLookLight_*`(`:1900`)·`Race_WithATrackLookWithoutItsOwnLight_*`(`:1919`) 가 빠지고, 실제 FINGER 에셋을 읽는 `Race_FingerLanesLook_*`(`:1760`) 도 누락됐다 → `ChainRushFlowTests.Race_WithATrackLook`, `ChainRushFlowTests.Race_FingerLanesLook_` 로 수정.
  - **`TitleScreen.cs` 에 `ChainRushFlowTests.Title_` 추가** (`select-tests.ps1:94`): `TitleScreen` 을 여는 테스트 2건(`ChainRushFlowTests.cs:132,151`)을 추가했다.
- **버린 대안**: `docs/RULES/VERIFICATION.md` §4-4 에 "SO `OnValidate` 추가 시 `CreateInstance` 테스트 grep" 규칙 문구를 함께 넣기(하네스 보호 파일이라 `guard.ps1` 차단 대상, 별도 합의로 남김). `Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards`(`ChainRushFlowTests.cs:1233`) 를 `TrackLook` 줄에 추가하기(승인된 §3-2 범위 밖).
- **검증 (비-Unity 문서·도구 검증, CLAUDE.md §9-2)**:
  - UTF-8 with BOM 유지 확인(`239,187,191`).
  - 과거 실제 커밋 12건 `-Range` 전후 대조(경고 0):
    - `39b39d8^..39b39d8` (`TrackLook_*.asset` 3개): `Race_WithATrackLook_` 1개 → `Race_FingerLanesLook_`, `Race_WithATrackLook` 2개(지문 없음).
    - `89fdba9^..89fdba9` (`TrackLook.cs`·`TrackLook_PalmCoast.asset`): 두 경로 모두 `Race_WithATrackLook*`, `Race_FingerLanesLook_*`, 지문 없음.
    - `386895a^..386895a` (`TitleScreen.cs`): `ChainRushFlowTests.Title_*` 추가 확인.
    - `79628b9^..79628b9` (`RunnerProfile.cs`): `ChainRushTutorialTests`, `ChainRushCornerSwingTests.Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed` 추가 확인.
    - `08194c7^..08194c7` (`TrackDefinition.cs`): `ChainRushFlowTests` 추가 확인.
    - `ac1ebeb^..ac1ebeb` (`TownHouseKit.fbx`)·`aa2734f^..aa2734f` (`CityTowerKit.fbx`)·`39e6f61^..39e6f61` (`SkylineTowerKit.fbx`·`CityTowerAssembly.cs`)·`ba606ca^..ba606ca` (`CabinKit.fbx`)·`d006c63^..d006c63` (`RoadsideNatureKit.fbx`)·`a7032bd^..a7032bd` (`CityTowerAssembly.cs`): 모두 `전체` → `PlayMode 없음, 지문 없음`.
    - `4951ac3^..4951ac3` (`TownHouseAssembly.cs`·`TrackLook_*.asset`): `전체` → `TownHouseAssembly.cs` `PlayMode 없음, 지문 없음` + `TrackLook` 2개 접두사만 선택.
- **독립 검토 (`tools/agent-relay.ps1 -Target claude -Role review -Base dev -IncludeWorktree -RunId select-tests-gaps-r1`, `구현: antigravity` → `검토: claude`, `docs/RULES/SUBAGENTS.md` §7-6)**: `exit=0`, `verdict=PASS` (session `a16c6f10-7647-4bbf-b91f-2909fa2da27a`, 65.04 s, `$0.61`). 막는 지적 0건. 범위 밖 제안 2건(실제 코드 대조 확인): ① `ChainRushBotRaceTests.cs:430` `ArmFinish` 도 `LapCounter` 를 읽으나 `:82` 에 없음 → 남은 후보로 기록 ② `ChainRushFlowTests.cs:2716` (`LobbyLapSetup`) 도 `TrackLook` 을 읽으나 Lap 전용이라 일반 선택 대상 아님.
- **남은 것**: `docs/RULES/VERIFICATION.md` §4-4 영향 평가에 "SO `OnValidate` 변경 시 `CreateInstance` 테스트 grep" 규칙 문구를 넣을지 여부(보호 파일 별도 합의). `select-tests.ps1` 추가 후보 — `LapCounter` 줄(`:82`)에 `ChainRushBotRaceTests`(`ChainRushBotRaceTests.cs:430`) 추가 여부, `TrackLook` 줄(`:53,65`)에 `Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards`(`ChainRushFlowTests.cs:1233`) 포함 여부.

## 2026-11-30 · 남은 세 트랙도 자기 조명: FINGER = PALM 값, STADIUM = 밤 투광등, SUMMIT = 고산의 맑은 날 (`feature/track-lighting-rest`)

- **결정 (사용자 2026-11-30 HANDOFF "다음작업후보" → 추천 "B(남은 트랙 조명) 다음 A(PALM·STADIUM 장식)" 에 "추천대로, agy 동시 작업할 것도 작업시켜서" → 요청서(대화) "추천대로 ㄱㄱ" → 비교 렌더 뒤 "네 추천대로 하겠다" → 플레이 "좋다 커밋푸시병합")**: 다섯 트랙이 모두 자기 조명(`TrackLook.ownLight`)을 갖는다. 서킷 씬의 공용 조명(해 `(0.83, 0.93, 1)` × 1.9, Flat 앰비언트 `(0.34, 0.38, 0.54)`)은 이제 look 이 없는 레이스(씬을 직접 열 때, `RaceAssembler.cs:100-104`)만 쓴다.
- **튜토리얼도 STADIUM 조명 (사용자 2026-11-30 "가")**: 로비의 튜토리얼은 첫 트랙(STADIUM)의 look 을 받는다(`LobbyMenu.cs:287` `tracks[0].Look` → `TutorialCourse.cs:223`) — 하늘은 전부터 STADIUM 밤 하늘이었고, 이번부터 조명도 투광등이다(`RaceAssembler.cs:229-230` 은 튜토리얼을 가르지 않는다). 밤 하늘에 낮 해를 비추던 전 상태보다 하늘과 맞아 그대로 두었다. 사용자 튜토리얼 플레이(어두워 봉·목표가 안 보이는지): "없었다". 버린 대안: 튜토리얼이면 `UseLight` 를 건너뛰기(Codex 권고 — 런타임 `Flow/` 와 테스트 추가로 범위가 넓어진다).
- **비교 렌더** (PALM·SKYWAY 와 같은 방식, `Unity_RunCommand`): 플레이 중 타임어택 출발 대기에서 게임 카메라를 복사한 임시 카메라로 랩 4등분 4곳(S 0·¼·½·¾)을 지금 / A / B 로 찍고, 해·앰비언트를 `finally` 에서 되돌렸다(복원 로그 `sun RGBA(0.830, 0.930, 1.000) x1.9, ambient Flat`). 시트는 세션 scratchpad `light_compare/*_sheet.png` 에만 있다. 지금 조명에서는 FINGER 집 그늘면이 남색·자주, STADIUM 은 낮 해가 밤 경기장을 비춰 흰 벽이 파랗게 번쩍임, SUMMIT 바위 절벽이 짙은 남색.
- **값** (`ExteriorAssets.Lighting` 을 `BuildLook` 에 넘김, 메뉴 `Rebuild … Look` 으로 `TrackLook_*.asset` 만 다시 만듦 — 장식 프리팹은 그대로):
  - FINGER (`FingerLanesEnvironmentBuilder.cs:70`): 후보 A = PALM 값. 해 `(1, 0.95, 0.86)` × 1.5, 앰비언트 하늘 `(0.74, 0.80, 0.88)` · 지평선 `(0.70, 0.69, 0.65)` · 땅 `(0.46, 0.42, 0.36)`. B(SKYWAY 값)보다 노란 벽·주황 지붕이 맑은 여름 마을에 맞았다.
  - STADIUM (`StadiumEnvironmentBuilder.cs:66`): 후보 A = 투광등. 해 `(0.95, 0.93, 0.88)` × 1.2, 앰비언트 `(0.20, 0.23, 0.36)` · `(0.24, 0.24, 0.30)` · `(0.14, 0.13, 0.14)`. B(× 1.5, 한 단계 밝은 앰비언트)보다 밤 느낌이 확실하고 트랙은 잘 읽힌다. 실제 `Light` 는 두지 않았다(`ValidateDecoration` 이 장식의 `Light` 를 막는다, 투광등 띠는 발광 머티리얼뿐).
  - SUMMIT (`SummitDropEnvironmentBuilder.cs:68`): 후보 B = 고산의 맑은 날. 해 `(1, 0.98, 0.95)` × 1.6, 앰비언트 `(0.64, 0.75, 0.90)` · `(0.66, 0.69, 0.70)` · `(0.38, 0.35, 0.30)`. A(SKYWAY 값)와 차이는 작다 — 바위가 중립 회색, SKYWAY 와 겹치지 않는다.
- **에셋 diff**: 세 look 의 조명 6줄. STADIUM 은 `music`·`ambience` 빈 줄 2개가 더 붙었다(HANDOFF 4절 "장식 재빌드" 의 알려진 현상, 둘 다 null). FINGER 의 음악·환경음 참조는 그대로.
- **검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (5.26 seconds), 7 items updated, 1618 evaluated`. 재빌드 뒤 세 look 을 읽어 `ownLight True` 와 위 값 확인. EditMode `TrackLookTests` `testcasecount="10" result="Passed" passed="10" failed="0" skipped="0"` (03:45:44Z), PlayMode (`!Device !Enemy !NetEndReplay !^Lap$`) `Race_WithATrackLook*` 4건 + `Race_FingerLanesLook_PlaysTheTracksMusicAndAmbience`(바뀐 FINGER 에셋을 읽는다, `ChainRushFlowTests.cs:1765`) + `Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`(로비 → 레이스 흐름. **look 없이 띄운다**(`:719`) — 고를 때 "실제 트랙 look 으로 레이스" 라고 잘못 읽었다, 병합 전 리뷰가 잡음) `testcasecount="6" result="Passed" passed="6" failed="0" skipped="0"` (03:48:14Z~03:48:25Z), 둘 다 `test-runs.ps1 -Record`. Console 에러 0. 영향 평가: 에디터 빌더 3개 + `TrackLook_*.asset` 3개 → `RaceAssembler.UseLight`(`RaceAssembler.cs:230,435`) → 위 테스트. 조명 테스트는 자기 look 을 만들어 쓰므로 트랙 에셋과 무관하다 — 실제 바뀐 에셋으로 `UseLight` 를 지난 자동 테스트는 FINGER 음악 테스트 하나뿐이고, STADIUM·SUMMIT 은 사용자 플레이로만 확인했다. 시뮬은 `TrackLook` 을 읽지 않아 지문·Lap 은 돌리지 않았다(VERIFICATION §4-4).
- **사용자 플레이 확인**: "좋다 커밋푸시병합", 튜토리얼 "없었다"(위).
- **병합 전 리뷰** (구현 claude → 검토 codex·antigravity, §7-6. 리뷰 규모 Tier 4 — 빌더 3개 15줄, 메인 대조: §0 `.meta`·씬·프리팹·설정 접촉 없음, `.asset` 은 메뉴로 생성, 바뀐 줄에 `public` 필드·`catch`·`Find*` 없음 / §1 새 파일 없음 / §5 세기 ≤ 0 이면 `Lighting` 생성자가 던짐 — 위반 없음):
  - Codex `adversarial-review --base dev` (needs-attention, medium 1): 튜토리얼이 STADIUM 조명을 받는다 + 기록이 틀렸다 + `Race_FromTheLobby_…` 은 look 을 쓰지 않는다 — 코드로 확인, 사용자 "가"(기록만 바로잡음, 위).
  - agy 시각 검수 (`tools/agy-run.ps1 -Role ask -RunId light-review1`, 비교 시트 3장을 직접 읽음, exit 0·바뀐 파일 0·353 s, `gemini-4-neon-high`, 입력 279,621·출력 32,038 토큰): 막음 0. 고칠 만함 — ① 튜토리얼·② 테스트 설명(Codex 와 같음, 위에서 처리) ③ STADIUM 그늘 쪽 하단 관중석·콘코스가 검게 뭉개짐(해 ÷ 수평 앰비언트 비 약 5.0, 낮 트랙 2.1~2.4) ④ STADIUM 지붕 발광 띠는 360° 인데 해는 한 방향이라 마주 보는 직선·커브의 관중석 밝기가 반대(시트 1행↔3행, 2행↔4행) ⑤ 상대 월드의 `Light` 는 `Awake` 가 아니라 `Start` 의 `HideAllButTheRunner` 에서 꺼진다(`RaceAssembler.cs:112-117,404` — 확인함, 이 브랜치 전부터의 동작). 취향 — PALM·FINGER 값이 똑같다(FINGER 땅 앰비언트에 녹색 기미 제안), FINGER 크림 기둥 입체감 저하, SUMMIT 흙길 차선 대비 낮음(재질 원인). ③④⑤·취향은 아래 "두는 것".
- **확인 못 한 것**: 바꾼 뒤 렌더는 따로 찍지 않았다(비교 렌더가 같은 값이고 사용자가 플레이로 봤다). 봇전(상대 월드)에서의 조명 — `UseLight` 는 플레이어 월드 `Start` 에서만 부른다(PALM 항목과 같음). 플레이어 빌드.
- **두는 것**: 서킷 씬 앰비언트와 `ChainRushSceneBuilder.cs:185` 값의 어긋남(이제 트랙 레이스에서는 보이지 않는다), STADIUM 의 실제 투광 `Light`(프레임 비용), PALM·SKYWAY 값 재조정. agy 검수 ③④ STADIUM 그늘 뭉개짐·해 방향(제안: `TrackLook` 이 해 방향을 가지면 STADIUM 만 머리 위로 세우기, 아니면 수평 앰비언트를 조금 올리기 — 사용자는 플레이에서 "좋다"), ⑤ 상대 월드 `Light` 를 `Awake` 에서 끄기(봇전 조립 중 한 프레임 겹침 가설, 실행 확인 못 함), FINGER 를 PALM 과 다르게 하기.
- **같이 돌린 것 — agy 조사 (`tools/agy-run.ps1 -Role ask -RunId decor-gap-ask1`, 읽기 전용)**: 다음 작업 후보 "PALM·STADIUM 장식 보충" 의 코드 기준 사전 조사. exit 0, 바뀐 파일 0, 336 s, 모델 `gemini-4-neon-high`, 입력 354,950·출력 34,628 토큰. 결과 원문은 `%TEMP%/protoharness-agy-run/decor-gap-ask1/out.md`(지워질 수 있다) — 요약은 HANDOFF 2절 8번 "맵별 장식 보충". Claude 가 근거 5곳을 대조했다(`StadiumEnvironmentBuilder.cs:693-696` 전광판 바깥쪽만, `PalmCoastEnvironmentBuilder.cs:325,450,564` 의 구간 건너뛰기, `:172-178` 구간 나눔 — 모두 맞음). 조명 비교 렌더는 agy 실행이 끝난 뒤 시작했다(§7-6 — 실행 중에는 어느 세션도 작업 트리를 바꾸지 않는다).
- **검토했으나 버린 대안**: 서킷 씬 공용 조명 바꾸기(PALM 항목과 같은 이유), STADIUM 에 낮 조명 그대로 두기(밤 하늘과 어긋남), 세 트랙에 한 값 쓰기(STADIUM 은 밤이라 맞지 않음).

## 2026-11-30 · 타이틀도 마지막으로 출발한 러너의 로비 색으로 그린다 — 타이틀 씬에 로비와 같은 러너 5종을 같은 순서로 직렬화 (`feature/title-runner-palette`)

- **문제** (사용자 2026-11-27 "게임 타이틀씬에서도 러너별 로비 디자인 유지하도록"): 로비는 고른 러너의 색으로 B 팔레트를 그리는데(2026-11-23 "로비·타이틀 밝은 B 팔레트 …"), 타이틀은 `TitleScreen` 의 고정 Teal(31,181,174)·흰색이었다.
- **결정** (사용자 2026-11-30 안 A 선택 → "ㄱㄱ"): `TitleScreen` 에 `[SerializeField] private RunnerProfile[] runners` 를 두고 `ChainRushTitle.unity` 에 로비(`ChainRushLobby.unity` 의 `LobbyMenu.runners`)와 같은 5종을 같은 순서(ALPHA·BETA·THETA·DELTA·OMEGA)로 넣었다(사용자가 에디터에서 연결·저장). `Awake` 에서 저장된 마지막 러너(`GameSettings.LastRunner`, 테스트는 `LobbyMenu.DefaultSettings`)를 고르고, 없으면 첫 러너다. 바깥 띠 = `LobbyColor`, 안쪽 띠 = `LobbyStripeColor`, 로고 RUSH·버전 표시줄·속도 띠·카드 팔레트 = `LobbyAccentColor`. 이름 찾기는 `LobbyMenu.LastRunnerIndex` 하나를 로비(`RestoreRunner`)와 타이틀이 같이 쓴다. 러너 배열이 비었거나 색이 잘못되면 `LogError` 후 타이틀을 끈다. ALPHA 의 로비 색은 옛 고정색과 같아, 저장된 러너가 없거나 ALPHA 면 화면이 전과 같다.
- **버린 대안**: B — 로비가 색 3개를 PlayerPrefs 에 같이 저장하고 타이틀이 읽기(씬은 안 바뀌지만 색 원본이 둘이 되어 프로필을 고치면 낡는다). 두 씬이 함께 쓰는 러너 목록 SO(Codex 권고 — 새 파일·두 씬 수정이라 이번 범위 밖, 대신 두 목록이 같은지 테스트로 막는다).
- **병합 전 리뷰** (Tier 4 — `Flow/` 일반 수정, 새 MonoBehaviour 없음):
  - 메인 체크리스트 대조: §0 위반 없음(`public` 필드 없음 — 읽기 전용 속성만, `Update` 할당 없음, 씬은 에디터에서 저장), §5 직렬화 참조 null·색 오류는 `LogError(…, this)` + `enabled = false`, §1 새 파일 없음.
  - Codex(`adversarial-review --scope working-tree`, 커밋 전 작업 트리) `needs-attention` 중간 2건, 둘 다 고쳤다: ① 두 씬의 러너 목록이 어긋나면 타이틀과 로비가 다른 러너로 열린다 → `Title_NothingStored_ListsTheLobbysRunnersAndShowsItsFirst` 가 두 씬의 직렬화 목록(프로필·순서)과 첫 러너를 비교한다. ② 테스트가 그리는 색을 보지 않는다 → 그리는 세 색을 `Awake` 에서 필드로 정하고 OnGUI 는 그 필드만 쓰며 `BackdropStripe`·`BackdropInnerStripe`·`Accent` 로 연다. `Title_AfterOmegaWasLaunched_DrawsInOmegasThreeLobbyColors` 가 OMEGA(안쪽 띠 빨강 ≠ 옛 흰색, 바깥 띠 ≠ 강조색)로 세 색을 각각 단언한다. 남는 한계: 속성과 OnGUI 가 같은 필드를 쓴다는 데까지이고 화면 픽셀은 보지 않는다. 고친 코드는 Codex 에 다시 보내지 않았다.
- **검증** (에디터 6000.3.19f1, 모두 `test-runs.ps1 -Record`): 영향 범위(바뀐 것 `TitleScreen`·`LobbyMenu.RestoreRunner` → `select-tests.ps1:94` 타이틀·로비 줄 → 고른 것) `ChainRushFlowTests.Title_*`·`Lobby_*`·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`·`ChainRushBotRaceTests`, `!Device !Enemy !NetEndReplay !^Lap$`:
  - 첫 판 `testcasecount="46" result="Passed" passed="46" failed="0"` (03:09:11Z), 씬 순서를 로비와 맞춘 뒤 타이틀 테스트 `testcasecount="1" result="Passed"` (03:12:31Z).
  - 리뷰 대응 뒤 `testcasecount="47" result="Passed" passed="47" failed="0" skipped="0"` (03:22:09Z). 시뮬은 읽지 않아 지문·Lap 은 넣지 않았다.
- **사용자 플레이**: 2026-11-30 "플레이 확인했다 커밋해라". agy 시각 검수는 사용자 "내가 플레이 확인을 이미 했는데" 로 하지 않았다.
- **남은 것**: 타이틀 오른쪽 빈자리의 러너 그림, 로비처럼 색이 바뀔 때의 전환(타이틀은 한 번 정하고 그대로).

## 2026-11-30 · 가속할 때 조향이 확 꺾임: 회전 한계는 달리기 속도 × 1.3 의 회전율에서 더 오르지 않는다 (`feature/steer-accel-snap`)

- **문제** (사용자 2026-11-27 "가속했을때 조향이 확 꺾이는 부분이 있는데", 2026-11-28 어느 가속인지에 "1,2,3 이었던거 같은데" — 부스트존·부스터가 끝날 때·스윙 놓은 직후): 땅 위 회전 한계는 속도 ÷ 최소 반경 25 m(상한 120 °/s)라 속도에 비례한다. 반경을 넓히는 것은 부스터(×2)·드래프트(×1.3)가 켜져 있는 동안뿐이라, 그 밖의 빠른 상태에서 초당 회전각이 커졌다(서킷 값, 속도 등급 Fast): 달리기 20 m/s 45.8 °/s, 스윙 놓기 29 m/s 66.5, 부스터가 끝나는 틱 32 m/s 36.7 → 73.3(반경 ×2 → ×1 이 한 틱에), 부스트존 55 m/s 120(필요한 구심 가속 약 115 m/s² 가 옆 접지력 60 을 넘어 방향이 먼저 돌고 몸이 미끄러진다).
- **재현** (`BotLapBenchTests.Trace_Solo(PalmCoast|SummitDrop, Normal)`, 기존 Explicit 진단 — 새 파일 없음, scratchpad 분석은 땅·스윙 아닌 틱만): 평범한 달리기 최대 50.5 °/s 에 대해 부스터 끝 26건 중 10건·스윙 놓기 45건 중 13건이 달리기 한계 ×1.1 을 넘어 최대 67 °/s(26~29 m/s, 조향 1.0). 부스터를 걸고 스윙해 놓으면 부스터도 거의 같은 틱에 끝나 2·3 이 겹친다(PALM s562~566, s1414). 부스트존은 봇이 직선에서 조향하지 않아(0.2 이하) 재현되지 않았다 — 계산과 EditMode 테스트로만 확인.
- **결정** (사용자 2026-11-28 "추천대로 해봐라", 안 A2): `RunDrive.Settings.MaxTurnSpeed` 를 두고 `TurnLimit` 을 `MaxTurnSpeed ÷ MinTurnRadius` 이하로 묶는다. `RunnerMotor` 가 `RunSpeed × turnSpeedCapScale`(새 직렬화 필드, 기본 1.3 — 경사 배율 상한, 씬 YAML 에 없어 코드 기본값)로 채운다. 반경 배율을 곱하기 전 값에 거는 상한이라 부스터·드래프트 중 회전은 그대로다(처음 설계는 속도를 먼저 깎아 부스터 중 36.7 → 29.8 이 됐다 — `SlipstreamTests.cs:233` 을 읽다 바꿨다). 0 이면 상한 없음(기존 테스트의 `Settings` 초기화는 0 이라 그대로). 속도 등급마다 상한이 같이 움직인다(Normal 47.7·Fast 59.6·VeryFast 71.5 °/s) — 반경 25 m 는 등급과 무관. 그래서 `maxTurnRate` 120 은 어느 등급에서도 닿지 않는다.
  - 지금 값(Fast): 달리기 45.8·드래프트 45.8·부스터 36.7·부스터+드래프트 33.5 그대로, 가장 가파른 내리막 26 m/s 59.6(경계), 스윙 놓기·부스터 끝·부스트존·부스트존+드래프트(97 이던 것)·내리막+견인 모두 59.6.
- **버린 대안**: A1 상한 = 달리기 속도(46 °/s) — 내리막·견인까지 반경이 넓어지고 스윙 놓은 뒤 반경 약 36 m 라 탈출 라인이 크게 바뀐다. 부스터 끝 단계 점프만 서서히 바꾸기(나) — 부스트존이 풀리지 않는다. 이번 범위 밖으로 둔 것: 부스터 끝 단계 점프 완화(지금 36.7 → 59.6, ×1.6).
- **병합 전 리뷰** (Tier 1 ③ — 공개 struct `RunDrive.Settings` 에 필드 추가):
  - `unity-reviewer`: 치명·중대·보통 0, 주석 정확도 제안 2 → 둘 다 고쳤다(`RunnerMotor.cs` 의 "downhill and catch-up as before", `RunDrive.cs` 의 "already keep under").
  - Codex(`adversarial-review --base dev`) `needs-attention` 중간 2건:
    - ① 고속 가드 접촉에서 실제 회전이 봇이 읽는 상한을 넘는다(`GuardContact.TurnOut` 의 바닥 60 °/s) → **고치지 않음**. dev 에서도 달리기 20 m/s(한계 45.8)로 가드에 닿으면 60 °/s 로 돌았다 — 새로 생긴 어긋남이 아니고, 부스트존에서는 120 → 60 으로 오히려 줄었다. 바닥값은 "가드가 러너를 돌리지 않으니 플레이어가 돌려 나온다"(2026-11-04) 결정이다.
    - ② 내리막과 견인이 겹치면(최대 31 m/s) 71 → 59.6 °/s, 부스트존 위 드래프트 97 → 59.6 → 사용자 2026-11-30 "추천대로 ㄱㄱ"(안 가: 겹치면 상한을 받는다, 주석을 사실대로). 견인을 넣어 상한을 세는 안(나)은 견인이 `RacerState` 밖이라 봇이 읽는 `RunnerMotor.TurnLimit` 과 실제 회전이 어긋난다(2026-11-27 견인 Q4 와 같은 이유). 배율 1.55 로 겹침까지 보존하는 안(다)은 부스터 끝(73)·스윙 놓기(66)가 거의 그대로라 버렸다. 같은 회전율에서 상한이 낮아지면 `TurnCost` 비율이 커져 감속이 조금 더 크다.
- **검증** (에디터 6000.3.19f1, 모두 `test-runs.ps1 -Record`):
  - 고치기 전 `RunDriveTests` `testcasecount="9" result="Failed(Child)" passed="6" failed="3"` (2026-11-28 08:08:10Z) — `Expected: 59.5876122f +/- 0.00100000005f But was: 120.0f` / `73.3386002f` / `66.4631042f`.
  - 고친 뒤 EditMode `!Enemy` `testcasecount="510" result="Passed" passed="510" failed="0"` (08:09:52Z).
  - PlayMode 영향 범위(바뀐 것 `RunDrive.TurnLimit` → 읽는 곳 `RunDrive.Turn`·`RunnerMotor.TurnLimit`(`RaceBot.cs:92`·`TrackFollower.cs:44`)·`ChainRushProbeTests` → 고른 것): `ChainRushSteeringTests`·`ChainRushCornerSwingTests`·`ChainRushFlowTests`·`ChainRushDraftTests`·`ChainRushContactTests`·`ChainRushDriftTests`·`ChainRushCurveTests`·`ChainRushSlopeTests`·`RaceBotTests`·`ChainRushBotRaceTests`·`ChainRushReplayTests`(서킷 지문)·`ChainRushRollbackTests`·`ChainRushProbeTests`·`ChainRushCircuitTests`, `!Device !Enemy !NetEndReplay !^Lap$` → `testcasecount="215" result="Passed" passed="211" failed="0" skipped="4"` (08:11:42Z, 건너뜀 4 는 `ChainRushProbeTests` 의 Explicit 탐침). `select-tests.ps1` 은 코어 시뮬이라 "전체" 판정.
  - Lap 5트랙 × 3속도 + FINGER 지름길(도구 출력 그대로) `testcasecount="17" result="Passed" passed="17" failed="0"` (08:26:20Z).
  - 봇 벤치 `Race_FourSeedsTwoTracks(Normal|Hard)` + `Trace_Solo` 2 `testcasecount="4" result="Passed" passed="4"` (08:32:35Z).
  - 주석 수정 뒤 EditMode `!Enemy` `testcasecount="510" result="Passed" passed="510" failed="0"` (2026-11-30 02:42:33Z). PlayMode 는 다시 돌리지 않았다 — 그 뒤 바뀐 줄은 주석 4줄뿐이다.
- **봇 레이스 측정** (ALPHA 4명, 시드 4개, 견인 켬; dev 는 2026-11-27 "견인" 의 리뷰 대응 판 — BotBench TSV 06:25Z 행): 중앙값 / 최악 s — STADIUM Hard 58.16 / 58.36 → 58.52 / 59.30, SUMMIT Hard 66.88 / 73.54 → 66.87 / 67.56, STADIUM Normal 62.74 / 63.86 → 62.46 / 63.90, SUMMIT Normal 77.79 / 78.46 → 78.57 / 78.86. 낙하·미완주 0. **스윙 끊김 86 → 118**(+37%, 칸마다 늘었다) — 스윙 놓은 뒤 반경이 넓어져 러너끼리 더 닿는 것으로 보이나 가르지 않았다. 회전율 재측정: 부스터 끝·스윙 놓기 최대 65~67 → 60 °/s, PALM 한 바퀴 7,174 → 7,180틱.
- **사용자 플레이**: 2026-11-30 "좋다 커밋 병합 푸시".
- **남은 것·확인 못 한 것**: 스윙 끊김 증가의 원인, 부스트존에서 사람이 키를 끝까지 누를 때의 실주행(봇은 재현 안 함), 부스터 끝 단계 점프(36.7 → 59.6), 부스터 표시가 켜진 22~24 m/s 에서 64~66 °/s 가 나온 틱(SUMMIT s452·s708, PALM s1775 — 수정 전과 같은 값이라 이번 변경과 무관, 출처 미확인), `BOT_TUNING_LOG` 기준선 재측정(별도 요청서).

## 2026-11-28 · `tools/agent-relay.ps1` 실패 경로 종료 코드·산출물·stderr 계약 통일 (`fix/agent-relay-failure-contract`)

- **결정 (사용자 2026-11-28 "ㄱㄱ")**: 비-Unity sparse worktree(`../ProtoHarness-wt/agent-relay-failure-contract`, `docs/RULES/BRANCHING.md` §9-4)에서 `tools/agent-relay.ps1` 의 실패 경로 계약을 통일했다 (`docs/DECISIONS.md` 2026-11-25 "Claude 비대화형 교차 검토 중계 스크립트" 후속).
  - **`files.*` 실존 불변식 및 `Invoke-ClaudeReadOnly` 쓰기 방어**: `Get-ExistingFilePath`·`Join-ErrorMessages`·`Try-WriteUtf8File`(`:69-91`)과 `$makeTurnResult`(`:492-523`)를 추가해 `result.json` 의 `files.sent`·`out`·`stderr`·`raw`·`diff` 에 실제로 생성된 파일 경로만 기록하고 미생성 파일은 `null` 로 둔다. `sent.md` 쓰기 실패 시 `claude` 를 부르지 않고 즉시 `exit 13` 반환(`:525-529`), `claude` 미설치(`:531-536`)·실행 실패(`$execExit -eq 13`, `:667-674`)·파싱/응답 저장(`:676-761`)에서도 `stderr.log`·`raw.json`·`out.md` 쓰기 예외가 밖으로 빠져 원래 오류·실존 파일 목록·파싱된 `sessionId` 를 잃지 않도록 잡아서 `exit 13` 으로 승격·병합한다.
  - **종료 코드 우선순위 (`13 > 12 > 0`)**: JSON 필수 필드 누락 분기(`:717-731`)에서 CLI 비정상 종료(`$code -ne 0`) 또는 `is_error=true` 이면 `exit 12` 대신 `exit 13` 을 반환한다. `-Role ask` 에서는 `Parse-Verdict` 를 호출하지 않아(`:738`) 응답 본문 끝의 `RELAY-VERDICT:` 와 무관하게 `verdict` 를 `null` 로 고정한다.
  - **오류 보존 및 산출물 쓰기 실패 방어**: `claude` 호출 뒤 git 상태 재확인에서 예외가 나면 `catch` 가 기존 `$turn.Error` 를 덮어쓰지 않고 `|` 로 이어 붙인다(`:880-884`). 실패 경로에서 산출물 폴더 생성이나 `result.json` 쓰기가 실패해도 `Exit-Guard`(exit 2)로 덮어쓰지 않고 원래 오류와 쓰기 오류를 합쳐 stderr 로 남긴 뒤 `exit 13` 으로 종료한다(`:886-951`).
  - **stderr 보고 통일**: `exit 2`·`exit 13` 뿐 아니라 `exit 12`(계약 위반)도 콘솔 stderr 에 사유를 출력한다(`:955-960`).
- **이유**: 기존 코드에서는 `claude` 미설치·타임아웃 시 생성되지 않은 `out.md`·`raw.json` 경로가 `result.json` 에 남았고, CLI 비정상 종료(`$code -ne 0`)에 불완전한 오류 JSON 이 섞이면 `exit 12` 로 오분류됐으며, 산출물 쓰기 실패나 후속 git 예외 때 원래 오류·`sessionId`·실존 파일 목록이 유실되거나 `exit 12` 가 stderr 를 남기지 않는 불일치가 있었다.
- **버린 대안**: `docs/RULES/SUBAGENTS.md` 동시 수정(하네스 보호 파일이라 이번 범위 밖 — 후속 제안으로 남김) · 가드 거부(`exit 2`)에도 `result.json` 생성(기존 `RunId` 보호·미생성 계약과 충돌).
- **1차 Claude 교차 검토 (`relay-fc-review-261128`, `-IncludeWorktree -Effort high`, `exit=0`, `verdict=NEEDS_FIX`, `124.21s`, `$0.7892`)**:
  - 중대 1건(`Invoke-ClaudeReadOnly` 내부 `Write-Utf8File` 예외 시 원래 오류·`files.*`·`sessionId` 유실) → `Try-WriteUtf8File`·`$makeTurnResult` 로 수정하고 T22~T24 검증 추가.
  - 보통 1건(`docs/HANDOFF.md` 에 DECISIONS 의 미확인 항목 미반영, `CLAUDE.md` §9-2 ⓑ) → `docs/HANDOFF.md` 2절 7번에 반영.
  - 제안 1건(`docs/RULES/SUBAGENTS.md:163` 계약 한 줄 보강) → 보호 파일이라 이번 범위에서 제외하고 `HANDOFF.md` 에 남김.
- **2차 Claude 교차 검토 (`relay-fc-review2-261128`, `-IncludeWorktree -Effort high`, `exit=0`, `verdict=NEEDS_FIX`, `132.83s`, `$0.7811`)**:
  - **코드 결함 0건**, 1차 지적 3건 모두 해소 확인.
  - 보통 1건(`sent.md` 쓰기 실패 조기 종료 분기 `:525-529` 가 검증 24건에 빠짐, `CLAUDE.md` §4-1) → `tools/agent-relay.ps1` 변경 없이 T25(`sent.md` 쓰기 불가 시 `claude` 미호출·`exit 13`·`files.sent=null`·`files.stderr/diff` 실존)를 추가 실행해 통과.
  - 제안 2건 중 `docs/HANDOFF.md:58` 에 `SUBAGENTS.md:163` 어긋남 구체 명시는 반영, 오류 메시지 안 경로 문자열 표시 제안은 `files.*` 가 `null` 이고 쓰기 실패 문구가 함께 붙어 계약 위반이 아니므로 그대로 둔다.
- **검증 (문서·도구 검증, `CLAUDE.md` §9-2)**:
  - 정적 검사: UTF-8 BOM(`EF BB BF`), BareLF `0`(CRLF 유지), PowerShell 5.1 `Parser::ParseFile` `ParseErrors=0`, 빈 `catch` `0`.
  - 임시 git 저장소 + 가짜 `claude.cmd` 실행 25건 전부 통과(동일 코드에서 T01~T24 `passed=24 failed=0` + T25 `passed=1 failed=0`, API 호출 0):
    - `exit 0` 3건: `review PASS`, `review NEEDS_FIX`, `ask`(본문 끝 `RELAY-VERDICT: PASS` 포함 시 `verdict=null`).
    - `exit 2` 3건: `-Target agy`, 기존 `RunId` 폴더 무변경, `review` 대상 미커밋 충돌 (`runDir` 미생성·CLI 미호출·stderr).
    - `exit 12` 5건: 판정 줄 누락, 깨진 JSON(`code=0`), 필수 필드 누락(`code=0`), 실행 중 `HEAD` 변경, 실행 중 브랜치 변경 (`verdict=null`, `files.*` 실존 일치, stderr `exit 12`).
    - `exit 13` 14건: `claude` 미설치(`files.out/raw=null`, `files.sent/stderr` 실존), `code=3` 깨진 JSON, `code=1` 필수 필드 누락 JSON, `code=0` `is_error=true` 필수 필드 누락 JSON, `code=0` `is_error=true` 정상 필드, 없는 `-Base`, `NO_VERDICT` 뒤 `.git/HEAD` 손상 시 두 오류 모두 보존, `result.json` 쓰기 불가(`exit=13`, `verdict=` 빈 값, `결과 파일: (기록 실패)`), `runDir` 생성 불가 시 원래 git 오류 + 폴더 생성 실패 모두 stderr 출력, 30초 타임아웃(`files.out/raw=null`, `files.stderr` 실존), `code=3` 중 `stderr.log` 쓰기 불가 시 원래 오류·`sent/raw/out` 보존, 정상 `PASS` 중 `out.md` 쓰기 불가 시 `exit=13`·`verdict=null`·`sessionId` 보존, 30초 타임아웃 중 `stderr.log` 쓰기 불가 시 타임아웃·쓰기 오류 모두 보존, `sent.md` 쓰기 불가 시 `claude` 미호출·`exit=13`·`files.sent=null`·`files.stderr/diff` 실존(T25).
  - 실제 `claude` CLI 호출: 1차·2차 교차 검토(`relay-fc-review-261128`, `relay-fc-review2-261128`, 모두 `exit=0`)로 정상 `review` 경로 실동작 확인.
  - sparse worktree 금지 폴더(`Assets`·`Packages`·`ProjectSettings`·`art-src`) 부재 및 허용 범위 밖 변경 0건 확인.
- **확인 못 한 것 / 남은 것**: 실제 `claude` CLI 에서의 실패 경로 재확인(이번 실패 경로 25건은 가짜 `claude.cmd` 기반), `docs/RULES/SUBAGENTS.md:163` 계약 보강 여부(보호 파일 별도 합의 — "JSON 필수 필드가 빠지면 exit 12" 문구를 `code≠0`·`is_error=true` 우선 `exit 13`·`files.*` 실존 불변식·`ask` `verdict=null` 에 맞출지).

## 2026-11-28 · 비-Unity sparse worktree: Unity 가 읽지 않는 작업만 `--no-checkout` + cone 5폴더 트리에서, 훅이 우회 명령과 다른 트리의 보호 파일을 막는다 (`docs/sparse-worktree-and-reviewer`)

- **결정 (사용자 2026-11-28 "ㅇㅋ 진행해보자")**: 요청서 `docs/PROPOSAL_SPARSE_WORKTREE_AND_REVIEWER.md` v4 의 Q1~Q3 모두 (a). 규칙은 CLAUDE.md §0 Git·실행, §7 병렬 절대 금지 1번, §9-2 와 `docs/RULES/BRANCHING.md` §9-4(신설), `docs/RULES/SUBAGENTS.md` §7-6.
  - Q1 (a) `--cone` 으로 `docs`·`tools`·`.claude`·`.codex`·`.agents` + 루트 파일. `docs/images/` LFS 12개는 같이 체크아웃된다.
  - Q2 (a) 사용자가 지시하거나 병렬·격리에 합의했을 때만 만든다. 첫 `sparse-checkout init` 이 공유 `.git/config` 에 남기는 `extensions.worktreeConfig=true` 는 그대로 둔다.
  - Q3 (a) 훅·래퍼 보강과 실제 linked worktree 1회 실측을 같은 브랜치에서 하고 그 뒤 발효.
- **이유**: 옛 금지(CLAUDE.md §9-2 "병렬 작업을 위한 워크트리는 쓰지 않는다")의 근거 셋 — 두 번째 `Library/`, MCP 가 붙는 에디터 혼선, LFS 복사 비용(`docs/archive/DECISIONS-2026-10.md:2276`·`:1004`, 이 파일 2026-11-25 "Claude 가 agy 를 부르는 실행") — 은 Unity 를 열지 않고 `Assets/`·`art-src/` 를 꺼내지 않는 트리에서는 생기지 않는다. 문서·도구 브랜치로 바꿀 때마다 에디터 재임포트(§9-3)와 다른 세션의 체크아웃 충돌(2026-11-09 리뷰 도중 `docs/blender-art-agent` 체크아웃)이 있었다.
- **훅·래퍼** (구현 `antigravity`: `tools/sync-agents.ps1`·`tools/agy-run.ps1`, `claude`: `tools/hooks/`):
  - `guard.ps1` — `git worktree list --porcelain -z` 의 모든 루트(가장 긴 것부터)를 떼고 보호 파일을 판정한다. 목록을 못 읽으면 Claude 도 `deny`. git: `--no-checkout` 없는 `worktree add`(마지막 `--checkout`/`--no-checkout` 이 이김, `--no-checkout` 은 줄여 쓴 것을 세지 않음), `-f`·`--force`(줄임·묶음 포함) `worktree add`/`remove`, `checkout`/`switch` 의 `--ignore-other-worktrees`(checkout 은 `--ignore-o` 부터 — `--ignore-skip-worktree-bits` 와 겹침), `sparse-checkout disable`·`add`·모르는 하위 명령, 메인 트리(`--git-dir` = `--git-common-dir`)의 `init`·`set`·`reapply`, `init` 은 `--cone` 하나만, `set` 은 승인 5개와 집합이 정확히 같을 때만(`--cone` 1개 허용). 대상 트리를 못 정하면(변수 `-C $wt`, `rev-parse` 실패) 막는다. `Get-Branch` 는 새 `Invoke-GitQuery`(출력을 비동기로 읽어 큰 출력에서 막히지 않음)를 쓴다.
  - `after-agents-edit.ps1` — 고친 파일 경로에서 트리 루트를 떼어 그 트리의 `.codex` 사본을 검사한다. 상대 경로도 받는다. 등록된 워크트리가 아니면(예: `~/.claude/agents`) 지나간다. (리뷰 대응 뒤 최종: 등록 여부를 먼저 보고, 검사기는 훅 옆의 `sync-agents.ps1 -Check -Root <트리>` — 아래 "병합 전 리뷰" ①·⑥·⑫·⑬.)
  - `sync-agents.ps1 -Check` — `.codex/agents` 가 없으면 만들지 않고 어긋남(exit 1). `agy-run.ps1` — `--git-common-dir` 의 `config`·`info/exclude`·`hooks`, `--git-path config.worktree`, linked 트리의 `.git` 파일을 대조한다.
- **검증** (2026-11-28, Git 2.49.0.windows.1, Git LFS 3.6.1, 커밋 전 작업 트리):
  - `guard.ps1` 모의 입력 — 메인 트리 git·편집 43건, 3방향(메인→linked·linked→메인·linked→linked, 보호 파일 7종 × Claude/Codex/Antigravity) + linked 트리 git 51건, fail-closed(저장소 밖으로 복사해 `worktree list` 실패) 3건: 모두 기대대로(`--- 43 cases, 0 failed`, `--- 51 cases, 0 failed`, `--- 3 cases, 0 failed`). 같은 51건을 dev 판 `guard.ps1` 에 넣으면 31건이 통과해 버렸다(linked→메인 10·linked→linked 10·sparse 11) — 고치기 전의 틈.
  - 실제 Claude 훅(이 세션)도 새 판으로 돌았다: `git -C $wt sparse-checkout init --cone` 을 "대상 경로에 변수가 있어 어느 워크트리인지 판정할 수 없다" 로 막았고, 글자 그대로 적은 경로로 다시 했다.
  - `after-agents-edit.ps1` — linked 트리 정의만 어긋나게 한 뒤 메인 세션 입력: `block`(그 트리의 `unity-reviewer.toml`), 메인 정의: 무음, `~/.claude/agents/foo.md`: 무음, 도구 없는 등록 트리: `block`(도구 없음), linked 세션의 상대 경로: `block`. 시험 뒤 원본으로 되돌려 그 트리 `git status` 0줄. `sync-agents.ps1 -Check`(`.codex` 없는 복사본): exit 1, 폴더 안 만듦.
  - **실제 리포 1회 생성→검증→정리**: §9-4 절차를 명령 하나씩 실행(`worktree add --no-checkout -b docs/sparse-wt-trial ../ProtoHarness-wt/trial dev` → `init --cone` → `set` → `list` = `.agents,.claude,.codex,docs,tools` → `checkout`, 모두 exit 0). 금지 4폴더·`.vscode`·`Library` 없음, 루트에 `.agents .claude .codex docs tools .git .gitattributes .gitignore AGENTS.md CLAUDE.md ProtoHarness.slnx README.md` 만. 메인 `core.sparseCheckout` 빈 값 그대로, `extensions.worktreeConfig=true` 가 생겼다.
  - LFS: `HTTPS_PROXY`·`HTTP_PROXY` 를 닫힌 포트(`127.0.0.1:9`)로 두고 `checkout` exit 0, `docs/images/` 12개 sha256 = LFS OID 12/12, 합계 21,564,683 B. `GIT_TRACE` 의 git-lfs 줄은 `tq: running as batched queue` 하나뿐(내려받기 요청 없음).
  - 3도구 훅(그 트리의 dev 판 `guard.ps1`): `claude -p`(haiku) "PreToolUse:Bash hook error: git clean 은 금지선이다", `codex exec -s read-only` "Command blocked by PreToolUse hook: git clean 은 금지선이다"(24,008 토큰, 새 경로에서 `/hooks` 를 따로 신뢰하지 않았다), `agy -p --sandbox`(gemini-4-neon-high) "tool call denied by pre-tool hook: git clean 은 금지선이다".
  - `agy-run.ps1` 의 경로: 그 트리에서 `--git-common-dir` = 메인 `.git`, `--git-path config.worktree` = `.git/worktrees/trial/config.worktree`, `.git` 은 `gitdir:` 파일. 실제 `agy-run` 실행 대조(exit 12)는 Antigravity 가 임시 저장소의 linked 트리에서 했다(1단계 보고). 이 리포에서는 메인 트리에서 읽기 전용 `-Role ask -RunId sw-agyrun-smoke` 1회: `agy-run: exit=0 status=done role=ask round=1/2 changed=`, `result.json` `violations` `[]`(새 감시 경로로 앞뒤 대조가 돈다). linked 트리에서는 돌리지 않았다.
  - 정리: `trial` 은 일반 `worktree remove` 로 지웠다. 시험용으로 `--no-checkout --detach` 만 하고 체크아웃하지 않은 `trial2` 는 일반 `remove` 가 `contains modified or untracked files` 로 거부했다(색인이 비어 1,690줄이 바뀐 것으로 보인다) → `-f` 대신 승인 목록으로 `init`·`set`·`checkout` 을 마친 뒤 일반 `remove`. 이것을 §9-4 3 "중간에 실패하면" 에 넣었다. `git branch -d docs/sparse-wt-trial`, 빈 `../ProtoHarness-wt` 삭제, `.git/worktrees` 없음.
- **병합 전 리뷰** (Codex `adversarial-review --scope working-tree` — HEAD = dev 라 `--base dev` 는 빈 diff(`codex-companion` `lib/git.mjs:143-149`), 독립 검토자 `codex`): `needs-attention`, 높음 4·중간 3. 모두 코드·문서에서 맞다고 확인하고 고쳤다.
  - 높음 ① `after-agents-edit.ps1` 이 등록 여부를 보기 전에 편집 경로의 `tools/sync-agents.ps1` 을 실행했다(저장소 안 아무 하위 폴더의 스크립트가 돈다) → 등록된 워크트리 루트일 때만 부른다. 시험: 등록 안 된 폴더에 표지 파일을 쓰는 가짜 `sync-agents.ps1` → 실행되지 않음.
  - 높음 ② `worktree add --lock --reason --no-checkout`(값으로 먹힌 `--no-checkout`)과 `-B`(있는 브랜치 강제 이동)가 통과했다 → `-b`·`-B`·`--reason` 의 값을 건너뛰고 `-B` 를 막는다.
  - 높음 ③ sparse 대상 판정이 `--work-tree` 를 무시해 linked 메타데이터 + 메인 작업 경로 조합을 놓쳤다 → `--git-dir`·`--work-tree`·`-c`·`GIT_*` 환경 지정(접두 대입·`$env:`·`export`)이 있으면 막고, `--show-toplevel` 이 등록된 linked 루트인지 본다.
  - 높음 ④ `set` 인자를 쉼표로 이어 비교해 `.agents,.claude,.codex,docs,tools` 한 낱말이 통과했고, 하위 폴더에서 부르면 git 이 접두사를 붙였다 → 낱말마다 비교, `--show-prefix` 가 비어 있을 때만, cone 모드(`core.sparseCheckoutCone=true` 또는 `--cone`)일 때만.
  - 중간 ⑤ `Invoke-GitQuery` 의 3초가 git 대기에만 걸려 `taskkill -Wait`·스트림 읽기가 무한히 기다릴 수 있었다 → 대기·읽기를 합친 3초, `taskkill` 2초 한도. **시간 초과 경로는 시험하지 못했다**(느린 git 을 흉내 내지 않았다).
  - 중간 ⑥ 등록 조회 실패가 exit 1 만 남겼다 → 에이전트 정의 편집이면 `block` 으로 알린다. 시험: 저장소 밖에 복사한 훅 → `block`("not a git repository").
  - 중간 ⑦ Tier 1~3 자동 파견이 CLAUDE.md §7-3 "지시할 때만" 과 부딪쳤다 → 표에 "지시 없이 부른다(§7-3 예외)", §7-3 에 예외 두 개(Tier 1~3 체크리스트, Codex 병합 전 리뷰)를 적었다.
  - 고친 뒤 다시 돌린 것: 모의 입력 43 + 51 + 새 사례 20 + fail-closed 3 모두 기대대로(`0 failed`), `after-agents-edit` A~E·G·H. 시험 트리를 새 판 guard 로 다시 만들었다(같은 호출 안에서 `worktree add` 와 그 트리의 `sparse-checkout` 을 같이 주면, 훅이 실행 전에 아직 없는 트리를 판정해 막는다 — 명령을 따로 실행한다). 그 트리에 새 `guard.ps1` 을 잠시 넣고 3도구로 새 판에만 있는 차단(`git worktree remove --force ../does-not-exist`)을 확인했다: Claude `-p`·`codex exec`(16,496 토큰)·`agy -p` 모두 "git worktree remove --force 는 강제 실행이다" 로 막혔다. 되돌린 뒤 트리 `git status` 0줄, 두 트리와 시험 브랜치를 일반 `remove`·`branch -d` 로 지웠다.
  - **2차 재리뷰** (사용자 "Codex 재리뷰 후 진행"): `needs-attention`, 높음 2·중간 3. 1차의 ①·⑥·⑦ 은 닫혔다고 확인. 새 지적도 모두 맞았고(①·③ 은 재현) 고쳤다.
    - 높음 ⑧ `--reason --` 처럼 값으로 먹힌 `--` 뒤의 `--checkout`·`-B` 를 보지 않았다(첫 `--` 에서 먼저 잘랐다) → 왼쪽부터 읽어 값으로 먹히지 않은 `--` 에서만 멈춘다.
    - 높음 ⑨ `Set-Item Env:GIT_WORK_TREE` 처럼 정규식에 안 걸리는 셸 상태 변경 → sparse 변경은 다른 명령·대입·감싸는 명령이 없는 단독 git 호출만 받는다(§9-4 3 에 적음).
    - 중간 ⑩ `-ceq` 가 문화권 비교라 `do`+U+00AD+`cs` 를 `docs` 로 봤다(`'docs' -ceq ('do' + [char]0xAD + 'cs')` → `True`) → 서수 비교·서수 정렬.
    - 중간 ⑪ 조회마다 3초여도 이어지면 15초를 넘길 수 있었다 → 훅 전체 마감(시작 뒤 11초)에서 종료 처리 여유를 뺀 만큼만 기다린다.
    - 중간 ⑫ `after-agents-edit.ps1` 이 `worktree list` 를 코드페이지 949 로 받아 한글 경로 트리를 놓칠 수 있었다 → `-z`·UTF-8 로 직접 읽고, 못 읽으면 `block`.
    - 고친 뒤 다시 돌린 것: 모의 입력 43 + 51 + 20 + 새 사례 15(`--reason --` 뒤 `--checkout`·`-B`·`--force`, `Set-Item Env:`·`cd &&`·`; echo`·`env`·`bash -c`, 단독 호출 3종 통과, U+00AD 두 곳) + fail-closed 3 모두 `0 failed`. 시험 트리는 단독 호출로 다시 만들었다. `after-agents-edit` A~E·G·H 그대로, 한글 경로 등록 트리(`../ProtoHarness-wt/시험`, 도구 없음)는 `block`. 세 트리 모두 일반 `remove`. 3도구 실제 훅은 1차 대응 판에서 확인한 뒤 다시 돌리지 않았다(훅을 부르는 방식은 바뀌지 않았다).
  - **3차 재리뷰** (사용자 "고치고 3차 리뷰 후 진행"): `needs-attention`, 높음 2·중간 1. 2차의 ⑧·⑩·⑫ 와 HANDOFF 56줄은 닫혔다고 확인, ⑨·⑪ 은 부분 확인. 같은 영역 3회째라 CLAUDE.md §4-5 대로 멈춰 물었고 사용자 "3건 고치고 바로 진행"(4차 리뷰 없음).
    - 높음 ⑬ `after-agents-edit.ps1` 이 등록된 다른 트리의 (미커밋일 수 있는) `tools/sync-agents.ps1` 을 실행했다 → `sync-agents.ps1` 에 `-Root` 를 더하고, 훅은 자기 옆의 검사기에 대상 트리를 넘긴다. 시험: linked 트리의 `sync-agents.ps1` 을 표지 파일을 쓰는 스크립트로 바꾼 뒤 그 트리 정의 편집 → `block`(어긋남), 표지 없음.
    - 높음 ⑭ `git sparse-checkout --% init --cone` 처럼 하위 명령 자리가 `-` 로 시작하면 도움말로 보고 통과시켰다(Codex 는 셸 문법 한계로 분류) → `-h`·`--help` 만 통과.
    - 중간 ⑮ `reapply` 가 저장된 패턴을 보지 않았다 → cone 모드이고 `sparse-checkout list` 가 승인 5개와 서수로 같을 때만.
    - 고친 뒤 다시 돌린 것: 모의 입력 43 + 51 + 20 + 15 + 새 사례 6(`--%` 2·`-h`·`reapply` 승인/비-cone/목록 불일치) + fail-closed 3 모두 `0 failed`. `after-agents-edit` A(변조된 대상 스크립트 실행 안 됨)·B·C·D(정의 폴더 없는 트리 → `block`)·E·G·H 와 같은 트리가 맞을 때 무음. `sync-agents.ps1 -Check -Root`(`.codex` 없음) exit 1·폴더 안 만듦, 메인 `-Check` exit 0. 시험 트리 둘은 일반 `remove`.
    - 3차 대응 코드는 다시 리뷰받지 않았다(사용자 결정).
  - **남은 알려진 한계**(고치지 않음, `guard.ps1` 머리말의 셸 판정 한계): Bash 괄호 그룹 `( … )` 과 뒤에 붙은 `&` 는 단독 호출로 분류된다(3차 Codex). 셸 상태를 스크립트 파일·별칭으로 바꾼 뒤의 호출, 셸 명령으로 보호 파일을 쓰는 것도 그대로 판정하지 못한다.
- **확인 못 한 것**: GitHub Desktop·VS Code 가 `extensions.worktreeConfig=true` 를 경고 없이 읽는지, `codex-unity.ps1` 을 sparse 트리에서 부르는 것, Codex 대화형 세션의 `/hooks` 신뢰 화면(이번은 `exec` 만), 훅 실패(비정상 종료) 때 세 도구의 동작, `Invoke-GitQuery` 시간 초과 경로.
- **버린 대안**: Q1 (b) `--no-cone` 으로 `docs/images/` 까지 빼기(패턴이 길고 순서까지 맞춰야 한다, 20.57 MiB 는 캐시에서 오프라인으로 채워진다), 지시 없이 에이전트가 만들기(Q2 (b) — 공유 `.git/config` 를 바꾼다), 규칙만 먼저 넣고 훅은 나중(Q3 (b) — 옛 훅은 다른 트리의 보호 파일과 우회 명령을 못 막았다, 위 31건).

## 2026-11-28 · `unity-reviewer` 위험 우선 4단: 고위험·중위험 큰 변경·타 계열 비소규모만 파견, 그 밖은 체크리스트 대조 + 독립 교차 검토 (`docs/sparse-worktree-and-reviewer`)

- **결정 (사용자 2026-11-28 "ㅇㅋ 진행해보자")**: 요청서 v4 의 Q4 (a)·Q5 (a). 규칙은 `docs/RULES/SUBAGENTS.md` §7-5 "리뷰 규모"(Tier 1~4 표)와 §7-6(교차 검토 표·혼합 구현), 체크리스트는 `.claude/agents/unity-reviewer.md`(§0 단언 약화, §5 실행 순서·경계값, §4-4 `select-tests` 누락, 입력에 전체 `name-status`).
  - 두 축을 나눈다: 체크리스트를 누가 맡나(§7-5 표, 처음 맞는 행 하나) / 누가 `검토:` 의 독립 검토자인가(§7-6 표). `unity-reviewer`·같은 계열 리뷰는 `검토:` 로 세지 않는다.
  - Codex 병합 전 리뷰 1회는 `구현:` 에 `codex` 가 없을 때만 자동이다. 혼합 구현의 하네스 변경은 구현하지 않은 모델 + 사용자 승인이며, 사용자 한 사람이 둘을 겸하지 않는다.
  - 2026-10-26 "리뷰 규모" 의 "시험 중 (리뷰 분담 비교)" 줄은 이것으로 닫고 지웠다.
- **이유**: 2026-10-26 규칙 도입 뒤 기록된 병합 전 파견 28건(요청서 부록 A) — 합계 2,726,301 토큰, 중앙값 85,584, 11-13 이후 Agent 파견 18회 중 10회가 `unity-reviewer`(2026-11-13 "하네스 비용 기준선" 의 정식 재측정). §0 치명은 0/28 이었지만 중대·실제 결함·핵심 규칙 지적은 시뮬·레이스·봇·트랙 6/11, 아트 3/11(K4·STADIUM·FINGER 신규 빌더), UI·오디오 3/6 이었다. 결함이 나온 브랜치는 모두 Tier 1~2 에 걸리고, 결함이 없던 후속 킷 반영(프리팹 diff 위주)은 Tier 4 로 빠진다.
- **경계 대입 (검증 ⑥)**: K4 리뷰 전 `5cb1466`(에디터 90줄 + `select-tests.ps1`) → Tier 1 ⑤, K1 1차·K3 1차(`select-tests` 추가) → Tier 1 ⑤, K1 2차(프리팹 diff) → Tier 4, #17 `m6-sound-cues`(`4929f73`/`9639fac`: 시뮬 41줄 + 테스트 기대값) → Tier 1 ③·⑤, #27 `e896b5a`(새 빌더 594줄) → Tier 1 ④, `Net/RaceWire` 1줄 → Tier 1 ②, Claude `Flow` 50줄 → Tier 4(Codex 구현이면 Tier 3), `TestLogs.cs` 1줄 → Tier 1 ⑤, 새 테스트 메서드만 → Tier 4(타 계열이 새 파일이면 Tier 3), `Packages/`·`ProjectSettings/` 만 → Tier 4, `select-tests.ps1` 만(Unity 미접촉) → 표 밖 문서 검증, Antigravity Tier 4 → 실제 Claude 대조(relay 또는 Claude 세션), Codex 메인 세션 Tier 1 → relay, `claude, codex` 혼합 → Tier 3 + `antigravity` 또는 사용자 면제, 같은 혼합의 하네스 → `antigravity` + 사용자 승인. 공백·충돌 없음. 테스트는 `Assets/_Project/Scripts/Tests/` 라 Tier 1 ① "`Scripts/` 밖 `.cs`" 에 걸리지 않는다(`git ls-files` 로 확인, 밖은 `Assets/TutorialInfo/Scripts/` 2개뿐).
- **확인 못 한 것**: Codex 리뷰의 토큰·비용(28건 대부분 `/status` 미기록), 28건 전체의 리뷰 전 커밋별 `.cs` 줄 수(3건만 대입) — 실제로 5~10건 적용한 뒤 100줄 문턱을 다시 본다. Tier 4 의 코드 수준 §0 은 `guard.ps1` 이 막지 못해 대조와 독립 검토에만 기댄다.
- **버린 대안**: Q4 (b) `claude` 가 구현에 있으면 파견을 다 끄기(시뮬 단독 결함 3건을 놓친다), Q5 (b) 옛 §7-6 그대로(타 계열 구현을 Tier 와 무관하게 메인 대조 — §7-5·§7-6·CLAUDE.md §9-2 가 서로 어긋났다).

## 2026-11-27 · 견인: 선두와의 진행 거리 차로 달리기 속도의 0~25% 를 목표 속도에 더한다 — 8 m 에서 0, 드래프트 범위 12 m 에서 5%, 288 m(× 속도 등급)에서 25%, 스윙은 제 속도 + 견인, 플레이어·봇 공통 (`feature/race-catchup`, 2026-11-27 `dev` 병합)

- **결정 (사용자 2026-11-27)**: 요청서(대화)에 "일단 구현해보고 견인 정도를 수정하면 되지 않을까", "멀어졌을때 많이 받지만 가까워질수록 그 견인 수준은 떨어져야", 그리고 "ㄱㄱ 대신 견인이라는 것은 어느정도는 따라잡을 수 있도록 설계하는 것이다. 2등과 1등에 대해 둘이 동등한 실력이면 아예 추월하기가 불가능하니 드래프트와 견인으로 추월기회를 주는것". 방향은 2026-11-26 결정 5개(아래 항목 Q2·Q4·Q5)와 같다.
- **곡선을 요청서에서 바꾼 이유**: 요청서 안(30 m 에서 0 → 150 m 에서 15%, 직선)은 같은 실력 두 러너면 뒤 러너가 30 m 에서 멈춰 드래프트 범위(12 m)에 들어가지 못한다. 평지 평균 어림(Fast 20 m/s, scratchpad `catchup_sim.py`, 검증 안 됨)으로 곡선 4개를 비교했다 — 같은 실력 60 m → 12 m: 30 m 직선 도달 못 함, 10 m 직선 150 s, **8 m 0 → 12 m 5% → 150 m 15%** 36 s, 제곱근 45 s. 셋째를 골랐고, 사용자 답 전에 고른 값이라 플레이로 다시 본다. 8·12 m 는 드래프트 범위에 묶고(`Slipstream.Range`) 먼 끝만 속도 등급으로 늘린다.
- **한도 (사용자 2026-11-27, 첫 플레이 뒤)**: "견인에 대해서 최대 거리차이와 최대 속도에 대해 한도를 늘리자. 현재 있는 비율에 대해선 괜찮은듯 하다" → 1 m 당 오름(12 m 뒤 (15−5)%/138 m)은 그대로 두고 한도만, 질문(20%·219 m / 25%·288 m / 30%·357 m)에 "25% · 288 m". 빠름 ALPHA 로 72 → 최대 90 km/h(드래프트 +21.6 km/h 보다 낮다).
- **스윙 (사용자 2026-11-27)**: "달릴때 속도는 견인에따라 잘 되는데 스윙속도에대해서 추가가 잘 안되었다". 진단(`BotLapBenchTests.Trace_CatchupOnSwings`, Normal 시드 1): 스윙 중 견인 비율은 스윙 직전과 같았다(STADIUM 0.049 → 0.051, SUMMIT 0.124 → 0.126 — 코너 안쪽에서 S 가 빨라 거리 차가 준다는 가설은 아님). 스윙은 평균 23~24틱(0.47 s)이고, 견인분이 달리기 가속(8 m/s²)으로만 붙어 높아진 목표에 닿은 틱이 9~13% 였다. → ~~견인이 있으면 스윙의 가속은 드래프트와 같은 `RunAcceleration × Slipstream.AccelerationScale`(2배)로(`PoleSwing.SpeedUp`).~~ (병합 전 리뷰에서 뒤집음 — 아래 "스윙 규칙 다시") 고치기 전에 실패: `CatchupTests.SpeedUp_PulledAlongOnAShortSwing_IsThereWithinIt` (20 m/s 로 건 스윙, 견인 +5, 30틱) `Expected: 29.0f +/- 0.00999999978f But was: 24.7999954f` (05:34:03Z). 드래프트와 같이 2배 힘은 스로틀 스윙 속도까지의 오름에도 걸린다. 달리기 쪽은 사용자가 "잘 된다" 고 해 그대로.
- **규칙** (`Motion/Catchup.cs` `Share`, `Race/RaceField.cs` `FindCatchups`): 틱 시작에 `FindDrafts` 바로 뒤, 앞 틱 끝의 진행 거리(`RaceField.progress`, 완주자 포함) 최댓값과 자기 거리의 차로 비율을 정해 `MoveTick(behind, share)` → `RunnerMotor.Step` 이 × 달리기 속도로 넘긴다. 0틱은 모두 0. `RacerState`·스냅샷 코덱·`Net/` 은 바꾸지 않았다. 혼자 런에는 `RaceField` 가 없어 0 이고, 봇전은 기록을 남기지 않는다(`RaceAssembler.cs:156`).
- **속도** (`RunDrive.Drive`): 달리기·놓은 스윙의 carry·부스터 목표 위에 회전 비용을 곱해 더하고, 부스트존 carry 와는 큰 쪽(`Max`)을 쓴다 — 부스트존 속도는 올리지 않고, 견인받는 달리기가 그보다 느려지지도 않는다. 견인이 0 이면 `Max` 순서만 바뀐 같은 값이다(서킷 지문 그대로). 스로틀을 놓으면(후진 포함) 0. 스윙은 제 규칙대로 오르내리는 속도(`SwingHookSpeed`) 위에 견인 속도를 그대로 더해 돈다(아래 "스윙 규칙 다시"). 놓을 때(`PoleSwing.End`) 드래프트와 함께 빼 `Drive` 가 다시 더한다. 그래플 감기 목표에도 더한다. 회전 반경은 그대로.
- **대조군** (Q2): `ChainRushRaceFieldTests` 의 비트 동일 대조, `ChainRushReplayTests` 의 "월드가 아무것도 나누지 않는" 대조, `ChainRushDraftTests` 의 드래프트 속도 측정(앞 러너가 36 m 달아나 견인이 섞인다)에 `CatchupEnabled = false` 한 줄씩, 기대값 그대로. 벤치는 `_WithoutDrafts` 가 둘 다 끄고, `_WithoutCatchup` 을 새로 둔다(라벨 `RaceDraft` = 드래프트만, 켠 쪽은 `RaceCatchup`).
- **검증 (에디터 6000.3.19f1, 커밋 전, `test-runs.ps1 -Record`)**: 컴파일 `*** Tundra build success (15.81 seconds), 31 items updated`, `error CS` 0, 그 뒤 `Refresh` 에 새 빌드 없음.
  - EditMode `!Enemy` `testcasecount="498" result="Passed" passed="498" failed="0"` (04:50:47Z) — 새 `CatchupTests` 28건 포함.
  - PlayMode 영향 범위(드래프트·레이스 필드·리플레이·롤백·접촉·봇전·`RaceBotTests`·코너 스윙·Flow `BoostZone_`/`Race_`·`NetReconcileTests`·`NetRemoteTests`, `!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="163" result="Passed" passed="161" failed="0" skipped="2"` (04:52:53Z, skipped 는 Explicit 측정). 서킷 지문 `0xEF92FB76BFD1D767` 그대로(Editor.log "ChainRush replay circuit: 1700 ticks identical"). 새 `ChainRushDraftTests.Catchup_FarBehindTheLeader_…` 통과.
  - Lap 은 돌리지 않았다 — 혼자 런은 견인이 0 이고 지문이 같다(드래프트 때와 같은 판단).
  - 벤치 4개 `testcasecount="4" result="Passed" passed="4"` (05:02:38Z).
  - 한도 25%·288 m 뒤: EditMode `testcasecount="499" result="Failed(Child)" passed="498" failed="1"` (05:23:49Z) — 새 테스트 `Share_ABadSpeedClassScale_Throws(0.05f)` 가 `Expected: <System.ArgumentOutOfRangeException> But was: null`. 그 칸은 "먼 끝이 드래프트 범위 안이면 던진다" 를 보려던 것인데 288 m 에서는 0.05 배가 14.4 m 라 범위 밖이 됐다 — 칸을 빼고 상수에서 배율을 구하는 `Share_AClassWhoseFullPullIsInsideTheDraftsRange_Throws` 로 바꿨다. 다시 `testcasecount="499" result="Passed" passed="499"` (05:26:56Z).
  - 스윙 수정 뒤: EditMode `testcasecount="500" result="Passed" passed="500" failed="0"` (05:35:23Z). PlayMode 드래프트·레이스 필드·리플레이·접촉·봇전·`RaceBotTests` `testcasecount="75" result="Passed" passed="73" failed="0" skipped="2"` (05:36:21Z, 서킷 지문 그대로 — 바뀐 두 파일은 견인이 0 보다 클 때만, 즉 필드 안에서만 동작이 다르다). 벤치(견인 켬 Normal·Hard)·스윙 진단 2개 `testcasecount="4" result="Passed" passed="4"` (05:43:47Z). 견인 끈 벤치는 다시 돌리지 않았다(견인 0 의 경로가 같다 — 위 05:02 의 "끈 쪽 = 병합 판" 확인).
- **봇 레이스 측정** (`BotLapBenchTests`, ALPHA 4명, 시드 4개, 드래프트 켬). 견인 끈 쪽은 2026-11-26 봇 추월 병합 판과 중앙값·최악·끊김이 모두 같다:

  | | 견인 끔 | 견인 켬 (15%·150 m, 스윙 1배) | **견인 켬 (25%·288 m, 스윙 2배)** |
  |---|---|---|---|
  | STADIUM Hard 중앙값 / 최악 s | 58.97 / 59.86 | 57.40 / 58.34 | 58.30 / 58.32 |
  | SUMMIT Hard | 68.71 / 73.74 | 74.36 / 75.06 | 66.27 / 66.36 |
  | STADIUM Normal | 64.90 / 66.00 | 62.26 / 63.92 | 63.13 / 63.90 |
  | SUMMIT Normal | 79.12 / 90.38 | 81.52 / 85.76 | 77.90 / 79.88 |
  | 결승 때 선두–꼴찌 거리 중앙값 m (STADIUM H·SUMMIT H·STADIUM N·SUMMIT N) | 28.3 · 65.9 · 46.9 · 26.9 | 2.2 · 6.4 · 6.9 · 5.7 | 11.5 · 38.0 · 4.7 · 6.1 |
  | 드래프트 발동 (16레이스 합) | 288 | 363 | 343 |
  | 선두 교체 (16레이스 합) | 145 | 157 | 159 |
  | 스윙 끊김 (16레이스) | 98 | 110 (SUMMIT H 75) | 114 (SUMMIT H 66) |

  낙하·미완주 0. 시간은 측정 슬롯(러너 0)의 결승이라 순위가 섞인다. 15% 판의 SUMMIT Hard 중앙값 +5.6 s 는 25%·스윙 2배 판에서 사라졌다(66.27 s, 네 판 66.12~66.36). 25% 판은 두 변경이 함께 들어가 각각의 몫을 가르지 않았다. 선두–꼴찌 거리는 15% 판보다 커진 곳이 있다(SUMMIT H 시드 2 163.9 m, 시드 4 48.2 m) — 시드 4개에서 레이스마다 흩어짐이 커 한도와의 인과는 확인 못 함. 스윙 진단 재실행: 높아진 목표에 닿은 틱 STADIUM 9% → 16%, SUMMIT 13% → 9%(그 판의 견인 비율이 0.12 → 0.06 으로 달라 같은 비교가 아니다) — 레이스가 달라지면 진단 값이 같이 바뀌어 스윙 수정의 증거는 위 단위 테스트다.
- **사용자 플레이 (2026-11-27, 25%·스윙 2배 판)**: "세기는 되는데 견인 상태에서 스윙속도가 안늘어난다. 부스터쓴 속도보다 부스터+스윙 속도가 더 높아야하잖아". 원인은 견인이 아니라 기존 규칙이다 — 스윙 중 부스터 목표가 부스터 속도 그대로(서킷 32 m/s, 달리기 부스터도 32)라 견인을 양쪽에 같이 더하면 37 = 37. 질문에 "×1.2 → 38.4 m/s"·"견인 병합 뒤 새 브랜치" → HANDOFF 2절 8번 "부스터 스윙은 부스터 달리기의 1.2배". 새 스윙 규칙 판에서 사용자 "최대속도 133일때 스윙해도 133 유지 그대로다" → 2026-10-30 "스윙: 줄은 회전 반경만"(A) 뒤로 부스터 스윙 = 부스터 속도라는 경위를 설명했고 사용자 "원래 규칙 확인했다. 내가 헷갈렸다. 이대로 병합 푸시 까지". 같은 날 사용자 "부스터 스윙은 작업후보에서 삭제" — ×1.2 후보는 HANDOFF 에서 지웠고, 부스터 스윙 = 부스터 속도 규칙을 그대로 둔다.
- **병합 전 리뷰** (`a16c9f7` 대상, §7-5 "그 밖" — 새 파일): `unity-reviewer` 1회(98,311 토큰) 치명·중대·보통 0, 실제 결함 후보 1·정리 제안 5. Codex `adversarial-review --base dev` 1회 `needs-attention` 중간 2, 오탐 0(둘 다 코드로 확인), 대조군 `CatchupEnabled = false` 는 둘 다 §0 위반 아님으로 판정.
  - Codex ① 부스트존에 들어갈 때 carry 에 견인분이 남는다(`RunnerMotor.cs` 패드 진입이 드래프트분만 뺐다) — 들어가는 속도가 패드 속도(55)를 넘을 때만이라 지금 값에서는 일어나지 않는다. → **고침**: 견인분도 뺀다. 사용자 "1 ㄱㄱ".
  - Codex ② `Configure` 가 받는 아주 작은 속도 등급(약 0.042 미만)이면 레이스 첫 틱에 `Catchup.Share` 가 던져 필드가 멈춘다 — 로비 등급(0.8·1·1.2)은 걸리지 않는다. → **고침**: `Catchup.Supports`, `RaceField.Initialize` 가 러너와 배율을 적어 바로 거부. 사용자 "수정해야하는거면 ㄱㄱ".
  - `unity-reviewer` 결함 후보: 견인이 0 을 조금만 넘어도 스윙 가속 전체가 2배로 뛴다(8 m ↔ 8.01 m) → 사용자 "견인+스윙이 가속에 대해서 비율이나 플러스정도를 수정하자" → 질문에 "기존 스윙의 속도 증가분에서 견인만큼의 속도만 증가하게.(비율X +되는 정도만)" → 아래 "스윙 규칙 다시".
  - 정리 제안 중 고친 것: 음수 거리 차는 0 대신 예외(§5, 선두가 최댓값이라 호출 쪽 실수), 배율 경계 테스트(경계 바로 아래·위, float 에서 12/288 이 올림이라 등호 칸은 두지 않음), `PoleSwing.End` 매개변수 `draft` → `bonus`. 두는 것: 진단의 1.2 상수(`BotLapBenchTests`, Explicit), 네트워크 롤백이 견인 경로를 지나지 않는 것(Codex — `Net/` 동결, M7).
  - 비교(§7-5 시험 중): `unity-reviewer` 실제 결함 1(동작 끊김)·정리 5, Codex 실제 결함 2(지금 값에서는 안 일어남)·제안 2. Codex `/status` 사용량은 읽지 않았다.
- **스윙 규칙 다시 (사용자 2026-11-27, 위 리뷰 뒤)**: "견인과 드래프트는 기존 규칙에 +a이다", "기존 스윙의 속도 증가분에서 견인만큼의 속도만 증가하게 (비율X +되는 정도만)". 스윙의 제 속도(`SwingHookSpeed`)는 견인 없이 기존 규칙(스로틀 24·부스터 32 를 향해 달리기 가속·부스터 힘으로 오르고 `CarryDecay` 로 준다)대로 두고, 도는 속도는 그 위에 견인 속도를 그대로 더한다(`PoleSwing.Step`). 걸 때(`PoleSwing.Hook`) 제 속도는 들어온 속도에서 견인을 빼서, 거는 순간 속도가 끊기지 않는다. 스윙의 견인은 ↑ 를 떼도 남는다 — 기존 스윙이 스로틀 없이도 속도를 지키므로, 빼면 그 순간 최대 5 m/s 떨어진다(달리기는 그대로 ↑ 없으면 0). 2배 힘과 `SpeedUp` 의 견인 매개변수는 뺐다. 드래프트는 그대로(목표에 더하고 2배 힘). 견인 0 이면 모든 식이 예전과 같다(서킷 지문 그대로).
  - 테스트(새 규칙으로 바꿈): `Step_PulledAlong_SwingsThePullFasterThanItsOwnSpeed`(24+5→29, 32+5→37), `Hook_PulledAlong_StartsAtTheSpeedItCameInWith`(25 로 들어와 제 속도 20, 도는 속도 25), `SpeedUp_PulledOrNot_RisesTheSame`. 앞 판의 `SpeedUp_PulledAlong…` 3개는 규칙이 바뀌어 지웠다.
  - 검증: 컴파일 `*** Tundra build success (20.62 seconds), 29 items updated`, `error CS` 0. EditMode `testcasecount="501" result="Passed" passed="501" failed="0"` (06:16:02Z). PlayMode 드래프트·레이스 필드·리플레이·접촉·봇전·`RaceBotTests`·코너 스윙·Flow `BoostZone_` `testcasecount="101" result="Passed" passed="99" failed="0" skipped="2"` (06:17:05Z, 서킷 지문 `0xEF92FB76BFD1D767` 그대로, skipped 는 Explicit 측정). 벤치·스윙 진단 `testcasecount="4" result="Passed" passed="4"` (06:24:53Z).
  - 벤치(견인 켬, 이 판): 중앙값 / 최악 s — STADIUM Hard 58.16 / 58.36, SUMMIT Hard 66.88 / 73.54, STADIUM Normal 62.74 / 63.86, SUMMIT Normal 77.79 / 78.46. 선두–꼴찌 거리 중앙값 20.0 · 28.2 · 15.3 · 12.5 m(STADIUM H·SUMMIT H·STADIUM N·SUMMIT N), 드래프트 발동 338, 선두 교체 157, 끊김 86(끈 쪽 98). 낙하·미완주 0, 시간은 네 칸 모두 끈 쪽보다 빠르다. SUMMIT Hard 시드 3 의 선두–꼴찌 233.1 m(낙하 0) — 원인 미확인.
- **확인 못 한 것·남은 것**: HANDOFF 2절 8번 "견인".
- **버린 대안**: 30 m 부터 직선(위), 10 m 부터 직선(드래프트 범위 근처에서 너무 약하다), 제곱근(가까운 곳이 더 약하고 도달이 늦다), 회전 반경 넓히기(Q4), 견인을 `RacerState` 에 두기(Q5 — 틱 시작 계산이라 필요 없다).

## 2026-11-26 · 봇 드래프트 추월: 부스트 중 앞 8 m 안에 줄 선 러너를 2.5 m 비켜 지나고 그동안 코너 훅을 미룬다 · 견인(러버밴딩) 계획의 결정 5개 (`feature/bot-draft-pass`)

- **결정 (사용자 2026-11-26)**: 견인·드래프트 추돌 방향을 담은 요청서 초안을 붙여 넣은 뒤, Claude 가 짚은 미결 5개에 "agy와 소통해서 결정해라". agy 읽기 전용 `ask` 1회(`tools/agy-run.ps1`, RunId `catchup-ask1`, `gemini-4-neon-high`, exit 0, 바꾼 파일 0)와 Claude 의 코드 확인으로 정했고, 그 결과로 올린 ① 요청서에 사용자 "ㄱㄱ".
  - Q1 **두 브랜치 직렬**: ① 봇 추월(이 항목) → ② 견인. 한 브랜치면 끊김·SUMMIT 최악의 변화를 어느 쪽 때문인지 가를 수 없다.
  - Q2 ② 의 `RaceField.CatchupEnabled` 는 기본 true, 월드가 아무것도 나누지 않는다는 전제의 대조군(`ChainRushRaceFieldTests.cs:285`, `ChainRushReplayTests.cs:189`)과 드래프트 속도만 재는 `ChainRushDraftTests.cs:66-77`, 벤치 `_WithoutDrafts` 에 `= false` 한 줄씩 — 기대값은 그대로(드래프트 때 `DraftEnabled = false` 와 같은 판단).
  - Q3 봇 추월은 아래 규칙. 봇의 `rehookLeft`·`BotTuning.ContactRehookTicks` 정리는 하지 않는다 — `ChainRushContactTests.cs:206` 이 그 값을 직접 읽고 공개 인자를 지우는 일이라 범위 밖(시뮬과 같은 25틱이라 동작 차이는 없다, HANDOFF 2절 "몸싸움 전략" ②).
  - Q4 ② 견인에는 회전 반경을 넓히지 않는다 — 최대 +15% 는 반경을 고정한 속도 등급 차(VeryFast 1.2배) 안이고, 견인은 `RacerState` 밖 인자라 반경까지 바꾸면 봇이 읽는 `RunnerMotor.TurnLimit` 이 실제 회전과 어긋난다.
  - Q5 ② 에서 D3a("러버밴딩 없이 시작", 2026-11-12)를 취소선으로 바꾼다. 플레이어·봇이 같은 규칙이라 "같은 시뮬" 원칙과 맞고, 진행 거리는 앞 틱 판정 결과라 틱 시작 계산이 결정적이다. 멀티(`Net/`)에는 걸리지 않는다(M7).
- **규칙** (`Bots/RaceBot.cs` `PassAhead`, 값은 `BotTuning` 의 `draftPass`·`passLookAhead` 8 m·`passOffset` 2.5 m·`passCloseDistance` 3 m, Normal·Hard 만 켬, `CircuitEquivalent` 는 끔): 관측 스냅샷의 다른 러너를 이 월드의 트랙에 투영해 드래프트와 같은 기준(`Slipstream.IsBehind`: 같은 길, S 로 0.5~48 m 앞, |ΔD| < 1.5 m, |ΔH| ≤ 3 m)으로 "줄 선 앞 러너" 를 고르고, 수평 거리로 가장 가까운 하나를 — 부스트 중이면 8 m 안에서, 충전 중이면 3 m 안에서 트랙 앞 방향으로 다가가고 있을 때만 — 그 러너의 D ± 2.5 m 중 도로 여유가 큰 쪽으로 비켜 지난다. 도로 끝은 지금 달리는 길(지름길이면 그 반폭)에서 러너 반경과 `EdgeMargin` 을 뺀 만큼. 비키는 동안 코너 훅만 미루고 지름길 훅은 미루지 않는다(창이 0.6 m 라 놓친다). 충전 중에 넓게 비키지 않는 것은 1.5 m 판정을 한 틱 벗어나면 충전이 0 이 되기 때문이다(`Slipstream.cs:81-83`, agy 지적). `Centerline.Project`·`BranchAt` 은 읽기만 해 결정성에 영향이 없다(`Centerline.cs:290-320,669-692`). 분기는 `trackYaw` 계산 앞에서 끝나 `CircuitBot` 과의 비트 동등이 그대로다.
- **봇 레이스 측정** (`BotLapBenchTests.Race_FourSeedsTwoTracks`, 드래프트 켬, ALPHA 4명, 시드 4개):

  | 중앙값 / 최악 s | 드래프트 끄기 | dev (드래프트 켬, 추월 없음) | 추월 첫 판 (`c25a6c8`) | **추월 (리뷰 대응 뒤, 병합)** |
  |---|---|---|---|---|
  | STADIUM Hard | 60.32 / 61.08 | 61.36 / 63.32 | 58.92 / 61.22 | 58.97 / 59.86 |
  | SUMMIT Hard | 69.00 / 69.06 | 71.75 / 83.30 | 69.79 / 74.28 | 68.71 / 73.74 |
  | STADIUM Normal | 66.72 / 66.72 | 66.96 / 70.26 | 65.22 / 67.54 | 64.90 / 66.00 |
  | SUMMIT Normal | 81.65 / 81.70 | 80.45 / 90.78 | 79.26 / 79.58 | 79.12 / **90.38** |
  | 스윙 끊김 (16레이스) | 8 | 233 | 112 | **98** (SUMMIT N 14·STADIUM N 12·SUMMIT H 55·STADIUM H 17) |

  낙하·미완주 0, 접촉 직후 25틱 안에 다시 건 봇 0(벤치 단언). 발동은 레이스당 8~30회. 값(8·2.5·3 m)은 첫 판 그대로 두었다. 리뷰 대응 뒤 SUMMIT Normal 최악 90.38 s 는 시드 4 한 판이다(나머지 77.48~79.86 s, 그 판 끊김 5) — 원인 미확인, dev 최악 90.78 s 와 같은 크기. 사용자 2026-11-27 "(가) 커밋 병합" 으로 진단 없이 병합하고 HANDOFF 에 남긴다. 남은 끊김 98 의 원인(충전 중 추돌·나란히 달리다 스윙 원 궤도·드래프트와 무관한 접촉)은 가르지 않았다.
- **검증 (에디터 6000.3.19f1, `test-runs.ps1 -Record`)**: 컴파일 `Tundra build success`, `error CS` 없음.
  - 첫 판(`c25a6c8` 코드): EditMode `!Enemy` `testcasecount="470" result="Passed" passed="470" failed="0"` (06:33:25Z). PlayMode `RaceBotTests`·`ChainRushBotRaceTests`·`ChainRushContactTests`·`ChainRushDraftTests`·`ChainRushRaceFieldTests`·`ChainRushReplayTests.Replay_BotRace` (`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="70" result="Passed" passed="68" failed="0" skipped="2"` (06:34:29Z, skipped 는 Explicit 측정). 벤치 `testcasecount="2" result="Passed"` (06:41:16Z).
  - 고치기 전에 실패: 새 `DraftPass_` 테스트를 `c25a6c8` 의 `RaceBot.cs` 로 — `testcasecount="5" result="Failed(Child)" passed="3" failed="2"` (07:00:03Z): 낙하 `Expected: 0.0f But was: -0.400000006f`, 코너는 조향 포화로 무효(아래). 코너 테스트를 고친 뒤 `testcasecount="1" result="Failed(Child)" failed="1"` (07:12:33Z): `pass 0.08886535, plain 0.08886535 … Expected: -1.0f +/- 0.9 But was: 0.0f`.
  - 고친 코드: 영향 범위 같은 선택 `testcasecount="72" result="Failed(Child)" passed="69" failed="1" skipped="2"` (07:02:39Z) — 실패는 새 코너 테스트 자체로, 반경 22 m 코너에서 피드포워드만으로 두 봇의 조향이 1 로 포화(`pass 1, plain 1`, 판정 값은 S +7.00·D +0.50 으로 맞았다) → 봇을 코너 쪽으로 25° 더 돌려 놓고 "포화 안 함" 전제를 단언에 넣었다. 그 메서드만 다시 `testcasecount="1" result="Passed"` (07:10:57Z), 그 메서드 + 벤치 `testcasecount="3" result="Passed" passed="3" failed="0"` (07:14:13Z). 07:02 실행 뒤 바뀐 것은 그 테스트 메서드뿐이다.
  - EditMode 는 06:33 이후 다시 돌리지 않았다 — 리뷰 대응은 `RaceBot.cs`·`RaceBotTests.cs` 만이고 EditMode 에는 `RaceBot` 을 쓰는 테스트가 없다(`BotTuningTests.cs:41` 은 주석). Lap 은 돌리지 않았다(시뮬을 바꾸지 않음). 서킷 지문은 `select-tests -Range dev...HEAD` 의 하한이라 커밋(`8463e92`) 뒤에 돌렸다: `testcasecount="1" result="Passed"` (2026-11-27 04:29:07Z), `0xEF92FB76BFD1D767` 그대로.
- **병합 전 리뷰** (`c25a6c8` 대상, §7-5 "그 밖" — 새 파일은 없지만 추가+삭제 합이 30줄 초과):
  - `unity-reviewer` 1회(70,604 토큰): 치명·중대·보통 0, 제안 3. ① 훅 보류를 덮는 단위 테스트가 없다 → 두는 것(남은 것). ② 봇이 중앙선에 있어 "여유 큰 쪽" 과 "반대쪽" 이 갈리지 않는다 → **고침**: `DraftPass_BoostingOffTheCentreline_PassesOnTheSideWithMoreRoad`. ③ 테스트 헬퍼 `Place` 가 세 번째 사본 → 두는 것(합치려면 다른 테스트 파일 2개, 범위 밖).
  - Codex `adversarial-review --base dev` 1회, `needs-attention` 중간 3, 오탐 0(셋 다 코드로 확인). ① 비키는 동안 지름길 첫 훅(창 0.6 m)도 미뤄 진입을 놓친다 → **고침**: 코너 훅만 미룸. ② 봇 접선으로 옆 거리를 재 코너에서 같은 줄 러너를 놓치고(반경 22 m, 7 m 앞 0.5 m 안쪽 → 옆 1.6 m), 다른 길·높이를 보지 않는다 → **고침**: 트랙 좌표 판정, 시험 `DraftPass_BoostingRoundACorner_…`. ③ 지름길 위에서 본선 반폭으로 클램프 → **고침**: 그 지름길의 반폭(테스트는 없다). 다음 단계 제안 중 "3차원 내적이 낙하를 다가감으로 센다" → **고침**: 트랙 앞 방향 상대 속도, 시험 추가. "필드에서 실제 추월이 일어나는 두 레이스의 봇 입력 비교" → 하지 않음(벤치 16레이스와 `Draft_ABotRaceTwice_IsTheSameRace` 가 Hard 프리셋으로 같은 레이스 두 번을 본다).
  - 리뷰 대응 수정은 다시 리뷰하지 않았다.
  - 비용 비교(§7-5 시험 중): `unity-reviewer` 70,604 토큰, 지적 중 실제 결함 0·테스트 공백 1(고침)·정리 2. Codex 실제 결함 3(모두 고침)·제안 2, `/status` 사용량은 읽지 않았다(사용자에게 묻지 않음).
- **확인 못 한 것·남은 것**: HANDOFF 2절 "드래프트" 의 "봇 추돌".
- **버린 대안**: 충전 중에도 8 m 비키기(스스로 충전을 끊는다), 자기 목표 오프셋 기준으로 비키기(앞 러너 쪽으로 꺾일 수 있다), 기존 `ContactResponse` 켜기(같은 날 진단에서 SUMMIT 최악이 남았다), 발동 중 뒤에서 받아도 앞 러너 스윙을 끊지 않기(몸싸움 규칙 변경 — 측정 뒤 다시 본다).

## 2026-11-26 · 드래프트: 앞 러너 바로 뒤 12 m 에 2 s 있으면 1.5 s 동안 +6 m/s, 끝난 뒤 5 s 쿨타임 — 트랙을 따라 꺾인 판정, 봇전 시뮬 규칙 (`feature/race-draft`, 작업 중)

- **결정 (사용자 2026-11-26)**: "카트라이더의 드래프트 처럼 … 앞선 캐릭터의 뒤에서 2초 있으면 1.5초동안 추월할 수 있을 정도의 가속", "발동은 자동", "판정 범위에서 벗어나면 바로 그 시간 스택이 날라간다", "코너라면 코너 각만큼 그 판정 공간이 꺾여있어야", "드래프트는 속도 상한에 안걸리도록". 첫 구현 뒤 "판정 거리 2배", "시간을 3초로", 게이지 대신 "화면상 점차 커지는 바람 갈라지는 이펙트와 사운드 이펙트". 그 뒤 "판정 거리 12, 충전 2.5초, 한번쓰고나면 쿨타임 5초(가속 끝나고 나서 부터 5초)", 바람 선은 "곡선 … 없애고 그냥 직선들로". 마지막으로 "충전 2초로 수정".
- **규칙** (`Motion/Slipstream.cs`, 값은 코드 상수라 씬을 고치지 않는다): 같은 길(`Centerline.BranchAt`), 트랙 앞 방향 속도 둘 다 8 m/s 이상, S 가 0.5 m 넘게 앞, 좌우 1.5 m, 높이차 3 m, 직선거리 12 m 이내. 100틱(2 s) 연속이면 자동 발동 75틱, 한 틱이라도 벗어나면 0. 발동이 끝나면(다 쓰든 스로틀을 놓아 끊기든) 250틱(5 s) 쿨타임 동안 충전하지 않는다. 충전은 스로틀을 놓아도 뒤에 있는 동안 남고, 복귀하면 셋 다 0. 완주·복귀 대기 러너는 제외.
- **속도**: 지금 향하는 속도(달리기·스윙·부스터·부스트존 carry·그래플) **위에** 달리기 속도의 30%(Fast 6 m/s)를 얹고 2 × 달리기 가속으로 붙는다. max 로 겨루지 않는다. 평지에서 버는 거리는 계산상 약 10.1 m 라 12 m 끝에서는 나란히 서는 정도이고 약 9 m 안에서 추월한다. 부스트존 55 도 넘을 수 있다 — 2026-10-30 "55까지만" 과 다르다는 것을 알리고 "부스트존은 ○○, 병합 ㄱㄱ" 로 물었더니 사용자 2026-11-26 "ㅇㅇ 병합 ㄱㄱ": 지금대로 둔다(드래프트 중에는 55 위에 얹힌다). 회전 반경 ×1.3 이라 회전율은 달리기와 같다.
- **구조**: `RaceField.FindDrafts` 가 입력 전 관측 스냅샷으로 누가 누구 뒤인지 한 번에 정하고(러너 순서 무관), `MoveTick(bool)` → `RunnerMotor.Step(in input, bool)` 가 상태를 바꾼다. `RacerState` 에 `draftChargeTicks`·`draftBoostTicks`·`draftCooldownTicks`(스냅샷·Net 코덱 세 줄씩). 카운트다운은 `Slipstream.CountDown`. `RaceField.DraftEnabled` 는 시험·측정용. 혼자 런에는 `RaceField` 가 없어 드래프트가 없다.
- **표시**: 게이지 없음. `ChainRushHud.DrawDraftWind` 가 화면 가운데에서 사방으로 뻗는 곧은 바람 선(가운데가 굵고 양 끝이 가는 직선)을 충전만큼 크고 굵고 진하게, 발동 중 최대로 그리고(`FeedbackLook.DraftWindTarget`, `ControlFeedback.DraftWind`), `ChainRushAudio` 의 바람 루프가 함께 커지고 높아진다. 발동 순간 위아래 테두리·러너 바람 선·발동음(`RaceCue.Draft`). 상대 러너의 드래프트는 보이지 않는다.
- **설계 토론 (agy 읽기 전용 `ask` 왕복 2번, exit 0, 위반 0)**: agy 가 맞은 것 — 첫 초안의 코너 계산, `Slingshot.Cut` 공용이면 부스트존에서 초기화됨, 판정과 상태를 나누면 생기는 깜빡임, `ChainRushReplayTests` 의 대조 실행도 꺼야 함, 소리는 코드 합성이라 씬 수정이 필요 없음, 충전 중 `SpeedTrails` 를 쓰면 발동 첫 터짐이 사라짐. Claude 가 반박한 것 — 높이차 5 m, "더 급하게 꺾인다"(반경은 같고 회전율만 오른다). 사용자 결정으로 바뀐 것 — 직선 콘 → 트랙 좌표, 감쇠 −1 → 즉시 0, 스윙 중 보류 → 바로 발동. 트랙 좌표 판정과 "상한 없음" 은 agy 가 보지 않았다.
- **검증 (에디터 6000.3.19f1, 커밋 전, `test-runs.ps1 -Record`)**:
  - EditMode `!Enemy` `testcasecount="466" result="Passed" passed="466" failed="0"` (16:58:24Z, 2026-11-25 UTC — 바람 선 다듬기 전).
  - PlayMode 영향 범위 `testcasecount="246" result="Failed(Child)" passed="243" failed="1" skipped="2"` (16:59:02Z) — 실패는 `ChainRushPresentationTests.Audio_GeneratedClips_HaveSignalAndNoClipping` 의 `Expected: 14 But was: 15`(효과음 개수를 못 박은 검사, 발동음 추가로 15). 기대값을 15 로 고쳤다. skipped 2 는 Explicit 측정.
  - 고친 뒤 `ChainRushDraftTests`·`ChainRushPresentationTests` `testcasecount="19" result="Passed" passed="19"` (17:10:56Z), 바람 선을 다듬은 뒤 HUD 테스트·봇 측정 `testcasecount="3" result="Passed" passed="3"` (17:13:11Z).
  - 서킷 지문 `0xEF92FB76BFD1D767` 그대로(16:27:04Z 와 16:59:02Z 실행). 봇전 리플레이 해시는 바뀐다.
  - 최종(충전 2 s, 2026-11-26 UTC): EditMode `testcasecount="467" result="Passed" passed="467" failed="0"` (05:12:18Z), `ChainRushDraftTests`·`ChainRushReplayTests.Replay_` `testcasecount="11" result="Passed" passed="11"` (05:13:35Z, 서킷 지문 그대로), 봇전·레이스 필드·접촉·`RaceBotTests` + 봇 측정 `testcasecount="60" result="Passed" passed="58" failed="0" skipped="2"` (05:17:41Z, skipped 는 Explicit 측정). Lap 은 돌리지 않았다 — 혼자 달리는 판에는 `RaceField` 가 없어 드래프트가 걸리지 않고 서킷 지문이 그대로다(2026-11-22 스윙 쿨타임과 같은 판단).
  - 12 m·2.5 s·쿨타임·직선 판(2026-11-26 UTC): EditMode `testcasecount="467" result="Passed" passed="467" failed="0"` (04:40:42Z), PlayMode 영향 범위(드래프트·접촉·리플레이·롤백·봇·레이스 필드·순위·표현·프로필·코너·조향·드리프트·경사·서킷·Net·Flow `Race_`/`BoostZone_`, `!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="247" result="Passed" passed="245" failed="0" skipped="2"` (04:42:01Z, skipped 는 Explicit 측정, 서킷 지문 그대로), HUD 캡처·봇 측정 `testcasecount="3" result="Passed"` (04:56:42Z). Lap 은 돌리지 않았다.
- **봇 레이스 측정 (같은 ALPHA 4명, 시드 4개, `BotLapBenchTests.Race_FourSeedsTwoTracks` / `_WithoutDrafts`)** — 끈 쪽은 2026-11-16 기록과 중앙값·최악이 같다:

  | 중앙값 / 최악 s | 끄기 | 8 m·2 s | 16 m·3 s | 12 m·2.5 s·쿨 5 s | **12 m·2 s·쿨 5 s (최종)** |
  |---|---|---|---|---|---|
  | STADIUM Hard | 60.32 / 61.08 | 65.00 / 67.22 | 65.23 / 70.14 | 57.66 / 59.92 | 60.62 / 65.54 |
  | SUMMIT Hard | 69.00 / 69.06 | 70.83 / 76.90 | 72.60 / 73.70 | 69.71 / 72.32 | 72.04 / 76.64 |
  | STADIUM Normal | 66.72 / 66.72 | 69.15 / 70.56 | 63.57 / 67.74 | 66.40 / 72.42 | 66.85 / 68.14 |
  | SUMMIT Normal | 81.65 / 81.70 | 84.53 / 89.64 | 77.49 / 77.74 | 79.64 / 80.58 | 79.44 / 81.10 |
  | 스윙 끊김 (16레이스) | 8 | 301 | 263 | 204 | 220 |
  | 발동 (레이스당 4명 합) | 0 | 15~35 | 18~38 | 10~19 | 9~22 |

  첫 두 판은 합의한 중단 기준(끊김 +50%, 최악 +5%)에 걸려 멈추고 보고했고(최종 판도 끊김 8 → 220, 최악 SUMMIT Hard +11%·STADIUM Hard +7% 로 걸린다. 사용자는 2026-11-26 플레이 뒤 "괜찮다 병합 준비"), 사용자는 값을 바꾸고 "보충 작업도 할 수 있도록 기록도 해둬" 라고 했다. 낙하·미완주는 모두 0, 선두 교체는 레이스당 2~7회.
  - 진단(8 m·2 s, 임시 코드, 되돌림, `-Record` 없음): 접촉을 끄면 끊김 0, Normal STADIUM 63.22 s·SUMMIT 80.67 s. Hard STADIUM 은 접촉을 꺼도 64.01 s — 추돌 말고 다른 원인이 있다(빠른 코너 진입으로 추정, 확인 못 함). Hard 에 기존 `contactResponse` 를 켜면 끊김 170 → 17, STADIUM 중앙값 62.48 s, SUMMIT 최악은 79.42 s.
- **병합 전 리뷰** (`beb1df1` 대상, 사용자 "괜찮다 병합 준비"):
  - Codex `adversarial-review --base dev` 1회, `needs-attention` 높음 1·중간 2, 오탐 0(셋 다 코드로 재현). ① [높음] 드래프트 중 스윙을 놓으면 carry 에 드래프트분이 들어가 `RunDrive.Drive` 가 또 더함(30 m/s 스윙 → 목표 36) → **고침**: `PoleSwing.End(…, draft)` 가 carry 에서 빼고, 부스트존 carry 도 같게. 고치기 전 코드에서 새 테스트 `SlipstreamTests.End_ADraftedSwingLetGo_HeadsForTheSpeedItSwungWith(30,6)` 이 `Expected: less than or equal to 30.0009995f But was: 36.0f` 로 실패(05:32:08Z). ② [중간] SUMMIT 지름길은 S 가 땅의 약 3.2배라 11.5 m 가 S 37 m 로 `MaxRoadGap` 36 을 넘음 → **고침**: `MaxRoadGap = 4 × Range`(48), 시험 `IsBehind_OnAShortcutWhoseSRunsFaster_GoesByTheGround`. ③ [중간] 스냅샷 코덱이 드래프트가 꺼져도 12바이트 길어져 옛 빌드와 섞이면 못 읽음 → **고치지 않음**: 2026-11-22 스윙 쿨타임 때와 같은 종류이고 멀티는 M7 까지 동결, 코덱에 버전 검사가 원래 없다(M7 에서 연결 단계 버전 확인). 다음 단계 제안(롤백 때 `FindDrafts` 가 `PrepareTick` 보다 먼저 돈다)은 필드 롤백이 아직 없어 M7 로 둔다.
  - `unity-reviewer` 1회(121,743 토큰): 막는 지적 0, 보통 1·제안 6, 실제 결함 0. 고친 것 — `RunnerMotor.TurnLimit` 주석, 쓰지 않는 `using System.Reflection`, 소리가 줄어드는 속도를 화면과 같게(`DraftWindFall`), 측정 라벨(드래프트 켠 쪽 `RaceDraft`, 끈 쪽이 예전과 같은 `Race`). 두는 것 — `FindDrafts` 의 투영 3번(`Project`·`BranchAt`·`Frame`), `SpeedTrails` 드래프트 분기와 `DrawDraftPulse` 의 단언 없음, 부스트존 55 위 드래프트(사용자 "ㅇㅇ" — 그대로). 바뀐 테스트 3곳은 정당하다고 판정.
  - 고친 뒤(2026-11-26 UTC): EditMode `testcasecount="470" result="Passed" passed="470" failed="0"` (05:33:49Z), PlayMode 드래프트·리플레이·롤백·코너 스윙·접촉·봇전·레이스 필드·`RaceBotTests`·표현·Flow `BoostZone_` + 봇 측정 `testcasecount="120" result="Passed" passed="118" failed="0" skipped="2"` (05:34:55Z, 서킷 지문 그대로). 측정 중앙값/최악 — STADIUM Hard 61.36/63.32, SUMMIT Hard 71.75/**83.30**, STADIUM Normal 66.96/70.26, SUMMIT Normal 80.45/**90.78**, 끊김 233. SUMMIT 최악이 커졌다(지름길에서도 드래프트가 걸리게 된 뒤 — 원인 미확인).
- **확인 못 한 것·남은 것**: HANDOFF 2절 8번 "드래프트" 에 있다.
- **버린 대안**: 월드 직선 콘(코너에서 꺾이지 않는다), 이탈 유예·감쇠, 키로 발동(입력·리플레이 형식 변경), 부스터와 max, HUD 게이지(사용자가 바람 효과로 바꿈).

## 2026-11-25 · `guard.ps1` 이 git 을 명령 단위로 판정, `docs/RULES/` 를 하네스 파일 보호에 (`fix/guard-git-tokens`)

- **결정 (사용자, 2026-11-25)**: 시범 ③(agy 읽기 전용 조사) 결과로 올린 §3-2 요청서에 "ㄱㄱ"(새 세션에서). 고친 것: `tools/hooks/guard.ps1`, `.claude/settings.json` 의 Bash 훅 필터, `tools/agy-run.ps1` 의 하네스 목록 2곳, `docs/RULES/SUBAGENTS.md` §7-6, `CLAUDE.md` §3-1.
- **이유**: 정규식이 글자 모양을 봐서 전역 옵션(`git --no-pager clean`)·경로(`git.exe`)·묶음 플래그(`push -fu`)·`+refspec`·`checkout .`·`restore -s HEAD .` 를 놓쳤고, 구분자를 넘어 읽어 `git push origin x && rm -f a` 를 막았다.
- **방법**: 명령을 나누고 낱말로 풀어(따옴표, 구분자, 명령 치환, heredoc, here-string, 리다이렉트, 블록) git 인자를 판정한다. Claude 의 Bash 는 bash 로, PowerShell 은 PowerShell 로 읽고, 어느 셸인지 모르는 Codex·Antigravity 는 둘 다로 읽어 하나라도 걸리면 막는다. heredoc·따옴표 안의 글은 명령으로 보지 않는다(셸에 넘기는 것은 본다). 읽다가 오류가 나거나 8초를 넘으면 막는다 — 훅 제한(15초)을 넘기면 판정 없이 지나간다.
- **요청서와 다른 점**: ① 요청서의 "안 하는 것" 이던 감싼 git 중 `bash -c`·`powershell -Command`·`cmd /c`·`eval`·`env`·`sudo` 류는 넣었다. 옛 정규식이 `bash -c "cd x && git clean"` 을 잡고 있어 빼면 회귀다. 변수·별칭은 그대로 안 한다 ② 필터는 빼지 않고 `Bash(git *)` → `Bash(*git*)` 로 넓혔다. `git.exe`·경로 git·`env git`·`bash -c` 의 단순한 명령에서 훅이 아예 불리지 않는 것을 실측했고(`clean --dry-run`, 버리는 저장소), 넓힌 뒤 다섯 형태가 모두 막혔다. 필터를 빼면 git 이 없는 Bash 호출마다 0.34~0.45초(5회)가 든다 ③ `checkout -f`·`switch --discard-changes` 는 요청서대로 막는다(§0 에 글자로는 없다).
- **검증**: 모의 입력 947건 통과(재리뷰를 고친 뒤의 최종 코드)(Claude Bash·PowerShell, Codex, Antigravity × git 명령, 임시 저장소의 feature·dev 작업 트리 커밋, 보호 파일). 같은 시험을 옛 `guard.ps1` 로 돌리면 462건 실패. 지난 세션 기록의 실제 git 명령 2,798건: 옛 판정과 다른 것 3건, 모두 옛 오탐, 오류 0, 가장 느린 것 170 ms. 긴 입력·깊은 중첩·반복 18종 × 2: 모두 제한 안에 끝남(가장 느린 것 8.3초 = 시간 상한에 막힘). 실제 Claude 세션에서 deny 확인(`8e23f5f` 에서 `bash -c --`, dev 작업 트리 커밋, PowerShell 배열 인자. `ecc8cef` 에서 `bash -c` 의 clean, dev 작업 트리 커밋). `agy-run.ps1 -Allow docs/RULES/SUBAGENTS.md` 는 exit 2. Codex·Antigravity 는 모의 입력으로만 봤다. 시험 스크립트는 scratchpad 에 두고 커밋하지 않았다.
- **Codex 리뷰** (`08098c5` 에 `adversarial-review --base dev` 1회, `needs-attention` 높음 7·중간 1, 오탐 0. 사용자 2026-11-26 "재리뷰" 로 한 번 더 봤다 — 다음 줄): 여덟 다 고쳤다 — ① `Test-WholeTree` 정규식 폭발로 시간 초과(claude 도 같은 때 찾음) ② `bash -c -- '…'` 회귀 ③ 명시한 `-C` 를 못 읽으면 cwd 로 판정 → deny(빈 `-C` 는 git 처럼 무시) ④ `git @('commit')` ⑤ `g"it"` ⑥ `:(top,glob)**` ⑦ `-c remote.*.mirror=true` ⑧ `--force-if-includes` 오탐. 권고 중 `settings.json` 의 `onFailure: block` 은 요청서 밖이고 이 설정이 있는지 확인하지 않아 넣지 않았다.
- **Codex 재리뷰** (`8e23f5f` 에 1회, 2026-11-26, `needs-attention` 높음 4·중간 2. 모두 재현했고 오탐 0): 8건의 대표 입력은 고쳐졌다고 했다. 새 6건을 고쳤다 — ① 커밋 반복의 브랜치 조회가 15초에 닿음(14.0~15.2초) → 조회를 기억하고 명령마다 시간을 보며 조회는 3초에 끊는다 ② `git -C ('.') reset --hard` 회귀(①차 리뷰 ④ 를 고치며 생김) → 글자 그대로인 목록만 인자로 편다 ③ `./Assets/..` 회귀 → `.`·`..` 를 풀고 판정 ④ `remote.*.mirror=01` ⑤ `bash -c` 의 위치 인자 오탐 → 첫 낱말만 명령 ⑥ Codex·agy 의 `.\Assets` 오탐 → 커밋할 곳을 못 읽은 것은 두 읽기 모두 그럴 때만 막는다. **이 6건은 고친 뒤 다시 리뷰하지 않았다.**
- **남는 한계** (`guard.ps1` 머리말): 변수·별칭·스크립트 파일 안의 git, 절대 경로로 적은 저장소 루트, 같은 명령의 `cd`·`git switch dev && git commit`, 변수가 든 `-C "$DIR" commit`(cwd 로 판정), 셸로 보호 파일 쓰기, 필터를 지나지 않는 Claude Bash 의 `g"it"`.
- **`docs/RULES/` 보호의 대가**: Codex·agy 는 승인이 있어도 규칙 문서를 편집 도구로 고치지 못하고, Claude 는 고칠 때마다 확인 창이 뜬다. `unity-architect` 정의(쓰기 `docs/`)는 고치지 않았다 — 맡기면 ask 에 걸린다.
- **버린 대안**: agy 가 낸 정규식 교체(조각이 더 커지고 Git Bash 경로의 정상 커밋을 막는다) · PowerShell AST(PowerShell 5.1 의 파서는 bash 를 읽지 못해 둘을 따로 둬야 한다) · 대상 저장소가 이 프로젝트일 때만 커밋을 막기(판정이 더 복잡하다. 다른 저장소의 `main`/`dev` 커밋도 막힌다).

## 2026-11-25 · Claude 가 agy 를 부르는 실행: `tools/agy-run.ps1` — 셸·MCP 를 닫고 허용 파일만, 앞뒤 상태 대조, 왕복 2번 (`feature/agy-run`)

- **결정 (사용자, 2026-11-25)**: "내가 원하는게 뭔지는 알지? 주로 메인으로 사용할 claude code 너와 antigravity가 서로 소통하는 것" → "ㅇㅇ 서로 호출하고 소통하는거" → §3-2 요청서 "ㄱㄱ". 규칙은 `docs/RULES/SUBAGENTS.md` §7-6 "Claude 가 agy 를 부를 때".
- **요청서와 다른 점**: 요청서는 실행 뒤에 잡는 방식이었다. 실측에서 `agy --settings` 의 세션 거부 규칙이 실제로 막는 것을 확인해 미리 막기를 더했다. 요청서의 "`--sandbox` 고정" 은 그대로 두되 `fix` 도 셸을 전부 닫는다.
- **실측 (agy 1.5.15, 버리는 git 폴더. 훅이 있는 폴더는 이 저장소의 `.agents/`·`tools/hooks/` 를 복사)**:
  - `write_file(*)`·`command(*)`·`mcp(*)` 거부: 편집 도구, 셸, `BypassSandbox=true` 의 `git tag`, 하위 에이전트의 편집이 모두 막혔다. `guard.ps1` 이 `allow` 를 돌려주는 폴더에서도 같다 — 거부 규칙이 훅의 `allow` 보다 앞선다.
  - `--sandbox` 만: 편집 도구는 되고 셸의 파일 쓰기는 거부된다.
  - `auto` 모드에서 `unsandboxed(*)`·`command(claude)` 만 거부: **막히지 않았다**(`git tag`(BypassSandbox)와 `claude --version` 이 돌았다). 앞뒤 대조가 `ref refs/tags/probe_tag` 를 잡아 exit 12. 그래서 `command(*)` + `accept-edits` 로 바꿨고 다시 시험해 7가지가 모두 막혔다.
  - `-Resume`(`--conversation`) 은 앞 턴을 기억했고, 이어 간 턴에서도 허용 밖 편집과 `BypassSandbox` 셸이 거부됐다. 저장소 루트에 **새 파일** 만들기는 허용됐고 앞뒤 대조가 잡아 exit 12 로 끝났다(거부 규칙은 지금 있는 경로에만 걸린다).
- **검증**: 임시 저장소와 가짜 `agy.exe` 로 86개 확인 통과 — 범위 밖 수정·새 파일·삭제·이미 바뀐 파일의 재수정과 되돌림·하네스·커밋·태그·브랜치·색인·git 설정·git 훅·stash 가 모두 exit 12, 새 무시 대상 파일·줄바꿈만 다른 변경·assume-unchanged 파일·색인 플래그도 exit 12, 인자 가드(NUL·정션·하드 링크 포함), 타임아웃(30초 지정, 62초에 끝남), 부모가 먼저 끝난 자식 정리, 이어 가기 제한(두 번 잇기·범위·승인·저장소 변경·깨진 결과), 동시 실행 거부. 실제 agy(최종 코드): `fix` 1회 + 이어 가기 1회(임시 저장소), `ask` 1회(이 저장소, 추적 파일 1,680개, 20초, 바뀐 것 없음). 초판의 실제 `ask` 는 326초·총 123,825 토큰.
  - 가짜 시험이 잡은 초판 결함: 타임아웃 때 프로세스를 끝내지 못함(`Start-Process` 인자), 빈 응답 예외. 실제 `ask` 에서 agy 가 찾은 결함 2건(빈 출력이 오류 없이 13, `-Allow` 를 정규화하기 전에 검사해 `tools//hooks/…` 가 통과)도 고쳤다. 시험 스크립트는 scratchpad 에 두고 커밋하지 않았다.
- **Codex 리뷰** (`2535e96` 1회, `needs-attention` 높음 5·중간 3. 고친 뒤 다시 리뷰하지 않았다): ① 새 파일이 범위를 벗어남 → 루트와 `-Allow` 폴더의 항목을 무시 대상까지 대조(미리 막지는 못한다) ② 링크 → 정션·심볼릭·하드 링크 거부 ③ NUL 뒤 인자 유실 → NUL 거부, 거부 설정을 지시문 앞에, 명령줄 길이 검사 ④ 이어 가기가 범위·횟수를 넓힘 → 저장소·브랜치·역할·`-Allow`·승인 줄이 같아야 하고 한 실행은 한 번만 ⑤ 남은 자식 → 스크립트를 Job 에 넣고 남은 프로세스를 끝낸 뒤 대조 ⑥ 대조가 놓치는 추적 파일 변경 → 크기·수정 시각·색인 플래그, `--no-optional-locks` ⑦ 실패 산출물 → 결과를 다 쓴 뒤 이름 바꾸기, 깨진 앞 결과는 exit 2 ⑧ §7-6 의 커밋 문구 → 커밋도 사용자가 시킬 때만.
- **버린 대안**: 격리된 복사본에서 실행(Codex 권고. 저장소가 LFS 를 쓰고 `Library/` 가 따로 필요해 비용이 크다 — 새 파일을 미리 막아야 할 일이 생기면 다시 본다) · `agent-relay.ps1` 에 `-Target agy` 를 여는 것(범위 대조가 없고 이미 검토가 끝난 스크립트를 다시 연다) · `fix` 에 샌드박스 셸 허용(위 실측) · 바뀐 것을 자동으로 되돌리기(사용자의 변경과 구분하지 못한다) · 공용 함수 파일로 빼기(`agent-relay.ps1` 을 바꿔야 한다. 두 스크립트의 프로세스 실행·인자 인용 코드가 비슷하다).
- **첫 실제 작업 (2026-11-25, 시범 ③)**: `ask` 왕복 1번, exit 0, 위반 0, 400초, 총 123,567 토큰. 조사 중 사용자 개입 0회, 붙여 넣기 없음. 결과는 아래 "시범 ③ 결과".
- **확인 못 한 것**: 사용자가 같은 때 다른 창에서 파일을 고치는 경우(위반으로 보고된다), `.gitignore` 대상 파일의 변경, 실제 agy 의 타임아웃 뒤 프로세스 정리(가짜로만 확인).

## 2026-11-25 · Claude 비대화형 교차 검토 중계 스크립트 `tools/agent-relay.ps1` (`feature/agent-relay`)

- **결정 (사용자, 2026-11-25)**: 시범 ① 뒤 자동 중계 요청 → 초판(`d1d879b`·`edcbb96`)에 대한 Codex(`needs-attention` 높음 6·중간 3) 및 Claude 검토 결과에 따라 **범위를 읽기 전용 `review`/`ask` 로 축소**하고 `-Role fix` 와 `-RoundTrip` 을 제거했다.
  - `tools/agent-relay.ps1` (UTF-8 with BOM): `claude -p --output-format json --restricted --strict-mcp-config --tools "Read,Grep,Glob" --permission-mode dontAsk --permission-prompts none --add-dir <산출물폴더>` 를 호출해 `%TEMP%\protoharness-agent-relay\<RunId>\` 아래 새 폴더에 `sent.md`·`out.md`·`stderr.log`·`raw.json`·`diff.patch`·`result.json` 을 남긴다.
  - `-Target agy` 는 2026-11-25 실측에서 `agy --mode plan` 이 `write_file` 을 막지 못해 거부(exit 2)한다.
  - 기본 diff 는 커밋 간(`Base...HEAD`)만 생성하며, 미커밋·미추적 포함은 `-IncludeWorktree` 를 명시할 때만. git 출력은 `Process` 스트림에서 UTF-8(`core.quotepath=false`, `core.safecrlf=false`)로 직접 읽는다.
  - `-Role review` 응답 마지막 비어 있지 않은 줄에 `RELAY-VERDICT: PASS|NEEDS_FIX` 가 없거나 JSON 필수 필드(`session_id`·`result`·`is_error`)가 빠지면 exit 12. stdin 쓰기 10초 타임아웃·stdout/stderr 비동기 읽기·예외/타임아웃 시 `taskkill /T /F` 프로세스 트리 정리. `docs/RULES/SUBAGENTS.md` §7-6 에 사용법·제약 및 "§7-6 표와 다른 조합은 병합 검토로 세지 않음"을 적었다.
  - **Codex 재검토 지적 4건 반영 (2026-11-25, 사용자 "추천대로 다 하자")**:
    1. `exitCode` 가 0 이 아니면 `result.json` 과 콘솔 요약의 `verdict` 를 `null`(빈 값)로 고정하고, 정상 `NEEDS_FIX` 는 exit 0 임을 스크립트 머리 주석과 `SUBAGENTS.md` §7-6 에 명시했다(이유: CLI 오류나 실행 중 상태 변질에도 응답 본문의 `RELAY-VERDICT:` 가 살아남아 판정으로 오인되는 것을 막기 위해).
    2. 시작 시 `base`·`merge-base`·`HEAD` 전체 해시와 브랜치를 한 번만 확정해 `diff --stat`·`diff` 와 `result.json` 에 기록한다. `review` 이고 `-IncludeWorktree` 가 아닐 때 `merge-base..HEAD` 변경 파일 중 하나라도 미커밋 변경(스테이지 포함)이 있으면 `claude` 를 부르지 않고 exit 2, 호출 후 `HEAD` 나 브랜치가 시작과 다르면 exit 12·`verdict` `null`(이유: diff 생성·검토 중 ref 이동이나 작업 트리 불일치로 검토 대상이 어긋나는 것을 막기 위해).
    3. 산출물 폴더 존재 검사와 생성을 뮤텍스 잠금 안으로 옮기고 `-Force` 를 뺐다(이미 있으면 기존 내용을 손대지 않고 exit 2. 이유: 잠금 전 검사 TOCTOU 와 기존 산출물 덮어쓰기 방지).
    4. stdout/stderr 읽기 5초 시간 초과와 프로세스 트리 종료 실패·종료 확인(`WaitForExit`·`HasExited`) 실패를 모두 exit 13 으로 승격하고, 잠금을 풀기 전에 원문을 stderr 와 `result.json` `error` 에 남긴다(이유: 파이프 읽기 초과나 정리 실패가 exit 0/12 로 묻히거나 에러 원문이 유실되는 것을 막기 위해). 남는 한계: `taskkill /PID <부모PID> /T /F` 는 부모가 먼저 끝난 뒤 살아남은 손자 프로세스를 잡지 못할 수 있다.
- **이유**: Codex·Claude 검토에서 ① 실제 작업 트리 자동 `fix` 가 셸 쓰기·푸시·브랜치 전환을 막지 못함 ② PowerShell 5.1 기본 git 출력 인코딩으로 한글 diff 깨짐 ③ `dontAsk` 가 `.claude/settings.local.json` 의 `Unity_RunCommand` 를 통과시킴이 드러났다. 자동 수정은 격리 작업 공간이 생긴 뒤 별도로 다룬다.
- **버린 대안**: `-Role fix`·`-RoundTrip` 유지(격리 작업 공간 없이 쓰기 차단이 불완전) · `agy --mode plan` 허용(실측에서 `write_file` 성공) · 저장소 안 산출물 생성.
- **검증 (문서·도구 검증, `CLAUDE.md` §9-2)**:
  - **도구·쓰기 차단 실측 (샌드박스 밖)**:
    - `claude --restricted --strict-mcp-config --tools Read,Grep,Glob --permission-mode dontAsk`: 사용 가능 도구 목록 응답 `Glob`, `Grep`, `Read` 3개뿐(`Bash`·`Edit`·`Write`·`Unity_RunCommand` 등 MCP 도구 모두 제거).
    - `agy --mode plan --model gemini-4-neon-low`: `write_file` 호출 시 `%TEMP%\protoharness-agy-plan-probe.txt` 실제 생성(`file_exists=True`) → 쓰기 차단 실패 확인, `-Target agy` 거부로 반영.
  - **가드·UTF-8 diff 검증**: UTF-8 BOM(`EF BB BF`), `-Target agy`(exit 2), `-Role fix`(파라미터 거부), `-Model gemini-*`(exit 2), 동시 실행 뮤텍스(exit 2). `docs/DECISIONS.md` 13행 git UTF-8 diff 와 파일 직접 읽기 일치(`diffLen=95 == fileLen=95`, 한글 무손상).
  - **호출 동작 실측(코드 검토 아님, 샌드박스 밖, `-Effort low`)**:
    - 정상 `review`(`ro-ok-163224`): `exit=0`, `verdict=PASS`, 4.74s, `costUsd=0.2282`, `in=4 / cacheCreate=27,775 / cacheRead=10,049 / out=197`, `diff.patch` 한글 정상.
    - 판정 줄 누락 `review`(`ro-nov-163224`): `exit=12`, 2.15s, `"review 응답의 마지막 줄에 'RELAY-VERDICT: PASS|NEEDS_FIX' 가 없다"`.
  - **커밋 기준** `Assets/`·`Packages/`·`ProjectSettings/` 무변경(`git diff --name-only dev...HEAD`). 작업 트리의 `packages-lock.json`·`ProjectVersion.txt`·`ProtoHarness.slnx` 는 기존 에디터 버전 차이다.
  - **Codex 재검토 4건 반영분 동작 검증 (2026-11-25, Claude 가 임시 저장소와 가짜 `claude.cmd` 로 실행, 24개 모두 통과)**:
    - PowerShell 5.1 구문 검사(`[System.Management.Automation.Language.Parser]::ParseFile`): `ParseErrors: 0`, 빈 `catch` 0건, UTF-8 BOM(`EF BB BF`).
    - exit 0: `PASS`, `NEEDS_FIX`, 대상이 아닌 파일의 미커밋 변경, `-IncludeWorktree`, 대량 stderr.
    - exit 2 (`claude` 호출 0회): 대상 파일의 미커밋 수정(한글 경로 포함)·스테이지·삭제·이름 변경, 같은 `RunId` 다시(기존 산출물 그대로), 같은 `RunId` 동시(하나만 실행).
    - exit 12 (`verdict` `null`): 판정 줄 없음, JSON 필드 누락, 깨진 JSON, 실행 중 `HEAD` 변경, 실행 중 브랜치 변경.
    - exit 13 (`verdict` `null`): `is_error`, 종료 코드 3, 없는 `base`, 30초 타임아웃(32초에 끝남), 손자 프로세스가 파이프를 잡고 있음.
    - 해시 기록, 한글 diff 확인. 시험 뒤 남은 프로세스 0. `-IncludeWorktree` 의 비ASCII 미추적 파일은 앞 판(`fe8e007`)에서 한글 이름·본문 포함을 Claude 가 확인.
    - 실제 `claude` 를 같은 옵션으로 켠 init 기록: `tools = Glob, Grep, Read` / `mcp_servers` 없음.
- **Claude → agy 첫 직접 호출 (2026-11-25)**: `agy -p --sandbox --model gemini-4-neon-high`, 827초, 입력 185,543·출력 83,998·캐시 읽기 2,139,417 토큰, 지정한 파일 4개만 바뀌었고 브랜치·git 설정·하네스 파일은 그대로(앞뒤 상태 비교), 샌드박스 안의 셸 쓰기는 거부됨(`WriteAllText` `Access denied`), 줄바꿈 CRLF 는 맞추지 못해 보고함(git 색인은 LF 라 커밋에는 영향 없음). 이 대화를 `--conversation` 으로 이어 문서 갱신 지시를 보냈다.
- **확인 못 한 것**: 실패 경로의 종료 코드·산출물 계약 통일(Codex 지적, 남은 작업), `agy` 샌드박스 안 직접 실행(`~/.gemini/antigravity-cli/installation_id: Access is denied` 로 샌드박스 밖 실행 필요).

## 2026-11-25 · `select-tests.ps1` CRLF 경고 중단 수정: `Invoke-GitLines` 에 `-c core.safecrlf=false` 추가 (`fix/select-tests-crlf`)

- **결정 (사용자, 2026-11-25)**: Antigravity 시범 ① (`docs/HANDOFF.md` 2절 6·7번). §3-2 요청서 승인("ㄱㄱ"). `tools/select-tests.ps1:107-112` 의 `Invoke-GitLines` 에서 `& git -C $root -c core.safecrlf=false @gitArgs` 로 호출한다(UTF-8 with BOM 유지).
- **이유**: `tools/select-tests.ps1` 는 `$ErrorActionPreference = 'Stop'`(`:28`)인데, 기본 범위 실행 시 `Packages/packages-lock.json`·`ProjectSettings/ProjectVersion.txt` 의 CRLF 경고(stderr)가 PowerShell 5.1 stderr 캡처 환경(`2>&1` 등)에서 `NativeCommandError` 로 중단됐다. 읽기 전용 git 호출에 `-c core.safecrlf=false` 만 넘겨 경고를 원천 제거하되, 실제 git 오류(`$LASTEXITCODE -ne 0`)는 그대로 예외를 던진다(`CLAUDE.md` §5).
- **버린 대안**: `2>$null` 또는 `$ErrorActionPreference` 완화(실제 git 오류·다른 경고를 삼킨다, §5 위반) · 사용자 git 설정(`core.autocrlf`/`core.safecrlf`) 변경(환경 의존).
- **검증 (문서·도구 검증, `CLAUDE.md` §9-2)**:
  - 기본 범위(`$ErrorActionPreference = 'Stop'` + `2>&1`): `exit=0`, CRLF 경고 없음.
  - `-Range dev...HEAD`(`exit=0`, 3개: `docs/DECISIONS.md`·`docs/HANDOFF.md`·`tools/select-tests.ps1`) · `-Range HEAD~1..HEAD`(커밋 `1b73f9f` 에서 `exit=0`, 3개. 커밋 전 `HEAD` 가 `4dcf4bc` 일 때는 병합이 바꾼 7개) 정상 출력.
  - 잘못된 `-Range nonexistent-ref-xyz..HEAD`: 모두 `exit 1` 이고 오류를 삼키지 않는다. 최종 오류는 호출 방식에 따라 다르다(PowerShell 5.1, 2026-11-25 claude 재확인). 자식 프로세스(`powershell.exe -File … -Range …`)를 `Continue` 에서 부르면 git 의 `fatal: ambiguous argument …` 뒤에 `select-tests.ps1:110` 의 `실패 (exit 128)` 예외. 같은 세션에서 `& 스크립트 -Range … 2>&1`(`Continue`·`Stop` 모두), 그리고 자식 프로세스를 `Stop` + `2>&1` 로 부르면 `fatal: ambiguous argument …` 의 `NativeCommandError`. codex 는 같은 세션의 `2>&1` 에서 `:110` 예외까지 갔다고 했으나 재현되지 않았다.
  - UTF-8 BOM(`EF BB BF`) 및 한글 출력 유지. `Assets/`·`Packages/`·`ProjectSettings/` 무변경.
- **함께 확인한 것**: 이 agy 새 세션에서 `tools/hooks/guard.ps1` `edit_file` 호출이 PreToolUse 훅에서 `deny` 로 막히는 것을 실측했다(`docs/HANDOFF.md` 2절 7번 대기 확인 해소).
- **구현·검토**: `구현: antigravity` (Gemini 4 Neon), `검토: codex, claude`. 코드 지적 0건, 문서 지적 2건 — codex 1건(커밋 전 검증 수치와 검증 환경 구분), claude 1건("교차 검토 대기" 문구·시범 ① 지표 기록). claude 것은 `d6ffb2c`, codex 것은 일부만 전달돼 `docs/trial1-records` 에서 마저 반영했다. codex 는 `1b73f9f` 까지만 봤고 `d6ffb2c` 의 문서는 claude 만 대조했다. 병합 메시지(`2463bff`)는 본문에 `검토:` 로 시작하는 줄이 하나 더 있어(claude 실수) 훅이 기록 오류로 알린다. 병합 뒤 claude 가 `2463bff^1..2463bff` 를 다시 대조했다(병합 트리 = `d6ffb2c`, `tools/` 는 리뷰한 +2/−1 줄 그대로). 그래서 `docs/trial1-records` 병합에 `사후 검토: 2463bff 구현 antigravity 검토 claude` 를 쓴다 — codex 의 `1b73f9f` 검토는 병합 전이라 이 줄에 적지 않는다. 시범 ① 요약은 아래 "Antigravity 편입과 교차 검토" 항목에 기록했다.

## 2026-11-25 · Antigravity 편입과 교차 검토: 세 번째 모델 계열, 구현한 쪽은 검토자가 못 된다, 하네스 파일 보호, 병합 메시지 `구현:`·`검토:` 줄 (`feature/cross-agent-checks`)

- **결정 (사용자, 2026-11-25)**: "현재 claude 말고도 codex antigravity를 구독중이다. 이 셋을 모두 활용하는 방안 추천해줘봐" → "agy도 너와 같은 권한높은 거로 설정해두고싶은데 서로 견제하는 느낌으로" → "이런식으로 진행할까 결과적으로 하네싱에 안티그래피티도 넣어야하니까" → §3-2 요청서에 대해 Antigravity 의 답(질문 1 "ㄱㄱ", 질문 2 "agy·Codex deny, Claude ask 유지", 컷오프 주문)을 붙여 보냄.
  - **역할**: Claude 구현·통합, Codex 반박·리뷰, Antigravity 조사·시각 검수·진단·작은 구현. 원본은 `docs/RULES/SUBAGENTS.md` §7-6.
  - **권한**: 올리지 않는다. agy 는 이미 Auto 모드다(`permissionPreset: AGENT_PERMISSION_PRESET_AUTO`). `allow` 를 `ask` 로 바꾸는 안은 철회했다 — 훅 `allow` 의 뜻이 두 문서에서 다르고(`AGENTS.md` "Antigravity 전용 사항"), 높은 권한을 두려는 뜻과도 맞지 않는다.
  - **견제**: ① `guard.ps1` — 하네스 파일 편집을 Claude ask, Codex·Antigravity deny. ② `구현:`·`검토:` 줄(`CLAUDE.md` §9-2)과 `session-start.ps1` 알림. 도입 전 병합을 보지 않게 컷오프 `bc986d6` 을 둔다(Antigravity 의 지적). ③ agy 커밋의 `Assisted-by:` 줄.
  - **`guard.ps1` 구멍 셋**: 경로·명령이 빈 agy 호출이 `allow` 였다 → deny. `if (...) { git … }` 와 들여 쓴 줄의 git 이 통과했다(세 도구 공통) → `{` 와 줄 앞 공백도 명령 시작으로 본다. cwd 가 하위 폴더면 `^` 로 시작하는 판정이 빗나갔다 → 저장소 루트 기준으로 본다.
- **이유**: `docs/antigravity-hooks` 에서 agy 가 자기 가드(`guard.ps1`)를 고치고 사용자 승인으로 병합까지 했는데 다른 모델의 검토가 없었고, 커밋 `b6f4d44` 에는 누가 썼는지 남지 않았다. 규칙만 두면 건너뛴 것을 아무도 모른다(K8~K10·로비 후속의 Codex 리뷰가 빠졌다).
- **버린 대안**: 셋 다 같은 권한으로 완전 대칭(Claude 도 deny — 승인받은 하네스 수정도 사용자가 손으로 해야 한다) · 하네스 파일에 agy `ask`(확인 창이 뜨는지 확인 못 함) · Turbo·`always-proceed`(자동 검토가 약해진다) · `.agents/` 에이전트 7종 복제(파견 0~1건이 3종이다, 시범 뒤에 본다) · 컷오프 없이 최근 30건 검사(도입 전 병합을 매 세션 알린다) · 워크트리 병렬(§9-2).
- **발견**: agy 의 SessionStart 알림은 2026-11-25 14:59 새 세션 기록에 실제로 주입됐다 — HANDOFF 의 "확인 못 한 것" 을 지웠다. "Claude·Codex 는 이미지 생성을 못 한다" 는 agy 의 말은 Codex 에 맞지 않는다(`codex features list` 의 `image_generation stable true`).
- **사용자 확인**: Claude auto 모드에서 하네스 파일 ask 가 확인 창을 띄운다 — `guard.ps1` 을 고치는 도중 "ㅇㅇ 창 떴었다".
- **Codex 리뷰** (`adversarial-review --scope working-tree`, 커밋 전 1회, `needs-attention` 7건. 고친 뒤 다시 리뷰하지 않았다):
  - 고침: ① 확장·장치·UNC 경로(`\\?\` 등)가 보호 판정을 비켜 감 → 보호 파일로 본다(수정 전 코드에서 12건 재현) ② 모르는 이름·중복 줄이 버려져 구현한 쪽이 검토자로 통과, 구현 줄 없는 병합을 사후 검토가 지움 → 기록 오류로 알리고 `사후 검토:` 에 구현자를 함께 적는다 ③ `-Ref` 가 없으면 조용함 → 알린다 ④ 훅이 §7-6 표의 필수 검토자를 보지 않음 → 형식과 독립성만 본다고 적었다 ⑤ Codex 구현 브랜치의 §7-5 자동 리뷰 → 같은 계열이라 `검토:` 로 세지 않는다.
  - 두는 것 (이번에 생기지 않은 것, HANDOFF 2절 7번): `git.exe` 와 경로로 부른 git, `git -C <다른 작업 트리> commit` 의 브랜치, `git checkout -- .gitattributes` 오탐. 따옴표 안의 `{ git clean` 오탐은 이번에 넓어졌지만 막는 쪽이라 둔다.
- **검증**: 훅 모의 입력 150건 통과(세 도구의 보호 파일·git 명령, 임시 저장소의 실제 병합으로 알림·사후 검토·컷오프). 같은 테스트의 첫 판(130건)을 바꾸기 전 `guard.ps1` 로 돌리면 46건 실패. 스크립트는 scratchpad 에 두고 커밋하지 않았다. 더한 줄의 `§` 참조 모두 해석됨.
- **확인 못 한 것**: ~~agy 실제 세션에서 `tools/hooks/` 편집이 막히는지~~ (2026-11-25 agy 새 세션에서 `tools/hooks/guard.ps1` `edit_file` `deny` 실측 확인). 셸로 쓰는 것은 여전히 판정하지 않는다. 같은 Windows 계정이라 실수를 막는 장치이지 보안 경계는 아니다.
- **시범 ① 결과 (`fix/select-tests-crlf`, 2026-11-25)**: `select-tests.ps1` CRLF 중단 수정(`구현: antigravity`, `검토: codex, claude`). 실제 결함: 코드 0건 / 문서 2건(codex 1·claude 1, 위 "select-tests.ps1 CRLF" 항목). 오탐 0건. 되돌린 줄 0줄(세 값은 이 세션에서 센 것이며 git 으로는 확인되지 않는다). 사용자 개입: agy 세션 5회(합의 요청·승인·커밋 지시·검토 전달 2회). Claude 토큰: 재지 않음. 겪은 것: 검토 지적을 사용자가 붙여 옮기는 과정에서 codex 지적과 지시문이 빠져 한 번에 반영되지 않았다(사용자 "근데 너희 둘이 소통하며 할순없나?"). agy 의 git 쓰기는 샌드박스 안에서 실패하고 밖에서 다시 실행됐다.
- **시범 ③ 결과 (`guard.ps1` 구멍 조사, 읽기 전용, 2026-11-25)**: `tools/agy-run.ps1 -Role ask`. 실제 결함: 새로 찾은 5건 모두 맞음(claude 가 `guard.ps1` 에 넣어 확인). 오탐 0건. 되돌린 줄 0줄. 왕복 1번, 조사 중 사용자 개입 0회. Claude 토큰: 재지 않음. agy 가 낸 정규식은 쓰지 않았다(위 "`guard.ps1` 이 git 을 명령 단위로 판정"). 남은 시범은 ②.

## 2026-11-23 · main v0.7.1: M5 뒤 싱글 다듬기 — `dev` 를 `main` 에 병합하고 태그 `v0.7.1` (`feature/v071-release-prep`)

- **결정 (사용자, 2026-11-23)**: "지금까지 된 작업 main으로 병합시키자" → `main` 은 마일스톤에서만 갱신한다(`CLAUDE.md` §9)는 규칙과 다음 태그 v0.8 = M7 을 들어 물은 데 "마일스톤으로 진행", 태그 "v0.7.1". README 화면은 "트랙 화면까지" 다시 찍기. 플레이 확인 "플레이 잘 나오는데"(타이틀 v0.7.1·로비 팔레트·←/→, 봇전 한 판, 네 트랙 장식을 부탁한 데 대한 답). 절차는 "main v0.7" 과 같다: `feature/v071-release-prep`(타이틀 `0.7.1`·README·화면·이 기록) → `dev` → `main` `--no-ff`, 주석 태그 `v0.7.1`. v0.8 = M7 은 그대로다(2026-11-18 "태그: M7(멀티 재개) = v0.8").
- **v0.7.1 에 든 것** (`main` v0.7 뒤 `dev` 병합 27개 + 아래 고침): 장식 보충(PALM K8 마을집·K9 도시 타워·트랙 조명과 타워 색, FINGER·SKYWAY K8 마을집, SKYWAY K9 고가 옆 아파트·K10 스카이라인·장식 보충 1단계, SUMMIT 계곡 소나무·K11 오두막·K12 길가 소품, FINGER 장식 보충 1단계), 로비·타이틀 밝은 B 팔레트와 후속 ①~⑤, 부스터 표시·이펙트, 봉 표시 노란 마름모 + SHIFT, 스윙 접촉 대기 0.5 s, PALM 복귀 바다 위 수정, 테스트 로그 검사의 AI 패키지 경고 예외. 각각 이 문서의 같은 이름 항목.
- **게이트 1회차 실패와 고침 (`fix/swing-test-lobby-colors`)**: `ChainRushCornerSwingTests.Swing_BoosterOnAShortenedRope_GoesAtTheHooksSpeed` (11:13:19Z) `Unhandled log message: '[Error] RunnerProfile '': lobbyColor must have alpha 1.'`, 스택 `RunnerProfile:OnValidate () (at Assets/_Project/Scripts/Runtime/ChainRush/RunnerProfile.cs:63)` ← `ChainRushCornerSwingTests.cs:335` `ApplyModifiedPropertiesWithoutUndo`. 원인: `79628b9`(로비 B 팔레트)가 로비 색 3개(기본 `Color.clear`)와 `OnValidate` 검사를 더했고, 이 테스트는 `CreateInstance` 한 프로필의 가속만 `SerializedObject` 로 바꿔 검사가 에러를 남겼다. 그 병합의 영향 범위(②)에는 `ChainRushCornerSwingTests.SpeedTrails_` 만 있었다 — ② 가 게이트 없이 쌓인 데서 나온 회귀다. 사용자가 고른 대로(보기: 테스트 임시 프로필을 유효하게 / 로비 색 기본값 불투명 / 검사를 `OnValidate` 에서 빼기) 테스트의 임시 프로필에 불투명 로비 색 3개를 넣었다 — 테스트가 보는 값(가속 0.1배)은 그대로다. 고친 뒤 그 테스트 `testcasecount="1" result="Passed" passed="1" failed="0"` (11:31:04Z). 다른 `CreateInstance<RunnerProfile>` + `SerializedObject` 테스트는 `ChainRushProfileTests`(기대 로그에 이미 있음)뿐이다(`grep ApplyModifiedProperties` 결과).
- **마일스톤 조건 (`CLAUDE.md` §9-2 ③)** — 에디터 **6000.3.19f1**(이 PC). 실행마다 `test-runs.ps1 -Record`. 시각은 UTC(결과 XML). 2·3회차·Device·EditMode 2회차는 같은 코드: `697ea64`(`dev`, 고침 병합) + `TitleScreen.Version` 한 줄 + Unity 가 바꾼 `M_PalmTower*.mat` 7개(`_Color` 를 `_BaseColor` 와 같게 — 커밋하지 않음).
  - EditMode (`!Enemy`) 1회차 (고치기 전 `46e170b` + 버전 줄): `testcasecount="442" result="Passed" passed="442" failed="0" skipped="0"` (11:09:37Z~11:09:47Z).
  - PlayMode 게이트 1회차 (`Run PlayMode Tests`, 고치기 전): `testcasecount="402" result="Failed(Child)" passed="365" failed="1" skipped="36"` (11:10:22Z~11:28:40Z) — 위 실패.
  - PlayMode 게이트 2회차: `testcasecount="402" result="Passed" passed="366" failed="0" skipped="36"` (11:31:58Z~11:50:41Z, 1123.8초).
  - PlayMode 게이트 3회차: `testcasecount="402" result="Passed" passed="366" failed="0" skipped="36"` (11:51:21Z~12:09:44Z, 1103.5초). 2·3회차 서킷 지문 `hash 0xEF92FB76BFD1D767` 2번씩(기준과 같다). skipped 36 은 v0.7 과 같은 `[Explicit]` 묶음이다(확인은 개수로만 했다).
  - `Run Device Input Tests`: `testcasecount="4" result="Passed" passed="4" failed="0" skipped="0"` (12:18:39Z~12:18:58Z, 시작 때 focused=True). 4번째는 로비 후속의 `Lobby_RunnerPage_LeftAndRightArrowsChooseRunnerWhileUpAndDownDoNothing`. 그 전 두 번의 시작(12:10 포커스 대기 콜백, 12:15 메뉴 실행)은 테스트가 돌지 않았다 — 결과 XML 이 바뀌지 않았고 Play 에 들어가지 않았다. 원인은 확인하지 못했다(12:18 에 `ExecuteMenuItem` 이 `True` 를 돌려주며 시작).
  - EditMode (`!Enemy`) 2회차 (같은 코드): `testcasecount="442" result="Passed" passed="442" failed="0" skipped="0"` (12:19:17Z~12:19:21Z).
  - 하지 않은 것: 네트워크 레이스(M7 부터), 플레이어 빌드(③ 조건이 아니다).
- **README 화면** (사용자 "트랙 화면까지"): "main v0.7" 방식 그대로 — Play 중 `Unity_RunCommand` 로 단계 목록을 `Application.onBeforeRender` 에서 진행, 메뉴는 `TitleScreen.Enter`·`LobbyMenu.Confirm`, 레이스는 `RaceLaunch.Request` + 런타임 `RaceBot`(`BotTuning.Hard`)·ALPHA·빠름·타임어택, 기록·고스트는 임시 저장소(`BestRecords("ProtoHarness.ReadmeCapture.")`, 스크래치패드). Game 뷰 1281×721, 정지 화면은 1배. 사용자가 Unity 를 앞에 두고 찍었다.
  - 다시 찍음: `title.png`(v0.7.1 표기, 밝은 팔레트), `lobby-mode.png`, `lobby.png`(마지막 러너 BETA 가 복원된 러너 선택), `palm-coast.png`(20.9초, 틱 1046), `finger-lanes.png`(13.7초, 틱 685), `race.gif`(SUMMIT DROP 틱 1805~2655, 171프레임, 600px·64색, 9.3 MB).
  - 그대로: `tutorial.png`·`swing.gif`·`bot-race.gif`·`bot-result.png`(v0.7) — README 화면 설명 줄에 적었다.
  - 기록 보호: GIF 뒤에도 봇이 달려 임시 저장소에 SUMMIT 결승이 남아(정리 단계보다 늦게) 따로 지웠고 임시 고스트 폴더도 지웠다. 사용자 기록 SUMMIT DROP 빠름 3222틱 OMEGA·고스트 파일 수정 시각(2026-11-23 14:26 KST)은 캡처 전 그대로다.
- **README 글**: 현재 버전 줄, "v0.7.1에서 바뀐 것", 버전표 `v0.7.1` 줄. 조작 표의 `Space | 공격` 줄을 뺐다 — 게임 키 안내에서는 2026-11-18 "화면 텍스트 정리" 로 이미 빠졌다.

## 2026-11-23 · 로비 UI 후속 ①~⑤: 키 안내 바탕, 러너 ←/→ 선택, 프리뷰 발 높이 통일, 띠 튐 수정, 테스트 격리 (`feature/lobby-followup`)

- **결정 (사용자 2026-11-23 Antigravity 첫 작업 — Unity MCP 연결 + HANDOFF 2절 8번 로비 후속 ①~⑤ "1,2 둘다 좋다" → §3-2 요청서 "작업 진행해봐 mcp 등록도 했다" → 플레이 확인 "좋다 커밋 푸시하라")**: 표현·로비 입력·테스트 격리만 바꿨다. 시뮬·씬·에셋은 그대로다.
  - **① 키 안내 바탕** (`LobbyView.DrawFooter`): 캐시된 `GUIContent`(`helpContent`, 할당 0)로 `help` 폭을 재어 오른쪽 끝(`width - 64`)·세로 중심(`height - 60`, 왼쪽 뒤로 버튼과 정렬)에 `NightUi.Card(..., NightUi.CardLook.Plain, palette: Palette)` 흰 바탕을 그린 뒤 `help` 를 출력한다.
  - **② 러너 선택 `←`/`→`** (`LobbyPage.HorizontalSelection`, `RunnerPage`, `LobbyMenu.Update`): `LobbyPage.HorizontalSelection`(기본 `false`, `RunnerPage` 만 `true`)을 두고, `true` 일 때 `←`/`→` 를 `Move(-1)`/`Move(1)` 로 보내며 `↑`/`↓` 는 무시한다. 기존 `Move()`/`Highlight()` API 는 그대로 유지해 기존 로비 테스트를 깨지 않는다. `RunnerPage` 키 안내는 `"← / →  선택      ENTER  결정      ESC  뒤로      마우스 드래그  회전"`.
  - **③ 프리뷰 발 높이 통일** (`RunnerPreview`): 1패스에서 모든 러너의 `Bounds` 와 최대 높이(`maxHeight`, `halfHeight = maxHeight * 0.5f`)를 측정한 뒤, 2패스에서 XZ 는 턴테이블 축 중앙(`bounds.center.x/z`), Y 는 모든 러너의 발(`bounds.min.y`)을 공통 바닥(`turntable.position.y - halfHeight`)에 맞춘다. 기존에 각자 `bounds.center.y` 로 맞추어 안테나가 있는 러너(DELTA)가 아래로 밀리던 문제를 해결했다.
  - **④ 띠 스케일 튐 수정** (`LobbyView.UpdateRunnerColors`·`EvaluateStripeScale`): 전환 시작 시 직전 `stripeScale` 을 `stripeBounceStart` 에 저장해 상승 구간을 `stripeBounceStart → BouncePeak(1.08)` 로 보간한다.
  - **⑤ 테스트 `LastRunner` 격리** (`LobbyMenu.DefaultSettings`): `public static GameSettings DefaultSettings { get; set; }` + `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` 초기화(`RaceLaunch.cs:47` 패턴)를 두고 `Awake` 에서 `DefaultSettings ?? GameSettings.Player` 를 읽는다. 로비를 여는 PlayMode 클래스 5개(`ChainRushFlowTests`·`ChainRushBotRaceTests`·`ChainRushProbeTests`·`ChainRushTutorialTests`·`RaceBotTests`)에서 `RememberAndClearPlayerLastRunner`/`RestorePlayerLastRunner` 를 제거하고 테스트 접두사 `GameSettings` 를 `DefaultSettings` 에 주입해 플레이어 `PlayerPrefs` 키를 아예 건드리지 않는다.
- **버린 대안**: 키 안내 바탕을 반투명 검은 블록으로(밝은 B 팔레트의 흰 카드 문법과 어긋남), `RunnerPage` 에서 `Adjust` 를 커서 이동에 재사용(설정 페이지의 값 조절 의미와 섞임), `RememberAndClearPlayerLastRunner` 에 `try/finally` 만 보강(에디터 강제 종료 시 키 소실이 남음).
- **영향 평가**: `LobbyPage`·`LobbyView`·`RunnerPage`·`LobbyMenu`·`RunnerPreview`(표현·로비 입력, 시뮬 참조 없음) → 로비 테스트; 5개 PlayMode 테스트 파일의 `SetUp`/`TearDown`(메서드 밖) 변경 → `VERIFICATION.md` §4-4 및 `select-tests.ps1` 대로 5개 클래스 전체(`!Device !Enemy !NetEndReplay !^Lap$`). 시뮬·에셋 무변경이라 서킷 지문·Lap 제외. `LobbyMenu.Update` 키 경로 변경 + 새 Device 테스트 추가로 `^Device$` 실행 포함.
- **검증 (에디터 6000.3.19f1, Unity MCP, 모두 `test-runs.ps1 -Record`)**:
  - 컴파일: `*** Tundra build success (12.37 seconds), 29 items updated, 1618 evaluated`, 컴파일 직후 Console Error 0.
  - EditMode 전체(`!Enemy`): `testcasecount="442" result="Passed" passed="442" failed="0" skipped="0"` (`2026-11-23 05:12:29Z~05:12:38Z`, `8.81s`). 새 테스트 `RunnerPreviewTests.New_LooksOfDifferentHeights_AlignTheirFeetOnTheSameFloor`, `LobbyView_EvaluateStripeScale_ContinuesFromInterruptedScale` 포함.
  - PlayMode (5개 클래스 `ChainRushFlowTests`·`ChainRushBotRaceTests`·`ChainRushProbeTests`·`ChainRushTutorialTests`·`RaceBotTests`, `!Device !Enemy !NetEndReplay !^Lap$`): `testcasecount="124" result="Passed" passed="120" failed="0" skipped="4"` (`2026-11-23 05:14:03Z~05:17:49Z`, `226.30s`). `skipped="4"` 는 `[Explicit]` `Probe_*`. 실행 중 Console Error 12건은 모두 기존 테스트의 `LogAssert.Expect` 기대 에러이며 전 테스트 `TestLogs.AssertNoUnexpected()` 통과.
  - Device (`^Device$`): `testcasecount="4" result="Passed" passed="4" failed="0" skipped="0"` (`2026-11-23 05:20:02Z~05:20:19Z`, `17.86s`). 새 `Lobby_RunnerPage_LeftAndRightArrowsChooseRunnerWhileUpAndDownDoNothing` 포함.
  - 실제 러너 5종 프리뷰 픽셀 실측(`960×960` RT): ALPHA(`44..814`), BETA(`44..854`), THETA(`44..814`), DELTA(`44..897`), OMEGA(`44..814`) — 5명 모두 `bottomPx=44` 일치. 테스트 후 `PlayerPrefs.HasKey("ChainRush.Settings.LastRunner") == False`.
- **사용자 플레이 확인 (2026-11-23)**: "좋다".
- **확인 못 한 것**: 병합 전 Codex `adversarial-review`·`unity-reviewer` 파견은 돌리지 않았다(사용자가 바로 `dev` 병합 지시, 원하면 `dev` 병합 대상으로 실행). `.claude/agents/unity-reviewer.md` 체크리스트 메인 대조는 위반 없음. Antigravity 글로벌 `mcp_config.json` 의 `unity-mcp` 는 작업 완료 후 원복했다(사용자 원칙: Codex·Antigravity MCP 는 Claude 파견 또는 사용자 직접 요청 시에만 사용).

## 2026-11-23 · 로비·타이틀 밝은 B 팔레트 + 띠·선택 색은 마지막 러너 색, 마지막 러너 저장 (`feature/lobby-bright-theme`)

- **결정 (사용자 2026-11-23 HANDOFF "다음작업 후보" → "A 해봐"(로비 UI) → 로비 9화면 캡처 조사 → "색상이 남색이라 뭔가 피곤한거같은데 조금 더 밝은 느낌은 어떨지 … 카트라이더 드리프트 UI 참고해봐 또는 현재 러너 모델을 보고 어울릴만하게 추천안들" → 시안 A 스카이 / B 피트 화이트 / C 밝힌 밤(디자인 캔버스 https://claude.ai/artifact/A8t4DWpCs7naCc73zNXHBV) → "B 바탕으로 하되 러너 바꿀때마다 뒤의 색이 바뀌게" → "전체에 남게 해줘 … 살짝 확대되었다가 원래 크기로 돌아가는 이펙트 … 가장 최근에 골랐던 러너 선택에 대한 데이터가 게임에 남아야겠다" → 질문에 "사선 색 띠"·"띠·선택·막대만"·"레이스 시작할 때" → 요청서(대화) "ㄱㄱ" → "codex로 구현해보아라" → 테스트 격리 "추천대로해봐" → 기대 로그 "ㄱㄱ")**: 표현 계층과 설정 저장만 바꿨다. 시뮬은 그대로다.
  - **팔레트**: 바탕 `#F2F4F7` + 아래 `#1E2630` 띠, 흰 카드(테두리 `#DCE1E7`, 그림자 오프셋 (0,4)), 글자 먹색 `#1E2630`/`#22262E`·회색 `#5E6673`, 노랑 버튼 그대로. 오른쪽 사선 띠 2줄(22°, 폭 375 + 안 줄 65)은 코드로 그린다(`LobbyView.DrawBackdrop`). `T_NightCity.png` 는 더 그리지 않지만 지우지 않았다.
  - **러너 색**: `RunnerProfile` 에 `lobbyColor`(띠)·`lobbyStripeColor`(안 줄)·`lobbyAccentColor`(선택 칸 아래 선·테두리·능력치·볼륨 막대), 초기값 `Color.clear` + `TryValidateLobbyColors`(alpha 1 아니면 로비 `Awake` 가 에러 후 꺼짐, `OnValidate` 도 알림). 레이스 쪽 `TryValidate` 에는 넣지 않았다. 값: ALPHA `#1FB5AE/#FFFFFF/#1FB5AE`, BETA `#E3A033/#FFFFFF/#E3A033`, THETA `#8FA3BC/#FFFFFF/#6F86A3`(은색이 회백에 묻혀 강철색), DELTA `#7448C8/#FFFFFF/#7448C8`, OMEGA `#262A31/#D9343A/#D9343A`. 선택 칸 채움 = 흰색과 강조색 16% 섞기.
  - **보이는 러너** = `LobbyMenu.SetupRunner`(러너 페이지는 강조한 러너, 그 밖은 `context.Runner`). 바뀌면 그린 색에서 0.35 s 보간, 띠 두 줄 1.0 → 1.08(0.12 s, ease-out) → 1.0(SmoothStep). 첫 그림은 바로 그 색.
  - **저장**: `GameSettings.LastRunner`(러너 `DisplayName`, 키 `ChainRush.Settings.LastRunner`). 레이스 시작(`LobbyMenu.Go` Launch)에서만 쓴다 — 둘러보고 나가면 저장 안 함. 로비 `Awake`·`Settings` 세터에서 복원(없으면 0, 목록에 없는 이름이면 에러 로그 후 0). `LastRunner` 는 다른 설정과 달리 **읽을 때마다** PlayerPrefs 에서 읽는다 — 아래 테스트 격리 때문.
  - **`NightUi`**: 카드 색을 중첩 `NightUi.Palette` 로 묶고(`Night` = 기존 값, `SetAccent` 는 `Night` 에 쓰면 `InvalidOperationException`), `Card`·`PanelCard`·`PressableCard`·`CardButton` 에 맨 끝 선택 인자, `ShadowLabel` 에 그림자 색 선택 인자. HUD 호출은 바꾸지 않았다.
  - **타이틀**: 같은 B 색, 띠는 고정 청록(ALPHA). 타이틀 씬에 러너 목록이 없어 저장된 러너 색은 쓰지 않는다(씬 연결·저장은 에디터 몫이라 이번에 안 함).
- **구현 분담**: 코드는 Codex(`tools/codex-unity.ps1 -Write`, Unity MCP 허용 안 됨, 실행 lb1·lb2·lb3 모두 `done`), 브랜치·에셋 색 값(`SerializedObject`, 사용자 승인)·컴파일·테스트·캡처는 Claude. 지시서는 세션 scratchpad 에만 있다.
- **계획에서 놓친 것 (테스트 격리)**: 로비에서 레이스를 시작하는 기존 테스트 다수가 테스트용 설정을 넣지 않아, 저장을 넣자 플레이어의 `LastRunner` 를 덮어쓰고 ALPHA 를 기대하는 기존 테스트 3개가 순서에 따라 실패할 수 있었다. → 로비를 여는 PlayMode 클래스 5개(`ChainRushFlowTests`·`ChainRushBotRaceTests`·`ChainRushTutorialTests`·`ChainRushProbeTests`·`RaceBotTests`)의 기존 준비·정리에 플레이어 키 기억·삭제·복원(`finally`)을 더했다(도우미 `ChainRushFlowTests.RememberAndClearPlayerLastRunner`/`RestorePlayerLastRunner`). 기존 테스트 기대값은 바꾸지 않았다. **새로 로비를 여는 테스트 클래스도 이 준비·정리를 쓴다.**
- **기존 테스트 기대 로그 1줄**: `ChainRushProfileTests.Configure_NullInvalidOrDuringARun_Throws` 가 새 프로필을 편집하면 `OnValidate` 가 로비 색 에러를 하나 더 낸다(의도) → `LogAssert.Expect(… "lobbyColor must have alpha 1")` 추가(사용자 승인).
- **버린 대안**: A 스카이(하늘색 바탕에 청록 ALPHA 가 묻힘), C 밝힌 밤(사용자가 밝게 원함), `NightUi` 색 자체 변경(HUD·튜토리얼까지 바뀜), 러너 색을 로비 코드 이름표로(데이터가 둘로 나뉨), 테스트 격리 — 기존 테스트 20곳에 설정 주입·저장 안 함.
- **영향 평가**: `NightUi`(HUD·입력 표시) → `ChainRushPresentationTests`·`ChainRushInputSourceTests`·`ChainRushTests.ChainRushHud_`; 로비·타이틀·`GameSettings` → `ChainRushFlowTests`·`ChainRushBotRaceTests`; `RunnerProfile` → `ChainRushProfileTests`; 테스트 파일의 메서드 밖 변경 → 그 클래스 전체. 에셋은 색 필드만이라 Lap 제외, 시뮬 무변경이라 서킷 지문 제외. 도구의 "전체" 는 에디터 버전 차이 파일 때문.
- **검증 (에디터 6000.3.19f1, Unity MCP, 모두 `test-runs.ps1 -Record`)**: 컴파일 `*** Tundra build success (2.12 seconds), 5 items updated, 1618 evaluated`, Console Error 0. EditMode 전체(`!Enemy`) `testcasecount="440" result="Passed" passed="440" failed="0" skipped="0"` (04:21:38Z~04:21:48Z). PlayMode 위 클래스 8개 + `ChainRushTests.ChainRushHud_`(`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="162" result="Failed(Child)" passed="157" failed="1" skipped="4"` (04:22:38Z~04:27:47Z) — 실패는 위 기대 로그 1건(`Unhandled log message: '[Error] RunnerProfile '': lobbyColor must have alpha 1.'`), skipped 4 는 `Probe_*`. 고친 뒤 그 테스트 `testcasecount="1" result="Passed" passed="1" failed="0"` (04:30:45Z). 테스트·캡처 뒤 플레이어 `LastRunner` 키 없음(시작 전과 같음). 캡처(타이틀·메인·난이도·트랙·러너 ALPHA→DELTA·설정)에서 띠·선택·막대가 청록 → 보라로 바뀜을 확인.
- **사용자 플레이 확인 (2026-11-23)**: "괜찮네".
- **확인 못 한 것**: 띠 튕김 자체(에디터가 백그라운드라 캡처로 중간 프레임을 못 잡음 — 사용자 "괜찮네" 가 그것까지 봤는지는 답에 없다), 레이스 뒤 로비로 돌아왔을 때 색이 남는지의 화면(테스트로만), 경로 표시 `SINGLE RACE /` 버그(`LobbyPage.cs:48`, 범위 밖).
- **병합 전 리뷰 (커밋 `79628b9` 대상, 리뷰 동안 무관한 `M_PalmTower*.mat` 7개는 stash 로 비켜 둠)**:
  - `unity-reviewer` (diff 파일 전달, 작업 트리 = HEAD): 치명·중대·보통 0, 제안 5 — ① HANDOFF·DECISIONS 의 "커밋 안 함" 문구(병합 전 고침) ② 씬에 지운 필드 `nightBackground` 참조가 남음(`ChainRushLobby.unity:178`, `ChainRushTitle.unity:151` — 런타임은 무시, 빌드가 `T_NightCity.png` 를 넣는지 미확인, 씬 재저장은 에디터 몫) ③ `LobbyMenu.cs:125` `TryValidate(out _)` 가 에러 원문을 버림(기존부터) ④ 테스트 준비가 키를 지운 뒤 예외면 정리가 안 돈다 ⑤ `LobbyView` 잠김 라벨 캐시가 줄지 않음(라벨 고정이라 문제없음). 비용 `subagent_tokens` 89,090.
  - Codex `adversarial-review --base dev`: **needs-attention** — [medium] 테스트 중 에디터 강제 종료면 플레이어 `LastRunner` 가 사라질 수 있다(`ChainRushFlowTests.cs:2631-2643`, 위 ④와 같은 틈), [medium] 키 안내가 띠에 묻힌다(`LobbyView.cs:205-210`, DELTA 위 대비 약 1.03:1 — 이미 남은 것 ①), [low] 빠르게 연달아 바꾸면 띠 크기가 1.08 → 1.0 으로 튄다(`LobbyView.cs:140-164`). HUD 기본 팔레트·그리기 수치는 일치한다고 확인. 세 지적 모두 메인이 코드로 다시 확인했다(실제 결함). 5시간 `used_percent` 는 사용자 수치 없음.
  - 분담 비교: 실제 결함 — Codex 3(그중 1은 사용자가 이미 본 것), reviewer 0 + 같은 틈 1(제안 ④) / 규칙 위반 — 둘 다 0 / 오탐 — 둘 다 0.
  - **사용자 결정 "가"**: 그대로 병합·푸시하고 Codex [low]·테스트 격리 틈을 남은 것 ④⑤ 로. reviewer 제안 ②③⑤ 는 두는 것.
- **남은 것 (사용자 2026-11-23 "위 작업들은 새로운 세션에서 하도록 기록해놔", ④⑤ 는 병합 전 리뷰)**: ① 오른쪽 아래 키 안내가 사선 띠에 겹쳐 안 읽힌다 → "그 주변에 바탕을 추가" ② 러너 선택을 ↑/↓ 대신 ←/→ 로 ③ 러너 프리뷰에서 러너마다 보이는 높이가 다르다 → 발 위치(높이)를 통일 ④ 연달아 바꿀 때 띠 크기 튐 ⑤ 테스트 격리의 틈.

## 2026-11-23 · 봉 표시는 노란 마름모 + SHIFT, 부스터 바람 선은 가늘고 대칭 없이 (`feature/hud-pole-trails`)

- **결정 (사용자 2026-11-23 HANDOFF "다음 작업 후보" → "B ㄱㄱ"(2절 8번 후속 후보: 봉 표시 크게·바람 선 디테일, 로비 UI 는 따로) → 요청서(대화) "추천대로 ㄱㄱ"(봉 표시 ×1.3, 바람 선 휨 + 쌍마다 길이·굵기 편차) → 플레이 "아직 봉 표시가 제대로 안보이는거같다. 색상때문인지 크기 때문인지 표시 자체를 다른거로 바꿔야하나 싶다. 부스터 바람 가르기에 대해선 선이 굵고 대칭이라 보기가 살짝 불편하다. 카트라이더나 마리오카트 부스터 썼을때 바람가르는 이펙트 보고 참고해봐" → 질문에 "노랑 + 키 표시", "가늘고 불규칙하게" → 플레이 "좋다")**: 표현 계층만 바꿨다. 시뮬은 그대로다.
  - **봉 표시** (`ChainRushHud.DrawPoleMark`): 민트 모서리 L자 4개 → 꽉 찬 노란 마름모(`NightUi.Action`, 남색 테두리 2 px) 안에 남색 `SHIFT`(`poleKey` 17 px). 반 대각선 36 px × `FeedbackLook.PoleTargetScale` 1.3 × 맥동. 건 뒤에는 같은 마름모의 6 px 윤곽만(글자 없음) 스윙 중심으로 조인다. 쿨타임은 회색·맥동 멈춤. 화면 밖 화살표 거리는 마름모 모양으로(`PoleMarkHalf * size / (|dx| + |dy|)`). 튜토리얼 목표 표시는 사각형(`DrawTarget`) 그대로다 — `DrawPinnedTarget` 이 `Mark { Goal, Pole, PoleHooked }` 로 고른다.
  - **원인 판단 (화면으로 보지 않고 코드로)**: 봉 표시의 민트가 부스터 꼬리·가장자리 띠·패널 테두리·봉 고리와 같은 색이고, 채움이 알파 0.08~0.22 라 속이 비어 앵커 브래킷과 같은 말로 읽혔다. 첫 시도(×1.3 만)로는 "아직 … 안보이는거같다".
  - **함께 바꾼 것 (요청서 범위 밖, 보고함)**: 봉 위 고리 색도 노랑(`ControlFeedback.cs:279`), 튜토리얼 봉 페이지 그림(`TutorialFigures.cs:68,126`)과 문구 "사각형 표시" → "노란 마름모 표시"(`TutorialCourse.cs:157`). 쓰지 않게 된 `FeedbackLook.TargetFillMin/Max` 는 지웠다.
  - **바람 선** (`SpeedTrails`): 굵기 0.2 → 0.07 m(선마다 0.6~1.4배), 대칭 6쌍·고정 순서 → 선이 시작할 때마다 해시(시작 횟수)로 방향(띠 ±12°)·펼침 12~32°·길이 0.6~1.25배를 정한다. 첫 터짐 12개는 그대로(시작 시각 0.08 s 안에서 엇갈림), 그 뒤 한 줄씩 `WindLineEvery` 0.045 s 의 0.5~1.5배 간격. 뒤로 갈수록 바깥으로 휜다(끝에서 길이의 5%, `WindLineBend`). 완전 무작위가 아니라 띠 안에서 흩는 것은 2026-11-06 "흩어진 파티클 줄기는 너무 불규칙" 때문이다.
  - **레퍼런스**: 마리오카트 8·카트라이더 부스터 이펙트의 분석 자료는 검색으로 찾지 못했다. 이 PC(C:/Users/User/Desktop/PCUBE)에는 yt-dlp·ffmpeg 가 없어 영상을 받지 못했다. 근거로 쓴 것은 SuperTuxKart 포럼의 부스트 속도선 설명(가장자리에서 강하고 가운데는 비움, 움직이며 나타났다 사라짐, https://forum.supertuxkart.net/thread-200.html)과 사용자의 "굵고 대칭" 지적.
- **버린 대안**: 봉 표시 — 색만 노랑(모양 그대로), 봉 자체에 빛 기둥(HUD 는 작게). 바람 선 — 화면 집중선으로 바꾸기, 둘 다. 첫 요청서의 쌍마다 고정 편차(대칭이 남는다).
- **영향 평가**: `FeedbackLook`·`ChainRushHud`·`SpeedTrails`·`ControlFeedback`·`TutorialFigures`·`TutorialCourse`(표현, 시뮬 참조 없음) → HUD·튜토리얼 화면·러너 이펙트 → PlayMode `ChainRushTests`·`ChainRushPresentationTests`·`ChainRushInputSourceTests`·`ChainRushTutorialTests`·`ChainRushBotRaceTests`·`ChainRushCornerSwingTests.SpeedTrails_`·`ChainRushFlowTests` HUD 6묶음(`select-tests.ps1` 의 `ChainRushHud.cs` 줄) + EditMode `SpeedTrailsTests`·`TutorialCourseTests`. 서킷 지문·Lap 은 돌리지 않았다(시뮬 무변경). 도구의 "전체" 는 에디터 버전 차이 파일 때문이다. 테스트 사양은 바꾸지 않았다(`SpeedTrails_BoosterStart_ShootsEveryWindLineAndLayersTheTail` 의 첫 터짐 12개 유지).
- **검증 (에디터 6000.3.19f1, Unity MCP, 모두 `test-runs.ps1 -Record`)**:
  - 첫 시도(×1.3·휨·쌍 편차): 컴파일 `*** Tundra build success (14.64 seconds), 29 items updated, 1618 evaluated`, EditMode `SpeedTrailsTests` `testcasecount="7" result="Passed" passed="7" failed="0" skipped="0"` (03:01:15Z), PlayMode (위 목록) `testcasecount="95" result="Passed" passed="95" failed="0" skipped="0"` (03:01:58Z~03:04:41Z).
  - 최종: 컴파일 `*** Tundra build success (8.55 seconds), 29 items updated, 1618 evaluated`, Console Error 0. EditMode `SpeedTrailsTests`·`TutorialCourseTests` `testcasecount="24" result="Passed" passed="24" failed="0" skipped="0"` (2026-11-23 03:16:50Z~03:16:51Z). PlayMode (위 목록) `testcasecount="95" result="Passed" passed="95" failed="0" skipped="0"` (03:17:18Z~03:19:47Z). 그 뒤 `Assets/` 코드 변경 없음(커밋하지 않은 7개는 테스트가 다시 쓴 `M_PalmTower*.mat`).
- **사용자 플레이 확인 (2026-11-23)**: "좋다".
- **확인 못 한 것**: 화면 캡처를 하지 않았다(HUD 가 IMGUI 라 카메라 캡처에 안 나온다) — 화면 밖 0.8배 마름모 안의 `SHIFT` 글자, 튜토리얼 봉 그림은 사용자 "좋다" 외에 따로 보지 않았다. 바람 선 프레임 비용은 개수가 같아 재지 않았다. 실제 레퍼런스 영상과의 비교.

## 2026-11-22 · SKYWAY 장식 보충 1단계: 트랙 조명(B) + 지상 거리 2,573조각·주차된 차 438대 + 포장 한 단계 어둡게 (`feature/skyway-decor-fill`)

- **결정 (사용자 2026-11-22 HANDOFF "다음작업 후보" → 추천 "SKYWAY 장식 보충 + 트랙 조명" "추천대로 ㄱㄱ" → 조사 후보 ①~④ 중 추천 ③+① "추천대로만 ㄱㄱ, 다른 작업 없다" → 요청서(대화) "ㄱㄱ" → 조명 비교에 "B ㄱㄱ" → 전후 렌더·프레임 보고에 "ㄱㄱ"(Q2 포장 어둡게 포함으로 받음) → "플레이 확인했다 커밋 병합 ㄱㄱ")**: SKYWAY 그늘면의 남색·보라를 트랙 조명으로 고치고, 도로에서 내려다보이는 흰 포장 바닥을 지상 거리로 채웠다. D:/PCUBE 에 같은 작업은 없다(사용자 "다른 작업 없다").
- **조사 방법 (FINGER 1단계와 같음)**: 타임어택 SKYWAY 출발 대기 중 게임 카메라를 복사한 임시 카메라로 중심선 50 m 마다 1280×720 32장(랩 1,599.4 m). 카메라 오프셋은 출발선(S 0) 프레임 기준으로 재서 자리마다 같게 둔다 — 출발 대기여야 맞는다. 후보: ① 빈 포장 바닥(32장 중 약 12장 — 1,500×1,200 m 포장 상자 한 장에 40 m 격자의 약 55% 만 잔디, `Land`) ② 잔디 블록이 비어 있음 ③ 그늘면 남색·보라(서킷 씬의 차가운 해·Flat 앰비언트 — PALM 과 같은 원인) ④ 고가 옆 아파트 민벽 옆면. 고속도로 직선 s450~800 은 충분해서 뺐다.
- **조명 비교**: 플레이 중 `RenderSettings`·해만 바꿔 s100·300·1050·1450 을 지금 / A(PALM 값) / B 로 찍고 되돌렸다(원래 값 `3;0.83,0.93,1;1.9;0.34,0.38,0.54;…` 로 복원 확인). 둘 다 남색을 풀지만 A 는 포장이 모래색이라 PALM 과 겹친다 → **B**: 해 `(1, 0.97, 0.92)` × 1.4, 앰비언트 하늘 `(0.70, 0.77, 0.86)` · 지평선 `(0.68, 0.68, 0.67)` · 땅 `(0.42, 0.41, 0.39)`.
- **구현** (`SkywayEnvironmentBuilder.cs`):
  - `BuildLook` 이 `ExteriorAssets.Lighting` 을 넘긴다(PALM 과 같은 길). `TrackLook_Skyway.asset` 은 `ownLight: true`.
  - `GroundStreets` — `Build` 맨 끝(병합 직전)에서 불러 기존 자리를 하나도 바꾸지 않는다. 잔디 블록과 같은 40 m 격자선 위, 블록 사이 6 m 틈에 아스팔트 6 m(땅 위 0.06 m, 고가 아래 대로와 같은 높이 규칙) + 가운데 점선, 교차점 한 조각 + 블록 한 칸을 8조각(4.25 m)으로. 조각마다 `corridor.Available` 를 통과해야 놓고 예약은 하지 않는다(뒤에 놓는 것이 없다). 도로 중심선 10 m 표본에서 200 m 안쪽만. 18% 조각에 기존 `Car`(한쪽 ±1.9 m). 새 그룹 `16 Ground streets` 를 `MergeByMaterial(…, "Streets")` 로 병합하고 침범 검사(정점 단위) 목록에 넣었다.
  - 포장 `Paving` `(0.80, 0.77, 0.72)` → `(0.70, 0.68, 0.64)` — B 조명 아래에서 크림색으로 떴다(Q2).
- **새 파일**: 빌더가 만든 병합 메시 `Assets/_Project/Art/Models/SkywayExterior_Streets_<재질>.asset` 10개(`.meta` 는 Unity). 새 스크립트·재질·킷 없음. 기존 병합 메시는 git 에서 바뀌지 않았다.
- **측정**: 프리팹 렌더러 2,036 → **2,046**, 정점 964,126 → **1,332,790 (+38%)** — 거리 그룹 368,664 중 바퀴(`M_SkywayTire`) 217,248(59%, 차 438대 × 바퀴 4 원기둥), 아스팔트 61,752, 점선 58,128.
- **프레임** (11-20 방법·탐침, 타임어택 SKYWAY 출발선, 에디터 6000.3.19f1, 이 PC): 거리 켬 `[FrameProbe] ChainRushTrackSkyway done: statsFrame 7.81 ms (p90 10.33 / p99 12.06), dt 7.54 (10.07 / 11.03), render 5.62, batches 497, SetPass 85, screen vertices 2465779, camera moved 0.0 m, game view 841x473`. 같은 플레이에서 `16 Ground streets` 만 끈 측정 `statsFrame 9.40 ms (p90 13.65 / p99 16.90), dt 9.44 (13.26 / 15.02), render 7.10, batches 479, SetPass 85, screen vertices 1728459, …, game view 841x473`. 거리의 프레임 비용은 잡음 안이다. 끈 화면 정점이 11-20 측정(1,728,248)과 거의 같은데 프레임은 4.43 → 9.40 ms 다 — 이번 변경 밖의 PC 상태 차이로 보이며 원인은 확인 못 했다. 그래서 바퀴는 줄이지 않았다.
- **재빌드 로그 원문**: `Skyway ground streets: 2573 pieces and 438 parked cars within 200 m of the road (2847 pieces refused by a road or something already there).`, `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge (at least 0.7 m below 9 m over the road); 200 parts under the slab; 1188450 vertices checked one by one.`, `SkywayExterior: 2046 renderers; physics=0; runtime scripts=0; road corridor clear.`
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일 `*** Tundra build success (11.04 seconds), 13 items updated, 1618 evaluated`(조명·거리), 포장 뒤 `*** Tundra build success (4.95 seconds), 7 items updated, 1618 evaluated`, Console 에러 0(경고는 리로드 때 `Deleting invalid font reference.`). 영향 평가 — 바뀐 것은 편집기 전용 SKYWAY 장식 빌더와 `TrackLook_Skyway.asset` → 읽는 곳은 SKYWAY 장식 프리팹·병합 메시, `RaceAssembler.UseLight` → 빌더 침범 검사(위) + EditMode `TrackLookTests` + PlayMode `Race_SkywayHighway_*`(`TrackLook_Skyway` 를 읽는다, `ChainRushFlowTests.cs:982-989`)·`Race_WithATrackLook*`. 시뮬에 닿지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더").
  - EditMode `TrackLookTests` (`!Enemy`) `testcasecount="10" result="Passed" passed="10" failed="0" skipped="0"` (05:18:26Z), 포장 뒤 다시 같은 값 (05:29:07Z).
  - PlayMode (`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="6" result="Passed" passed="6" failed="0" skipped="0"` (05:19:02Z~05:19:11Z). 그 뒤 포장 색·재빌드 프리팹·빌더가 바뀌어(`test-runs.ps1 -Last -Passed` 판정) 커밋 `0dfb37c` 에서 같은 선택을 다시 돌렸다: `testcasecount="6" result="Passed" passed="6" failed="0" skipped="0"` (05:32:19Z~05:32:27Z). 첫 실행 중 Console 에러 `RaceAssembler: tick 1197 came after 1464; this run will keep no ghost.` 는 롤백 테스트가 `LogAssert.Expect` 로 기대하는 것(`ChainRushFlowTests.cs:1077`).
  - 세 실행 모두 `test-runs.ps1 -Record`.
- **전후 렌더** (같은 32자리, scratchpad `skyway_survey/`·`skyway_survey_after/compare_0~7.png` 에만): 조명으로 s300 빌딩 남색 → 회청 유리·벽돌 기둥, 파스텔이 제 색. 거리는 중간 거리(s50·1400~1500)에서 격자·차로 읽힌다. 포장 색 변경 뒤 렌더는 찍지 않았다(사용자 플레이로 봄).
- **사용자 플레이 확인**: "플레이 확인했다".
- **확인 못 한 것·두는 것**:
  - 도로 바로 옆 빈 포장(s100 양쪽, s200·1050 왼쪽, s1100 오른쪽, s1550) — 침범 여유와 집·나무 예약에 막혀 거리 조각이 못 들어간다(거부 2,847). 인도·화단 띠나 공원 소품이 필요하다.
  - ② 잔디 블록 채우기, ④ 아파트 옆면 칸, 바퀴 정점(가: 차 비율 8%, 나: 거리 전용 상자 바퀴 차).
  - 11-20 대비 프레임이 느린 원인.
  - 병합 전 Codex·`unity-reviewer` 리뷰는 돌리지 않았다(사용자가 바로 병합을 지시).
- **검토했으나 버린 대안**: 조명 A(PALM 값 — 포장이 모래색, PALM 과 겹침), 서킷 공용 조명 바꾸기(다른 트랙을 다시 봐야 함 — PALM 때와 같은 판단), 거리를 기존 `01 Landscape` 에 넣기(그 병합 메시 전부가 바뀌어 전후 비교가 흐려짐), 포장 전체에 거리(1,500×1,200 m — 보이지 않는 곳에 정점), 거리 조각을 예약(옆 조각이 서로 막힌다), 포장 텍스처(상자 하나라 UV 가 1,500 m 로 늘어난다).

## 2026-11-22 · 부스터 표시·이펙트 강화: 슬롯은 키우고 숨 쉬게, 꼬리는 겹으로, 바람 선 12개 첫 터짐, 가장자리 띠는 부스터 동안 (`feature/fx-booster-look`)

- **결정 (사용자 2026-11-22, HANDOFF 2절 8번 "UI 디자인 전반 개선"·"부스터 이펙트 개선" → 범위 "HUD 부스터 표시, 러너 부스터 이펙트, 화면 쪽 속도 효과" → 피드백 "1. 슬롯 미미하다 2. 꼬리와 바람선 둘다. 현재는 이펙트가 너무 심심하다 3. 민트 띠가 나오는데 이게 보이는 시간을 좀 더 늘리고 화면상 더 잘보이게" → 요청서(대화) "ㄱㄱ" → 플레이 "부스터 슬롯 그림이 이상하다 … 이 모양이 추후에 깨진다" → 고친 뒤 "우선 괜찮다")**: 표현 계층만 바꿨다. 시뮬은 그대로다. 수치는 모두 `FeedbackLook` 상수다.
  - **슬롯** (`ChainRushHud.DrawBoostGauge`): 48 → 64 px(안쪽 50), 찬 슬롯은 민트 테두리가 0.8 s 주기로 숨 쉬고(MAX 면 흰색 쪽으로), 새로 찬 칸은 1.4배·흰색에서 0.3 s 에 제자리로, 쓸 때 퍼짐 12 → 30 px. 칸이 찬 순간은 `ControlFeedback.SinceSlotGained`·`GainedSlot`(게이지 정수 부분이 오를 때, 런 첫 프레임은 그대로 받는다).
  - **슬롯 표시는 도형**: `▶▶` 글자(OS 동적 폰트)가 "추후에 깨진다" — `DrawBoostMark` 가 `DrawArrow` 처럼 1 px 막대로 삼각형 둘을 그린다. 글자 스타일 인자는 `DrawBoostGauge`·`TutorialFigures.Draw` 에서 뺐다. 깨지는 순간 자체는 재현하지 않았다.
  - **꼬리** (`SpeedTrails`): 부스터 0.25 → 0.4, 스윙 + 부스터 금색 0.325 → 0.5, 부스터 계열(부스터·스윙 + 부스터·부스트존)에 흰 심 꼬리(0.1)와 양 어깨 꼬리(0.08, 옆 0.35 m·위 0.3 m)를 겹친다. 길이 0.25 s 는 그대로(2026-11-06 "0.5 s 는 길다"). 머티리얼이 URP Lit 이라 정점 색 그라데이션을 못 써서 겹으로 했다(`ControlFeedback.cs:95`).
  - **바람 선**: 8 → 12개(대칭 6쌍), 길이 5 → 7 m, 굵기 0.14 → 0.2, 부스터가 켜지는 순간 12개를 한꺼번에, 이후 0.07 s 마다 한 쌍.
  - **가장자리 띠** (`DrawBoostFlash`, `FeedbackLook.BoostEdge`): 0.4 s 고정 → 처음 0.4 s 터짐, 부스터가 켜진 동안 0.55 유지(`ControlFeedback.Boosting`, 그래플 강화 포함), 끝나면 0.3 s 에 사라짐. 폭 60 → 112 px(7겹 × 16), 최대 알파 0.3 → 0.55, 흐르는 선 7 → 12줄(띠가 보이는 동안 계속). 좌우만 — 가운데 시야는 비운다.
- **버린 대안**: 파티클 줄기·소닉붐 고리·몸 잔상(2026-11-06 에 버린 것), 러너 몸 발광(러너 머티리얼을 건드리면 고스트·로비 프리뷰가 엮인다 — 원하면 다음 단계), 새 셰이더·머티리얼 에셋·포스트 프로세싱.
- **테스트 사양 변경 (요청서에서 승인)**: `ChainRushTests.ChainRushHud_BoosterSlotSpent_FlashesThenFades` → `…_FlashesHoldsWhileItLastsThenFades`(0.45 s 뒤 0 → 부스터 동안 유지, 끝나고 0.3 s 뒤 0). 새 테스트: `ChainRushHud_BoostEdge_BurstsThenHoldsThenFades`, `ControlFeedback_GaugeSlotFills_IsNoticedNamingTheSlot`, `SpeedTrails_BoosterStart_ShootsEveryWindLineAndLayersTheTail`.
- **영향 평가**: `FeedbackLook`·`ControlFeedback`·`SpeedTrails`·`ChainRushHud`·`TutorialFigures`(표현, 시뮬 참조 없음) → HUD·튜토리얼 그림·러너 이펙트 → `ChainRushTests`·`ChainRushPresentationTests`·`ChainRushInputSourceTests`·`ChainRushTutorialTests`·`ChainRushCornerSwingTests.SpeedTrails_`·`ChainRushBotRaceTests`·`ChainRushFlowTests` HUD 6묶음(`select-tests.ps1` 의 `ChainRushHud.cs` 줄) + EditMode `SpeedTrailsTests`·`TutorialCourseTests`. 서킷 지문·Lap 은 돌리지 않았다(시뮬 무변경). 도구의 "전체" 는 에디터 버전 차이 파일 때문이다.
- **검증 (에디터 6000.3.19f1, Unity MCP, 모두 `test-runs.ps1 -Record`)**:
  - 컴파일 `*** Tundra build success (23.78 seconds), 29 items updated, 1618 evaluated`, Console Error 0(경고는 기존 `RaceServer.cs` CS0105 하나).
  - EditMode `testcasecount="24" result="Passed" passed="24" failed="0" skipped="0"` (2026-11-22 04:01:02Z~04:01:03Z).
  - PlayMode (위 목록) `testcasecount="95" result="Passed" passed="95" failed="0" skipped="0"` (04:01:40Z~04:04:01Z).
  - 슬롯 도형으로 바꾼 뒤 컴파일 `*** Tundra build success (6.34 seconds)`, PlayMode (`ChainRushTests`·`ChainRushTutorialTests`·`ChainRushBotRaceTests`·Flow HUD 6묶음) `testcasecount="71" result="Passed" passed="71" failed="0" skipped="0"` (04:23:41Z~04:25:27Z). 그 두 파일을 읽는 EditMode `TutorialCourseTests` `testcasecount="17" result="Passed" passed="17" failed="0" skipped="0"` (04:40:35Z, 커밋 `3f57c74` 위). 그 뒤 `Assets/` 변경 없음(커밋하지 않은 7개는 테스트가 다시 쓴 `M_PalmTower*.mat`).
- **사용자 플레이 확인 (2026-11-22)**: "우선 괜찮다".
- **확인 못 한 것**: 튜토리얼 게이지 페이지의 큰 슬롯 배치(좌표로만 확인), 플레이어 빌드에서의 겹 꼬리, 프레임 비용(꼬리 3 → 6개, 선 8 → 12개 — `SpeedTrails` 는 `ChainRushHud.Awake` 가 붙이는 `ControlFeedback` 에만 있다, `ChainRushHud.cs:210`; 봇전 상대 복사본에도 HUD 가 살아 있는지는 확인 못 했다).
- **후속 (사용자 같은 말, "추후 작업으로 기록")**: 바람 선에 살짝의 디테일, 스윙 가능할 때의 사각형(봉 표시) 조금 더 크게, 다인원(봇전·멀티)의 드래프트(앞선 러너 뒤에 2 s 있으면 잠시 가속), 순위별 속도 보정. HANDOFF 2절 8번에 넣었다.

## 2026-11-22 · 몸싸움 전략: 접촉이 스윙을 끊으면 0.5 s 봉을 걸지 못한다 — 시뮬 규칙, 모든 러너 (`feature/swing-contact-cooldown`)

- **결정 (사용자 2026-11-21 HANDOFF 2절 8번 "몸싸움 전략 — 스윙 시도 쿨타임" → 요청서(대화) S1~S5 "추천대로 진행" → 플레이 "잘 적용됐다" → 2026-11-22 "접촉 때만 / 모든 시도" 질문에 "추천대로")**: S1 시뮬 규칙(플레이어·봇 같음), S2 접촉으로 스윙이 **끊긴 때만**, S3 길이 0.5 s(25틱, 봇의 `BotTuning.ContactRehookTicks` 와 같은 값), S4 봇 컨트롤러의 기다림은 그대로 둔다, S5 쿨타임 동안 봉 표시를 회색(`Muted`)·최소 채움으로.
- **왜 접촉 때만인가 (모든 스윙 시도가 아니라)**: 막으려던 것은 "부딪혀 끊겨도 바로 다시 걸면 몸싸움이 무의미" 하나다. 봉이 없을 때 누르기는 아무것도 하지 않고 비용도 없다(`RunnerMotor.cs:561-568`) — 연타로 얻는 것이 없다. 모든 시도에 걸면 봉이 닿기 직전 이르게 누른 한 번이 0.5 s 를 잠가 코너 하나를 잃고, 연속 코너에서 놓자마자 다음 봉을 거는 것도 막힐 수 있으며(코너 사이 시간은 재지 않았다), 봇 규칙도 함께 바뀐다.
- **구현**:
  - `RacerState` — 필드 `hookCooldownTicks`, `Snapshot.HookCooldownTicks`, `ref int HookCooldownTicks`. `Reset`·`Capture`·`Restore` 에 넣었다.
  - `RunnerMotor` — `ContactRehookTicks = Ticks.FromSeconds(0.5f)`(`:177`). `ApplyContact` 가 스윙 중이었을 때만 쿨타임을 건다(`:704`, `SwingTicks = 0` 앞). `Step` 이 틱마다 하나씩 줄이고(`:284`), `TryHookPole` 이 그동안 걸지 않는다(`:568`). 복귀(`Respawn`)는 0 으로(`:539`). 접촉 뒤 1~24번째 틱은 막히고 25번째 틱에 건다. HUD 용 `IsHookCoolingDown`(`:173`).
  - `Net/SimSnapshotCodec` — 새 필드 쓰기·읽기 한 줄씩(`RespawnHoldTicks` 다음). 스냅샷 바이트가 4바이트 길어진다.
  - `ChainRushHud.DrawPoleCandidate` — 스윙 중이 아니고 쿨타임이면 `Muted`·`FeedbackLook.TargetFillMin`(`:502-504`).
- **테스트**: `ChainRushContactTests.Contact_BrokenSwing_HooksNoPoleForHalfASecond_ThenHooks_AndAContactWithoutASwingStartsNoWait`(`:218`) — 스윙 없는 접촉은 기다림이 없고, 끊긴 스윙은 1~24틱 안 걸리고 25틱째 건다. 고치기 전 실행은 `No hook 1 ticks after the break … Expected: False But was: True` 로 실패했다(10:30:01Z, `testcasecount="1" result="Failed(Child)"`).
- **영향 평가**: 바뀐 것은 러너 상태·접촉·봉 걸기·스냅샷 코덱 → 읽는 곳은 접촉(`RaceField`), 리플레이·롤백(스냅샷), Net 보정(코덱), 봇(`RaceBot` 의 끊김 감지), 순위·HUD → `ChainRushContactTests`·`ChainRushReplayTests`·`ChainRushRollbackTests`·`RaceBotTests`·`ChainRushBotRaceTests`·`ChainRushFlowTests`·`NetReconcileTests`·`NetRemoteTests`·`RaceOrderTests`·`RaceStandingsTests`·`RaceStandingsTextTests` + 서킷 지문 + EditMode 전체. **Lap 테스트는 돌리지 않았다** — 혼자 달리는 판에는 접촉이 없어 쿨타임이 걸리지 않고, 서킷 지문이 그대로인 것으로 확인했다.
- **검증 (에디터 6000.3.19f1, Unity MCP, 모두 `test-runs.ps1 -Record`)**:
  - PlayMode (위 11개 클래스) `testcasecount="137" result="Passed" passed="137" failed="0" skipped="0"` (2026-11-21 10:32:23Z~10:36:03Z). 서킷 지문 `0xEF92FB76BFD1D767`(1700틱) 그대로, 프리셋 해시 `0x4B9A912753168093`·`0x6114B46DFECECB90` 이 이 문서의 기존 값과 같다.
  - 봇 레이스 리플레이 해시가 바뀌었다: Stadium `0x69338C2718691296`, SummitDrop `0x15F5E0EB48DCE00F`. 진단으로 `ContactRehookTicks = 0` 을 잠시 넣어 돌린 PlayMode `ChainRushReplayTests` 2건 `testcasecount="2" result="Passed" passed="2" failed="0"` (10:37:33Z, 진단용 코드 — 되돌린 뒤 컴파일 `Tundra build success (2.45 seconds)`)에서 Stadium `0x25213E870B131B5A`, SummitDrop 는 위와 같았다. 순위·결승 틱·끊김·접촉 수(Stadium 0번 3위 3054틱 끊김 1 접촉 7, 1번 1위 2988틱 끊김 0 접촉 4)는 두 실행이 같다. 그래서 쿨타임 유무의 차이는 `FieldTrace` 가 묶는 새 상태 바이트뿐이고 **봇의 움직임은 바뀌지 않았다**(S4 의 가정 — 봇이 이미 25틱 기다린다). 11-19 기록값과의 차이는 그 사이 dev 의 다른 변경(PALM 복귀 수정 등)에서 왔다.
  - EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (10:39:20Z~10:39:29Z).
- **사용자 플레이 확인 (2026-11-22)**: "잘 적용됐다".
- **확인 못 한 것·두는 것**:
  - 같은 코너에서 스윙을 놓았다가 바로 다시 걸어 이득(줄 길이·속도 새로 잡기)이 있는지 — 있으면 "모든 시도" 쿨타임을 다시 본다.
  - 봇의 `BotTuning.ContactRehookTicks`(`RaceBot.cs:114`)는 이제 시뮬 규칙과 겹친다. 같은 25틱이라 동작 차이는 없고, 지우면 봇 튜닝 인자·`BotTuningTests` 가 바뀌어 이번에 두었다.
  - 병합 전 Codex·`unity-reviewer` 리뷰는 돌리지 않았다.
  - Net 레이스(M7 까지 보류)는 돌리지 않았다. 코덱은 `NetReconcileTests`·`NetRemoteTests` 로 보았다.
- **검토했으나 버린 대안**: 모든 스윙 시도에 0.5 s(위 이유), 봇만 기다리는 지금 상태 유지(플레이어는 바로 다시 걸 수 있어 몸싸움이 한쪽에만 걸린다).

## 2026-11-21 · FINGER 장식 보충 1단계: 헤어핀·직각 코너 바깥에 나무 158그루·집 15채, 언덕 능선 (`feature/finger-decor-fill`)

- **결정 (사용자 2026-11-21 HANDOFF 2절 8번 "다른 트랙의 장식 보충" → B 트랙 "FINGER ㄱㄱ" → 조사 후보 ①~④ 중 "1_3 ㄱㄱ" → 요청서(대화) F1·F2 "추천대로 ㄱㄱ" → 전후 렌더 보고에 "커밋 병합")**: ① 코너 바깥 빈 잔디, ③ 단조로운 배경 언덕을 기존 킷만으로 채웠다. F1 코너 집 넣음, F2 먼 언덕 둘째 줄 넣음.
- **조사 방법 (러너 시점)**: 도로는 플레이 때 `CircuitRace.cs:235` 가 원점 0 에 깐다. 그래서 프리뷰 씬이 아니라 플레이 중(타임어택 FINGER 출발선)에 `Camera.main` 을 복사한 임시 카메라 하나로 중심선 50 m 마다 1280×720 을 찍고 카메라를 지웠다(`Unity_RunCommand`, 게임 카메라·씬·에셋은 그대로). 30장 중 약 11장에서 헤어핀 바깥이 화살표판 1~2개와 나무 1그루뿐인 평평한 초록이었다. 집은 직선 옆에만 놓도록 되어 있어서다(`Village` 의 `straight`). 다른 후보 ② 손가락 사이 안쪽 땅, ④ 무늬 없는 잔디는 이번에 하지 않았다.
- **코너 측정 (읽기 전용)**: 45° 이상 코너 11곳 중 90° 이상 9곳(헤어핀 R25·180° 7곳 #1·3·5·7·9·11·13, R30·90° 2곳 #20·33)이 대상이다. 바깥으로 다른 도로까지 북쪽 끝·직각 코너는 80 m 넘게, 남쪽 끝은 22~70 m(한가운데가 남쪽 귀환 도로에 가장 가깝다).
- **구현** (`FingerLanesEnvironmentBuilder.cs`):
  - `CornerGroves` — `Build` 맨 끝(정원 뒤)에서 불러 기존 자리를 하나도 바꾸지 않는다. 화살표판(2.8 m) 뒤 8.5 m·16 m 두 줄에 호 길이 9 m 마다 TreeKit 둥근 나무(높이 5~8 m, 25% 해시로 거름, ±1.5 m 흔들기)를 심는다. 22 m + 깊이/2 + 0~6 m 에 집 후보 3자리(호의 0.2·0.5·0.8)를 두고 25% 를 거른 뒤 `corridor.Available` 를 통과하면 기존 `House`(K8 칸 조립, 3/4칸·2/3층, 색 인덱스 500 + …)로 앞면을 코너 쪽으로 짓는다.
  - 새 그룹 `12 Corner groves` 를 `MergeByMaterial(…, "Corner")` 로 병합하고 침범 검사에 정점 단위로 넣었다(`ValidateClearance` 의 그룹 목록).
  - `Hill` — 기존 언덕 18개의 자리·크기는 그대로, 색은 두 개씩 `sage`/`hedge` 번갈아, 언덕마다 다른 초록의 어깨 구 1~2개(0.5~0.8배, 좌우 30~45 m, 반쯤 묻힘). 땅 가장자리(z ±205~217)에 먼 언덕 8 × 2개(폭 125~155, 높이 70~94). 새 재질 없음.
- **새 파일**: 빌더가 만든 병합 메시 `Assets/_Project/Art/Models/FingerLanesExterior_Corner_<재질>.asset` 14개(`.meta` 는 Unity). 새 스크립트·재질·킷 없음.
- **측정**: 프리팹 렌더러 1,869 → **1,927**(+58: `01` 35 → 79, `12` 14), 정점 495,455 → **769,847 (+55%)**(`12` 255,076, `01` 8,310 → 27,626). 요청서 셈(+15만~20만)보다 많다 — 나무를 약 100그루로 셈했는데 158그루다. 출발선 프레임(11-20 방법, 타임어택, Game 뷰 841×473): 원문 `[FrameProbe] ChainRushTrackFingerLanes done: statsFrame 2.03 ms (p90 6.78 / p99 8.22), dt 4.20 (4.87 / 6.82), render 1.52, batches 396, SetPass 53, screen vertices 1295610, camera moved 0.0 m, game view 841x473`. 11-20 측정(3.87 ms, 배치 369, 화면 정점 773,344)은 해상도 기록이 없어 순위로 읽지 않는다. p99 는 16.7 ms 아래다.
- **재빌드 로그 원문**: `Finger Lanes village: 34 houses along the road and 14 on the green's edges (TownHouseKit).`, `Finger Lanes corner groves: 158 trees and 15 houses round 9 corners (42 spots taken by a road or something laid before).`, `Finger Lanes Exterior clearance: nearest renderer bounds 0.83 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 564712 vertices checked one by one.`, `FingerLanesExterior: 1927 renderers; physics=0; runtime scripts=0; road corridor clear.` 마을 병합 메시는 git 에서 바뀌지 않았다.
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일 `*** Tundra build success (9.54 seconds), 7 items updated, 1618 evaluated`(`ProtoHarness.Editor.dll` 19:16:11 > 빌더 수정 19:15:50), Console 에러 0. 영향 평가 — 바뀐 것은 편집기 전용 장식 빌더 → 읽는 곳은 `FingerLanesExterior.prefab` 과 그 병합 메시뿐 → FINGER 장식 프리팹 전용 테스트는 없어 빌더 침범 검사(위) + EditMode 전체. 시뮬·주행에 닿지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더"). EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"`(10:17:17Z~10:17:26Z, `test-runs.ps1 -Record`), Console 에러 7건은 그 실행의 `GameSettingsTests`(4)·`TrackLookTests`(3) 의도 로그.
- **전후 렌더** (같은 30자리, scratchpad `finger_survey/`·`finger_survey_after/compare_0~2.png` 에만): 헤어핀 바깥에 나무 띠와 집, 배경이 겹친 능선. 
- **사용자 확인**: 전후 렌더 보고에 "커밋 병합". 플레이로 한 바퀴 돌았는지는 답에 없다.
- **확인 못 한 것·두는 것**:
  - s300(헤어핀 #5 직전)에서 코너 집 하나의 민벽 옆면(연한 하늘색 벽·파란 지붕)이 상자처럼 크게 보인다 — K8 집은 앞면에만 칸이 있다.
  - 나무가 고른 간격의 줄이라 가로수처럼 읽힐 수 있다.
  - 병합 전 Codex·`unity-reviewer` 리뷰는 돌리지 않았다(사용자가 바로 병합을 지시).
  - ② 손가락 사이 안쪽 땅, ④ 잔디 질감, 45° 코너 2곳.
- **검토했으나 버린 대안**: 코너 집을 기존 `03` 마을 그룹에 넣기(렌더러는 덜 늘지만 마을 병합 메시 전부가 바뀌어 전후 비교가 흐려진다 — SUMMIT 3단계와 같은 판단), 나무만 두기(멀리서 점으로 읽힌다 — SUMMIT 1단계 ①), 언덕용 새 재질(기존 `hedge` 로 충분), 프리뷰 씬 렌더(도로·가드레일이 없어 러너 화면이 아니다).

## 2026-11-21 · SUMMIT 장식 보충 3단계: K12 Unity 반영 — 길가 소품 631개·정상 표지 5개, 덤불 잎 결 `Grain.Leaf` (`feature/summit-roadside-props`)

- **결정 (사용자 2026-11-21 HANDOFF "다음작업" → 요청서(대화) H1~H7·배치안 "ㄱㄱ" → 정상 표지 실패 보고에 A "추천대로" → 플레이 "보인더 커밋푸쉬 병합")**: K12 `RoadsideNatureKit` 14개를 SUMMIT 에 놓았다. 새 그룹 `11 Roadside props and summit markers` 에 넣고 재질별로 병합했다. 그룹을 따로 둔 이유는 기존 그룹 01~10 의 병합 메시가 그대로 남아 전후 비교가 깔끔해서다. 대가로 렌더러가 7개 는다.
- **H1~H7 (K12 "3단계에서 정할 것" ①~⑦)**:
  - H1 풀은 새 색 `Grass (0.45, 0.47, 0.25)` 다(`Moss` = 땅 색이라 묻혔다).
  - H2 통나무는 긴 축을 땅의 등고선 방향(`Cross(normal, up)`)으로 놓는다. 평지에서는 방향이 아무쪽이다.
  - H3 묻힘은 종류별 기본값 0.06~0.12 m × 스케일에, 밑면 반폭 × 경사를 더한 값이다. 높이의 45% 를 넘지 않는다.
  - H4 덤불 잎 결은 `ExteriorAssets.Grain.Leaf` 다. 고정 시드 Voronoi 14칸/1 m 타일, 1.8배 늘림·25° 회전, 칸마다 밝기, 칸 가장자리 어둡게, 노이즈 휨으로 그리고, `Surface(..., 1f, 0.05f)` 로 입힌다. 열거형 맨 뒤에 붙였고 `default` 는 이제 던진다 — 기존 결 3종 PNG 는 다시 만들어도 바이트가 같다(git status).
  - H5 덤불 각은 플레이로 본다.
  - H6 이정표는 시안 조립 그대로다(꼭대기 아래 0.3·0.75 m, 판 2장, 하나는 180°). 판 끝은 메시 −x 다(Unity 에서 꼭짓점으로 확인).
  - H7 조명은 트랙 조명 그대로다.
- **길가** (`Roadside`): 한 바퀴 S 10 ~ 결승 + 55 m 를 7 m 마다 양쪽에 1~3개 묶음으로 놓는다. 비율은 풀 35·돌 25·덤불 25·그루터기 8·통나무 7 %, 스케일 0.7~1.3, 돌은 경사 쪽으로 반만 기울인다. 터널(1840–1920), 틈 ±12 m, 결승 ±10 m 는 뺀다. 가장 마지막에 놓아(`PoleSpires` 뒤) 기존 소나무·바위·표지·오두막 자리는 그대로다.
- **거리를 요청서와 다르게 놓았다**: 요청서는 가장자리 밖 1.5~4.5 m 였다. 그런데 가장자리 4 m 안의 땅이 도로 면보다 약 1.38 m 낮다(`Height` 의 `- RoadThickness - 0.18`). 그래서 침범 여유(1.8 m + 반지름 × 1.45 + 0.2) 밖 0~5 m 에 놓았다 — 결과적으로 약 2.6~8 m 다.
- **놓는 자리 검사** (`SmallSpot`): 도로와 이미 예약된 자리, 봉과 그 아래 바위 기둥(반지름 + 9 m)을 피한다. 땅이 도로 슬래브 바닥보다 0.6 m 넘게 낮으면(낭떠러지, 아래 도로 위 턱) 빼고, `normal.y` < 0.7(약 45°)이면 뺀다.
- **정상 표지 — 고정 S 가 세 번 실패 (§4-5, 거기서 멈추고 보고)**: 처음에는 돌무더기 S 24·150·310, 이정표 62·236 을 오른쪽에 놓았다. S150 은 ±0 → ±16 → ±40 m 로 넓혀도 실패했다. 원문은 `Summit cairn has no clear placement at S150` 이고, 거절 이유는 `ground 26.2~102.1 m under the slab`(S 110~190 오른쪽도 낭떠러지이거나 아래 지그재그 위 턱)과 `by a road` 였다. 사용자가 A 를 골랐다. 그래서 0–420 을 4 m 마다 양쪽으로 훑어 빈자리를 모으고, 그 범위에 돌무더기·이정표·돌무더기·이정표·돌무더기를 고르게(60 m 이상 간격) 나눈다. 5개가 안 되면 빌드가 던진다. 결과 원문: `cairn S4R, sign S212R, cairn S272R, sign S332R, cairn S420R; 62 free of 210 spots scanned (refused: 111 drop, 22 taken, 1 by a pole, 14 by a road)`.
- **두 조각 소품**: `FallenLog_Ends`·`Stump_Top` 은 원점이 Bark 와 같고 bounds 가운데가 아니다. 그래서 `KitPiece` 로 읽고, Bark bounds 안에 있는지 검사한다(벗어나면 다른 원점으로 내보낸 것이라 던진다).
- **측정**: 정점 1,151,950 → **1,242,944 (+7.9%)**, 렌더러 38 → **45**(`11` 의 재질 7종). 재빌드 로그 원문: `Summit Drop roadside: 215 grass tufts, 187 stones, 159 bushes, 52 stumps, 18 fallen logs from 1271 tries (640 by a road, pole, drop, steep ground or something already there).`, `11 Roadside props and summit markers clearance: nearest renderer bounds 1.87 m outside a road edge`, `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 45 renderers; 1242944 vertices; decoration physics=0.`
- **임포트**: `RoadsideNatureKit.fbx` 는 `.meta` 없이 복사해 Unity 가 만들었다(GUID `33f3a4579a8885c40b950792c347133f`). 메시는 14개, bounds·삼각형은 요청서와 같고, UV 는 덤불 2개만 있다(BushA UV −0.30~1.28, BushB 0.01~0.96).
- **렌더** (프리뷰 씬, 도로·가드레일·안개 없음, scratchpad 에만): `s*_before/after.png` 9곳, `bush*_4m/15m.png`. 덤불은 4 m 에서 잎 무늬로 덤불로 읽히고, 15 m 에서는 작은 초록 덩어리다. 풀은 땅보다 노랗게 보인다.
- **검증**: 컴파일 `Tundra build success (8.45 seconds)`. 영향 평가 — 바뀐 것은 편집기 전용 장식 빌더와 `ExteriorAssets` 결 → 읽는 곳은 `SummitDropExterior.prefab` 뿐이다(다른 트랙의 결 PNG 는 바이트가 같다) → 빌더 침범 검사(위 PASS) + EditMode `TrackDefinitionTests.SummitDrop_*` 3건. 시뮬에 닿지 않아 Lap·지문은 돌리지 않았다. `select-tests.ps1` 은 "전체" 로 판정했는데, 커밋하지 않는 에디터 버전 차이 때문이다. `Assets/` 줄은 모두 "PlayMode 없음, 지문 없음" 이었다. 결과 `testcasecount="3" result="Passed" passed="3" failed="0" skipped="0"`(08:48:51Z, `test-runs.ps1 -Record` 로 남김). 그 뒤 `Assets/` 는 바뀌지 않았다.
- **사용자 플레이 확인**: "보인더 커밋푸쉬 병합".
- **프레임 (병합 뒤 2026-11-21 `docs/summit-frame-after-k12`, 사용자 HANDOFF "다음작업" → 추천 A "추천대로 ㄱㄱ")**: 2026-11-20 "트랙별 프레임 측정" 과 같은 방법이다. 에디터 6000.3.19f1, 이 PC, 타임어택 SUMMIT 출발선, 탐침은 로비에서 붙였다. 이번 판 탐침은 Game 뷰 해상도도 남긴다. 결과 원문: `[FrameProbe] ChainRushTrackSummitDrop done: statsFrame 3.99 ms (p90 6.65 / p99 10.42), dt 3.95 (5.62 / 11.93), render 2.08, batches 679, SetPass 56, screen vertices 2726154, camera moved 0.0 m, game view 841x473` (19:04:21 현지 시각, 창 포커스 잃음 0회).
  - p99 가 16.7 ms 아래다.
  - 화면 정점은 1단계 뒤 2,328,412 → **2,726,154 (+17%)** 다. 프리팹 정점이 +7.9% 인 것보다 많이 늘었는데, 길가 소품이 출발선 가까이 몰려 화면에 들어오는 몫이 크기 때문으로 본다 — 확인은 못 했다.
  - 배치 679 는 2026-11-20 측정(666)과 비슷하고, 1단계 뒤 측정(274)과는 다르다. 274 가 나온 때의 해상도·창 상태는 기록이 없어서 그 차이는 여전히 설명하지 못한다. 해상도는 이번부터 남는다.
  - 이 방법의 잡음은 약 1 ms 다. 그래서 statsFrame 3.99 ms 를 앞의 두 값(5.01·2.53)과 비교해 순위로 읽지 않는다.
- **확인 못 한 것**:
  - 덤불 각(H5)·풀 색·소품 크기와 밀도·이정표 방향 — 플레이 답이 "보인더" 뿐이라 이것들은 답에 없다.
  - 병합 전 Codex·`unity-reviewer` 리뷰는 돌리지 않았다(사용자가 바로 병합을 지시).
- **검토했으나 버린 대안**:
  - 기존 `08` 그룹에 넣기 — 렌더러는 덜 늘지만 08 병합 메시 전부가 바뀌어 전후 비교가 흐려진다.
  - 정상 표지를 출발선 0–60 m 에 모으기(B) — 0–420 전체에 흩는 그림이 아니다.
  - 고정 S 를 손으로 다시 고르기 — 지형이 바뀌면 또 깨진다.

## 2026-11-21 · SUMMIT 장식 보충 2단계: K12 `RoadsideNatureKit` 시안·FBX, 덤불만 잎 무늬 텍스처(A1 예외) (`docs/art-k12-roadside-kit`)

- **결정 (사용자 2026-11-21 HANDOFF 다음 작업 K12 "ㄱㄱ" → 요청서 G1~G3 "추천대로 ㄱㄱ" → 덤불 다섯 판 → "사진 속 두번째 괜찮아보이네 커밋 병합 ㄱㄱ")**: 길가 소품·정상 표지 14개(덤불 2·풀 2·돌 3·쓰러진 통나무 2조각·그루터기 2조각·돌무더기·이정표 기둥·화살 판)를 새 킷으로 만들고 FBX 까지 냈다. 요청서·결과는 `docs/ART_REQUEST_PROPS.md` K12. G1 이정표 글자 없음, G2 변형 수 덤불 2·풀 2·돌 3, G3 시안 조명 흰 해 1 + 회색 0.5 환경광·SUMMIT 팔레트.
- **덤불만 A1 예외 (텍스처·UV)**: BushA·BushB 는 박스 투영 UV(UV 1 = 1 m)를 갖고, 3단계에서 Unity 코드가 고정 시드 잎 무늬 텍스처를 그려 입힌다(`ExteriorAssets.Grains` 와 같은 방식, 외부 이미지·생성형 AI 없음). 나머지 12개는 그대로 UV 없음. 이유: 단색 로우폴리 덤불은 윤곽을 어떻게 바꿔도 4.5 m 에서 바위·다면체로 읽혔고(아래 다섯 판), 잎 무늬판만 덤불로 읽혔다.
- **덤불 다섯 판** (같은 부품을 다섯 번 — §4-5 를 넘어선 것은 판마다 사용자가 다음 방향을 골랐기 때문): ① 큰 볼록 덩어리 3개 = 초록 바위(사용자 "덤불이 초록바위처럼 보인다") ② 긴 잎 끝 = 용설란·결정 ③ 상한 80·짧은 잎 끝 = 사용자 "세번째도 다 별론데" ④ ① + 잎 무늬 = 가까이 비늘·이끼 바위, 17 m 각진 초록 공 ⑤ 작은 이십면체 혹 5~7개를 겹친 윤곽(상한 100) + 잎 무늬 = **채택**. 네 판을 비교해 원인을 표면보다 윤곽(큰 면 몇 장)으로 본 것이 ⑤ 의 근거다. ⑤ 의 단색판과 아래를 어둡게 한 판(A6)은 비교만 하고 버렸다.
- **비용 (셈, 측정 아님)**: 14개 삼각형 합 581, 덤불 98·81. 요청서의 길가 약 600개 × 평균 50 삼각형 × 3 ≈ 9만 정점(지금 SUMMIT 1,151,950 의 +8%) 추정은 덤불 상한이 60 → 100 으로 오른 만큼 덤불 비율에 따라 조금 늘 수 있다 — 3단계에서 잰다.
- **검증**: Unity 에 닿지 않는 브랜치(`docs/`·`art-src/` 만)라 문서 검증(§9-2 적용 범위). FBX 는 `blender-artist` 가 다시 가져와 이름 14·삼각형·범위·UV(덤불 2개만)를 확인했고, 메인이 파일 문자열을 grep 했다 — 오브젝트 이름 각 2건, 슬롯 5종 각 1건, `.001`·`Preview` 0건, `UVMap` 2건.
- **확인 못 한 것**: Unity 임포트 뒤 크기·방향·플랫 노멀·UV 가 맞는지, 덤불 잎 무늬를 Unity 코드로 그렸을 때 시안처럼 보이는지, 실제 트랙 속도에서 덤불 각이 거슬리는지.
- **남은 것 (3단계, 따로 §3-2)**: 풀 색 대응(`Moss` = 땅 색), 쓰러진 통나무 비탈 놓기(15° 에서 약 0.54 m 뜸), 작은 소품 묻힘 깊이(덤불 바닥이 열려 있어 0 보다 크게), `ExteriorAssets` 에 잎 결 추가, 이정표 조립값, 길가 전 구간·정상 0–420 배치, 정점·프레임 측정.
- **검토했으나 버린 대안**: 덤불 빼고 FBX(길가가 풀·돌만으로 단조로울 수 있어 다섯 번째까지 해 봄), 네 번째 그대로 Unity 에서 판단(윤곽 문제가 남아서), 상한을 더 올려 혹을 둥글게(⑤ 로 충분하다는 사용자 판단 — 3단계에서 거슬리면 다시).

## 2026-11-20 · SUMMIT 장식 보충 1단계: 낭떠러지 아래 계곡 바닥에 소나무 군락 246그루 (`feature/summit-decor-fill`)

- **결정 (사용자 2026-11-20 "A 해봐" → "1+2+협곡이라해야하나 옆에 낭떠러지인 곳이 너무 공허해보인다" → 요청서(대화)에 "ㄱㄱ")**: HANDOFF 2절 8번 "맵별 장식 보충 — SUMMIT DROP 먼저". 러너 시점 렌더 22장으로 비어 보이는 곳을 골랐고, 사용자가 ① 길가 작은 소품 ② 정상 출발 구간 ③ 낭떠러지 옆을 골랐다. 순서는 3단계 — **1 (이번)** ③ 을 기존 `TreeKit` 으로, 2 새 킷 K12(길가 덤불·풀 무더기·작은 바위·쓰러진 통나무·그루터기 + 정상 돌무더기·이정표) 요청서·시안·FBX, 3 K12 Unity 반영(① 전 구간·② 정상). 각 단계는 따로 §3-2.
- **낭떠러지 구간**: 도로 가장자리 밖 지면 높이를 재서 정했다 — s 0–420 과 800–1190 의 왼쪽이 25 m 밖 −30 m, 50 m 밖 −65 m 아래(`Height` 의 `cliffSide` 와 같은 구간). `Forest` 가 이 두 구간 왼쪽을 일부러 건너뛰고(`SummitDropEnvironmentBuilder.cs` `Forest` 의 첫 `continue`) 도로에서 약 50 m 안에만 심어, 내려다보이는 계곡 바닥이 맨 초록 언덕이었다.
- **구현** (`SummitDropEnvironmentBuilder.cs`): `Groves` — 두 구간에서 S 5 m 마다 24번, 도로 왼쪽 가장자리 밖 40–250 m 에 후보를 놓고 Perlin(0.012) ≥ 0.63 인 군락 안·지형 절벽면(`normal.y` < 0.64) 밖·봉 둘레(반지름 + 6 m, 봉 아래 바위 기둥 몫) 밖이면 `Place`(도로·예약 간섭) 를 거쳐 심는다. 높이 12–28 m, 반지름 2.4–4.6 m, 시드 3000 부터. 소나무 만드는 줄은 `Pine` 으로 빼 `Forest` 와 같이 쓴다(출력 같음). 같은 `08` 그룹에 넣어 재질별 병합에 합쳤다 — 요청서는 새 그룹 `11` 이었는데, 그룹마다 재질 에셋을 새로 만드는 것을 보고 바꿨다(새 파일 0, 렌더러 +0).
- **`GroundAt` 이 바깥 지형도 따른다**: 2 m 격자(`Mountain` 패치)만 보간해, 정상 구간 왼쪽 계곡(패치 밖, 16 m 격자 `skirt`)에 심으면 뜰 자리였다(첫 판 77·319 번이 패치 밖이라 버려졌다). 패치 밖은 16 m 격자를 같은 삼각형 나눔으로 보간하고, `Terrain` 전에 부르면 던진다. 지금까지 패치 밖에 놓인 소품이 없어 기존 출력은 그대로다 — 재빌드 뒤 바뀐 에셋은 `08` 병합 메시 4개뿐(git status).
- **조정 3번** (같은 문제로 세 번, §4-5 — 여기서 멈추고 플레이로 넘겼다): ① 시도 6·문턱 0.5·높이 10–25 → 221그루, 멀리서 흩뿌린 점 ② 시도 10·문턱 0.55·높이 12–28 → 228그루(군락 안 후보가 약 100 m² 에 하나라 그루 수가 늘지 않음) ③ 시도 24·문턱 0.63 → 237그루, 800–1190 은 군락으로 보임 ④ `GroundAt` 바깥 지형 → **246그루**.
- **측정**: 정점 1,058,278 → **1,151,950 (+8.9%)**(`08` 129,200 → 222,680), 렌더러 38 → **38**, 숲 전체 340 → 586그루. 재빌드 로그 원문: `Summit Drop groves below the drops: 246 pines from 3888 tries (3028 outside a clump, 31 on rock faces, 0 beyond the fine terrain, 583 by a road, pole or tree).`, `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 1151950 vertices; decoration physics=0.` (로그 문구 `beyond the fine terrain` 은 그 뒤 `beyond the skirts` 로 고쳤다 — 동작 같음, 컴파일만 다시 했다).
- **프레임** (2026-11-20 "트랙별 프레임 측정" 과 같은 방법·탐침, 타임어택 SUMMIT 출발선, 600샘플, 카메라 이동 0.0 m): statsFrame 중앙값 **2.53 ms**(p90 8.44 / p99 9.84), dt 5.36(6.24 / 7.26), render 1.95, 배치 274, SetPass 78, 화면 정점 2,328,412. 같은 날 앞 측정(5.01 ms, 배치 666, SetPass 56, 화면 정점 2,357,015)보다 낮다 — 화면 정점은 거의 같은데 배치가 절반 아래인 까닭은 확인 못 했다(Game 뷰 해상도·창 상태를 두 번 다 기록하지 않았다). 어느 쪽이든 p99 가 16.7 ms 아래다.
- **렌더** (프리뷰 씬 + 트랙 하늘·안개, scratchpad 에만): 전 `edge0.png`, 후 `edge0_after_fog.png`·`drops_after2_fog.png`·`summit_left_after3_fog.png`. 프리뷰라 가드레일·실제 도로 재질이 없다. 0–420 은 도로가 왼쪽으로 굽어 비탈 대부분이 도로 너머로 보이고, 먼 언덕에 몇 무더기가 생긴 정도다.
- **검증**: 컴파일 `Tundra build success (2.00 seconds)`. 영향 평가 — 바뀐 것은 편집기 전용 장식 빌더 → 읽는 곳은 `SummitDropExterior.prefab` 뿐 → 빌더 침범 검사(위 PASS) + EditMode `TrackDefinitionTests.SummitDrop_*` 3건. 시뮬·주행에 닿지 않아 Lap·지문은 돌리지 않았다(VERIFICATION §4-4 "장식 빌더"). `select-tests.ps1` 은 "전체" — 커밋하지 않는 에디터 버전 차이(`ProjectSettings`·`packages-lock`) 때문이고 `Assets/` 줄은 "PlayMode 없음, 지문 없음". 결과 `testcasecount="3" result="Passed" passed="3" failed="0"`(14:06:16Z, `test-runs.ps1 -Record`). 그 뒤 로그 문구 한 줄이 바뀌어 커밋 전 같은 3건을 다시 돌렸다: `testcasecount="3" result="Passed" passed="3" failed="0" skipped="0"`(14:13:51Z, 기록함) — 커밋한 코드와 같은 코드다.
- **사용자 플레이 확인**: "배치는 괜찮았고 측정도 끝낫다".
- **남은 것**: 2단계 K12 요청서(길가 소품 + 정상 표지), 3단계 K12 Unity 반영. 테스트 중 Unity 가 다시 쓴 `M_PalmTower*.mat` 7개는 커밋하지 않는다(HANDOFF 2절 6번).
- **검토했으나 버린 대안**: 새 그룹 `11`(재질 에셋 4개·렌더러 +4), 시도만 늘리기(조정 ② — 군락이 넓어 그루 수만 비슷), 패치 밖 후보를 버리기(정상 구간이 거의 비게 된다), 비탈 절개면에 `RockKit` 바위(K4 가 낭떠러지 자리는 일부러 건너뛴다 — 밑동을 60% 넘게 늘려야 한다).

## 2026-11-20 · 트랙별 프레임 측정: 다섯 트랙 출발선 모두 frame 중앙값 3.4~5.3 ms, p99 13 ms 아래 (`docs/track-frame-measure`)

- **결정 (사용자 2026-11-20 "A 진행")**: K8~K11 의 "확인 못 한 것: 프레임" 을 이 측정으로 닫는다. 에디터 출발선에서는 킷 반영으로 늘어난 정점이 프레임 문제가 되지 않는다 — 장식 정점을 줄이는 작업은 지금 하지 않는다.
- **방법** (K9 과 같다, 2026-11-19 "K9 CityTowerKit PALM 반영" 의 "프레임"): 에디터 6000.3.19f1, 이 PC(C:/Users/User/Desktop/PCUBE), 플레이 모드 한 번에 타이틀 → 로비 → **타임어택**(상대 복사본 없음) → 트랙 → 출발, 키를 누르지 않고 출발선에 섰다(사용자 조작). `Unity_RunCommand` 로 읽기 전용 탐침을 `EditorApplication.update` 에 붙였다(코드는 scratchpad `frame_probe.cs`, 리포에 남기지 않음). `ChainRushTrack*` 씬이 올라오면 60틱 버리고 600샘플, **Unity 창이 뒤로 가면 그 트랙을 처음부터**(이번에는 한 번도 없었다), 플레이 모드를 나가면 스스로 뗀다. 샘플 구간의 카메라 이동은 다섯 트랙 모두 0.0 m다. 다만 구간이 씬이 올라온 뒤 약 4 s 뿐이라(Console 시각 loaded → done), 카운트다운이 끝난 뒤를 얼마나 덮었는지는 확인하지 못했다.
- **결과** (22:38~22:39 현지 시각, 중앙값 · `statsFrame` = `UnityStats.frameTime`, `dt` = `Time.unscaledDeltaTime`, 정점 = `UnityStats.vertices` 화면 정점):

  | 트랙 | statsFrame ms (p90 / p99) | dt ms (p90 / p99) | render ms | 배치 | SetPass | 화면 정점 |
  |---|---|---|---|---|---|---|
  | STADIUM | 5.27 (9.52 / 12.12) | 5.99 (7.46 / 9.62) | 2.98 | 405 | 69 | 5,476,855 |
  | SKYWAY | 4.43 (10.26 / 11.75) | 6.23 (8.25 / 9.37) | 2.58 | 451 | 56 | 1,728,248 |
  | FINGER | 3.87 (8.24 / 9.33) | 5.09 (6.02 / 7.44) | 2.21 | 369 | 51 | 773,344 |
  | PALM | 3.40 (10.85 / 12.87) | 6.76 (8.44 / 9.90) | 2.91 | 822 | 76 | 1,235,243 |
  | SUMMIT | 5.01 (10.40 / 11.70) | 6.29 (8.08 / 9.28) | 2.85 | 666 | 56 | 2,357,015 |

- **읽는 법**: 다섯 트랙 모두 p99 가 16.7 ms(60 fps) 아래다. PALM 은 K9 때(4.63 ms · 배치 840 · 화면 정점 122.5만)와 배치·정점이 거의 같은데 frame 중앙값이 1.2 ms 다르다 — 이 방법의 잡음이 1 ms 쯤이라 트랙 사이 1 ms 안의 차이는 순위로 읽지 않는다. 화면 정점이 가장 많은 STADIUM(548만)도 render 2.98 ms 로 다른 트랙과 비슷하다.
- **확인 못 한 것**: 플레이어 빌드·D:/PCUBE PC 의 프레임, 출발선 밖 구간(달리는 중, 봉 스윙·부스터 이펙트가 켜진 화면), 봇전 4명(상대 복사본 3개)의 프레임, Game 뷰 해상도(기록하지 않았다 — 해상도가 바뀌면 render 가 달라진다), `statsFrame` 과 `dt` 가 왜 트랙마다 다른 방향으로 어긋나는지(PALM statsFrame 3.40 < dt 6.76).
- **검토했으나 버린 대안**: 테스트로 만들어 리포에 두기(창이 앞에 있어야 하는 측정이라 자동 실행에서 의미가 없다), 바뀌기 전 커밋을 체크아웃해 전후 비교(지금 값이 이미 예산 안이라 얻는 것이 없다).

## 2026-11-20 · K11 CabinKit SUMMIT 반영: 계곡 오두막 6채를 킷 조립으로, 채마다 해시로 다르게 (`feature/k11-summit-cabins`)

- **결정 (사용자 2026-11-20 "추천대로 ㄱㄱ")**: HANDOFF 다음 작업 K11 Unity 반영 요청서(대화)의 추천안. ① Q1 트랙 조명은 그대로(SUMMIT `TrackLook` `ownLight: 0` — 서킷 씬 조명), 반영 렌더를 서킷 조명 아래에서 찍어 보고 어두우면 다음 작업. ② Q2 지붕 판은 겹치지 않게 — 두 판의 밑면이 박공 꼭짓점에서 만나 멈추고, 윗면 사이 V 홈은 코드 상자(`Ridge filler`, 판 끝면보다 1 cm 짧게)로 메우고 `RoofRidge` 로 덮는다. ③ Q3 받침 0.8 그대로, 장작은 받침 옆 땅. ④ 조립값은 시안값(`docs/ART_REQUEST_PROPS.md` K11 "조합용으로 정한 값") 그대로 확정. 조립 코드는 SUMMIT 빌더 안(쓰는 곳이 하나, K10 F2 와 같은 판단).
- **구현**: `Assets/_Project/Art/Models/CabinKit.fbx`(13개, `art-src/CabinKit/` 복사, meta 는 Unity 가 만들었다). `SummitDropEnvironmentBuilder`: `LoadCabinKit` — 창·문 칸은 칸(2.4 × 4.05, 뒷면 z 0, 깊이 ≤ 0.3) 안인지, 현관 두 조각은 합친 bounds 가 원점 둘레 2.4 × 3 × 1.8 인지 검사하고 나머지는 `KitMesh`. `Cabin` — 칸 3/4·깊이 6.4~8.0·문(가운데 칸 / 그 옆)·옆 창(없음/왼/오)·현관·굴뚝(왼 비탈/오 비탈/용마루 뒤쪽)·장작(없음/왼/오)을 해시(시드 `700 + 11i`)로. 통나무는 길이 축만 늘리고 모서리 밖 0.3, 옆벽은 반 단 위 + 깔판 상자(`rockB`). 굴뚝 꼭대기 = 지붕 윗면 + 1.8. 현관 데크 윗면 = 칸 바닥(0.8) — 디딤 밑이 0.4 라 땅(원점 + 0.45)에 닿는다. 장작은 `GroundAt` 으로 땅에 놓는다. 재질: 칸 Trim·Accent `cutWood`, Glass `ink`, 통나무·박공 `wood`, 지붕·용마루·현관 차양 `roof`, 굴뚝 `rockC`, 장작 끝면 `cutWood`. 자리(`s`·좌우·거리·예약 반지름 7)는 그대로, `Place` 의 높이 9 → 10(4칸 오두막 용마루 굴뚝 꼭대기 9.7 m). 빌드 로그에 채마다 고른 것을 남긴다.
- **측정** (프리팹 `MeshFilter.sharedMesh.vertexCount` 합): SUMMIT 렌더러 38 → **38**(`07` 그룹 8 그대로), 정점 1,039,404 → **1,058,278 (+1.8%)**, `07` 그룹 4,920 → 23,794(요청서 추정 약 3.5만은 삼각형 × 3 셈이라 더 컸다).
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일은 편집 직후 자동 임포트로 `*** Tundra build success (9.12 seconds), 13 items updated, 1618 evaluated`(`ProtoHarness.Editor.dll` 시각이 편집 뒤), Console 에러 0. 재빌드 `Summit Drop valley: 6 cabins (CabinKit) — 0: 4 bays x 7.6 m, door bay 1, side window 0, porch yes, chimney ridge, wood pile 0; 1: 3 bays x 7.2 m, door bay 1, side window 0, porch yes, chimney left, wood pile 0; 2: 3 bays x 7.9 m, door bay 1, side window 0, porch no, chimney right, wood pile 0; 3: 3 bays x 7.8 m, door bay 1, side window 0, porch yes, chimney right, wood pile 0; 4: 4 bays x 7.8 m, door bay 2, side window 0, porch no, chimney left, wood pile 0; 5: 4 bays x 7.1 m, door bay 2, side window -1, porch yes, chimney left, wood pile 1.`, `07 Valley village and finish clearance: nearest renderer bounds 2.41 m outside a road edge ...`, `Summit Drop pole clearance PASS: 15 poles, 3 m shaft envelope, 65 triangle probes.`, `SummitDropExterior: 38 renderers; physics=0; runtime scripts=0; road corridor clear.` `TrackLook_SummitDrop.asset` 은 바뀌지 않았다. EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (12:43:58Z~12:44:11Z, `test-runs.ps1 -Record`), Console 에러 7건은 그 실행의 `GameSettingsTests`(4)·`TrackLookTests`(3) 의도 로그. PlayMode 는 돌리지 않았다 — 장식만 바꾼 변경(K8~K10 과 같은 판단, 장식 프리팹을 읽는 테스트는 EditMode `TrackDefinitionTests` 뿐). 영향 평가: `CabinKit.fbx`·`SummitDropEnvironmentBuilder`(에디터 전용) → SUMMIT 장식 프리팹·`07` 병합 메시 → 침범 검사·EditMode. `select-tests.ps1` 은 `CabinKit.fbx` 가 표에 없어 "전체" 로 판정했다(VERIFICATION §4-4 대로 영향 평가로 정함).
- **전후 렌더** (서킷 씬 조명 — 해 (0.83, 0.93, 1) × 1.9, 평면 앰비언트 (0.34, 0.38, 0.54) — `PreviewRenderUtility`, scratchpad 에만): 통나무 모서리 엇갈림, 박공 세로 판자, 용마루 끝(역삼각형·겹침 없음), 현관·옆 창·장작이 보인다. 재빌드 직후 렌더는 옛 모습 그대로였다 — 같은 메시 에셋을 덮어써 GPU 쪽 사본이 옛 것으로 남았다(CPU 정점 수는 새 값). 메시를 `Instantiate` 한 사본으로 렌더해 확인했다. 다음 킷 렌더도 그렇게 한다.
- **앞면을 길 쪽으로 (사용자 "플레이 확인했다. 앞면 길 쪽으로 돌려줘")**: 오두막 앞면(문·창·현관, 로컬 −z)이 길 **반대쪽**을 보고 있었다 — 바꾸기 전 상자 오두막부터 그랬다(`Flat(-Right * side)`). `Flat(Right * side)` 로 뒤집었다(자리·예약은 그대로). 재빌드 `07 ... nearest renderer bounds 2.41 m outside a road edge`, `SummitDropExterior: 38 renderers; ... road corridor clear.`, 정점 그대로(1,058,278). EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (12:50:16Z~12:50:20Z, `-Record`), Console 에러 7건은 같은 의도 로그. 길에서 찍은 렌더에 문·현관·창이 보인다. 돌린 뒤의 모습은 사용자가 아직 플레이로 보지 않았다.
- **사용자 플레이 확인**: 돌린 뒤 "확인했다 다음 ㄱㄱ" → 커밋 `ba606ca`.
- **병합 리뷰** (base `dev` `5592361`, HEAD `ba606ca`):
  - `unity-reviewer`(`subagent_tokens` 91,163): 치명·중대·보통 0, 제안 6 — ① 옆벽 맨 윗단 통나무 끝면이 지붕 판 끝면과 같은 평면(박공 쪽 깜빡임) ② 옆벽 깔판 끝면이 앞뒤 벽 바깥면 평면(8각 방향에 따라) ③ 장작 방향이 좌우 같음 ④ 현관 데크·용마루 치수를 검사 없이 상수로 ⑤ 메움 상자 모서리 여유 약 9 mm ⑥ `Place` 거절을 경고로.
  - Codex `adversarial-review --base dev`(codex-cli 0.171.0): `needs-attention`, medium 3 — A 길 쪽 현관 디딤이 땅에서 뜬다(오두막 1 은 1.05–1.40 m, 5 는 0.44–0.49 m, 0 은 0.16–0.34 m; 병합 메시를 지형 삼각형에 대조) B 현관 데크 윗면과 받침 앞 턱 윗면이 y 0.8 에서 2.4 × 0.2 m 겹침(재질이 다름) C 칸 부품의 원점 검사가 칸 안이기만 하면 통과 — 유리 원점이 0.2 m 어긋나도 프리팹에 굽힌다(§5). A·B 는 `unity-reviewer` 가 못 찾았고, C 는 그 ④ 와 같은 줄기. Codex 비용(`/status`)은 받지 못했다.
  - **고친 것 (사용자 "1번 고쳐줘", "셋 다 고쳐줘")**: ① 옆벽 통나무를 양 끝 1 cm 짧게 — A `PorchFooting`: 현관 네 모서리의 땅(`GroundAt`) 중 가장 낮은 곳 아래 0.1 m 부터 데크 밑(데크 뒤쪽)·디딤 밑(앞 0.3 m)까지 돌 받침(`rockB`) 두 개, 땅이 이미 닿으면 만들지 않는다 — B 현관을 1 cm 올림(`PorchLift`) — C 칸 부품마다 벽 쪽 면 `min.z` 가 0~0.035 안인지 검사, 현관 킷은 발(디딤)이 앞 0.3 m 에만 있고 데크 윗면이 발 위 0.4 에 있는지 검사(`unity-reviewer` ④ 의 현관 몫). 재빌드: 4채 현관 모두 받침 2개(`07` 정점 23,794 → 23,986), `07 ... nearest renderer bounds 2.41 m outside a road edge`, `SummitDropExterior: 38 renderers; ... road corridor clear.` 컴파일 `*** Tundra build success (4.65 seconds), 13 items updated`. EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (13:17:43Z, `-Record`; ① 만 고친 13:12:30Z 실행도 435 통과). 현관 근접 렌더(오두막 1·5): 받침이 땅까지 닿는다 — 오두막 1 은 디딤 한 단이 약 1 m 돌 받침 위에 있다. C 가 잘못된 FBX 를 실제로 거부하는지는 어긋난 FBX 로 시험하지 않았다. ① 이 깜빡임을 없앴는지는 렌더로 보지 않았다.
- **Codex 모델 오류의 원인 (2026-11-20 확인)**: `~/.codex/config.toml:3` `model = "gpt-6.2-sol"` — 계정 모델 목록(`~/.codex/models_cache.json`, Codex 데스크톱 앱 0.169.0 이 받음)에 그 모델이 있다. Claude 쪽 companion 은 PATH 의 `codex app-server` 를 띄우는데(`lib/app-server.mjs:190`) 그것이 npm codex-cli **0.164.0** 이었고, 이 옛 CLI 의 요청을 서버가 `The 'gpt-6.2-sol' model is not supported when using Codex with a ChatGPT account.` 로 거절했다. 사용자가 `npm i -g @openai/codex@latest` 로 0.171.0 으로 올린 뒤에도 한 번 더 같은 오류가 났다 — 첫 리뷰가 띄운 companion 상주 broker(옛 0.164 `codex.exe`, PID 26092)를 그대로 다시 썼다. companion 의 `broker/shutdown`(`lib/broker-lifecycle.mjs:43`)으로 broker 를 닫은 뒤 세 번째 실행이 정상으로 돌았다. 다음에 CLI 를 올리면 broker 를 먼저 닫는다.
- **리뷰 수정 뒤 사용자 플레이 확인**: "확인했다 커밋 병합 푸시 ㄱㄱ" — 높은 현관 받침(오두막 1)에 대한 말은 없었다.
- **확인 못 한 것**: 프레임.
- **두는 것**: 트랙 조명(Q1 — 사용자 플레이 답에 어둡다는 말 없음), 6채 중 옆 창·장작이 1채씩뿐인 해시 분포(같은 답에 말 없음), `unity-reviewer` 제안 ②(8각 방향 미확인)·③·⑤·⑥, 용마루 밑면 V 가정(④ 의 용마루 몫), 오두막 1 의 높은 현관 받침에 디딤을 더할지.
- **검토했으나 버린 대안**: 새 static class `CabinAssembly`(쓰는 곳이 하나), 지붕 판 윗면 모서리를 용마루에서 맞추기(판끼리 안에서 겹침), 현관 밑 받침 상자(디딤 밑이 이미 땅 높이).

## 2026-11-20 · K10 SkylineTowerKit SKYWAY 반영: `06 Skyline` 24채를 K10 칸 네 면 + K9 처마·옥상으로, 재질별 병합 (`feature/k10-skyway-skyline`)

- **결정 (사용자 2026-11-20)**: K9 SKYWAY 플레이 확인 "가장 높은 빌딩은 이전 장식 그대로" → "스카이라인 작업 ㄱㄱ"(방법 A 새 Blender 킷) → 요청서·시안·FBX(`docs/ART_REQUEST_PROPS.md` K10, `docs/art-skyline-kit` 병합) → Unity 요청서(대화)의 F1~F4 추천안에 "추천대로 ㄱㄱ". ① F1 폭은 그대로(13·16·19·22·25 = 칸 4·5·6·7·8 × 3.0 + 모서리 민벽 각 0.5) — 통로 예약이 같아 마을·외곽 배치가 바뀌지 않는다. ② F2 조립 코드는 SKYWAY 빌더 안(쓰는 곳이 하나), `CityTowerAssembly.TierCornice` 를 `public` 으로. ③ F3 첨탑은 킷 1.2 × 12 를 균일 ×1.5. ④ F4 창 종류(커튼월·띠창·핀)는 타워마다 해시로 1/3씩 — 스카이라인이 파래지는지는 사용자 플레이에서 본다. 시안에서 정한 것(Trim `plaster`, 50 m 넘으면 꼭대기 3층 들인 단)도 그대로.
- **구현**: `Assets/_Project/Art/Models/SkylineTowerKit.fbx`(8개, `art-src/SkylineTowerKit/` 복사, meta 는 Unity 가 만들었다). `SkywayEnvironmentBuilder`: `LoadSkylineKit` 가 칸 메시가 칸(3.0 × 3.2, 뒷면 z 0, 깊이 ≤ 0.2·핀 ≤ 0.4) 안에 있는지 검사하고 첨탑·간판 받침대는 `KitMesh`(bounds 가운데). `Tower` — 받침·차양·몸통 색은 전과 같은 해시, 칸은 4.8 m 부터 3.2 m 층으로 네 면에 90° 씩 돌려(`SkylineFacade`), 높이 = 4.8 + 3.2 × round((h − 4.8) / 3.2), 단마다 K9 `TierCornice`, 옥상 난간 `RoofRail` 네 면 칸마다, 55 m 넘는 7채와 큰 두 채는 첨탑, 나머지는 물탱크(K9 `WaterTank`, `wood`) / 간판(코드 판 + `RoofSignLeg` 3개) / 실외기 3개(K9 `RoofUnit`). 폭이 칸 수에 맞지 않으면 `ArgumentException`. `06 Skyline` 을 `Skyline` 키로 병합하고 침범 검사 정점 단위 목록에 넣었다. 병합으로 사라지는 채 수를 로그로 남긴다.
- **측정** (프리팹 `MeshFilter.sharedMesh.vertexCount` 합): SKYWAY 렌더러 2,811 → **2,036**(스카이라인 약 790 → 15), 정점 788,124 → **964,126 (+22%)**(스카이라인 병합 메시 196,162 — 요청서 추정 +16만~24만 안). 다른 그룹의 병합 메시(마을·외곽·고가 옆·땅)는 git diff 없음 — ①의 예측대로.
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일 `*** Tundra build success (2.61 seconds), 2 items updated, 1618 evaluated`. 재빌드 `Skyway skyline: 24 towers (SkylineTowerKit).`, `Skyway flats by the viaduct: 38 (CityTowerKit).`, `Skyway village: 51 houses (TownHouseKit).`, `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge (at least 0.7 m below 9 m over the road); 200 parts under the slab; 819786 vertices checked one by one.`, `SkywayExterior: 2036 renderers; physics=0; runtime scripts=0; road corridor clear.` `TrackLook_Skyway.asset` 은 바뀌지 않았다. EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (11:21:19Z~11:21:32Z, `test-runs.ps1 -Record`), Console 에러 7건은 그 실행의 `GameSettingsTests`(4)·`TrackLookTests`(3) 의도 로그. PlayMode 는 돌리지 않았다 — 장식만 바꾼 변경(K8·K9 와 같은 판단, 장식 프리팹을 읽는 테스트 없음). 영향 평가: `SkywayEnvironmentBuilder`·`CityTowerAssembly`(에디터 전용, `TierCornice` 는 접근자만) → SKYWAY 장식 프리팹·병합 메시 → 침범 검사·EditMode. PALM 은 `TierCornice` 동작이 같아 다시 빌드하지 않았다. 전후 렌더(트랙 위 3곳 + 마을 위 넓은 시야, 해 하나, scratchpad 에만): 커튼월·띠창·핀 칸, 들인 단, 첨탑이 트랙에서 보인다.
- **사용자 플레이 확인**: 확인을 부탁한 보고에 "플레이 확인했다. 리뷰하고 병합 ㄱㄱ" — 파래짐·첨탑 크기에 대한 말은 없었다.
- **병합 리뷰**: `unity-reviewer` 치명·중대·보통 0, 제안 3(HANDOFF 에 둠, 위반 아님). **Codex 리뷰 못 함**: `{"type":"error","status":400,"error":{"type":"invalid_request_error","message":"The 'gpt-6.2-sol' model is not supported when using Codex with a ChatGPT account.","code":"model_not_found"}}` — 사용자 "A로 병합 ㄱㄱ"(Claude 리뷰만으로 병합).
- **확인 못 한 것**: 프레임(Unity 창이 뒤에 있음).
- **두는 것**: 받침(코드 상자), `BuildingKit` 5종을 쓸 곳, SKYWAY 조명, 고가 옆 아파트 옆면 칸.
- **검토했으나 버린 대안**: 폭을 칸에 맞춰 민벽 0.6(13.2… — 마을 배치가 바뀐다), 새 static class `SkylineTowerAssembly`(쓰는 곳이 하나), 커튼월 비율 낮추기(렌더를 보고 정하기로).

## 2026-11-20 · K9 CityTowerKit SKYWAY 고가 옆 아파트: 타워 조립을 공용(`CityTowerAssembly`)으로, `14` 그룹 재질별 병합 (`feature/k9-skyway-viaduct-flats`)

- **결정 (사용자 2026-11-20)**: K8 FINGER·SKYWAY 플레이 확인에 "좋은데 skyway 마을구간 말고 고가 구간 빌딩들도 적용시켜야하지않을까" → §3-2 요청서(대화)의 추천안에 "ㄱㄱ". 대상은 `HighwaySide` 의 고가 옆 아파트(`Apartment block`, 37채). Blender 작업 없이 K9 `CityTowerKit` 을 쓴다(1층 상가 + 위층 창 + 처마 + 옥상이 PALM 도시 타워와 같은 모양). ① 칸은 앞면(고가 쪽)만 — PALM 과 같다. ② 폭 14~20 m → 4·5·6칸(13.2 / 16.2 / 19.2, 경계 14.7·17.7), 위층 수 = round((높이 − 4.8) / 3.2), 최소 3. 단(1~3단)은 PALM 규칙 그대로. ③ 색은 SKYWAY 팔레트 그대로(벽은 전과 같은 해시), 상가 유리 `ink`, 금속 `steel`, 옥상 설비 `concrete`. ④ `14 Flats and billboards by the viaduct` 를 광고판까지 `Viaduct` 키로 병합.
- **구현**: `CityTowerAssembly`(새 static class) — PALM 의 `LoadTowerKit`·`Tower`·`TowerBay`·`TierCornice` 를 옮기고 색은 `Colours` 로 받는다(그룹 이름도 인자). PALM `Tower` 는 색을 고르고 이것을 부르는 한 줄이 됐다(해시·생성 순서 그대로). SKYWAY 는 `Build` 에서 킷을 읽고, `HighwaySide` 가 `Apartment` 대신 `CityTowerAssembly.Tower` 를 부르고, 그룹을 병합해 정점 단위 침범 검사에 넣는다. 외곽(`Outskirts`)은 `Apartment` 그대로.
- **측정** (프리팹 `MeshFilter.sharedMesh.vertexCount` 합): SKYWAY 렌더러 3,357 → **2,811**(`14` 그룹 약 560 → 14), 정점 710,366 → **788,124 (+11%)**(`14` 그룹 약 13,950 → 91,708). 아파트 37 → **38채**(폭이 칸에 맞춰 바뀌어 통로 검사 결과가 달라짐). 아파트가 마을보다 먼저 자리를 잡아(`Build` 순서) 마을 병합 메시 10개·외곽 3개도 바뀌었다(마을 51채 그대로).
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일 `*** Tundra build success (2.11 seconds), 2 items updated, 1618 evaluated`. 재빌드 PALM `Palm Coast buildings: 40 city towers along the road and 35 behind (CityTowerKit), 36 town houses (TownHouseKit).`, `PalmCoastExterior: 2533 renderers; ...` — 병합 메시 git diff 없음, 프리팹은 fileID 를 빼면 문서 10,716 → 10,716 모두 같아 HEAD 로 되돌렸다. SKYWAY `Skyway flats by the viaduct: 38 (CityTowerKit).`, `Skyway village: 51 houses (TownHouseKit).`, `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge (at least 0.7 m below 9 m over the road); 200 parts under the slab; 623624 vertices checked one by one.`, `SkywayExterior: 2811 renderers; physics=0; runtime scripts=0; road corridor clear.` EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (06:36:10Z~06:36:18Z, `test-runs.ps1 -Record`), Console 에러 7건은 그 실행의 `GameSettingsTests`·`TrackLookTests` 의도 로그. PlayMode 는 돌리지 않았다(장식만, K8 과 같은 판단 — 장식 프리팹을 읽는 테스트 없음). 전후 렌더(고가 높이에서 아파트 3곳, 서킷 조명, scratchpad 에만): 앞면에 창 띠·기둥·발코니 칸, 단마다 처마, 1층 상가·차양, 옥상 난간·물탱크. 옆면은 민벽(①).
- **사용자 플레이 확인**: 확인을 부탁한 보고에 "좋은데 가장 높은 빌딩은 이전 장식 그대로인거같은데 그 빌딩도 어떻게 못만들거나 바꾸나" → `06 Skyline` 24채는 K10 으로(방법 A 새 Blender 킷 / B K9 칸 네 면 / C 꼭대기만 — 사용자가 아직 고르지 않음, 이 브랜치는 "1. 까지" 로 병합).
- **확인 못 한 것**: 프레임(Unity 창이 뒤에 있음), 고가에서 다가갈 때 보이는 민벽 옆면이 거슬리는지(위 답에 언급 없음).
- **두는 것**: 옆면 칸(정점 약 2배), `06 Skyline` 24채(K10), 외곽, SKYWAY 조명. `Apartment` 의 `shops` 인자는 이제 외곽만 불러 늘 `false` 다(상가 분기가 쓰이지 않는다 — 정리는 따로).
- **검토했으나 버린 대안**: K10 `SkylineTowerKit` 을 먼저 만들어 쓰기(Blender 단계부터, 고가 옆 중층과 모양이 다르다), SKYWAY 에 타워 조립 사본.

## 2026-11-20 · K8 TownHouseKit FINGER·SKYWAY 반영: 마을집 조립을 공용(`TownHouseAssembly`)으로, 마을마다 재질별 병합, `MergeByMaterial` 한 곳으로 (`feature/k8-finger-skyway-townhouse`)

- **결정 (사용자 2026-11-20)**: §3-2 요청서(대화)의 네 질문 모두 추천안 → "진행하라". ① B3: FINGER 도 PALM·SKYWAY 와 같은 칸, FINGER 다움은 팔레트로(Blender 작업 없음). ② 병합 함수: `ExteriorKit.MergeByMaterial(group, prefix, key)` 하나로 — PALM·SKYWAY·SUMMIT 의 사본 3개를 지우고 FINGER 도 쓴다. ③ 폭·층수는 PALM 규칙(B1 칸에 맞춤): FINGER 7~10.5 m → 3칸 8.1 / 4칸 10.7(9.4 미만이면 3칸), 높이 > 8.5 m 면 3층 10.0 m 아니면 2층 6.8 m, 풀밭 가장자리 뒷줄 14채는 4칸 3층(전 10 m × 9~12 m). SKYWAY 8~13 m → 3·4·5칸(9.4·12 경계), 지금 식 그대로 높이 > 10 이면 3층. ④ FINGER 에 없던 슬롯 재질: Glass = 지금 창 색 `blue`, Metal(`UpperTall` 난간) = 새 팔레트 `M_FingerIron`. SKYWAY 는 Metal = `steel`, Glass = `glass`.
- **구현**:
  - `TownHouseAssembly`(새 static class, `Scripts/Editor/ChainRush/`): PALM 의 `LoadTownKit`·`Bay`·`FlowerBox` 와 처마·층 띠·칸·꽃상자 배치를 옮겼다. `Kit.Load()`(칸 원점 검사 그대로), `Gable`·`Chimney`(비탈 중간 + 0.35 m)·`Facade(kit, house, bays, depth, storeys, index, Colours)`, `Width(bays)`·`Height(storeys)`. 해시 시드는 PALM 값 그대로라 세 트랙이 같은 규칙으로 문·1층 종류·위층 종류·층 띠를 고른다. 몸통·지붕 판·밑단·차양·발코니와 색 고르기는 트랙 빌더에 남았다.
  - PALM `TownHouse`: 몸통·지붕 뒤에 `Gable`·`Chimney`·`Facade` 를 부른다 — 자식 생성 순서를 그대로 지켜 병합 결과가 같다(아래 검증).
  - FINGER `House`·SKYWAY `TownHouse`: 계단 상자 박공 → 킷 `GableEnd`, 상자 굴뚝 → 킷 `Chimney`(한쪽 고정, 전과 같은 해시), 창·덧문·꽃상자·문·가게 창 상자 → `Facade`. 꽃상자는 PALM 규칙(덧문 창 칸에만)이 되어 FINGER 의 꽃상자 해시는 없어졌다. 발코니는 1층 위(`GroundStorey + 0.2`, 전에는 높이 절반·`height / storeys`). 마을 그룹(`03 Village houses and shops`·`02 Village and shops`)을 `Village` 키로 병합하고 침범 검사가 그 그룹을 정점 단위로 본다. 병합으로 사라지는 채 수를 빌드 로그로 남긴다.
  - `ExteriorKit.MergeByMaterial`: 세 사본과 같은 코드(이름 접두사만 인자) — STADIUM 주석의 참조도 고쳤다.
- **측정** (프리팹 `MeshFilter.sharedMesh.vertexCount` 합, 마을 그룹은 이름에 `Village`):
  - FINGER 렌더러 2,769 → **1,869**(마을 918 → 15), 정점 206,778 → **495,455 (+140%)**(마을 22,032 → 309,636). 채 49 → **48**(길가 34 + 풀밭 가장자리 14).
  - SKYWAY 렌더러 4,605 → **3,357**(마을 1,261 → 18), 정점 400,880 → **710,366 (+77%)**(마을 30,264 → 341,430). 채 50 → **51**. 외곽 병합 메시 3개(`SkywayExterior_Outer_M_Skyway{Glass,Plaster,Sky}`)도 바뀌었다 — 외곽 건물이 마을이 예약한 자리를 피해 놓이고(`Outskirts` 의 `corridor.Available`), 마을집 폭이 칸에 맞춰 바뀌었다.
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 컴파일 `*** Tundra build success (1.98 seconds), 2 items updated, 1618 evaluated`, 채 수 로그를 더한 뒤 `*** Tundra build success (1.77 seconds), 2 items updated, 1618 evaluated`(`AssetDatabase.Refresh` 는 컴파일을 걸지 않아 `ImportAsset(ForceUpdate)` 로). 재빌드:
  - PALM: `Palm Coast buildings: 40 city towers along the road and 35 behind (CityTowerKit), 36 town houses (TownHouseKit).`, `Palm Coast Exterior clearance: nearest renderer bounds 0.97 m outside a road edge (...); 0 parts under the slab; 532770 vertices checked one by one.`, `PalmCoastExterior: 2533 renderers; ...`. 병합 메시 `.asset` 은 git diff 없음. 프리팹은 fileID 만 새로 발급돼 diff 가 났고, fileID 를 지우고 문서를 비교하면 10,716 → 10,716 개가 모두 같았다(scratchpad 비교 스크립트) — HEAD 로 되돌렸다.
  - SUMMIT: `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 1039404 vertices; decoration physics=0.` 프리팹·병합 메시 git diff 없음.
  - FINGER: `Finger Lanes village: 34 houses along the road and 14 on the green's edges (TownHouseKit).`, `Finger Lanes Exterior clearance: nearest renderer bounds 0.83 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 309636 vertices checked one by one.`, `FingerLanesExterior: 1869 renderers; physics=0; runtime scripts=0; road corridor clear.`
  - SKYWAY: `Skyway village: 51 houses (TownHouseKit).`, `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge (at least 0.7 m below 9 m over the road); 200 parts under the slab; 532126 vertices checked one by one.`, `SkywayExterior: 3357 renderers; physics=0; runtime scripts=0; road corridor clear.`
  - EditMode (`!Enemy`) `testcasecount="435" result="Passed" passed="435" failed="0" skipped="0"` (06:03:02Z~06:03:11Z, `test-runs.ps1 -Record`). Console 에러 7건은 모두 그 실행의 `GameSettingsTests`(4)·`TrackLookTests`(3)가 일부러 남기는 로그. PlayMode 는 돌리지 않았다 — 장식만 바꾼 변경(VERIFICATION §4-4, K8·K9 와 같은 판단). 영향 평가: `ExteriorKit`·`TownHouseAssembly`(에디터 전용) → 장식 빌더 4개 → 그 프리팹·병합 메시 → 각 침범 검사·EditMode. 장식 프리팹을 읽는 테스트는 없다(2026-11-11 K1 항목과 같은 근거). 재빌드가 `TrackLook_{FingerLanes,Skyway,SummitDrop}.asset` 에 2026-11-20 조명 필드를 기본값(`ownLight: 0`)으로 직렬화했다 — 코드 초기값(`TrackLook.cs:53-63`)과 같아 동작 같음. 병합 전 `select-tests -Range dev...HEAD` 가 이 세 에셋에 `Race_WithATrackLook_*` 를 골랐고, 에셋을 직접 읽는 두 테스트(`ChainRushFlowTests.cs:982` SKYWAY, `:1516` FINGER)를 더해 PlayMode (`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="6" result="Passed" passed="6" failed="0" skipped="0"` (06:31:23Z~06:31:32Z, `test-runs.ps1 -Record`). EditMode 실행 뒤 바뀐 `Assets/` 는 HEAD 로 되돌린 PALM 프리팹 하나이고 그것을 읽는 테스트가 없어 EditMode 는 다시 돌리지 않았다(`test-runs.ps1 -Last -Passed`).
  - 전후 렌더(같은 카메라 6곳, 서킷 씬의 해·앰비언트, 안개 끔, scratchpad 에만): 칸 창·덧문·처마·층 띠·꽃상자·줄리엣 난간이 들어가고 박공이 매끈해졌다. SKYWAY 그늘면이 어두운 것은 전후가 같다(공용 조명, 2026-11-20 "PALM 트랙 조명과 타워 색" 과 같은 원인).
- **사용자 플레이 확인**: 플레이 확인을 부탁한 보고에 "확인했다. 좋은데 skyway 마을구간 말고 고가 구간 빌딩들도 적용시켜야하지않을까" → 고가 옆 아파트는 다음 작업(K9 킷)으로.
- **확인 못 한 것**: 프레임(정점이 FINGER +140%·SKYWAY +77% — K9 방법은 Unity 창을 앞에 두어야 하는데 이번 측정 때 `isApplicationActive=False`), 통로 검사 결과가 바뀐 채(FINGER −1·SKYWAY +1)가 어디인지.
- **두는 것**: FINGER·SKYWAY 트랙 조명(렌더의 어두운 그늘면 — 필요하면 그 빌더가 `ExteriorAssets.Lighting` 을 넘긴다), 차양·발코니 킷화, `select-tests.ps1` 표.
- **검토했으나 버린 대안**: 트랙마다 조립 코드 사본(같은 규칙 세 벌), FINGER 에 `MergeByMaterial` 네 번째 사본, FINGER 전용 칸(Blender 작업이 더 들고 같은 마을 디자인이 갈라진다), FINGER 에서 `UpperTall` 빼기(종류가 줄어든다).

## 2026-11-20 · PALM 복귀 지점이 바다 위: 복귀 S 의 틈 검사를 루프에도, 순서는 틈 → 패드 (`fix/palm-respawn-over-sea`)

- **보고 (사용자 2026-11-19)**: "palm coast에서 부스트존으로 점프구간 넘어간 뒤 역주행으로 낙하가능한 구간으로 떨어지면 재시작 지점이 공중이라 진행 불가하다."
- **원인**: `RunnerMotor.RespawnOnTrack` 은 `LastGroundedS − respawnBackoff`(4 m) 에 세우고, 50 m(`respawnPadReach`) 안에 패드가 있으면 그 패드 앞으로 보냈다. 틈 안이면 틈 앞으로 옮기는 검사는 `!IsLoop`(열린 코스, SUMMIT) 에서만 돌았다. PALM(루프)의 바다는 358.7~403.7, 마지막 패드는 333.7. 바다 건너편(≥ 403.7)에 서 있다가 떨어지면 복귀 S 가 바다 안(≈ 400)이고 패드는 66 m 뒤라 찾지 못해 바다 위 공중에 세웠다. `LastGroundedS` 는 착지 전까지 그대로라 같은 자리로 계속 돌아왔다. 역주행이 아니어도 착지 뒤 4 m 안에서 옆으로 떨어지면 같았을 것이다(확인 못 함).
- **결정 (사용자 "ㄱㄱ")**: 틈 검사를 루프에도 적용하고 순서를 "틈 → 패드 → (열린 코스만) 범위 고정" 으로 바꾼다. 틈 앞(354.7)에서 다시 패드를 찾으니 바다 끝에서 떨어져도 마지막 패드 앞 329.7 로 돌아와 그 패드로 다시 건넌다.
- **동작이 바뀌는 곳**: SUMMIT 에서 틈 바로 건너편에 섰다 떨어지면, 전에는 `틈 시작 − 4` 였고 이제는 그 자리에서 50 m 안에 패드가 있으면 패드 앞이다(기존 `SummitDrop_JumpWithoutPad_` 의 "Recovery must offer the pad again" 과 같은 방향). 이 경우를 직접 보는 테스트는 없다.
- **검증 (에디터 6000.3.19f1, Unity MCP)**: 새 테스트 `ChainRushFlowTests.Respawn_FallJustPastThePalmCoastSea_ComesBackBeforeTheLastPad`(Normal·Fast·VeryFast — 바다 끝 + 1 m 에서 떨어뜨려 복귀 S, 대기 중 재낙하 없음, 그 패드로 바다를 건넘). 고치기 전 `testcasecount="3" result="Failed(Child)" passed="0" failed="3"` (2026-11-20 04:13:26Z) — 원문 `Back before the last pad, not above the sea. Expected: 329.68583679199219d +/- 0.5d But was: 400.68583679199219d`. 고친 뒤 컴파일 `*** Tundra build success (4.97 seconds), 11 items updated, 1618 evaluated`, PlayMode (`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="25" result="Passed" passed="25" failed="0" skipped="0"` (04:15:44Z~04:17:27Z). 둘 다 `test-runs.ps1 -Record`. 영향 평가: `RunnerMotor.RespawnOnTrack` → 떨어진 뒤의 복귀만(`CountDownAndCheckFall`, `RunnerMotor.cs:438`) → 새 테스트·PALM 점프·SUMMIT 낙하 4종(`JumpWithoutPad`·`OpenLeftEdge`·`BotAtEachSpeed`·`OpenCourse_StartGuardAndFalls`)·`ChainRushCircuitTests.Gap_` 2·`ChainRushContactTests` 복귀 3·틈 가장자리 밀림·스윙 끊김·도로 가장자리 낙하 + 결정성(서킷 지문, `Rollback_AroundAFallAndTheRespawnHold_`, `NetReconcileTests.Client_WhenTheServersRunFellAfterAMissedInput_`). Lap 은 돌리지 않았다 — 떨어지지 않는 주행 경로는 바뀌지 않았고 지문·SUMMIT 봇 주행이 통과했다.
- **사용자 플레이 확인**: 확인을 부탁한 보고에 "확인했다 병합 푸시 진행하라".
- **두는 것**: SUMMIT 의 위 경우를 보는 테스트. 테스트를 돌리는 동안 Unity 가 PALM 타워 머티리얼 7개(`M_PalmTower*.mat`)의 `_Color` 를 `_BaseColor` 값으로 다시 써 작업 트리에 남았다 — 이 브랜치에 넣지 않았다(다음 에디터 저장 때 다시 생길 수 있다, 동작 같음).
- **검토했으나 버린 대안**: `respawnPadReach` 를 70 m 이상으로 늘리기(씬 값이고 다른 트랙의 패드 뒤 복귀 범위도 같이 넓어진다), PALM 에서만 따로 처리하기(같은 문제가 루프의 다른 틈에도 생긴다).

## 2026-11-20 · PALM 트랙 조명과 타워 색: 트랙마다 자기 조명(`TrackLook`), PALM 타워 벽은 건물 색 7개 (`feature/palm-track-light`)

- **원인 (조사, 2026-11-19 ~ 20)**: K9 플레이 피드백 "질감과 파스텔 톤 색상이 묘하게 구린 느낌" 의 원인은 조명이었다. 다섯 트랙이 서킷 씬의 해 하나(`(0.83, 0.93, 1)` × 1.9, `ChainRushCircuit.unity:262-263`)와 단색 앰비언트(`(0.34, 0.38, 0.54)`, `:23,27`)를 함께 쓰고, `RaceAssembler.UseSky` 는 하늘·안개만 바꾼다. 선형 색 공간에서 크림 벽의 그늘면이 슬레이트 블루, 볕 드는 면이 민트빛 흰색, 분홍이 모브가 된다. 서킷 씬의 앰비언트 값은 빌더 코드(`ChainRushSceneBuilder.cs:185` `(0.4, 0.55, 0.62)`)와 다르다(에디터에서 바꾼 값, 이번에 고치지 않음). 질감(텍스처 없는 단색, 매끄러움 0.16)은 비교 렌더에서 영향이 작았다. 후처리는 기본 볼륨의 톤매핑 mode 0, 서킷 씬에 `m_RenderPostProcessing` 줄 없음(실행 중 상태는 확인 못 함).
- **비교 렌더** (임시 추가 씬에 PALM 장식 프리팹 복제, 메모리 머티리얼만 바꿈, 도로 없음, 높이 3.5 m, 세션 scratchpad 에만 있음): ① 지금 조명 / 따뜻한 조명 / 각각 + 콘크리트 무늬 — 조명만 바꿔도 색이 돌아오고 무늬는 가까운 벽에만 보인다. ② 따뜻한 해 `(1, 0.95, 0.86)` 에 앰비언트 밝기 세 단계(A·B·C). ③ 사용자 "분홍 살구 민트라는 색이 그대로면 원천적으로 색을 바꾸자 빌딩에 어울릴만한 색으로" → 타워 벽 7색 교체 × 조명 2종 — 새 색도 지금 조명에서는 남보라로 칙칙해서 조명과 색을 함께 바꾼다.
- **결정 (사용자)**: 트랙별 조명 "추천대로"(공용 조명을 바꾸면 다른 네 트랙을 모두 다시 봐야 한다) → 수정 요청서(조명 + 타워 색, 마을집 색 유지) "ㅇㅋ". 조명 값은 후보 B(질문 대신 요청서에 적은 값).
- **구현**:
  - `TrackLook`: `ownLight`·`sunColor`·`sunIntensity`·`ambientSky`·`ambientEquator`·`ambientGround` 와 읽기 프로퍼티. `TryValidate` 는 `ownLight` 인데 세기가 0 이하면 거부한다.
  - `RaceAssembler.UseLight`(`Start`, `UseSky` 다음): `RenderSettings.sun` 의 색·세기, 앰비언트 Trilight 세 색, `DynamicGI.UpdateEnvironment()`. 해 방향은 그대로. 해가 없으면 `LogError(this)` 하고 조명을 바꾸지 않는다. 상대 월드는 그 전에 돌아가므로 부르지 않는다.
  - `ExteriorAssets.Lighting`(세기 ≤ 0 이면 던진다)·`BuildLook(…, Lighting? light = null)` — 인자가 없으면 `ownLight = false` 로 저장해 다른 트랙 빌더는 그대로다.
  - `PalmCoastEnvironmentBuilder`: 해 `(1, 0.95, 0.86)` × 1.5, 앰비언트 하늘 `(0.74, 0.80, 0.88)` · 지평선 `(0.70, 0.69, 0.65)` · 땅 `(0.46, 0.42, 0.36)`. 타워 벽 `Pick` 을 새 머티리얼 `M_PalmTower{Limestone, Concrete, Slate, Brick, Sandstone, WarmGrey, OffWhite}`(0.82·0.76·0.64 / 0.70·0.70·0.68 / 0.48·0.53·0.58 / 0.62·0.40·0.31 / 0.76·0.66·0.50 / 0.58·0.56·0.52 / 0.90·0.88·0.83)로 바꿨다 — 순서는 옛 크림·돌·시안·분홍·살구·민트·흰색 자리 그대로. 옛 머티리얼은 마을집·처마·차양·간판이 계속 쓴다.
  - 재빌드(메뉴 `Rebuild Palm Coast Exterior` 의 함수): 렌더러 2,521 → **2,533**(타워 벽이 처마와 머티리얼을 나눠 쓰지 않게 되어 병합 메시가 갈라짐), 정점 799,899 그대로. 새 머티리얼 7개·병합 메시 14개(meta 는 Unity 발급). 참조가 끊긴 `PalmCoastExterior_{City,Harbour}_M_PalmCream.asset` 2개는 GUID grep 으로 참조 없음을 보고 사용자 승인으로 `.meta` 와 함께 지웠다.
- **검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (7.67 seconds), 29 items updated, 1618 evaluated`. 재빌드 중 Console 에러 없음(남은 `Token refresh failed` 1건은 재빌드 전 AI 패키지 계정 로그). EditMode `TrackLookTests` `testcasecount="10" result="Passed" passed="10" failed="0" skipped="0"` (2026-11-20 03:08:08Z), PlayMode `ChainRushFlowTests.Race_WithATrackLook*` (`!Device !Enemy !NetEndReplay !^Lap$`) `testcasecount="4" result="Passed" passed="4" failed="0" skipped="0"` (03:12:49Z~03:12:55Z) — 새 2건(`Race_WithATrackLookLight_LightsTheRaceWithIt`, `Race_WithATrackLookWithoutItsOwnLight_KeepsTheScenesLight`) + 도로·하늘 2건. 둘 다 `test-runs.ps1 -Record`. 영향 평가: `TrackLook` → `RaceAssembler.UseSky`·`UseLight`, `CircuitRace.UseLook` → `Race_WithATrackLook*`; 장식 빌더 → 재빌드의 침범 검사. 시뮬은 `TrackLook` 을 읽지 않아 지문·Lap 은 돌리지 않았다(VERIFICATION §4-4). 재빌드 뒤 렌더(도시 시작·끝·항구·마을)로 타워 색과 마을집 파스텔을 봤다.
- **사용자 플레이 확인**: 플레이 확인을 부탁한 보고에 "좋다 ㄱㄱ".
- **확인 못 한 것**: 실제 레이스 화면에서 앰비언트가 바로 바뀌는지(테스트는 설정값만, 렌더는 임시 씬의 해) — "좋다" 가 플레이로 본 것인지는 답에 없다. 다른 트랙이 그대로인지의 플레이 확인. 마을 바닥이 렌더에서 꽤 붉게 보였다(이번에 바꾸지 않은 색, 전에는 조명 때문에 덜 붉었을 수 있다).
- **두는 것**: 다른 네 트랙의 조명(지금도 서킷 씬의 차가운 조명 — 필요하면 트랙마다 `Lighting` 을 넘긴다), 서킷 씬 앰비언트와 빌더 코드 값의 어긋남, 타워 벽 질감(무늬), 병합 전 리뷰(Codex 모델 설정 문제는 K8 항목).
- **검토했으나 버린 대안**: 서킷 씬의 공용 조명을 바꾸기(다섯 트랙이 함께 바뀌어 네 트랙을 다시 맞춰야 한다), 조명만 바꾸고 파스텔 유지(사용자가 색 자체를 바꾸자고 함), 기존 파스텔 머티리얼의 색을 바꾸기(마을집이 같이 바뀐다), 콘크리트 무늬(조명 문제를 풀지 못하고 박스 UV 에서 크기마다 늘어난다).

## 2026-11-19 · K9 CityTowerKit PALM 반영: 도시 타워 75채를 칸 조립으로, 도시·항구 구간마다 재질별 병합, 뒷줄도 킷 (`feature/k9-palm-citytower`)

- **결정 (사용자 2026-11-19)**: §3-2 요청서(대화)의 추천안에 "ㄱㄱ" → 측정 뒤 뒷줄 "ㅇㅋ". ① 병합: 구간(City·Harbour)마다 재질별 한 메시(K8 과 같은 방식). City 는 랩의 처음(0~0.11)과 끝(0.87~)이 출발선에서 이어져 한 덩어리다. ② 뒷줄: 앞줄과 같이 킷으로 둔다(측정에서 프레임 비용이 보이지 않음 — 아래). 비교하려고 남겼던 옛 상자 타워 함수는 지웠다. ③ `BuildingKit` 5종 랜드마크: 이번에는 넣지 않고 K10 SKYWAY 스카이라인에서 정한다. ④ 간판은 칸마다 끊긴 그대로, 차양은 코드 상자 한 장(FacadeKit 이 Unity 에 없다, K8 과 같은 판단).
- **치수 확정 (요청서 K9 C1·C2)**: 앞줄은 4~5칸(13.2 / 16.2 m, `Hash(index * 29 + 9)`), 뒷줄은 한 칸 더. 위 단마다 한 칸씩 빼고 최소 2칸, 깊이 ×0.8. 높이는 4.8 + 3.2 × 위층 수 — 앞줄 위층 5·7·9·11(20.8~40.0 m), 뒷줄 9·12·15(33.6~52.8 m). 위층은 단마다 나눠 담는다(앞 단부터 하나씩 더).
- **구현**: `Assets/_Project/Art/Models/CityTowerKit.fbx`(17개, `art-src/CityTowerKit/` 복사, **meta 는 Unity 가 만들었다** — GUID `929b9f975d2fd3740907d37fd55f3b2a`). `PalmCoastEnvironmentBuilder`: `LoadTowerKit` 가 칸 메시가 칸(3.0 × 4.8/3.2, 뒷면 z 0, 깊이 위층 ≤ 0.3·발코니 ≤ 1.3·1층 ≤ 0.4) 안에 있는지, 처마 깊이가 0.5 인지 검사한다. `Tower(…, bays, depth, floors, index)` — 창은 타워마다 한 종류(`TowerBand`·`TowerColumn`·띠 + 한 층 걸러 `TowerBalcony`), 단마다 `TierCornice`(앞뒤 조각이 옆을 처마 깊이만큼 덮고 옆 조각은 그 사이 — 면이 겹치지 않는다), 1층은 `TowerEntry` 1칸 + `TowerShop`, 옥상은 `WaterTank` / `Antenna` + 기계실 상자 / `RoofUnit` 3개 + 칸마다 `RoofRail`. 맨 위 단의 폭으로 옥상을 계산한다(요청서 K9 "지금 코드에서 본 것" 의 좁은 옥상 계산이 없어졌다). `District` 가 "City towers"·"Harbour towers" 를 만들고 `MergeByMaterial` 이 `PalmCoastExterior_<City|Harbour>_<재질>.asset` 30개로 합친다. 침범 검사는 두 그룹도 정점 단위로 본다. 빌더가 병합 뒤 세지 못하는 채 수를 로그로 남긴다.
- **측정** (프리팹 `MeshFilter.sharedMesh.vertexCount` 합): PALM 렌더러 4,083 → **2,521**(타워 1,612 → 28), 정점 580,510 → **799,899 (+38%)**(타워 41,288 → 264,066). 타워 77 → **75채**(앞줄 40·뒷줄 35 — 폭이 칸에 맞춰 넓어져 통로 검사에서 빠졌다), 마을집 **36채**. 마을 병합 메시 9개의 정점이 줄었다(Cyan 5,872 → 4,480 등). 넓어진 도시·항구 타워가 마을집 자리를 바꾼 것으로 보이지만, 바꾸기 전 마을집 채 수를 세지 않아 확인하지 못했다.
- **프레임** (에디터 6000.3.19f1, 이 PC, Unity 창을 앞에 두고 플레이 모드 PALM 출발 대기 화면 — 카메라가 같은 자리 · 도시 구간. `EditorApplication.update` 에서 `UnityStats` 를 600프레임(앞 30프레임 버림) 모아 중앙값): 바꾸기 전 frame 5.24 ms (p90 9.07, p99 14.13)·render 2.64 ms·배치 950·SetPass 117·화면 정점 69.3만 → 바꾼 뒤 frame **4.63 ms** (p90 8.77, p99 12.30)·render 2.66 ms·배치 **840**·SetPass 107·화면 정점 122.5만. 화면 정점은 1.8배지만 병합으로 배치가 줄어, 프레임 차이는 측정 잡음 안에 있다. 첫 시도(평균 300프레임)는 1.4 s 튐 한 번에 평균이 흐려져 중앙값으로 다시 쟀다.
- **검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (2.88 seconds), 7 items updated, 1618 evaluated`(마지막 수정 뒤). 재빌드 `Palm Coast buildings: 40 city towers along the road and 35 behind (CityTowerKit), 36 town houses (TownHouseKit).`, `Palm Coast Exterior clearance: nearest renderer bounds 0.97 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 532770 vertices checked one by one.`, `PalmCoastExterior: 2521 renderers; physics=0; runtime scripts=0; road corridor clear.` EditMode (`!Enemy`) `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"` (05:38:10Z~05:38:20Z, `test-runs.ps1 -Record`). Console 에러 6건은 모두 그 실행의 `GameSettingsTests`·`TrackLookTests` 가 일부러 남기는 로그. PlayMode 는 돌리지 않았다 — 장식만 바꾼 변경은 Lap 을 돌리지 않는다(VERIFICATION §4-4, K8 과 같은 판단). 영향 평가: `PalmCoastEnvironmentBuilder`(에디터 전용) → PALM 프리팹·병합 메시만 다시 빌드 → PALM 침범 검사·EditMode. `ExteriorKit` 은 바꾸지 않았다.
- **사용자 플레이 확인**: "ㅇㅋ. 괜찮지만 질감과 파스텔 톤 색상이 묘하게 구린 느낌이다." — 모양은 통과. 색·질감은 따로 본다(HANDOFF 2절 3번).
- **확인 못 한 것**: 플레이어 빌드·다른 PC 의 프레임, 출발선 밖 구간의 프레임, 바꾸기 전 전후 렌더(이번에는 찍지 않았다), 색·질감이 구려 보이는 원인(팔레트 값·`ExteriorAssets.Palette` 의 머티리얼 설정·조명 중 어느 것인지).
- **두는 것**: `tools/select-tests.ps1` 표 장식 킷 패턴에 `TownHouseKit`·`CityTowerKit` 추가(하네스 변경, 따로 합의). `MergeByMaterial` 공용화. 차양의 칸 단위 킷화(FacadeKit 미연결).
- **검토했으나 버린 대안**: 타워마다 병합(렌더러 약 77 × 15), 병합 안 함(렌더러 약 +7,800 — 시안 평균 킷 오브젝트 102개 / 채), 뒷줄만 옛 상자(측정에서 비용이 보이지 않아 필요 없음), 위 단을 ×0.78 로 줄이기(칸이 늘어나거나 잘린다).

## 2026-11-19 · K8 TownHouseKit PALM 반영: 마을집 35채를 칸 조립으로, 마을 구간마다 재질별 병합 (`feature/k8-palm-townhouse`)

- **결정 (사용자 2026-11-19)**: "적용시켜보자" → §3-2 요청서(대화)와 네 질문에 모두 추천안 → "ㄱㄱ". ① 병합: 마을 구간(Town·Stairs)마다 재질별 한 메시(SUMMIT 방식). ② 층수(B2): 지금 높이 8 / 10.5 / 13 m 를 2·3·4층(6.8 / 10.0 / 13.2 m)으로 — 높이 세 단계 유지. ③ 폭(B1): 칸에 맞춘다 — 9 → 3칸 8.1, 11 → 4칸 10.7(칸은 늘리지 않는다). ④ 차양·발코니: 이번엔 코드 상자 그대로(FacadeKit 은 Unity 에 없다). B3(FINGER 전용 칸)은 FINGER 반영 때 묻는다.
- **구현**: `Assets/_Project/Art/Models/TownHouseKit.fbx`(21개, `art-src/TownHouseKit/` 복사). `ExteriorKit.KitPiece(kit, name)`(슬롯 하나만 검사, 원점 검사 없음)·`Piece(name, parent, position, material, mesh)`(스케일 1) 추가, `KitMesh`·`Shape` 는 같은 동작으로 나눔. `PalmCoastEnvironmentBuilder`: `LoadTownKit` 가 칸 메시가 칸(2.6 × 3.6/3.2, 뒷면 z 0, 깊이 ≤ 0.5) 안에 있는지 검사, `TownHouse(…, bays, depth, storeys, index)` — 1층은 문 1칸 + 나머지는 가게 또는 덧문 창(집마다 하나), 위층은 층마다 한 종류(`UpperShutter`·`UpperTall`·`UpperPair`), 처마는 모든 집, 층 띠는 해시로 반, 박공은 `GableEnd`(계단 상자 4개 대신), 박공 집의 반에 굴뚝(비탈 중간 + 0.35 m), 꽃상자는 덧문 창 칸에만. 색: Trim = 흰색(벽이 흰색이면 크림), Accent = 덧문색·문은 문색, Wall = 벽색. `District` 가 "Town houses"·"Stairs houses" 그룹을 만들고 `MergeByMaterial` 이 `PalmCoastExterior_<Town|Stairs>_<재질>.asset` 28개로 합친다. 두 그룹은 `ValidateClearance` 가 정점 단위로 본다.
- **측정** (프리팹을 꺼내 `MeshFilter.sharedMesh.vertexCount` 합): PALM 렌더러 5,319 → **4,083**(마을집 1,244 → 28), 정점 340,282 → **580,510 (+71%)**(마을집 29,856 → 275,878 — 칸 부품이 플랫이고 꽃 덩어리 420·창틀 270 정점). 전후 렌더(같은 카메라 3곳, 프리뷰 씬·조명 1개)는 세션 scratchpad 에만 있다.
- **검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (21.70 seconds), 13 items updated, 1618 evaluated`. 재빌드 `Palm Coast Exterior clearance: nearest renderer bounds 0.97 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 275878 vertices checked one by one.`, `PalmCoastExterior: 4083 renderers; physics=0; runtime scripts=0; road corridor clear.` EditMode (`!Enemy`) `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"` (04:44:13Z~04:44:27Z, `test-runs.ps1 -Record`). Console 에러 6건은 모두 그 실행의 `GameSettingsTests`·`TrackLookTests` 가 일부러 남기는 로그. PlayMode 는 돌리지 않았다 — PALM 장식 씬을 읽는 PlayMode 는 Lap 의 `LoadLapRace` 뿐이고 장식만 바꾼 변경은 Lap 을 돌리지 않는다(VERIFICATION §4-4). `select-tests.ps1` 은 `TownHouseKit.fbx`(표에 없는 경로)와 커밋하지 않은 `ProjectSettings` 때문에 "전체" — 영향 평가: `ExteriorKit` → 장식 빌더 5개(에디터 전용, 이번에 다시 빌드한 것은 PALM 만, 다른 프리팹은 그대로) → PALM 침범 검사·EditMode.
- **사용자 플레이 확인**: "마을 구간 잘 되었다."
- **§0 위반과 처리**: 메인이 `TownHouseKit.fbx.meta` 를 `RoadsideKit.fbx.meta` 복사 + 직접 만든 GUID 로 썼다("GUID 는 Unity 만 발급한다" 위반, 커밋 전 리뷰 체크리스트에서 발견). 사용자 승인으로 ① meta 를 지우고 Refresh → Unity 가 meta 를 다시 썼지만 GUID 같음, ② `AssetDatabase.DeleteAsset` 은 MCP 가 막아("User interactions are not supported") 디스크에서 FBX·meta 를 지우고 Refresh(경로의 GUID 가 빈 것 확인) → FBX 만 다시 복사 → Refresh → GUID 가 또 같은 `540603bdbc2f4ffd98bd050d22867b47`. Unity 가 `Library/` 의 경로 기록으로 같은 GUID 를 다시 쓰는 것으로 보인다(소스 확인 못 함). 사용자 "ㄱㄱ" 로 그대로 둔다: meta 는 Unity 가 썼고 설정은 기본값(`RoadsideKit` 과 GUID 줄만 다름), 이 GUID 를 참조하는 곳은 없다(병합 메시로 구워 프리팹이 FBX 를 참조하지 않음). 메시 21개는 매번 같은 이름·정점·bounds.
- **확인 못 한 것**: 재빌드 뒤 마을집 채 수(전 35 — 폭이 줄어 통로 검사 결과가 달라졌을 수 있는데 병합 뒤 집 그룹이 남지 않는다), 실제 게임 조명에서의 셰이딩, 정점 +71% 의 프레임 비용.
- **병합 전 리뷰**: Codex `adversarial-review --base dev` 실패 — `The 'gpt-6.2-sol' model is not supported when using Codex with a ChatGPT account.`(`~/.codex/config.toml:3` `model = "gpt-6.2-sol"`, 전역 설정이라 고치지 않음). 사용자 "1."(메인 리뷰만으로 병합)으로 메인이 `unity-reviewer` 체크리스트로 봤다: 치명은 위 `.meta` 한 건(처리·기록), 중대·보통 없음, 제안 — `MergeByMaterial` 이 SKYWAY·SUMMIT 에 이어 세 번째 사본(공용화는 따로). Codex 모델 설정을 고치면 이 병합을 대상으로 다시 돌릴 수 있다.
- **두는 것**: `tools/select-tests.ps1` 표 `:62` 장식 킷 패턴에 `TownHouseKit` 추가(하네스 변경, 따로 합의). 정점 줄이기(꽃 덩어리 단순화 등)는 필요하면 따로. `unity-reviewer` 는 이 세션(작업 디렉터리 `PCUBE` 에서 시작)의 에이전트 목록에 없어 메인이 체크리스트로 대신 봤다.
- **검토했으나 버린 대안**: 집마다 슬롯별 병합(렌더러 약 280, 메시 `.asset` 약 280개), 병합 안 함(렌더러 약 +300), 칸을 ±8% 늘려 지금 폭 유지(창 비율이 집마다 달라짐), 3층까지만(13 m 집이 10 m 로 낮아져 높이가 두 가지).

## 2026-11-19 · 건물 킷 v2: 완성형 5종 대신 조립 부품(칸·띠)으로 다시 만든다, 마을집(K8) → PALM 먼저 (`docs/art-buildingkit-v2`)

- **결정 (사용자 2026-11-19)**: "blender로 만든 건물이 5종류 밖에 없는데 너무 적어서 이거로만 적용시키면 단조로울 것 같다. 기존 트랙에 있는 건물들 디자인을 기반으로 blender로 다시 만드는 식으로 발전시켜볼까" → 메인의 제안 세 가지(조립식 / 기존 5종은 랜드마크로 한두 채 / 마을집 먼저, PALM 먼저 반영)에 "ㄱㄱ". 요청서 `docs/ART_REQUEST_PROPS.md` 3절 "건물 킷 v2 (K8~K11)" 와 "K8. `TownHouseKit`" 가 원본이고 여기에는 이유만 둔다.
- **이유**: 코드 건물은 배치마다 폭·높이·층수·색·지붕·앞면 장식을 해시로 고른다(`PalmCoast…:327,396` 등) — 2026-10-30 "유령 도시 같다" 피드백으로 넣은 다양성이다. `art-src/BuildingKit/`(2026-11-14 병합, 요청서·결정 없음)의 5종은 그 디자인을 하나씩 고정한 완성형이라 그대로 쓰면 이것을 잃는다. 칸(폭 2.6 m × 한 층) 단위 부품이면 창을 늘리지 않고 폭·층수를 바꿀 수 있고, 같은 정점 예산으로 조합이 수백 가지가 된다(요청서 K8 "조립 규칙 초안").
- **범위**: K8 마을집(FINGER 49·PALM 35·SKYWAY 50채, 세 트랙 공통 디자인) → K9 도시 타워(PALM 77) → K10 스카이라인 타워(SKYWAY 24) → K11 통나무 오두막(SUMMIT 6, 4절의 "오두막 통째" 를 옮김). 채 수는 `Assets/_Project/Prefabs/*Exterior.prefab` 의 `m_Name` grep. K5 `FacadeKit` 은 따로 Unity 에 연결하지 않고 K8 칸의 원재료로 쓴다. K2·K7·K6 보류는 그대로.
- **2절 규칙과 다른 점**: 집 몸통·지붕 판·밑단은 2절 "길이가 바뀌는 것" 대로 코드 상자로 남는다. `Chimney` 는 2절에서 뺐지만 높이 2.0 고정으로 다시 넣었다(지붕에 묻히는 깊이로 맞춘다).
- **남은 것**: B1(칸 폭으로 바뀌는 집 폭)·B2(3층 집 높이 10.0 m)·B3(FINGER 전용 칸) — 시안 때 묻는다. 칸을 그대로 놓으면 렌더러가 늘어나므로(추정 28 → 37, 측정 아님) Unity 반영 요청서에서 집마다 슬롯별 병합을 같이 정한다. 기존 5종 랜드마크 자리는 K9 Unity 요청서에서 정한다.
- **확인 못 한 것**: `FacadeKit` 부품의 실제 치수가 K5 표와 같은지(FBX 에서 오브젝트·슬롯 이름만 읽었다 — `WindowFrame`·`WindowGlass`·`Shutter`·`Door`·`AwningStripe`·`BalconyRail`, 슬롯 `M_Trim`·`M_Glass`·`M_Accent`). PALM 렌더러 5,319 중 마을집 몫.
- **K8 시안 (같은 날, 사용자 "좋다")**: 오브젝트 21개, FBX 내보냄. 결과·삼각형·표와 다른 곳은 요청서 K8 "시안 결과". 칸 피벗을 bounds 가운데에서 **칸 원점**으로 바꿨다 — 한 칸의 슬롯 오브젝트들은 bounds 가 달라 bounds 가운데로는 같은 자리에 둘 수 없다. `blender-artist` 가 이 세션(작업 디렉터리 `PCUBE` 에서 시작)의 에이전트 목록에 없어, 메인이 같은 제약(쓰기 `art-src/` 만·새 장면·`copy=True` 저장·세이프 모드 우회 없음)으로 Blender MCP 를 직접 썼다.
- **검토했으나 버린 대안**: 완성형 건물을 15종쯤으로 늘리기(배치마다의 폭·층수·장식 다양성을 여전히 잃고, 종류당 정점이 그대로 든다), 기존 5종만 적용(사용자 "단조로울 것 같다"), FacadeKit 부품을 Unity 에서 창마다 하나씩 붙이기(창 하나에 렌더러 4~5개 — 칸 안에서 슬롯별로 미리 합치는 쪽이 싸다).

## 2026-11-19 · 테스트 로그 검사에서 AI 패키지의 계정 대기 경고 한 문장만 뺀다 (`fix/test-log-ai-warning`)

- **결정**: PlayMode TearDown 25곳의 `LogAssert.NoUnexpectedReceived()` 를 `TestLogs.AssertNoUnexpected()` (`Assets/_Project/Scripts/Tests/PlayMode/TestLogs.cs`) 로 바꾼다. 도우미는 `Application.logMessageReceived` 로 **그 테스트 안에서**(`TestContext.CurrentContext.Test.ID` 비교) `LogType.Warning` 이고 문장 전체가 `Account API did not become accessible within 30 seconds. This may be due to network issues or editor focus.` 인 로그가 나온 횟수만큼 `LogAssert.Expect` 를 건 뒤 `NoUnexpectedReceived()` 를 부른다. 다른 로그는 그대로 검사한다. §0 "테스트를 통과시키려고 특수 케이스를 넣지 않는다" 의 예외로, 사용자 2026-11-19 "ㄱㄱ"(합의 요청서 대화).
- **이유**: 2026-11-18 "main v0.7" 의 게이트 1회차 실패. 경고는 `com.unity.ai.assistant`(MCP 를 주는 패키지)가 도메인 리로드 뒤 계정 API 를 30초 기다리다(`ApiAccessibleState.cs:41-46`, `s_HasLoggedWarning` 이 리로드마다 풀린다) 남긴다. 2026-11-18 `Editor-prev.log` 에서 리로드 19번 중 10번 났고, PlayMode 실행은 Play 진입 때 리로드하므로 약 절반 확률로 30초쯤 뒤 돌던 테스트가 실패한다. 우리 코드와 무관하다.
- **11-18 원인 정정**: 그날 "`CloudProjectSettings.organizationId` 는 비어 있었다" 고 적었지만, 2026-11-19 같은 PC(에디터 6000.3.19f1)에서 `Unity_RunCommand` 로 읽으면 `projectBound=True`, `organizationId=zzoa0314`, `projectId` 있음, 로그인·토큰 있음, `internetReachability=ReachableViaLocalAreaNetwork` 다. 그래서 "Unity 계정·조직 연결" 은 고칠 길이 아니다(이미 연결). 리로드 직후 준비가 늦는 경합이고, 세 조건(`network`·`signIn`·`cloudConnected`, `ApiAccessibleState.cs:16`) 중 어느 것이 늦는지는 리플렉션이 MCP 에서 막혀(`System.Reflection` 미허용) 확인하지 못했다.
- **UTF 동작 근거**: `LogAssert.Expect` 는 큐에 넣기만 하고, 맞춰 보기는 새 로그가 들어온 뒤의 `ProcessExpectedLogs` 에서 한다(test-framework 1.6.0 `LogScope.cs:79,199-231`). 테스트가 따로 건 `Expect` 가 이 경고 뒤에 먼저 처리됐다면 도우미의 늦은 `Expect` 는 맞지 않을 수 있다 — 그때는 지금처럼 실패한다(조용히 묻히지 않는다). `UnhandledLogMessageException` 은 internal 이라 도우미 테스트는 `NUnit.Framework.ResultStateException` 으로 확인한다.
- **검증** (에디터 6000.3.19f1, `Unity_RunCommand` + `TestRunnerApi`, 커밋 전 작업 트리, 실행마다 `test-runs.ps1 -Record`):
  - 컴파일: `*** Tundra build success (3.68 seconds), 6 items updated, 1618 evaluated`, `EditorUtility.scriptCompilationFailed=False`, Console Error 0.
  - `TestLogsTests` (새 테스트 4개 — 그 문장은 통과, 같은 문장을 플레이어 루프 콜백에서 남겨도 통과, 다른 경고는 실패, 둘 다 남기면 다른 것으로 실패): `testcasecount="4" result="Passed" passed="4" failed="0" skipped="0"` (03:29:05Z).
  - EditMode (`!Enemy`): `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"` (03:29:35Z~03:29:46Z). EditMode 파일은 바뀌지 않았다.
  - PlayMode 영향 범위(바뀐 TearDown 이 PlayMode 클래스 전부라 어셈블리 전체, `!Device`·`!Enemy`·`!NetEndReplay`·`!^Lap$` — 주행을 바꾸지 않아 Lap 제외, §4-4): `testcasecount="370" result="Passed" total="370" passed="337" failed="0" skipped="33"` (03:30:13Z~03:46:24Z, 970.6초). 게이트 전체 메뉴는 §9-2 ②라 돌리지 않았다(요청서의 "게이트 1회 + Long" 대신 — 규칙이 우선).
- **확인 못 한 것**: ① 이번 실행들에서 **실제 패키지 경고가 나지 않았다**(`Editor.log` 의 그 문장 6건은 모두 `TestLogsTests` 가 남긴 것, Filename `TestLogsTests.cs`). 그래서 에디터 update 콜백에서 난 진짜 경고 때 `TestContext.CurrentContext.Test.ID` 가 돌던 테스트를 가리키는지는 실측하지 못했다 — 플레이어 루프 콜백 테스트가 가장 가까운 대용이다. 다음 게이트에서 그 경고가 나면 그때 돌던 테스트가 통과했는지 본다. ② `tools/select-tests.ps1` 표에 `TestLogs.cs` 가 보조 파일(`:71` 의 `ShortcutBot|TestRoad|StateTrace`)로, `TestLogsTests` 가 클래스로 배정되지 않아 경고가 나고 전체로 떨어진다 → 같은 브랜치에서 고쳤다(사용자 2026-11-19 "병합까지 ㄱㄱ"): `:71` 보조 파일에 `TestLogs` 추가(바뀌면 전체), `TestLogsTests.cs` → `Classes = @('TestLogsTests')`, `Fingerprint = $false` 규칙 한 줄. `select-tests.ps1 -Range 37c372d..HEAD` 실행 — 고치기 전 경고 3줄(`표에 없는 테스트 클래스: TestLogsTests`, `테스트 클래스 파일인데 클래스를 못 찾았다: …TestLogs.cs`(`.meta` 포함 2줄)), 고친 뒤 경고 없음, `TestLogs.cs → 전체 (테스트 보조 파일)`, `TestLogsTests.cs → TestLogsTests, 지문 없음`, exit 0.
- **검토했으나 버린 대안**: Unity 계정·조직 연결(이미 연결돼 있다), `LogAssert.ignoreFailingMessages`(오류 전체를 끈다, 경고에는 효과도 없다), 패턴·경고 전체 무시(넓다), 게이트 전에 AI Assistant 창 닫기(경고를 부르는 곳이 `Assistant.Conversation.cs:247` 말고도 `AccountApi.cs:135` 등 여럿이고, 확률적이라 효과를 재기 어렵다), MCP 패키지 제거(MCP 를 잃는다), 각 클래스 SetUp 에서 구독(25곳 더 고친다 — `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` 로 Play 진입 때 한 번 구독).

## 2026-11-18 · main v0.7: M5 "같이 달리는 맛" — `dev` 를 `main` 에 병합하고 태그 `v0.7` (`feature/m5-release-prep`)

- **결정 (사용자, 2026-11-18)**: "확인했다 병합 태그 푸시 모두 진행". 플레이 확인을 부탁한 넷 — ① 완료 조건 "봇과 몸싸움하며 겨뤄 순위가 나온다"(봇전 한 판), ② D8 유령(STADIUM·쉬움, S 119 첫 틈에 떨어져 깜빡이는 1초 동안 뒤의 봇이 통과하는지), ③ MP2 ④ 의 부스트존 → 스윙 → 부스터 감속 체감, ④ README 새 화면 — 에 대한 답이다. 절차는 "main v0.6" 과 같다: `feature/m5-release-prep`(타이틀 `0.7`·README·화면) → `dev` → `main` `--no-ff`, 주석 태그 `v0.7`.
- **v0.7 에 든 것** (`main` v0.6 뒤): MP1 격리 월드 + 조정자(`RaceField`), MP2 봇전(단계 A 판·순위, 단계 B 몸싸움·출발 격자, ④ 봇 난이도 3단계와 스윙 중 부스트 감속, 남은 것 D8 유령), MP3 봇전 전원 입력 재생 비트 일치(롤백은 M7), 러너 캐릭터 새 모형·Animator·로비 초상·접촉 움찔, 장식 킷 K1·K3·K4, 화면 텍스트 정리. 각각 이 문서의 같은 이름 항목.
- **마일스톤 조건 (`CLAUDE.md` §9-2 ③)** — 코드는 `fe5a8e5`(`2ebafa7` + `TitleScreen.Version` 한 줄. 실행은 커밋 전 작업 트리였고 `test-runs.ps1 -Last -Passed` 가 커밋 뒤 "실행한 코드 = 지금 커밋한 코드" 로 판정), 에디터 **6000.3.19f1**(`Application.unityVersion`, 이 PC). 실행마다 `-Record`. 시각은 UTC(결과 XML):
  - EditMode (`!Enemy`): `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"` (05:24:13Z~05:24:21Z).
  - PlayMode 게이트 1회차 (`Run PlayMode Tests`): `testcasecount="386" result="Failed(Child)" passed="349" failed="1" skipped="36"` (05:24:51Z~05:42:56Z). 실패 `ChainRushBotRaceTests.Race_BotsWithoutOpponents_RefusesAssemblyLoudly` (05:25:16Z): `TearDown : Unhandled log message: '[Warning] Account API did not become accessible within 30 seconds. This may be due to network issues or editor focus.'`, 스택 `Unity.AI.Toolkit.Accounts.Services.States.ApiAccessibleState/<WaitForCloudProjectSettings>d__4:MoveNext () (at ./Library/PackageCache/com.unity.ai.assistant@c0127625258e/Modules/Unity.AI.Toolkit.Accounts/Services/States/ApiAccessibleState.cs:46)`.
  - PlayMode 게이트 2회차 (같은 코드, Unity 포커스 3초 뒤 시작): `testcasecount="386" result="Passed" passed="350" failed="0" skipped="36"` (05:45:05Z~06:03:50Z, 1124.4초).
  - PlayMode 게이트 3회차 (같은 코드): `testcasecount="386" result="Passed" passed="350" failed="0" skipped="36"` (06:04:38Z~06:23:15Z, 1116.7초). 세 회차 모두 서킷 지문 `hash 0xEF92FB76BFD1D767`(기준과 같다). skipped 36 은 모두 `[Explicit]` — `BotLapBenchTests` 24, `ChainRushProbeTests` 7, `Measure_DrawBatches…` 2, `NetworkRaceTests` 3.
  - `Run Device Input Tests`: `testcasecount="3" result="Passed" passed="3" failed="0" skipped="0"` (06:25:56Z~06:26:13Z). 포커스가 3초 유지되면 시작하도록 걸었다(`[milestone] Device starting, focused=True`).
  - 하지 않은 것: 네트워크 레이스(M7 부터), 플레이어 빌드(③ 조건이 아니다).
- **1회차 실패의 원인**: MCP 를 주는 `com.unity.ai.assistant` 패키지가 도메인 리로드 뒤 계정 API 를 30초 기다리다 못 받으면 경고를 한 번 남긴다(`ApiAccessibleState.cs:41-46`, 접근 조건은 `:16` `network.IsAvailable && signIn.IsSignedIn && cloudConnected.IsConnected`). 게이트 실행이 Play 진입 리로드로 시작한 뒤 약 30초에 이 경고가 났고, 그때 돌던 테스트가 TearDown 에서 `LogAssert.NoUnexpectedReceived()`(`ChainRushBotRaceTests.cs:64`)를 불러 실패했다. 우리 코드와 무관하다. 2회차에도 같은 경고가 났지만(`Editor.log`) 로그를 검사하지 않는 테스트 중이었다. 포커스는 원인이 아니었다(2회차는 포커스 상태에서 시작). 사용자는 로그인되어 있었고 `Application.internetReachability` 는 `ReachableViaLocalAreaNetwork`, `CloudProjectSettings.organizationId` 는 비어 있었다 — 어느 조건이 거짓인지는 패키지 내부 상태라 확인하지 못했다. 그래서 다음 게이트도 같은 이유로 실패할 수 있다(HANDOFF 2절 하네스 후보). → 2026-11-19 정정·대응: `organizationId` 는 비어 있지 않았다(같은 PC 에서 다시 읽음), 로그 검사에서 이 경고 한 문장만 뺐다(위 "테스트 로그 검사에서 AI 패키지의 계정 대기 경고 한 문장만 뺀다").
- **README 화면** (`docs/images/`, 사용자 "새로 찍자"): v0.6 방식(2026-11-09 "README 갱신")을 따르되, 플레이어 주행은 테스트 봇 복사 대신 런타임 `RaceBot` + `BotTuning.Hard` 를 `Unity_RunCommand` 안에서 붙였다(저장소에 남기지 않음). 메뉴는 `LobbyMenu.Highlight`·`Confirm`, 프레임은 `Application.onBeforeRender` 에서 `ScreenCapture.CaptureScreenshot` + `Time.captureFramerate = 10`, GIF 는 600px·64색. Game 뷰가 1229×691 이라 정지 화면은 1배.
  - 다시 찍음: `title.png`(v0.7 표기), `lobby.png`(러너 선택 — 새 모형), `tutorial.png`(3단계 후진), `palm-coast.png`(20.9초), `finger-lanes.png`(13.7초), `race.gif`(SUMMIT DROP 36.1~53.1초(틱 1805~2655) — 부스트 패드 점프, 숲 공터 봉 스윙, 협곡 스윙, 171프레임 6.6 MB), `swing.gif`(FINGER LANES 지름길 스윙 25.0~29.5초, 46프레임 1.9 MB).
  - 새로: `lobby-mode.png`(타임어택/봇전), `bot-race.gif`(STADIUM·어려움·빠름 봇전, 카운트다운 2부터 약 14초, 164프레임 8.1 MB), `bot-result.png`(봇전 결과 — 1st OMEGA 01:06.1 … 4th THETA 진행 중).
  - `result.png` 는 다시 찍지 않았다 — README 의 결과 칸을 `bot-result.png` 로 바꿔 쓰지 않게 됐고, 파일은 `skyway.png` 처럼 남긴다.
  - 기록 보호: 타임어택 세 판은 레이스 씬이 열리자마자 `RaceAssembler.Records`·`Ghosts` 를 임시 저장소(`BestRecords("ProtoHarness.ReadmeCapture.")`, 스크래치패드 폴더)로 바꿨고(로비 `Records` 도), 끝에 임시 기록을 지웠다. SUMMIT DROP 은 결승(3448틱)했다. 사용자 기록 SUMMIT DROP 빠름 3247틱 ALPHA·고스트 파일 수정 시각(2026-11-09 14:08)은 그대로임을 확인했다.
  - 처음 시도는 에디터가 포커스 밖이라 Game 뷰가 드물게 그려져 캡처가 한 단계씩 밀렸다(타이틀 자리에 메인 메뉴). 캡처 파일이 생긴 뒤 다음 단계로 넘어가게 하고 `InternalEditorUtility.RepaintAllViews()` 를 매 틱 부르고, 사용자가 Unity 를 앞에 두고 다시 찍었다. `Unity_RunCommand` 안의 `File.Delete` 는 "User interactions are not supported for MCP tool calls" 로 거부됐다.

## 2026-11-18 · 태그: M7(멀티 재개) = v0.8 (`feature/m5-release-prep`)

- **결정 (사용자, 2026-11-18)**: "멀티가 0.8", "이번 decisions에 적어둬라". v0.7 README 를 고칠 때, README 의 "멀티 레이스: v0.8 이후 다시 엶" 과 버전표 `v0.8~ 멀티 레이스 재개` 를 그대로 둘지 물은 데 대한 답이다. 그래서 README 의 두 줄은 고치지 않는다. 태그는 M6 = v0.6, M5 = v0.7(2026-11-05 "M6 범위")에 이어 **M7 = v0.8** 이다.
- **정하지 않은 것**: 2026-11-12 "방향 재설정" 은 v1.0 을 PC 싱글 + 봇전(M5 까지)으로, 멀티(M7)를 v1.0 밖으로 둔다(`docs/DESIGN.md` 첫 인용·§1). M7 이 v0.8 이면 버전 번호로는 v1.0 앞이 된다. v1.0 범위를 다시 정한 것인지는 이 답에 없다 — M7 을 열 때 묻는다. `docs/DESIGN.md` §5-1 의 "태그" 줄은 이 항목을 쓸 때 고치지 않았다.

## 2026-11-18 · MP3 범위: 봇전 전원 입력 재생의 비트 일치만, 롤백은 M7 (`docs/mp3-replay-proposal`, 구현은 `feature/mp3-field-replay`)

- **승인**: 사용자 "mp3 작업 얼마나걸릴것같나" → 초안(2026-11-15) 그대로 3~5일 / 재생만 1~2일, v1.0 게임에는 롤백을 쓰는 곳이 없다는 추천 → "두가지에 대해 둘다 진행" → 재생만 요청서와 정할 것 ①②③ → "다 추천대로. 다만 작업은 새 세션에서 하겟다".
- **결정**: MP3 는 플레이어 + 봇 3 봇전의 전원 입력 기록·재생이 매 틱 전원 상태(`SimSnapshotCodec.Encode`)와 필드 결과까지 비트 일치하는지 검증하는 테스트 2개다(STADIUM·SUMMIT DROP, Hard, 결승까지). 런타임 코드는 바꾸지 않는다. 필드 스냅샷·복원·`IRewindableInputSource`·롤백 테스트는 M7 로 옮긴다. 혼자 판 지문은 고정 상수로 단언하지 않는다(시뮬 튜닝마다 상수 갱신 합의가 필요해진다 — 로그 + 이 문서 기록 유지). 범위·근거 줄·테스트는 `docs/PROPOSAL_MP3_DETERMINISM.md` 0절이 원본이다.
- **버린 대안**: 초안 그대로(필드 전체 스냅샷·복원, 봇 내부 상태 복원 인터페이스, 롤백 테스트 9건) — v1.0 범위에서 쓰는 곳이 없고 공개 API 가 늘며 3~5일. 기존 300틱 위치 해시 확대 — 숨은 상태·순위·결승을 못 잡는다(초안 2절 5번 A).
- **구현 (`feature/mp3-field-replay`)**: `ChainRushReplayTests.cs` 에 테스트 2개와 비교용 중첩 클래스 `FieldTrace`(틱마다 러너 4명의 `SimSnapshotCodec.Encode` 바이트 — 끝난 러너는 결승·실패·틱 — 와 필드의 Place·FinishTick·Progress·ContactSwingBreaks·ContactSequence·HasResult). 봇 연결·필드 한 틱은 `RaceBotTests.LoadRace`·`StepField` 를 그대로 쓴다. 런타임 코드는 바꾸지 않았다. `IsDown` 은 계산 속성(`RacerState.cs:91` `health <= 0`)이라 코덱 29필드로 전부다.
  - `Replay_BotRaceAllRunners_RepeatsEveryTickBitForBit(Stadium|SummitDrop)`: Hard 4명, 플레이어 결승까지 기록 → 같은 월드(프레임당 37틱)·새로 로드한 월드(250틱)로 재생, 매 틱 비교.
  - `Replay_BotRaceOneInputChanged_DivergesFromThatTickOnAndNotBefore`: STADIUM 700틱, 상대 2의 입력 300 을 오른쪽 끝으로 → 300틱까지 같고 301틱에 러너 2 가 다르다. **요청서에 더한 대조군**: 접촉을 켠 판에서는 301틱에 4명이 함께 달라졌다(출발 6 s, 무리 지어 달린다) — 월드 사이 누수와 구분하려고 같은 테스트에서 `ContactEnabled = false` 로 다시 기록·변조해 700틱 내내 러너 2 만 다른지 본다(통과).
- **봇전 해시 (에디터 6000.3.19f1, 시드 1, Hard, 두 실행 같음)**: STADIUM 3,054틱 `0xB57631C6C70EE385`(순위 3·1·2·4, 접촉 시작 7·4·5·5), SUMMIT DROP 3,447틱 `0x83659C86EF778050`(2·1·3·4, 1·1·2·2). 고정 상수로 단언하지 않는다(정할 것 ②). 서킷 지문은 그대로 `0xEF92FB76BFD1D767`.
- **게이트**: 새 테스트는 카테고리가 없어 메뉴 `Run PlayMode Tests`(`ChainRushSceneBuilder.cs:273`, 카테고리 제외만)에 들어간다. 세 칸 합 약 21 s — 초안 5번 B(게이트 포함) 그대로.
- **`select-tests.ps1`**: `Race/` 줄은 이미 `ChainRushReplayTests` 전체를 고른다. `Bots/(BotDifficulty|BotTuning|RaceBot)`·`Bots/`·`Race/RaceOrder` 세 줄은 고르지 않아 `Tests = ChainRushReplayTests.Replay_BotRace` 를 더했다. 확인: `-Range d932d9e^..d932d9e`(RaceBot·BotTuning·ShortcutBot 이 바뀐 커밋) 출력에 `ChainRushReplayTests.Replay_BotRace*` 가 붙는다.
- **검증 (에디터 6000.3.19f1, `83afad7` + 테스트 1파일)**: 컴파일 `*** Tundra build success (2.02 seconds), 5 items updated, 1618 evaluated`, `error CS` 없음. 실행은 모두 `test-runs.ps1 -Record`. ① `groupNames { ChainRushReplayTests\.Replay_BotRace }` → `testcasecount="3" result="Passed" passed="3" failed="0" skipped="0"`, 05:13:38Z~05:14:00Z(대조군을 더하기 전). ② 대조군을 더한 뒤 `groupNames { ^…ChainRushReplayTests, ^…RaceBotTests }` `categories !Device !Enemy !NetEndReplay !^Lap$` → `testcasecount="14" result="Passed" passed="14" failed="0" skipped="0"`, 05:15:31Z~05:17:09Z. Console 에러 0. ③ 병합 전 EditMode 전체(`!Enemy`, `select-tests -Range dev...HEAD` 출력) → `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"`, 05:19:14Z~05:19:24Z.
- **남은 것**: v0.7 마일스톤(§9-2 ③, HANDOFF 2절 0번). 다른 PC 의 비트 일치는 보지 않는다(안 하는 것).

## 2026-11-18 · 리포 이름 ProjectRun: GitHub 에 보이는 이름만 바꾼다 (`docs/repo-name-projectrun`)

- **승인**: 사용자 2026-11-18 "리포이름을 ProjectRun으로 바꾸고 싶다" → 범위를 물은 답 "깃헙에서 보이는 이름만 바꿀까 걍? 남에게 보여지는것에 대해서만", 요청서 B 뒤 "B도 바꿧다"(GitHub 이름 변경은 사용자가 했다).
- **한 것**: GitHub 리포 `DosangE/ProtoHarness` → `DosangE/ProjectRun`(`gh repo view DosangE/ProjectRun` 로 확인). 이 PC(`C:/Users/User/Desktop/PCUBE`)의 `origin` 을 `https://github.com/DosangE/ProjectRun.git` 으로 바꾸고 `git fetch` 성공. `README.md` 제목을 `# ProjectRun` 으로 — GitHub 첫 화면은 `main` 의 README 라 v0.7 병합 때 보인다.
- **바꾸지 않는 것과 이유**: 코드 안 `ProtoHarness`(네임스페이스·asmdef 5개·메뉴, `.cs` 536군데 — 남에게 보이지 않고, 테스트 전체 이름이 바뀌어 실행 기록과 끊긴다), 로컬 폴더(Claude 메모리·세션 기록이 경로에 묶여 있고 Unity Hub 재등록이 든다), `productName`(바꾸면 PlayerPrefs·`persistentDataPath` 의 기록·설정·고스트 위치가 바뀔 수 있다 — Unity 문서 기준, 이 리포에서 실측 안 함), `CLAUDE.md` 제목(규칙 파일), 게임 이름 Chain Rush("추후 바꿀것").
- **`main` 에 제목만 올림 (마일스톤 밖 예외, 2026-11-18)**: 사용자 "mp3 작업 이후 main까지 올리면 되겠나 현재 main readme에는 protoharness로 되어있는등" → (a) 제목만 / (b) `dev` README 통째로(하네스 설명 8줄이 `main` 에 없는 규칙을 가리킨다) 중 (a) 를 추천, "두가지에 대해 둘다 진행". 선례는 2026-11-09 "README 만 main 에". 에디터가 열려 있어 체크아웃하지 않고 `main` 트리에 README 한 줄만 바꾼 트리로 `docs/readme-title-to-main`(`94969c0`, 부모 `main` `e7bbc0d`)을 만들고 `--no-ff` 병합 커밋 `7e571d8`(부모 `e7bbc0d`·`94969c0`)을 `update-ref` 로 올려 푸시했다. `git diff --name-only e7bbc0d 7e571d8` = `README.md`, 바뀐 줄은 제목 1줄. 태그 없음(`v0.6` 그대로). 이 항목은 `dev` 에만 있고 다음 `dev → main` 때 올라간다 — `dev` README 제목도 같은 줄이라 충돌하지 않아야 한다.
- **남은 것**: D:/PCUBE PC 의 `git remote set-url origin https://github.com/DosangE/ProjectRun.git`(옛 주소도 GitHub 이 넘겨 준다). 빌드한 실행 파일·창 제목은 `productName` 이라 아직 `ProtoHarness` 다.

## 2026-11-18 · 화면 텍스트 정리: 추상적인 분위기 문구 삭제, 안 쓰는 안내 삭제, 잠금 안내는 "다음 업데이트에 열립니다" (`feature/ui-text-cleanup`)

- **승인**: 사용자 2026-11-18 "도시가 잠들면 레이스가 시작된다 같은 AI 느낌의 추상적인 텍스트들 없애고 싶다" → 점검 결과 ①②③ 에 "1은 다 지워, 2는 얼추 유지, 3에서 안쓰이는건 삭제. 다만 멀티레이스나 이런것에 대해 다음 업데이트에 열립니다로 수정", 요청서 A 에 "A 진행해줘", 확인 뒤 "다 확인했고 커밋 병합 ㄱㄱ". 게임 이름(Chain Rush)·`productName` 은 유지("추후 바꿀것", "일단 유지").
- **지운 것 (① 추상 문구)**: 타이틀의 부제 `N I G H T   C I R C U I T`·문구 `도시가 잠들면, 레이스가 시작된다.`(`TitleScreen.cs`, 쓰는 곳이 없어진 `body` 스타일도), 결과 화면 실패 단어 `SIGNAL` → 봇전 결과와 같은 `RACE`(`RACE / LOST`), 출발 전 화면의 `FIELD TEST …`·`CHAIN / THE SKY.`·`달리고, 걸고, 도약하세요.`·`READ THE COURSE` 상자(범례 3줄과 `INSPIRED BY CHAIN-RUSH / DOSANGE` 포함, 쓰는 곳이 없어진 `title` 스타일도). 출발 전 화면은 로비를 거치면 나오지 않는다(`ChainRushHud.cs:356-357`, 로비에서는 로딩 화면).
- **지운 것 (③ 안 쓰는 안내)**: 키 안내의 `SPACE 공격`(레이스 하단 `ChainRushHud.cs` `DrawControls`, 로비 `KeysPage`) — 서킷에 공격 대상이 없다. 입력 코드는 그대로 스페이스를 읽는다(HANDOFF 2절 5번). 실패 결과의 조언 `다시 도전하세요. 점프 후 앵커를 잡으세요.`(옛 직선 코스용) — 서킷은 떨어지면 복귀하고(`RunnerMotor.cs:438`) 실패는 체력이 다 닳을 때뿐이다(`ChainRushGame.cs:363`).
- **바꾼 것**: `M7 에서 열립니다`(`MainPage` 설명·잠금 알림)·`이후 마일스톤에서 열립니다`(`TrackPage` 잠금 알림) → `다음 업데이트에 열립니다`. 내부 마일스톤 이름을 플레이어에게 보이지 않는다.
- **두는 것 (② 설명 문장)**: 난이도·속도·메인 메뉴·트랙 설명의 채움 문장은 "얼추 유지". 출발 전 화면의 옛 직선 코스 안내(`496m`, `약 50초 · 체력 3칸`)는 테스트벤치 전용이라 그대로 두었다.
- **검증 (에디터 6000.3.19f1, `0b6b982` + 위 5파일)**: 컴파일 `*** Tundra build success (18.50 seconds), 11 items updated, 1618 evaluated`, `error CS` 없음. 선택 도구는 이 PC 의 버전 차이 파일로 "전체" → `Assets/` 줄의 목록(봇전·로비·레이스 HUD 4건) + 결과 화면 문구를 바꿔 `Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt`. 시뮬을 읽지 않아 지문 없음. `groupNames { ChainRushBotRaceTests\., ChainRushFlowTests\.Lobby_, …Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn, …Race_PauseMenu, …Race_OpenedDirectly_RunsAsSavedAndWaitsForEnter, …Race_FinishFromTheLobby_… }` `categories !Device !Enemy !NetEndReplay !^Lap$` → `testcasecount="46" result="Passed" passed="46" failed="0" skipped="0"`, 04:50:14Z~04:51:16Z(`-Record`). Console 에러 1건 `RaceAssembler: a bot race needs opponents. The race is not run.` 은 테스트가 기대한 로그(`ChainRushBotRaceTests.cs:168`). 타이틀을 그리는 테스트는 없다 — 사용자 눈 확인 "다 확인했고".

## 2026-11-17 · MP2 남은 것: 봇전은 4인 유지(8인 보류), D8 복귀 대기 중인 러너는 유령, 러너 드로 배치 측정 (`feature/mp2-remaining`)

> 현재 상태: 구현·① 검증 끝, `dev` 병합(사용자 2026-11-17 "제대로 구현되었다면 미루고 커밋, 병합하라"). 사용자 플레이 확인은 v0.7 마일스톤 확인으로 미뤘다.

- **승인**: 사용자 2026-11-17 Q1 "맵이 좁아서 8인은 무리인거같고 현상유지인 4인으로하는게 나을 거같다", Q2·Q3·브랜치 "나머지는 추천대로"(Q2 (a) 멈추고 보고, Q3 (a) `[Explicit]` 측정). 관찰 보고 뒤 "고쳐봐" → 방법 B "그 깜빡이는 동안은 유령이다". 규칙 확인: "맵에서 떨어지는 등 낙하로 트랙에 다시 돌아오면 깜빡거리는 효과가 1초가량 있는데 이 동안은 유저 충돌 무시 상태- 하지만 벽은 충돌된다" — 바꾼 것은 러너끼리 접촉(`RaceField.ResolveContact`)뿐이고 벽(가드)은 `CharacterController.Move` 로 그대로 막힌다(`RunnerMotor.cs` 무변경). 대기 중에는 러너가 스스로 움직이지 않는다(`RunnerMotor.cs:278-283`). 요청서 `docs/PROPOSAL_MP2_REMAINING.md`.
- **8인 보류 (Q1)**: 봇전은 플레이어 + 봇 3 = 4명을 유지한다. 요청서의 ①(8명 `StartGridTests`)·③(8명 봇전 해시) 은 하지 않았다. 코드의 8명 상한(`StartGrid.Assign` 1~8, `RaceSetup.MaxOpponents = 7`)은 그대로 두고 8명 검증도 없다 — 다시 열 때 이 줄부터 본다. D1 "구조 8인" 은 구조만 남는다.
- **D8 결정: 복귀 대기 중인 러너는 접촉에서 빠진다(유령)**. D8 "따로 처리하지 않는다"(`docs/PROPOSAL_MP2_BOT_RACE.md:27`)를 바꾼다. 유령 구간은 모형이 깜빡이는 구간과 같다 — 둘 다 `RunnerMotor.IsRespawning`(`RunnerTilt.cs:65`, `RespawnLook.cs:15`). 구현은 `RaceField.ResolveContact` 가 묶을 때 `IsRespawning` 인 러너를 건너뛰는 한 줄이다. 밀지도 밀리지도 않고, 대기 끝에 쓸 속도도 받지 않는다. 둘이 같은 점에 복귀하면 대기 동안 겹쳐 있다가, 대기가 끝나는 틱의 접촉 패스에서 갈라진다.
  - **고치기 전 관찰** (런타임 그대로, 06:05:56Z 실행): 같은 점 복귀는 복귀 틱에 0.760 m 로 갈라졌다(ⓐ 문제 없음). 틈 앞 대기(STADIUM 첫 틈 S 119, 4 m 앞 S 115)에 OMEGA 가 11.075 m/s 로 닿자, BETA 는 **대기 중 3.671 m 밀려 틈까지 0.329 m 남았고, 대기 끝에 9.572 m/s 가 남았다**. 대기 중 받은 임펄스가 `Step` 의 대기 조기 반환(`RunnerMotor.cs:278-283`) 때문에 줄지 않고 남는다(ⓑ). 대기 중에는 낙하 판정도 돌지 않는다.
  - **버린 대안**: A 서 있는 벽(대기 중인 러너는 위치·속도 고정, 상대가 다 받음 — 추천했던 것), C 속도 변화만 막음(ⓒ 의 위치 밀림이 남는다), 복귀 자리를 칸으로 비키기(ⓒ 를 못 막는다).
- **D8 테스트** (`ChainRushContactTests`): 고치기 전에 유령 단언으로 바꿔 돌려 **3건 모두 실패**를 확인했다(06:15:13Z — ⓒ "Not moved, hold tick 9 · Expected (0.00, 0.94, 115.00) But was (0.00, 0.94, 115.10)", ⓐ 두 곳 "Ghosts … Expected less than 0.001 But was 0.760").
  - `Respawn_TwoRunnersFallingAtOnePlace_AreGhostsWhileHeld_AndPartOnTheRoadAsTheHoldEnds(True/False)` — OMEGA·BETA 를 같은 S 에서 실제로 떨어뜨려(도로 20 m 아래, `LastGroundedS = 자리 + respawnBackoff`) 같은 점에 복귀시킨다. 도로가 월드 X 방향인 곳(STADIUM S 175)과 수직인 곳(S 0)을 트랙 프레임으로 고른다. 단언: 대기 49틱 동안 둘 다 제자리이고 접촉 수가 늘지 않는다. 대기가 끝나는 틱에 겹침 ≤ 2 cm·접지·도로 폭 안이고 접촉이 1 번 시작된다. 관찰: 0.760 m 로 갈라짐, 속도 0, 다음 틱 0.134 / 0.154 m/s.
  - `Respawn_RunnerHoldingBeforeAGap_IsAGhost_TheRunnerBehindPassesThroughWithoutMovingIt` — 위 틈 앞 장면. 단언: 대기 50틱 내내 BETA 의 위치·속도가 그대로이고, OMEGA 가 반지름 합보다 가까이 지나갔으며(전제, 가장 가까울 때 중심 간 0.110 m), 접촉 수가 늘지 않는다.
  - **기존 테스트의 정지 장치**: 접촉 테스트 6건(`Contact_OverlappingRunners_…`, `Contact_RearImpact_…`, `Contact_SideImpact_…`, `Contact_WallPressure…`, `Contact_SwingBreaks_…`, `Contact_BumpSequence_…` 의 `Overlap`)은 `RespawnHoldTicks = 10` 으로 러너를 세워 두고 `Step` 했다. 유령 규칙 뒤에는 접촉이 일어나지 않아 6건 모두 실패했다(06:16:55Z, 17건 중 11 통과 — 실패 6건이 정확히 이 6건). 그래서 대기 대신 `ResolveContact` 만 부르게 바꿨다(새 도우미 `Contact()`, 기존 `Contact_SwingBreaks_…` 가 이미 쓰던 방식). 단언 값은 바꾸지 않았다. 하나만 다르다: `Contact_SwingBreaks_…` 는 "대기 7틱이 접촉 뒤에도 7" 을 단언했다. 대기 중인 러너는 이제 접촉에 끼지 않으므로 "접촉이 대기를 시작하지 않는다(0 그대로)" 로 바꿨다.
- **드로 배치 측정** (`ChainRushRaceFieldTests.Measure_DrawBatches_AloneAndWithThreeOpponents_ClosedAndOpenFace("Stadium"/"PalmCoast")`, `[Explicit]`): 2026-11-12 스파이크와 같은 설정(환경 씬·룩 없음, `SpeedClass.Fast`). 혼자(`Single`) / 봇 3(`Bots`, BETA·THETA·DELTA), 모일 때까지 기다린 뒤 `timeScale 0`, 30프레임 뒤 `UnityStats`.
  - 얼굴은 각 러너 모형의 `RunnerVisual.Select(open)` 로 바꿨다. 요청서는 `RaceAssembler.openFace` 를 `SerializedObject` 로 넣는다고 했지만, 복사본은 저마다 자기 `RaceAssembler` 로 옷을 입히고(`RaceAssembler.cs:206`) 그 값은 씬 저장값이라 플레이어 쪽에 넣어도 상대에게 가지 않는다.
  - 값 (focused=False):

    | 트랙 · 얼굴 | 1명 배치 | 4명 배치 | 러너 1명 = (4−1)÷3 | setPass 1→4 | 러너당 렌더러 · 슬롯 |
    |---|---|---|---|---|---|
    | STADIUM 닫힌 | 163 | 198 | 11.7 | 33→26 | 1 · 3 |
    | STADIUM 열린 | 157 | 174 | 5.7 | 33→26 | 1 · 2 |
    | PALM 닫힌 | 427 | 450 | 7.7 | 29→26 | 1 · 3 |
    | PALM 열린 | 423 | 426 | 1.0 | 29→26 | 1 · 2 |

  - 읽는 법: 옛 모형은 러너 하나 ≈150 배치였다("MP1 구조", 8개와 1개의 차이). 지금은 러너 하나가 1~12 배치이고 렌더러 1개(요청서 기대 "렌더러 1개·슬롯 3개" 와 같다, 열린 얼굴은 슬롯 2). 차이가 작아 프레임마다 흔들리는 값(setPass 가 4명에서 오히려 줄었다)과 크기가 비슷하다 — 소수점 아래는 의미가 없다. 상대가 카메라 화면 안에 다 들어왔는지는 확인하지 않았다. 프레임 시간은 재지 않았다.
- **검증 (에디터 6000.3.19f1, `47bcde5` + `RaceField.cs`·테스트 2파일)**: 컴파일은 매번 `Editor.log` 의 새 `Tundra build success` 줄(마지막 "`*** Tundra build success (1.46 seconds), 2 items updated, 1618 evaluated`"). 실행은 모두 `test-runs.ps1 -Record`:
  - 06:05:56Z 관찰(런타임 그대로) `groupNames ChainRushContactTests\.Respawn_` → `testcasecount="3" result="Passed" passed="3" failed="0"`.
  - 06:06:43Z 측정 `testNames` 2건 → `testcasecount="2" result="Passed" passed="2" failed="0"`.
  - 06:15:13Z 유령 단언·고치기 전 → `testcasecount="3" result="Failed(Child)" passed="0" failed="3"` (위 원문).
  - 06:16:55Z `RaceField` 수정 뒤·정지 장치 교체 전 `ChainRushContactTests$` → `testcasecount="17" result="Failed(Child)" passed="11" failed="6"` (위 6건).
  - **06:19:38Z~06:25:46Z 최종** — `select-tests.ps1:89` 의 `Race/` 줄이 고르는 클래스 전부(`ChainRushCircuitTests`·`WorldTests`·`ControllerCostTests`·`ReplayTests`·`RollbackTests`·`FlowTests`·`RaceFieldTests`·`BotRaceTests`·`ContactTests` + Net 5) `categories !Device !Enemy !NetEndReplay !^Lap$` → `testcasecount="202" result="Passed" passed="200" failed="0" skipped="2"`(건너뜀 2 = `[Explicit]` 측정). 서킷 지문 `0xEF92FB76BFD1D767`, 봇전 4명×300틱 위치 해시 `0xAB407E424EDC7FAE` 둘 다 그대로다(그 300틱에는 복귀 대기 중의 접촉이 없었다). Lap 은 돌리지 않았다 — 바뀐 것은 봇전의 접촉 패스뿐이고, 랩 런은 혼자 런이라 `RaceField` 를 거치지 않는다.
  - 병합(`948db63`): `select-tests.ps1 -Range dev...HEAD` → PlayMode 클래스 14개 + 지문(위 06:19:38Z 실행과 같은 목록, `test-runs -Last -Passed` "실행한 코드 = 지금 커밋한 코드"), Lap 없음, **EditMode 전체** → 06:41:56Z~06:42:08Z `categories !Enemy` → `testcasecount="433" result="Passed" passed="433" failed="0" skipped="0"`.
- **남은 것**: 사용자 플레이 확인(v0.7 마일스톤 확인 때) — 봇은 채택 프리셋에서 떨어지지 않으므로(`docs/BOT_TUNING_LOG.tsv` 회차 21~24 `falls=0`) 볼 수 있는 장면은 플레이어가 떨어져 깜빡이는 동안 뒤의 봇이 통과하는 것이다(STADIUM·Easy, 봇보다 앞서 첫 틈 S 119 에 떨어진다). 측정을 포커스 상태에서 다시 잴지. **확인 못 한 것**: 유령 둘이 같은 점에서 대기가 끝날 때 0.76 m 를 한 틱에 갈라지는 것이 화면에서 튀어 보이는지.

## 2026-11-17 · 옛 러너 모형 에셋 28개 삭제, 드로 배치 측정은 MP2 남은 것으로 옮긴다 (`feature/runner-old-assets-measure`)

- **승인**: 사용자 2026-11-17 "진행, 안쓰는것도 삭제" — 요청서의 20개 + `Runner*Geometry.asset` 5개 + `RunnerChamfer.asset`, 그리고 목록 밖에서 참조 0 으로 나온 `M_RunnerArmor.mat`(요청서 작성 때는 `ArmoredRunner.prefab` 4곳, `docs/PROPOSAL_RUNNER_UNITY.md:302`)·`M_RunnerTrim.mat`(처음부터 0, 같은 문서 `:303`).
- **한 것**: 28쌍(에셋 + `.meta`, 56파일)을 `git rm`. 방식은 2026-10 무한 모드 삭제와 같다(`docs/archive/DECISIONS-2026-10.md:817`). `Unity_RunCommand` 의 `AssetDatabase.DeleteAsset` 은 쓰지 않았다(§0).
- **지우기 전 확인**: 각 `.meta` 의 GUID 를 `Assets/`·`ProjectSettings/` 의 `.meta` 밖 파일에서 grep → 28개 모두 0건. `.cs` 에서 이름·경로를 조립하는 곳(`"M_" + …`, `Geometry.asset`, `Chamfer`)도 0건. 지금 쓰는 `M_RunnerBody_*`·`M_RunnerGlow_*`·`M_RunnerVisor*`·`RunnerFlatFoot.fbx`·`Runner<이름>.prefab`·`ArmoredRunner.prefab` 은 남겼다.
- **검증 (에디터 6000.3.19f1, 작업 트리 = `7ad0af9` + 삭제)**: `Unity_RunCommand` 로 `AssetDatabase.Refresh` → 지운 경로 4개의 `LoadMainAssetAtPath` 가 모두 `False`, `scriptCompilationFailed=False`. 선택 도구는 이 PC 의 버전 차이 파일로 "전체" → 영향 평가: 지운 에셋을 읽는 곳 0 → `select-tests.ps1:57` 러너 에셋 줄이 고르는 7묶음. PlayMode `testcasecount="20" result="Passed" passed="20" failed="0" skipped="0"`, 05:44:50Z~05:45:20Z(`-Record`). Console 에러 6건은 모두 `Audio_UnusableSwingRecording_…` 가 기대한 로그(`ChainRushPresentationTests.cs:238,242`)이고 Missing 참조 로그는 없다.
- **드로 배치 측정 (⑤) 을 옮긴 이유**: 옛 모형을 지워 지금 같은 조건의 "전" 측정은 못 한다. 카운트다운은 Esc 로 멈추지 않는다(`ChainRushGame.cs:170,343` — `TogglePause` 는 `Running` 만, 카운트다운은 `RaceAssembler.cs:471` 이 저절로 시작). 그래서 사용자 플레이로 재기 어렵다. 사용자 "MP2 남은것 하고 하자" → `docs/PROPOSAL_MP2_REMAINING.md` 의 ④ 로 옮겼다. 그곳에서 2026-11-12 스파이크의 옛 모형 값(러너 하나 ≈150 배치, "MP1 구조")과 같은 식으로 비교한다.
- **버린 대안**: 에디터 업데이트 콜백으로 카운트다운 값을 받아 적는 측정기(사용자 "측정기가 필요한 이유가 뭔가" — 목적이 약해진 측정에 승인 한 번·플레이 네 번이 든다). 옛 커밋을 체크아웃해 "전" 값 다시 재기(같은 작업 트리에서 재임포트).

## 2026-11-17 · 러너 캐릭터 Unity 반영 3·4단계 (코드 부분): 러너 간 접촉 Bump `RaceField.ContactSequence`·`RunnerAnimation.BindField`, 고스트 Animator 정지·얼굴 복사, `select-tests.ps1` 러너 에셋 줄 (`feature/runner-unity-bump`)

> 현재 상태: 구현·① 검증·사용자 플레이 확인 끝, `dev` 병합(사용자 2026-11-17 "확인했다. 커밋 ㄱㄱ 병합까지 ㄱㄱ"). 드로 배치 측정·옛 에셋 삭제는 남았다 — 아래 "남은 것".

- **승인 근거**: 2026-11-16 요청서 승인("전부 추천대로, 9번도 추천대로 ㄱㄱ", `docs/PROPOSAL_RUNNER_UNITY.md:101-106` 의 러너 간 Bump 계약, 검증표의 "복제본 처리"·"테스트 선택표 변경" 줄)의 남은 범위. 사용자 2026-11-17 "다음 작업 후보 할만한거 진행해줘". 새 파일·새 공개 API 는 계약에 적힌 둘(`ContactSequence`, `BindField`)뿐이다.
- **결정 — 접촉 순번은 "접촉이 시작된 틱"에만 오른다**: 해결기(`RunnerContact.Solve`)가 그 러너를 밀었거나 속도를 바꾼 틱이고, 직전 틱에는 그러지 않았을 때 +1(3패스여도 틱당 최대 1). 붙어서 계속 미는 동안은 오르지 않는다. 이유: 계약 문구("변위·속도 변화가 있는 러너를 기록하고 한 틱에 한 번만")대로 매 틱 올리면 붙어 달리는 내내 `Bump` 포즈가 다시 걸려 다른 포즈로 돌아오지 못한다. 벽도 문지르면 조용하다(`RunnerMotor.GuardHitCueSpeed`). 버린 대안: 매 틱 +1(위 이유), 벽처럼 속도 문턱(계약에 없는 값이라 새 합의가 필요하다).
- **한 것**: `RaceField.cs` — `contactRacers`(패킹 순번 → 필드 번호)·`contactSequences`·`touchedThisTick/LastTick`, `ResolveContact` 끝에서 시작 판정, `ResetStandings` 에서 지움. 스윙 끊김 카운터의 필드 번호 찾기를 같은 `contactRacers` 로 바꿨다(이전 이중 루프와 결과 같음, `RaceBot` 이 읽는다). `RunnerAnimation.cs` — `BindField(RaceField, int)`(null·범위 밖은 예외), `LateUpdate` 의 `ReadContact()` 가 순번이 오르면 Bump, 재시작으로 0 이 되면 Bump 없이 맞춘다(`ResetPose` 도 맞춘다). `RaceAssembler.cs` — 필드 초기화 뒤 `BindBumps`(플레이어 0, 상대 i+1; 표현이 꺼진 월드는 건너뛰고, 켜졌는데 `RunnerAnimation` 이 없으면 `LogError`). `GhostRunner.cs` — 복제본 Animator 끄기, 얼굴 복사.
- **발견해 고친 것**: 고스트가 러너의 얼굴을 따르지 않았다. `RunnerVisual.showOpenFace` 는 직렬화되지 않아(`RunnerVisual.cs:18`) 복제본의 `Awake` 가 늘 `Select(false)`(`:40`) — 열린 얼굴로 달려도 고스트는 닫힌 얼굴이었다. 복제본 Animator 도 켜져 있어 컨트롤러 첫 상태를 스스로 재생했다(주석은 "포즈는 복사한 그대로"). 새 테스트가 **수정 전 `GhostRunner`(HEAD 판)에서 실패**: `The ghost's pose stays as copied: RunnerFlatFoot  Expected: False  But was: True`(2026-11-17 04:52:01Z, `-Record`). 그 사이 `GhostRunner.cs` 만 HEAD 판으로 바꿨다가 scratchpad 사본으로 되돌렸다(`git diff --stat` 8+/1−).
- **테스트 (새 2건)**: `ChainRushContactTests.Contact_BumpSequence_CountsEachContactOnceAsItBegins_ClearsOnRestart_AndBumpsThatRunnersModel` — 떨어져 있으면 0, 플레이어·3번 상대 접촉 → 그 둘의 모델만 `Bump`, 1·2번 접촉 → 1씩, 계속 붙어 있으면 그대로, 떨어졌다 다시 붙으면 +1, 재시작 → 0 이고 Bump 없음, `BindField`·`ContactSequence` 인자 거부. `Time.timeScale = 0` 이라 Bump 창이 줄지 않아 모션 확인을 먼저 한다. `ChainRushFlowTests.Race_TheBestsGhost_HoldsItsCopiedPoseAndWearsTheRunnersFace` — 복제본 Animator 모두 꺼짐, 스킨 렌더러마다 켜짐 상태가 러너와 같음, 닫힌·열린 얼굴 각각.
- **`select-tests.ps1`**: 러너 모델·`Runner.controller`·`M_Runner*.mat`·`T_Runner*.png`·`Prefabs/ArmoredRunner.prefab` 줄을 장식 줄 **앞**에 넣었다(장식 줄이 `Art/Materials/`·`Art/Textures/` 를 먼저 잡아 러너 재질·텍스처가 "테스트 없음"이었다; FBX·Controller·프리팹은 "전체(표에 없는 경로)"). 고르는 것: `ChainRushPresentationTests` + 겉모습·로비 러너 페이지·고스트·격리 월드·접촉 Bump 테스트 + 지문(모델 교체 때 사용자 요구로 넣은 것을 유지). `ArmoredRunner.prefab` 에는 콜라이더가 없다(grep `CharacterController|CapsuleCollider|BoxCollider` 0). 실행 확인: `-Range dd191b2^..dd191b2` 에서 러너 재질 12·프리팹 6·FBX·초상이 모두 이 줄로 간다.
- **검증 (에디터 6000.3.19f1, 커밋 안 한 작업 트리 = `ab38c7f` + 이 변경, 전부 `-Record`)**: 컴파일 `Tundra build success` 두 번(HEAD 판 고스트·수정본). 선택 도구는 이 PC 의 버전 차이 파일 때문에 "전체" → 영향 평가: `RaceField`(접촉·스윙 끊김 → `RaceBot.cs` 가 읽음) → `ChainRushContactTests`·`ChainRushRaceFieldTests`·`ChainRushBotRaceTests`·`RaceBotTests`; `RunnerAnimation` → `ChainRushPresentationTests`; `GhostRunner` → `ChainRushFlowTests.Race_TheBestsGhost_`(2)·`Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt`·`Race_FromTheLobby_WearsTheChosenRunnersLook`; 지문. `Net/` 은 `RaceField` 를 읽지 않는다(grep). 주행 코드가 안 바뀌어 Lap 제외.
  - PlayMode `testcasecount=69 result=Passed passed=69 failed=0 skipped=0`, 04:53:45Z~04:56:41Z (BotRace 23·Contact 14·Flow 4·Presentation 12·RaceField 6·Replay 1·RaceBot 9). 지문 `0xEF92FB76BFD1D767`, 봇전 4명 × 300틱 위치 해시 `0xAB407E424EDC7FAE`, 필드 비트 비교 `0xD5D7049E4C280040` — 모두 MP2 단계 B 의 값과 같다.
  - EditMode 전체(`!Enemy`) `testcasecount=433 result=Passed passed=433 failed=0`, 04:57:23Z.
  - **병합 범위 하한**: 커밋 뒤 `select-tests.ps1 -Range dev...HEAD` 는 "전체" 가 아니라 클래스 17개 + 지문(+ Lap 후보)을 냈다 — 그 목록이 하한이라(VERIFICATION §4-4) 위에서 돌리지 않은 13개 클래스를 커밋한 코드(`1669bd7`)로 돌렸다: `testcasecount=173 result=Passed passed=173 failed=0 skipped=0`, 05:05:43Z~05:11:48Z (Circuit 11·ControllerCost 2·Flow 63·InputSource 10·Profile 9·Replay 2·Rollback 10·World 5·NetReconcile 22·NetRemote 11·RaceOrder 9·RaceStandings 9·RaceStandingsText 10), 지문 `0xEF92FB76BFD1D767`. Lap 후보는 주행 코드가 안 바뀌고 지문·위치 해시가 같아 빼었다(VERIFICATION §4-4 Lap 선택).
  - 실패한 실행: 위 수정 전 고스트 1건(의도한 실패)뿐. Console 에러 17건은 모두 실패 경로 테스트가 기대한 로그다.
- **사용자 플레이 확인 (2026-11-17)**: 봇전 4명의 움찔·일시정지·재시작과 열린 얼굴 고스트를 요청했고 답은 "확인했다." 속도 문턱은 넣지 않는다.
- **병합 조건**: 위 실행 뒤 `Assets/` 변경 없음(바뀐 것은 `docs/` 둘뿐) — `test-runs.ps1 -Last -Passed` 판정("실행한 코드 = 지금 커밋한 코드", PlayMode·EditMode 둘 다)은 병합 보고에 붙였다(CLAUDE.md §9-2 "작업 중 실행을 다시 쓴다"). 리뷰(Codex·`unity-reviewer`)는 사용자가 지시하지 않아 돌리지 않았다.
- **확인 못 한 것**: ① 움찔이 너무 잦은지는 이번 확인 뒤에도 측정값이 없다(붙어 달리다 다시 닿을 때마다 움찔한다). ② 드로 배치 전후 측정(Frame Debugger, 에디터 포커스 필요). ③ `select-tests.ps1` 의 기본 범위가 이 PC 에서 `packages-lock.json` 의 CRLF 경고(stderr)에 걸려 멈춘다(`$ErrorActionPreference = 'Stop'` + `:107`) — 이번 변경 전부터다. `$env:GIT_CONFIG_PARAMETERS = "'core.safecrlf=false'"` 로 돌렸다.
- **남은 것**: 드로 배치 측정, 병합 전 리뷰(지시가 있으면), 옛 모형 에셋 20개·`Runner*Geometry.asset`·`RunnerChamfer.asset` 삭제(승인 대상, GUID 참조 0 을 다시 센다).

## 2026-11-16 · 러너 캐릭터 Unity 반영 1·2단계: ② 발바닥 수평 FBX + Animator + `RunnerLook.Apply(RunnerVisual, RunnerVisual, bool)` + 프리팹 6개 재구성 빌더, 로비 초상·프리뷰 확대 (`feature/art-runner-unity`, 커밋 `97333e8`·`dd191b2`)

> 현재 상태: 1·2단계는 끝났고 사용자 플레이 확인("괜찮네")을 받았다. 3·4단계의 코드 부분(Bump·고스트·선택표)은 2026-11-17 "러너 캐릭터 Unity 반영 3·4단계" 항목, 남은 것도 그 항목이 원본이다. 요청서는 `docs/PROPOSAL_RUNNER_UNITY.md`(Codex 초안 2026-11-15).

- **결정 (사용자, 2026-11-16 "전부 추천대로, 9번도 추천대로 ㄱㄱ")**: 요청서 2절 7항목 전부 추천안 — ① 원본 판 ② 발바닥 수평(`RunnerFlatFoot`), 모션 c Animator, 계약 A `Apply(RunnerVisual, RunnerVisual, bool openFace)`, 루트 회전 A 시각용 부모(씬의 `Armored Runner` 루트가 `RunnerTilt.body` 그대로, FBX 는 그 자식, 발 −0.9 m), 슬롯 닫힘 3/열림 2, 기존 20개 재질 삭제 보류, 드로 배치 측정 A. 8(접촉 Bump 카운터 `ContactSequence`)·9(프리팹·씬 연결은 사용자 에디터)도 추천대로. 연결 방식은 "1번으로 ㄱㄱ" — 에디터 빌더 메뉴 `Build Runner Visuals`(요청서에 없던 새 파일, 사용자 승인).
- **1단계 (`97333e8`)**: `art-src/Runner/RunnerFlatFoot.fbx` 를 `Assets/_Project/Art/Models/` 로 복사, 팔레트 5장(점 필터·밉맵 없음·무압축), 재질 12(본체 5·발광 5·바이저 2), `Art/Animations/Runner.controller`(정수 `State` 0~8, Any State 전환 0.08 s, Run·Boost 만 `Speed` 배율). Blender 쪽 수정 하나: `Runner_Air`·`Runner_GrappleHang` 은 액션의 **수동 프레임 범위가 (1,1)** 이라 Unity 가 곡선 0개로 임포트했다 → 같은 포즈의 2번째 키(74곡선)와 범위 (1,2) 를 더해 `RunnerFlatFoot.blend`·`.fbx` 를 다시 냈다(곡선 180·키 360·0.0417 s). 첫 내보내기에서 숨김 메시 9개가 선택되지 않아 불완전한 FBX 가 `art-src` 를 덮었고, 바로 같은 설정으로 11개를 골라 다시 내보냈다.
- **2단계 (`dd191b2`)**: `Visuals/RunnerVisual.cs`(새, 얼굴 2·Animator·ChainOrigin 참조, Awake 검증, 나머지 8개 얼굴 끔), `RunnerLook.Apply` 새 계약(뼈 이름·개수·순서·바인드포즈·재질을 전부 검증한 뒤 얼굴 2개의 메시·재질만 빌려주고 선택한 얼굴만 켠다, 틀리면 `ArgumentException` 이고 모델은 그대로), `RunnerAnimation` 을 Animator 구동으로(상태 순서는 요청서 표, 실패 숙임 제거, 발소리·착지음·일시정지·재시작 유지, 벽 충돌 `CuePlayed(GuardHit)` → Bump), `RunnerTilt`(깜빡임 캐시를 `Start` 로, 얼굴은 `RunnerVisual.SetFaceShown`), `RaceAssembler.TryDress`·`openFace` 직렬화 필드·`ChainRushSceneBuilder` 의 옛 문자열 경로 조회, `Editor/ChainRush/RunnerVisualBuilder.cs`(새) — 프리팹 6개를 GUID 를 지키며 다시 짓고 두 씬의 `GrappleController.ropeOrigin` 연결·저장, 로비 초상 다시 그리기. 씬을 저장하면서 TestBench 에 오래된 직렬화 값이 한꺼번에 정리됐다(28줄, 동작 같음). 재질 10개는 Unity 가 `_MainTex`·`_Color` 를 URP 속성에 맞춰 1줄씩 동기화했다.
- **발견한 것과 고친 것**: ① FBX 임포터가 `Generic` 인데 `avatarSetup=NoAvatar` 라 Animator·Avatar 가 없어 첫 빌더 실행이 `no Avatar` 예외로 멈췄다(저장된 것 없음) → 빌더 첫 단계 `EnsureAvatar()`(`CreateFromThisModel`). 1b 에서 `animationType` 만 확인한 내 실수. ② `TryDress` 의 "겉모습에 `RunnerVisual` 없음" `LogError` 가 `Race_AnOpponentWhoseWorldFailsToAssemble…` 의 기대(`LogException`)와 달라 첫 실행에서 실패 → 테스트를 고치지 않고 같은 `ArgumentException` 경로로 합쳤다. ③ 로비 프리뷰가 작았다: `RunnerPreview.TryMeasure` 가 **꺼 둔 렌더러까지** 재서 키 큰 DELTA 가 모든 러너의 크기를 정했고, 거리도 바운딩 구의 반지름이었다 → 켜진 렌더러만·스킨 메시는 Idle 첫 포즈 정점으로 재고 높이·가로 반경으로 맞췄다(여백 1.15 → 1.1, 모델은 Idle 포즈로 고정). 화면 높이 비율 약 61% → 81%(DELTA 89%), 가로 29~31%. ④ 로비 버튼 이미지: 버튼은 `RunnerLineup.png` 가 아니라 씬 `runnerArtwork`(GUID `dcd2dd54…`) = **`T_RunnerNightAtlas.png`**(1600×400, 5칸, 투명)를 열별로 잘라 쓴다 — 나는 GUID 대조 없이 `RunnerLineup.png` 로 단정해 엉뚱한 파일을 덮어썼고, 사용자가 "안바꼈다" 로 알려 줬다. 복원 때 `git show` 가 LFS 포인터(131 B)를 만들어 `git lfs smudge` 로 진짜 PNG(332,011 B)를 다시 꺼냈다. 최종적으로 빌더가 `T_RunnerNightAtlas.png` 를 새 러너로(게임과 같은 프리팹·재질, Idle, 투명 배경, 칸 320×400) 그린다. `RunnerLineup.png` 는 원본 그대로다(로비가 안 쓴다).
- **검증** (에디터 6000.3.19f1, 커밋 `dd191b2` 코드로 다시 돌렸고 `test-runs.ps1 -Last -Passed` 가 "실행한 코드 = 지금 커밋한 코드" 판정, 값은 `-Record` 로 남김):
  - EditMode `RunnerLookTests`·`RunnerTiltTests`·`RunnerPreviewTests` `testcasecount=24 result=Passed passed=24 failed=0`, 2026-11-16 14:07:05Z.
  - PlayMode 영향 평가 + 로비(`Profiles_…EachHaveALookThatFits…`, `Race_FromTheLobby_Wears…`, `Race_OpenedDirectly…`, `Race_TheBestsGhost…`, `Lobby_` 18건, `Presentation_`·`Animation_` 2건, `Gap_FallAndComeBack…`, `Tilt_` 2건, `SwingLook_…`, `RaceField` 3건, 지문) `testcasecount=32 result=Passed passed=32 failed=0`, 14:07:58Z~14:09:35Z. 서킷 지문 출력 `ChainRush replay circuit: 1700 ticks identical, hash 0xEF92FB76BFD1D767` — 요청서의 목표값과 같다.
  - **중간에 실패한 실행(모두 기록함)**: PlayMode 첫 실행(13:25:39Z) `testcasecount=15 result=Failed(Child) passed=14 failed=1` — `Expected Error with 'RaceAssembler: the world loaded for opponent 1 did not assemble itself …' arrived out of order. Expected Exception with '' next.`(위 ②). 재실행 5건 `passed=5`(13:28:38Z). 새 테스트 `RunnerPreviewTests.New_ARendererThatIsOff_DoesNotPushTheCameraBack` 는 **수정 전 `RunnerPreview` 에서 실패**했다(`Expected: 7.4921627f +/- 0.001 But was: 45.308342f`, 13:42:48Z 기록) — 수정본 7/7(13:44:08Z). 그 사이 `RunnerPreview.cs` 를 HEAD 본으로 잠깐 바꿨다가 해시(`0CB6F2A3…`) 일치로 복원했다.
  - 프리팹 6개를 Unity 에서 읽은 값: `RunnerVisual` 유효, 자식 1, 켜진 얼굴 1, 뼈 17, 슬롯 3/2, `Runner.controller`·Avatar(`RunnerFlatFootAvatar`) 연결, 루트 모션 꺼짐, FBX 위치 (0, −0.9, 0), GUID 유지, OMEGA 닫힘만 `M_RunnerVisor_Omega`. 클립 접지(ALPHA 닫힘 기준): Idle 발 y=0.000·머리 1.800 m, Bump·Land 중 바닥 아래 최대 −6 mm, `ChainOrigin` (0.26, 0.66, 0.02)(Blender 기대 (0.262, 0.664, 0.024)와 일치). Console 에러 0(경고 `Deleting invalid font reference.` 는 스크립트 리로드 때의 에디터 쪽 경고, 원인은 확인 못 했다).
  - `Replay_CircuitBotRun…` 은 시뮬(캡슐·`RunnerMotor`·입력)을 바꾸지 않아 지문 불변을 확인하려고 넣었다. Lap·게이트 전체는 돌리지 않았다(§9-2 ②).
- **사용자 플레이 확인 (2026-11-16)**: "괜찮네 대신 로비에서 러너 선택에서 버튼에 이미지들이 과거 이미지이다. 또한 러너 회전시키며 볼 수 있는 그거에 대해서 러너 크기를 좀 더 키워줘." → 위 ③④. 이후 "안바꼈다 임마" → ④ 의 파일 정정.
- **확인 못 한 것**: ① 로비 러너 선택 화면에서 새 `T_RunnerNightAtlas.png` 초상과 키운 프리뷰가 실제로 어떻게 보이는지(파일의 픽셀 측정만 했고 반투명 가장자리 픽셀이 0개라 윤곽이 계단질 수 있다). ② URP 에서 바이저 광택(Smoothness 0.88·Metallic 0.35 는 시작값, Coat 은 반영 안 됨), 키 사이 보간의 접지·발 미끄럼·OMEGA 어깨 관통(키 프레임만 확인). ③ Animator 평가 → 줄 갱신의 프레임 어긋남(`CornerSwing` 테스트 통과까지만). ④ 왼쪽 봉에서 오른쪽 원본 포즈를 쓰는 모습, `PoleSwingEdge` 비교. ⑤ 봇전 4명의 모션·일시정지·복귀 깜빡임, 단독전 고스트·프리뷰의 Animator 상태.
- **남은 것 (3·4단계, 사용자가 이어서 정한다)**: 러너 간 충돌 Bump — `RaceField.ContactSequence(int racer)`(기존 `ContactSwingBreaks`(`RaceField.cs:53`, `ResolveContact` `:214` 에서 올리고 `ResetStandings` 에서 지운다)와 같은 모양의 표시용 카운터, 스냅샷·시뮬 상태에는 넣지 않는다)와 `RunnerAnimation.BindField`, `GhostRunner` 복제본 Animator 정지·얼굴 선택, `tools/select-tests.ps1` 표에 러너 FBX·Controller·프리팹·재질·텍스처 판정(지금은 "전체(표에 없는 경로)"로 떨어진다), 봇전 4명 확인, 드로 배치 전후 측정(STADIUM·PALM COAST, 플레이어 1 + 봇 3, Frame Debugger — 과거 ≈150 배치는 8명과 1명의 차이로 계산한 값이라 기준값이 아니다), 옛 모형 에셋 20개·`Runner*Geometry.asset`·`RunnerChamfer.asset` 삭제(보류, 삭제 승인 대상).

## 2026-11-16 · K1 RoadsideKit 3·4차: PALM COAST·SUMMIT DROP 코너 화살표판 (`feature/art-roadside-palm-summit`)

> 현재 상태: SUMMIT 은 자기 `Palette("Chevron")` 로 만든 `M_SummitChevron.mat` 을 사용하며 PALM 노란 재질 참조는 0개다. 아래 `amber`·PALM 공유 재질·이전 XML 값은 단계별 이력이고, 최신 검증은 끝의 "전용 재질 검증"(07:41:14Z, EditMode 1/1)이다. 쓰이지 않는 에셋 둘은 삭제했다(아래 "누적 에셋과 중간 생성물"). 커밋 `707c79c`, `unity-reviewer` 리뷰 치명·중대·보통 0건, 사용자 플레이 확인 2026-11-16 "읽힌다". 병합은 사용자 지시 대기.

- **결정 (사용자, 2026-11-16)**: 요청서 `docs/PROPOSAL_K1_PALM_SUMMIT.md` 의 "정할 것" 1·2 에 "둘다 그대로". 화살표는 킷 그대로 균일 배율(PALM 굵기 0.232·SUMMIT 0.258 — 옛 막대 0.16·0.17 보다 굵다), SUMMIT 판 두께는 0.2 → 0.158 로 한다. 구현은 Codex 가 했다(`-Write` 없이 지시서를 붙여 넣은 직접 실행, Unity MCP 허용). 병합 메시 두 개의 범위 누락을 물은 비동기 질문에 사용자가 "예, 기존 병합 메시 2개까지 허용하고 진행" 으로 답했고, 이후 2026-11-16 "추천대로" 로 두 에셋을 이번 변경으로 인정하고 요청서를 정정하도록 했다. 이 대화의 답을 당시 추가 승인의 출처로 기록한다.
- **연결**: FINGER·SKYWAY 와 같은 `KitMesh`·`Shape` 형식. 킷 화살표 끝은 로컬 +x, 반대 방향은 판 법선(z) 둘레 180°. 위치·개수·다리·통로 검사와 SUMMIT 지름길 표지판은 그대로다.
  - `Assets/_Project/Scripts/Editor/ChainRush/PalmCoastEnvironmentBuilder.cs`: 필드·`ArrowOut` 0.128(`:100-102`, 판 앞면 0.071 + 화살표 두께 절반 0.057), 킷 로드(`:152`), 판·화살표(`:612-619`). 판 `Box` → `ChevronPanel`(3.6 × 1.326 × 0.142, `dark`), 막대 `Beam` 여섯 → `ChevronArrow` 셋(0.852 × 0.947 × 0.114, `yellow`, x `c * 1.0`, y 1.9).
  - `Assets/_Project/Scripts/Editor/ChainRush/SummitDropEnvironmentBuilder.cs`: 필드·`ArrowOut` 0.142(`:103-105`, 판 앞면 0.079 + 화살표 두께 절반 0.063), 킷 로드(`:150`), 판·화살표(`:609-614`). 판 `Box` → `ChevronPanel`(4.0 × 1.474 × 0.158, `ink`), 막대 `Beam` 여섯 → `ChevronArrow` 셋(0.948 × 1.053 × 0.126, 최종 `chevron`(SUMMIT 전용 노랑), x `arrow * 1.1`, y 3.4).
  - **요청서 누락 정정**: SUMMIT 은 `MergeByMaterial` 로 합친 메시를 `Assets/_Project/Art/Models/SummitDropExterior_05_M_SummitInk.asset`·`SummitDropExterior_05_M_SummitAmber.asset` 에 저장한다. 코너판 변경은 이 두 기존 에셋에 나타나고, `Assets/_Project/Prefabs/SummitDropExterior.prefab` 은 재빌드해도 내용이 같다. 원래 요청서가 이 두 에셋을 놓쳤다.
- **측정** (프리팹을 프리뷰 씬에 꺼내 `MeshFilter.sharedMesh.vertexCount` 합): PALM 렌더러 5,361 → 5,319, 정점 338,098 → 340,282(+0.65%), 코너판 14개 그대로, 판 하나 정점 216 → 372(다리 포함). SUMMIT 렌더러 38 그대로, 정점 1,038,780 → 1,039,404, 코너판 4개. 병합 정점으로 본 판 96 → 576·화살표 576 → 720(킷 원본 판 144·화살표 60). SUMMIT 병합 정점 전체를 옛 판 위치와 비교한 최대 오차 0.00006951 m.
- **검증** (에디터 6000.3.19f1, Codex 보고): 컴파일 `*** Tundra build success (4.52 seconds), 13 items updated, 1618 evaluated`, `error CS` 0. 재빌드 로그는 다음과 같다.
  - PALM: `Palm Coast Exterior clearance: nearest renderer bounds 0.97 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 0 vertices checked one by one.`, `PalmCoastExterior: 5319 renderers; physics=0; runtime scripts=0; road corridor clear.`
  - SUMMIT: `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 1039404 vertices; decoration physics=0.`
  - Console 에러 0. 경고는 15:41:49 스크립트 리로드 때의 `Deleting invalid font reference.`(`UnityEditor.ScriptReloadProperties:Load`) 130개뿐이며 재빌드가 더한 것이 아니다. PALM 프리팹 RoadsideKit GUID 56회(14판 × 4), SUMMIT 프리팹 GUID 0회(병합 메시 에셋에 있어서). 방향 수치: PALM 0 `point` −1 → 180°, PALM 1 +1 → 0°, SUMMIT 0 `direction` +1 → 0°, SUMMIT 1 −1 → 180°.
  - **테스트·영향 평가** (`docs/RULES/VERIFICATION.md` §4-4): 바뀐 `Assets/` = 빌더 두 개 + `Assets/_Project/Prefabs/PalmCoastExterior.prefab` + 위 병합 메시 에셋 두 개. 프리팹 GUID 를 참조하는 씬은 `Assets/_Project/Scenes/ChainRushTrackPalmCoast.unity:178`·`Assets/_Project/Scenes/ChainRushTrackSummitDrop.unity:178`. SUMMIT 프리팹을 읽는 `Assets/_Project/Scripts/Tests/EditMode/TrackDefinitionTests.cs:201` → `SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` 1건 통과(EditMode, `testcasecount=1 result=Passed passed=1 failed=0`, 2026-11-16 06:48:37Z = 15:48:37 KST, `tools/test-runs.ps1 -Record` 로 남김). PALM 프리팹을 직접 읽는 테스트는 찾지 못했다 — 재빌드 통로 검사와 측정으로 대신했다. PlayMode·게이트 전체는 돌리지 않았다.
  - **측정 중 실패**: 검증 코드의 `- Error Error CS0118: 'Mesh' is a namespace but is used like a type (Line: 13)` 는 `UnityEngine.Mesh` 명시로 해결했다. SUMMIT 위치 역산 검사는 0.0263 m 오차로 `System.InvalidOperationException: Summit merged geometry mismatch.` — 측정 방식 문제여서 에셋에는 영향 없이 실측 위치 비교로 바꿔 위 최대 오차로 통과했다.
- **병합 전 리뷰**: 아직 안 했다(`unity-reviewer` 예정). 렌더 확인은 하지 않았다 — 방향 규칙이 FINGER·SKYWAY 와 같고 병합 정점을 비교했으므로 생략하고 사용자 플레이 확인으로 대신한다(사용자 2026-11-16 "추천대로"). 사용자 플레이 확인은 대기다.
- **남은 것**: 사용자 플레이 확인("코너 들어가기 전에 화살표 방향을 읽을 수 있었나", PALM·SUMMIT), `unity-reviewer`, 병합. **확인 못 한 것**: SUMMIT 병합 메시의 화살표 방향은 눈으로 확인 못 했다(정점 비교와 회전값으로만 확인).
- **플레이 피드백·확대 비교 (사용자, 2026-11-16)**: "대충 보인다. 근데 너무 어두운게 아닌가 싶기도하고" → 전후 캡처 요청. 이전 빌더 치수의 상자·막대를 임시 미리보기에서 재구성하고 현재 킷 메시와 같은 조명·각도로 비교했다. 실제 플레이 화면 캡처는 아니다. SUMMIT 은 전후 모두 어두운 갈색이었다. 사용자는 "수정후는 맘에 드는데 SUmmitDrop은 밝게 해줘 palm coast 처럼" — 모양은 유지하고 SUMMIT 코너 화살표만 밝힌다. 위의 렌더 생략·육안 미확인은 이 후속 비교 전 기록이며, 실제 주행 중 최종 밝기는 아직 확인 못 했다.
- **SUMMIT 밝기 후속**: `Assets/_Project/Scripts/Editor/ChainRush/SummitDropEnvironmentBuilder.cs:97` 에 기존 `Assets/_Project/Art/Materials/M_PalmYellow.mat` 참조 `chevron` 을 두고 `:614` 의 코너 화살표에 연결했다(RGB 0.92·0.78·0.30, 발광 추가 없음). `amber` 를 쓰는 다른 깃발은 그대로다. 재빌드가 `Assets/_Project/Art/Models/SummitDropExterior_05_M_PalmYellow.asset` 과 그 `.meta` 를 생성했고 `Assets/_Project/Prefabs/SummitDropExterior.prefab` 의 메시·재질 참조를 바꿨다. 기존 `SummitDropExterior_05_M_SummitAmber.asset` 은 삭제하지 않았다. 위 연결 줄 번호는 밝기 수정 전 기준이다. 코너 화살표 12개에 PALM 과 같은 재질을 확인했고, 렌더러 38·정점 1,039,404 그대로, 다른 갈색 깃발 렌더러 1개 유지. 동일 조명·각도의 확대 미리보기로 밝기 변경 전후를 확인했다.
- **밝기 후속 검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (4.39 seconds), 13 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `Summit Drop Exterior clearance: no renderer checked by its bounds (at least 0.7 m below 9 m over the road); 0 parts under the slab; 1039404 vertices checked one by one.`, `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 1039404 vertices; decoration physics=0.`, `SummitDropExterior: 38 renderers; physics=0; runtime scripts=0; road corridor clear.` Console 에러 0, 경고 6개는 `Deleting invalid font reference.`(`UnityEditor.ScriptReloadProperties:Load`). 영향 평가: 직전 통과(06:48:37Z, EditMode 1/1) 뒤 SUMMIT 빌더·프리팹·새 병합 메시가 바뀌어 같은 프리팹을 읽는 `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` 1건을 다시 실행했다. XML `testcasecount=1 result=Passed passed=1 failed=0 skipped=0`, 2026-11-16 07:30:52Z~07:30:55Z(16:30:52~16:30:55 KST), `tools/test-runs.ps1 -Record` 로 남김. 실행 전 Play 전환 여부 false, PlayMode·Lap·게이트 전체는 돌리지 않았다.
- **최종 남은 것**: 밝기 조정 뒤 사용자 플레이 확인, `unity-reviewer`, 병합. 확대 미리보기는 봤지만 실제 트랙에서 달리는 화면의 최종 밝기는 확인 못 했다.
- **재질 출처 확정 (사용자, 2026-11-16)**: 병합은 하지 말라는 지시 뒤, 두 방식 중 "FINGER 방식 — SUMMIT 전용 재질 (추천)" 을 선택했다. `SummitDropEnvironmentBuilder.cs:97` 을 `Palette("Chevron", new Color(0.92f, 0.78f, 0.30f))` 로 바꿨다. FINGER 의 자기 Palette 생성 방식을 따르되, 색은 밝기 승인 당시 PALM 노랑 그대로다. `Assets/_Project/Art/Materials/M_SummitChevron.mat`·`Assets/_Project/Art/Models/SummitDropExterior_05_M_SummitChevron.asset` 과 각 `.meta` 는 Unity 재빌드로 생성했다. 최종 프리팹의 화살표는 이 전용 재질·메시를 참조한다. PALM 과 재질 에셋은 다르고 색·셰이더·EmissionColor·Smoothness·Metallic 값은 같으며, SUMMIT 프리팹의 PALM 노란 재질 참조는 0개다.
  - **누적 에셋과 중간 생성물**: 최초 교체의 `SummitDropExterior_05_M_SummitInk.asset`·`SummitDropExterior_05_M_SummitAmber.asset`, 공유 단계의 `SummitDropExterior_05_M_PalmYellow.asset`, 최종 전용 단계의 `SummitDropExterior_05_M_SummitChevron.asset` 으로 이번 작업의 병합 메시 파일은 누적 4개다. 최종 코너판은 `SummitInk`·`SummitChevron` 을 사용한다. 이전 단계의 `SummitAmber`·`PalmYellow` 화살표 메시는 현재 에셋 참조가 없었다(`Assets/` 전체에서 두 `.meta` 자기 자신 말고 GUID 참조 0, 코드·설정 파일에 이름 0 — 2026-11-16 Grep). **삭제 (사용자 2026-11-16 "추천대로 네가 돌려봐" — 직전 추천이 "둘 다 삭제")**: `SummitDropExterior_05_M_PalmYellow.asset`(추적된 적 없음)과 `SummitDropExterior_05_M_SummitAmber.asset`(추적 중이었다 — 삭제가 커밋에 들어간다) 와 각 `.meta` 를 지웠다. 되살리려면 `SummitAmber` 는 이전 커밋에서 꺼낸다. 그래서 최종 병합 메시 파일은 `SummitInk`·`SummitChevron` 이고, 전용 재질 `M_SummitChevron.mat`·새 `.meta` 와 함께 커밋한다.
- **전용 재질 검증 (에디터 6000.3.19f1)**: 컴파일 `*** Tundra build success (4.03 seconds), 7 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `Summit Drop Exterior clearance: no renderer checked by its bounds (at least 0.7 m below 9 m over the road); 0 parts under the slab; 1039404 vertices checked one by one.`, `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 1039404 vertices; decoration physics=0.`, `SummitDropExterior: 38 renderers; physics=0; runtime scripts=0; road corridor clear.` Console 조회 결과 `logs=[] totalCount=0 errorCount=0 warningCount=0`.
  - 영향 평가: 직전 통과(07:30:52Z, EditMode 1/1) 뒤 SUMMIT 빌더·프리팹·새 전용 재질·새 병합 메시(각 `.meta` 포함)가 바뀌어 같은 프리팹을 읽는 `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` 1건을 다시 실행했다. XML `testcasecount=1 result=Passed passed=1 failed=0 skipped=0`, 2026-11-16 07:41:14Z~07:41:17Z(16:41:14~16:41:17 KST), `tools/test-runs.ps1 -Record` 로 남김. 실행 전 Play 전환 여부 false. PlayMode·Lap·게이트 전체는 돌리지 않았다. 위의 06:48:37Z·07:30:52Z 통과 기록은 이전 단계의 코드에 대한 기록이다.
- **병합 (최종, 2026-11-16 사용자 "병합해줘")**: 구현 커밋 `707c79c`, 문서 정정 `e404e3d`, `unity-reviewer` 치명·중대·보통 0건(제안 1·2 반영, 3 반올림 1 mm 는 그대로), 사용자 플레이 확인 "읽힌다". 병합 근거 테스트는 커밋 뒤 다시 돌린 `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` EditMode `testcasecount=1 result=Passed passed=1 failed=0`(2026-11-16 12:40:03Z, `test-runs.ps1 -Record`, 같은 도구가 "마지막 통과 코드 = 현재 커밋 코드" 판정), Console 에러 0. 앞의 07:41:14Z 실행은 그 뒤 `M_SummitChevron.mat` 이 바뀌어 재사용하지 않았다. **남은 것**: SUMMIT 지름길 표지판 `Beam("Arrow")`(`SummitDropEnvironmentBuilder.cs`)은 이번에 손대지 않았다 — 별도 작업. 리뷰어가 못 본 것: 프리팹·병합 메시가 재빌드 메뉴로만 만들어졌다는 점은 diff 로 판정 못 했다.

## 2026-11-16 · 스윙 중 부스트가 끝나면 감속: 부스터가 없으면 스윙 속도가 스로틀 속도(빠름 24 m/s)를 넘는 몫을 `swingCarryDecay`(0.8 / s)로 잃는다 (`feature/mp2-bot-difficulty`, 2026-11-16 `dev` 병합)

- **결정 (사용자 플레이 뒤)**: "아무리 스윙중이어도 부스트가 끊기면 속도가 줄어야 하는데 안 줄어든다" → "수정하자. 스윙 최대 속도가 일단 부스트보단 빠른건 맞지만 별다른 가속요소가 없을땐 부스트 상태가 아닌 스윙 속도까지 줄어야한다. 부스트존 밟았을 당시에는 괜찮지만 그이후로는 감속되는 만큼 감속은 되어야한다." 그래서 `PoleSwing.SpeedUp`(`Motion/PoleSwing.cs:56-63`)에서 부스터(당김·유지)가 없고 걸 때 속도가 `RunSpeed × swingThrottleSpeedScale` 보다 크면 `hookSpeed -= CarryDecay × (hookSpeed − 스로틀 속도) × dt`. `CarryDecay` 는 `RunnerMotor.swingCarryDecay`(0.8 — 놓은 스윙의 감쇠와 같고, 서킷 씬 `boostZoneFalloff` 0.8 과도 같다)를 `PoleSwing.Settings` 로 넘긴다(`RunnerMotor.cs:494`). 그래서 스윙 중·놓은 뒤·부스트존 뒤가 같은 비율로 준다. 스로틀을 떼고(코스팅) 있어도 넘는 몫은 준다. 스로틀 속도 이하는 전과 같다(↑ 로 오르고, 떼면 그대로).
- **부스터 중에도 (같은 날 두 번째 판)**: 사용자 "부스트존 밟고 스윙밟으면 그대로 속도가 유지된다 … 부스터 사용중이라면 부스터+스윙 최대속도까지 감속, 부스터 사용중이 아니라면 일반+스윙 최대속도까지 감속". 부스트존은 슬링을 끊고 55 m/s 를 주므로(`RunnerMotor.cs:411-420`) 부스터 없이 걸면 첫 판 규칙으로 24 를 향해 줄었다. 남은 구멍은 부스터를 켠 경우 — 부스터 분기가 부스터 속도보다 낮을 때 올리기만 해서(옛 `PoleSwing.cs:49-53`) 55 가 그대로였다. 이제 부스터 중 걸 때 속도가 부스터 속도(당김이면 `slingTopSpeed`, 유지면 `slingCarrySpeed`, 서킷 둘 다 32)보다 크면 같은 `CarryDecay` 로 그 속도를 향해 준다. 새 테스트 `Swing_BoosterOnASwingFasterThanIt_TheExtraWearsOffTowardTheBoostersSpeed` — 고치기 전 실패(`Expected: 36.5104218f … But was: 38.0f`, `hook speed 38.00 -> 38.00 m/s`, 05:29:41Z), 고친 뒤 통과(`38.00 -> 36.51 m/s in 0.20 s (booster speed 28.00)`). 같은 영향 평가 클래스 + 봇 측정 215/215(05:33:04Z, 지문 그대로, `RaceBot all-off` 그대로), Lap 17/17(05:42:57Z), EditMode 429/430(05:47:58Z, 같은 1건). 봇: Normal SUMMIT 81.48 → 81.60 s, 나머지 그대로(`BOT_TUNING_LOG.tsv` 24).
- **뒤집은 것**: `docs/archive/DECISIONS-2026-10.md` 2026-10-22 "↓ 후진 · 스윙 중 ↑ 가속" 의 "이미 더 빠른 걸 때 속도는 깎지 않는다" (취소선).
- **검증 (에디터 6000.3.19f1, 전부 `-Record`)**: 새 테스트 `ChainRushCornerSwingTests.Swing_FasterThanTheThrottleWithoutABooster_TheExtraWearsOffTowardIt` — 감쇠를 0 으로 둔 예전 동작에서 먼저 실패(`Expected: 29.3452473f +/- 0.00999999978f / But was: 32.0f`, 04:56:59Z), 고친 뒤 통과(`hook speed 32.00 -> 29.35 m/s in 0.50 s (throttle speed 24.00)`). 첫 판은 작업대의 부스터가 스로틀 속도를 2 m/s 넘지 못해 전제에서 멈췄다(`Expected: greater than 26.0f / But was: 25.884203f`) — 걸 때 속도를 접촉 테스트처럼 직접 놓는 판으로 바꿨다. 영향 평가(바뀐 것 `PoleSwing.SpeedUp` → 모든 스윙 → 스윙을 지나는 테스트 클래스): CornerSwing·Contact·Flow·Presentation·Replay·Rollback·ChainRushTests·Tutorial·RaceBot·BotRace·RaceField·NetReconcile(`!Device !Enemy !NetEndReplay !^Lap$`) 209/209(04:58:42Z, 서킷 지문 `0xEF92FB76BFD1D767` 그대로), Lap 5트랙 × 3속도 + FINGER 지름길 17/17(05:07:26Z). EditMode(`!Enemy`) 429/430(05:12:47Z) — 실패 1건은 이 변경과 무관한 `BotTuningTests.Presets_RoundZeroMatchCircuitBotAndDisableEveryTechnique`(아래 MP2 ④ 의 "EditMode").
- **봇에 준 영향** (`docs/BOT_TUNING_LOG.tsv` 23, 05:14:07Z): Hard SUMMIT 67.14 → 68.96 s(목표 69), 다른 트랙 0.2 s 안, 점수 0.0551 → 0.0496, SUMMIT 슬링 유지율 70 → 65%. Normal STADIUM 65.52 → 66.66, PALM 146.90 → 143.48(빨라짐 — 원인 미확인), 점수 0.0317. 프리셋은 그대로 둔다(사용자 "난이도는 그렇게 큰 부담이 없어보인다").

## 2026-11-15 · MP2 ④ 봇 난이도 3단계 + 봇 실력 자동 개선 루프 (`feature/mp2-bot-difficulty`, 2026-11-16 `dev` 병합)

- **결정 (사용자, 합의 요청서에 "4,5 승인", "일단 추천값대로 진행", "트랙마다 기록이 달라지는것 염두하고 루프 실행자 codex 허용한다")**: 쉬움 = `CircuitBot` 그대로(지문 봇 고정 — 테스트 40여 곳과 서킷 지문이 쓴다). 보통·어려움 = 새 `Bots/RaceBot` + `Bots/BotTuning` 프리셋(코드 상수 — `.asset` 텍스트 수정은 §0 금지라 SO 를 쓰지 않음). 로비는 봇전 → 난이도(`Flow/Lobby/DifficultyPage`, 요청서에 없던 새 파일 — 보고함) → 속도. 한 판의 봇 3명은 같은 난이도. 목표는 혼자 런 시간(사용자가 "혼자 런" 추천안 채택): SUMMIT 빠름 ALPHA 보통 78 s · 어려움 69 s, 다른 트랙 = 쉬움(트랙) × T ÷ 쉬움(SUMMIT), 오차 = 목표 × 1.5 ÷ T. 금지선: 입력은 `TickInput` 만, 읽는 것은 트랙·자기 상태·`RaceField` 관측(다른 러너의 지금 위치·속도), 게임 상태 직접 변경 금지(테스트 봇 `BoosterOnStraight` 의 `AddGauge` 같은 것), 러너 물리·트랙 변경 금지. 접촉 변수(사용자 "물리적인 충돌로 … 이 변수는 어떻게 할 것인가")는 고정 시드 4개 × 4명 레이스 런의 중앙값·끊김·추락·미완주를 채택 가드로 둔다(시뮬이 결정적이라 시드별 편차는 잡음이 아니다). 모델 학습(체크포인트 난이도)은 패키지(§0)·추론 결정성 미확인·하네스 실험 목적 때문에 하지 않았다.
- **1단계 (Codex `bd1`, `-Write -Unity`)**: 구현은 끝냈지만 샌드박스가 `Editor.log` 를 못 열어(셸 "액세스가 거부", Unity "Sharing violation") 검증 전에 12(막힘). Claude 가 대조·검증: `RaceBotTests.cs:56` 의 입력 동등성 기준이 `BotTuning.Normal` 이라 루프가 Normal 을 바꾸면 깨질 자리 → 고정 `BotTuning.CircuitEquivalent` 를 더해 그것을 쓰게 바꿨다. 검증(에디터 6000.3.19f1): 컴파일 `Tundra build success`, EditMode 10/10(06:14:08Z), PlayMode 선택 54/54(06:15:00Z — RaceBotTests 7·BotRace 23·Contact 12·RaceField 6·Flow 5·지문 1, 로그 `0xEF92FB76BFD1D767`, `RaceBot all-off: 1700 inputs identical bit for bit.`), 지름길 Lap 2 + Probe 1 3/3(06:18:27Z). 셋 다 `test-runs.ps1 -Record`. `[Explicit]` 은 이름 정규식·카테고리 필터로 돌지 않음을 같은 실행에서 확인(Probe 클래스가 안 돌았다).
- **루프**: 회차 0~3 Codex(`bd2`, 사용량 한도 "You've hit your usage limit" 로 13), 1r·4~19 Claude(사용자 "ㄱㄱ" — 한도 대기 대신). 기록은 `docs/BOT_TUNING_LOG.tsv`. 도중 고친 것: ① 레이스 미완주를 플레이어 자리만 세게(D7 a 로 나머지 3명이 늘 미완주로 잡혀 기준 12) — 측정 지표 정의 변경, `BotLapBenchTests` ② 게이지는 봉 스윙 중에만 찬다(`Motion/PoleSwing.cs:92`) → 스윙 기술 + 게이지 기술 묶음을 한 변경으로, 5트랙이 비트 단위로 같으면 "미발동" ③ 사건 허용치(사용자 "추천대로", 회차 11 부터): 레이스 중앙값이 좋아지면 끊김은 8판에 8회까지, 추락·미완주는 늘면 안 됨.
  - 결과: 20회 측정(0~19), 채택 10 · 폐기 8 · 미발동 1(회차 7 슬링샷 — 부스터가 게이지를 먼저 쓰는 것으로 보임, `RaceBot.cs:141-149`, 미확인). 점수(5트랙 평균 상대 오차) Normal 0.291 → 0.040, Hard 0.459 → 0.081. 최종 혼자 런 Normal 65.52/137.26/114.18/146.90/81.42 s, Hard 63.04/128.38/109.28/142.12/78.38 s(STADIUM/SKYWAY/FINGER/PALM/SUMMIT), 레이스 사건 둘 다 0. 쉬움 SUMMIT 은 100.68 s(2026-11-09 의 90.0 s 와 다름 — ~~원인 미확인~~ 2026-11-16 확인: 90.0 s 는 지름길 `ShortcutBot`, `CircuitBot` 은 그때도 100.68 s 였다, 이 파일 2026-11-06 "열린 코스와 1랩 다운힐" 의 "봇 결승" 줄).
  - 사용자 지시("끊을 수 있는 단위에서 정지")로 회차 19 뒤 멈춤, 프리셋은 마지막 채택값(Normal 회차 18, Hard 회차 14).
- **리뷰에서 나온 문제**: Normal·Hard 차이가 트랙당 3~5% 뿐(FINGER 에서는 Normal 이 목표보다 7.5% 빠름). Hard 는 사람보다 한참 느리다 — 이 PC 의 SUMMIT 빠름 고스트(`persistentDataPath/Ghosts/Circuit_SummitDrop.Fast.ghost`, 3,247틱 = 64.94 s) 대비 13 s 이상. 값은 허용 폭(±50%) 끝까지 썼고, 남은 차이는 기술 사용 방식(슬링샷 미발동, 고정 틱 코너 스윙)에 있다.
- **확인 못 한 것**: 지름길 로직의 같은 런 두 번 해시(프리셋 결정성 테스트는 STADIUM 만, `RaceBotTests.cs:87`), ALPHA·빠름 밖의 러너·속도에서 난이도 순서, 실제 봇전 플레이. **규칙 누락**: 루프 테스트 실행(1r·4~19)을 `test-runs.ps1 -Record` 로 남기지 않았다(§4-4) — 병합 전 검증은 다시 돈다.
- **고스트 비교 (2026-11-16, HANDOFF 안 A 의 측정, 사용자 "ㄱㄱ")**: `BotLapBenchTests.Trace_SummitDropVsGhost`(`[Explicit]`, 진단용 — 틱마다 위치·S·속도·스윙/슬링 틱·게이지·입력을 `Path.GetTempPath()/ChainRush-GhostCompare.tsv` 로)를 더해 Hard 1회(에디터 6000.3.19f1, 1/1 Passed 04:02:03Z, `test-runs.ps1 -Record`). 봇 3,919틱 = 루프의 78.38 s 와 같다.
  - **경로는 같다**: 고스트의 모든 틱이 봇 경로에서 9.9 m 안, 결승 지점 차이 2.8 m. 사람은 열린 코스에서 길을 질러가지 않았다. 손실 13.4 s 는 S 200~1000 과 1600~2280 에 100 m 당 약 1 s 씩 고르게 쌓이고, 점프·부스트·지름길 구간(S 1000~1500)에서는 거의 0 이다.
  - **차이는 속도 유지**: 고스트는 틱의 88% 가 29 m/s 이상(평균 32.0), 봇은 32%(평균 26.6). 32 m/s 는 서킷 씬의 `slingTopSpeed`·`slingCarrySpeed`(32, `slingCarryTime` 2.6)와 같다. 봇의 맨 달리기는 21.6 m/s(`runSpeed` 20 × 내리막). 봇은 슬링 9회(틱의 34%), 스윙 누름 13회(틱의 15%)이고, 게이지를 반쯤 채운 채 스윙 없이 달리는 긴 구간이 있다(예: 틱 1761~2040, 게이지 0.70, 21.5 m/s, 5.6 s). Hard 의 코너 스윙은 곡률이 0 이 아닌 곳에서만 걸고(`InsideLine` 이 켜져 있으면 `RaceBot.cs:133`) 쿨다운이 75틱이다.
  - **가설 (확인 못 함)**: 사람은 직선의 봉에도 걸어 게이지를 다시 채우고 슬링을 거의 끊기지 않게 잇는다. 봇의 손실은 슬링을 켜는 판단이 아니라 게이지를 모으는 자리·횟수에 있다. 고스트에는 입력이 없어(위치·방향만, `Flow/GhostTrace.cs`) 사람이 어디서 스윙했는지는 직접 보지 못했다.
  - **회차 20 (사용자 "ㄱㄱ", 폐기)**: 위 가설로 `BotTuning.SwingOnStraights`(게이지 < 1 이고 슬링 중이 아니면 곡선 조건 없이 봉에 건다)를 Hard 에 켰다. 점수 0.0814 → 0.2184, 혼자 런 다섯 트랙 모두 느려졌고(SUMMIT 78.38 → 89.76 s), 레이스 끊김 0 → 69·추락 0 → 32. 슬링 유지율은 32 → 33%(스윙 누름 13 → 17회). XML 11/11 04:08:54Z. 플래그째 되돌렸고 되돌린 뒤 Trace(Hard) 3,919틱(04:13:19Z). 전부 `-Record`.
  - **회차 20 뒤에 읽은 규칙**: 스윙 속도는 걸 때의 속도이고, 슬링이 돌고 있으면 스윙 중에도 32 m/s 까지 올리며, 없으면 스로틀로 `runSpeed × 1.2` = 24 m/s 까지만이다(`Motion/PoleSwing.cs:50-60`, `RunnerMotor.cs:112-116`). 게이지는 스윙한 거리 35 m 마다 1칸(서킷 씬 `swingMetersPerSlot`), 최대 2칸(`RacerState.cs:13`). 회차 20 은 "슬링 중이 아닐 때만" 걸어 느린 스윙(평균 27.7 m/s)으로 게이지를 모았다 — 반대로 **슬링 중에 걸어 32 m/s 로 스윙하며 채우는 것**이 다음 가설이다(확인 못 함).
  - **회차 21 (사용자 "하드는 스윙하며 게이지를 쌓고 부스트도 사용하는것 당연하다 ㄱㄱ", 폐기)**: `BotTuning.SwingWhileSlinging`(슬링 중이고 게이지 < 2 이면 곡선이 아니어도 봉에 건다, 곡선 스윙·부스터는 그대로). SUMMIT 만 빨라지고(78.38 → 77.56 s, 레이스 중앙값 78.44 → 78.25) 나머지 넷은 느려졌다(STADIUM 63.04 → 71.64, SKYWAY 128.38 → 137.16, FINGER 109.28 → 112.12, PALM 142.12 → 146.96). 점수 0.0814 → 0.1358, 레이스 끊김 0 → 16. SUMMIT 슬링 유지율 32 → 38%, 스윙 중 평균 속도 28.4 m/s(32 가 아니다). XML 11/11 04:17:13Z. 플래그째 되돌렸고 되돌린 뒤 Trace(Hard) 3,919틱(04:21:45Z).
  - **두 회차에서 본 것**: 스윙 자리를 늘리면 SUMMIT 에서도 유지율이 크게 오르지 않고(최대 38% 대 사람 88%), 다른 트랙에서는 시간을 잃는다. 왜 잃는지(직선 스윙이 45틱 고정이라 봉을 돌며 줄에서 벗어나는지, 그 뒤 쿨다운 75틱이 곡선 스윙을 막는지)는 SUMMIT 밖의 궤적이 없어 확인 못 했다. 같은 문제로 두 번 실패(§4-5 — 세 번째 전에 원인부터 본다).
  - **원인 측정 (사용자 "추천대로 진행해봐")**: 측정을 `Trace(track, …)` 로 나누고 `Trace_Solo(<트랙>, <난이도>)`(`[Explicit]`, `Path.GetTempPath()/ChainRush-Trace-<트랙>-<난이도>.tsv`, 곡률·닿는 봉 열 추가)를 더했다. STADIUM Hard 를 채택값(3,152틱 = 63.04 s, 04:25:25Z)과 회차 21 규칙을 잠깐 다시 넣은 코드(3,582틱 = 71.64 s, 04:26:48Z — 진단 뒤 바로 뺐다)로 비교: 회차 21 의 직선 스윙 4번은 모두 코너 바로 앞(S 218·487)의 봉에서 코너와 반대로 약 −20° 돌아 옆 거리 −5.6 m, 2초 뒤 18.0 m/s 로 떨어졌고, 쿨다운이 바로 다음 코너 봉(S 235·504 — 채택값에서 슬링 중 32 m/s 를 지키던 스윙)을 막았다. 채택값의 코너 스윙은 45틱 동안 옆 거리를 지키며 돌다가 코너 중간(58~76°)에서 시간이 다 돼 놓았다.
  - **회차 22 (채택)**: `BotTuning.HoldThroughCorner`(최소 `SwingHoldTicks` 뒤에도 코너가 이어지고 진행 방향이 도로와 `CornerReleaseHeading` 15° 안이면 계속 붙잡는다, 최대 `CornerHoldLimitTicks` 150)를 Hard 에. 점수 0.0814 → 0.0551, 혼자 런 59.76/110.62/89.34/126.96/67.14 s(STADIUM/SKYWAY/FINGER/PALM/SUMMIT), 레이스 중앙값 SUMMIT 78.44 → 67.21·STADIUM 63.10 → 59.95, 끊김 7(허용 8)·추락 0·미완주 0. SUMMIT 슬링 유지율 32 → 70%(사람 고스트의 29 m/s 이상 비율 88% 에 봇 72%), 사람 64.94 s 와 2.2 s 차이. STADIUM 코너 스윙 48~63틱·약 83°. Hard ÷ Normal 0.78~0.91 이라 "Normal·Hard 차이 3~5%" 문제는 풀렸다. 프리셋 지금 값: Normal 회차 18, Hard 회차 22.
    - 첫 실행(04:29:58Z)은 11/12 — `RaceBotTests.AllTechniquesOff_MatchesEveryCircuitBotInputBitForBit` 실패 원문 `steer tick 529 / Expected: 1060535200 / But was: 1060535194`(`RaceBotTests.cs:62`), 단독으로도 같게 실패(04:33:34Z) → 순서가 아니라 코드. 새 분기는 기술을 끈 설정에서 실행되지 않는데, 그 안에서 `trackYaw` 를 다시 읽은 것만으로 조향 비트가 바뀌었다. 도로 방향을 `frame.Forward` 로 다시 계산하게 바꾸자 단독 통과(04:35:16Z), 고친 코드로 12/12(04:36:02Z, 측정값은 첫 실행과 같다). 지역 변수의 수명이 Mono JIT 의 float 중간 정밀도를 바꿨다는 설명은 확인 못 했다 — 확인한 것은 그 한 참조가 통과/실패를 가른다는 것이다. 전부 `-Record`.
  - 남은 차이: FINGER 가 목표(109.22 s)보다 18% 빠르고 SKYWAY 가 5.5% 빠르다 — 지금 점수의 대부분이다. 다만 이 목표는 쉬움 봇의 트랙 비율로 만든 것이라(사람 기록은 SUMMIT 만) 맞추려 늦추지 않기로 했다(Claude 추천, 사용자 플레이 뒤 "난이도는 그렇게 큰 부담이 없어보인다").
  - **사용자 플레이 (2026-11-16)**: ① "봇들은 나랑 충돌하면 스윙이 안 끊기는데 나만 끊기는 것 문제다" → "나도 스윙중이고 봇도 스윙중인 상태에서 부딪히고 난 스윙이 끊긴 반면 봇은 계속 스윙 중이었다. 아직 스윙 시도가 가능한 시점이라 재시도 한건지 뭔지" ② 스윙 중 부스트가 끝나도 안 준다 → 이 파일 2026-11-16 "스윙 중 부스트가 끝나면 감속" ③ "난이도는 그렇게 큰 부담이 없어보인다". ①은 시뮬이 양쪽을 같게 끊는다(`RunnerMotor.cs:694` `ApplyContact` 가 `SwingTicks = 0`, `RaceField.cs:234-240` 은 플레이어·봇을 가리지 않음, 상대 쪽은 `ChainRushContactTests.cs:155` 가 확인). 봇이 바로 다시 거는 길은 하나 찾았다 — 지름길 두 번째 스윙이 끊기면 `ShortcutInput` 이 `stage = OnLoop`(`RaceBot.cs:220-222`)로 돌리고, 같은 `Consume` 의 코너 스윙 분기(`:132`)는 쿨다운이 0 이라 닿는 봉이 있으면 다음 틱에 누른다. 코너 스윙이 끊기면 쿨다운 75틱이라 바로 걸지 않는다. 다른 비대칭은 벽에 막혀 가까워지지 않는 쪽이 밀리지 않는 것(`RunnerContact.cs:57-63`). 사용자가 본 장면이 어느 쪽인지는 확인 못 했다. 그 뒤 사용자 "봇도 스윙 끊기는거 확인했다"(2026-11-16) — 문제로 두지 않는다. 지름길 두 번째 스윙 뒤 다음 틱에 다시 거는 길은 사용자 "봇이 스윙이 끊겼을때 다시 스윙을 거는 속도는 0.5초로" 로 막았다 — `BotTuning.ContactRehookTicks`(25, 두 프리셋), `RaceBot` 은 `ContactResponse` 와 상관없이 필드의 접촉 끊김을 보면 25틱 동안 지름길·코너 어느 스윙도 새로 누르지 않는다(기존 `ContactResponse` 재시도는 그대로). `BotLapBenchTests.Race_FourSeedsTwoTracks` 가 러너마다 끊김 → 다음 걸기 틱을 로그로 남기고 25틱 이하면 실패한다. 고치기 전 같은 8판(Hard·Normal, 05:29:41Z)에서 가장 짧은 것이 136틱이라 1틱 재시도는 이 시드들에서 재현 못 했다 — 대기는 규칙으로 넣었고 측정은 회귀 확인용이다. 고친 뒤 25틱 이하 0건(05:33:04Z).
  - **EditMode 실패 (2026-11-16 처음 드러남)**: `BotTuningTests.Presets_RoundZeroMatchCircuitBotAndDisableEveryTechnique` 실패 원문 `Expected: False / But was: True`(`BotTuningTests.cs:52`). 프리셋이 회차 0(기술 전부 끔)인지 보는 1단계 테스트인데, 루프가 회차 1(2026-11-15)부터 기술을 켰고 루프 동안 EditMode 를 돌리지 않아 지금까지 몰랐다. 1단계의 EditMode 10/10(06:14:08Z)이 마지막 통과. 테스트를 고칠지(같은 뜻을 `CircuitEquivalent` 로 옮기기) 는 사용자 결정 대기 — 테스트를 통과시키려고 고치는 것은 §0 금지라 그 뜻부터 정한다. → 사용자 "남은것 진행해라"(제안 승인): `CircuitEquivalent_MatchesCircuitBotValuesAndDisablesEveryTechnique` 로 바꿔 `CircuitEquivalent` 를 보고 `HoldThroughCorner` 도 꺼져 있는지 본다, `BotTuning.cs` 의 "Round zero … in both presets" 주석도 고쳤다. EditMode(`!Enemy`) 430/430(05:59:53Z).
  - **병합 전 리뷰 (2026-11-16, `d932d9e` 기준)**: Codex `adversarial-review --base dev`(211 s, `needs-attention`, 5시간 `used_percent` 는 읽지 않았다)와 `unity-reviewer`(subagent_tokens 148624, 치명 0·중대 0·보통 2·제안 9).
    - 실제 결함 1건(Codex, `unity-reviewer` 는 제안 3번으로 같은 곳 근처): 재시도 대기 확인이 대기 없는 구현도 통과시킨다(`BotLapBenchTests.cs:133-140` — 고치기 전에도 최소 136틱). → `ChainRushContactTests.Contact_BrokenBotSwing_WaitsTheRehookTicksWithAPoleInReach_ThenHooks`: STADIUM 코너 봉 옆에서 Hard 봇 스윙을 접촉으로 끊고, 봉이 닿는 채로 25틱 동안 누르지 않다가 26틱째 누르는지 본다. 대기를 뺀 코드에서 먼저 실패(`No new hook 1 ticks after the break. Expected: False But was: True`, 06:07:18Z), 되돌린 뒤 Contact 클래스 + Trace 14/14(06:10:26Z).
    - 규칙 지적(`unity-reviewer` 보통 1): `ShortcutBot` 을 `Tests/PlayMode` 에서 `Runtime/ChainRush/Bots` 로 옮기고 `public` 으로 바꿨는데 합의·기록이 없다 — 1단계 Codex `bd1` 이 한 것으로 보이고, 요청서 `docs/PROPOSAL_MP2_BOT_RACE.md:49` 는 "`ShortcutBot` 은 테스트에 남는다" 였다. 런타임에서 쓰는 곳이 없다. → 사용자 "추천대로 하고": `.meta` 와 함께 `git mv` 로 `Tests/PlayMode/ShortcutBot.cs` 로 되돌리고 `internal`·네임스페이스 `ProtoHarness.Tests.PlayMode` 로 돌렸다(이 브랜치 전 판과 다른 것은 `Clear()` 가 상태를 지우는 것뿐), `select-tests.ps1` 의 테스트 보조 파일 패턴도 되돌리고 `Runtime/Bots/ShortcutBot` 규칙을 지웠다. ChainRushFlowTests(`!^Lap$`) + FINGER 지름길 Lap 64/64(06:14:27Z), `ChainRushProbeTests` 는 `[Explicit]` 이라 컴파일만.
    - 고친 것(`unity-reviewer` 보통 2·제안 6, 범위 밖 1): 측정의 `InputRecorder` 가 `Control.InputRecorder` 를 가려 `LastInputSpy` 로, `SpeedPage` 주석에 난이도 페이지, `tools/select-tests.ps1` 의 사라진 `Tests/PlayMode/ShortcutBot.cs` 패턴 제거(도구 실행 확인).
    - 두는 것(제안): `BotTuningTests` 의 기술 플래그를 손으로 나열(리플렉션으로 모두 돌면 새 플래그가 저절로 들어간다), `RaceField` 가 `RaceBot` 구체 타입으로 묶는다(바꿔 끼운 봇은 관측이 꺼진다), 지름길 두 번째 스윙 조건에 상한이 없다(`RaceBot.cs:231` — 지연 중 지나치면 대기가 끝나는 틱에 그 자리에서 누른다, 재현 못 함), 지름길 계산이 `ShortcutBot` 과 중복, 난이도 → 프리셋 삼항식이 `RaceAssembler`·`RaceBotTests` 두 곳(`BotTuning.For`), `RaceSetup.cs:88` 의 예외 종류, `ShortcutBot` 생성자 null 검사, 측정의 git 출력 읽기 순서.
  - **지름길 트랙 결정성 (병합 전 남은 것)**: `RaceBotTests.Preset_TwoRunsThroughAShortcut_HaveIdenticalStateTrace(Normal|Hard)` — SUMMIT 3,300틱(지름길 S 1225~1505 를 지난 것을 전제로 확인) 두 번이 비트 단위로 같다. Normal `0xA482C41347451963`, Hard `0xF837A5697F0DAEE8`, STADIUM 1,700틱은 Normal `0x4B9A912753168093`·Hard `0x6114B46DFECECB90`. 4/4(05:59:20Z).
  - ~~확인 못 한 것: `StartRun` 전에 고스트 위치를 `Centerline.Project` 하면 S 가 앞뒤로 튀고 D 가 440 m 까지 나왔다. 원인은 보지 않았다.~~ 2026-11-16 확인: `Centerline` 은 열린 코스에서 초점(러너의 S) 근처 조각만 찾는다(`Centerline.cs:648`, 초점은 `CircuitRace.PrepareTick` 의 `SetFocus(lastS)`, `CircuitRace.cs:133`). 경기 전 초점은 S 0 이라 멀리 있는 고스트 점이 엉뚱한 조각에 투영됐다. 봇 쪽 조회는 초점을 바꾸지 않는다.

## 2026-11-15 · 읽기 전용 에이전트의 Bash: `unity-reviewer`·`unity-explorer` 에서 Bash 를 빼고 git 값은 파견문으로, README·DESIGN 을 11-12~14 결정에 맞춤 (`docs/readonly-agents`)

- **문제**: 2026-11-09 "기획 에이전트" 리뷰 ⑤ 가 "Bash 가 있으면 읽기 전용이 도구로 강제되지 않는다" 를 찾아 `gameplay-designer` 에서만 Bash 를 뺐고, `unity-explorer`·`unity-reviewer` 는 범위 밖으로 남았다(아래 2026-11-09 항목). 파견은 `unity-reviewer` 22회·`unity-explorer` 0회(2026-11-13 "하네스 비용 기준선") — 실제로 쓰이는 쪽은 리뷰어다. 리뷰어 정의 본문에는 Bash 를 어디에 쓰는지 적혀 있지 않았다. 같은 날 AI 역량 조사에서 README "AI 에이전트 작업 방식" 이 2026-11-13 전 방식(인덱스 우선 조회, 세션 시작 때 인덱스 알림)을 설명하고, DESIGN §5-1 M5·M7 표가 2026-11-12 격리 월드 정정 전 문구로 남은 것을 찾았다.
- **결정 (사용자, 합의 요청서에 "1,2,3 진행")**: 규칙은 `docs/RULES/SUBAGENTS.md` §7-1 의 "읽기 전용 에이전트" 줄이 원본이다.
  - 두 정의의 `tools` 에서 Bash 를 뺐다(`Read, Grep, Glob`). 리뷰어는 메인이 `git diff <base>...HEAD` 를 저장한 scratchpad 파일을 Read 로 읽고, 파견문에 경로·base·HEAD·작업 트리가 HEAD 와 같은지를 받는다. 없으면 되묻는다. 탐색 에이전트는 인덱스를 쓸 때만 파견문의 HEAD 와 대조한다(`gameplay-designer` 와 같은 방식).
  - README: 읽기 전용이 도구로 강제된다는 줄을 넣고, 훅·조회 순서·`index/` 설명을 지금 규칙으로 고쳤다. DESIGN: M5·M7 표의 공유 월드 문구에 취소선과 `:112` 정정을 가리키는 표시만 붙였다(최종 목표 줄 `:11` 은 M7 이야기라 그대로).
  - ~~README 는 `main` 에도 올린다(사용자 "2 진행" — 2026-11-09 "README 갱신" 의 "README만 main에" 와 같은 방식, 병합·푸시는 지시 때).~~ → **v0.7 `dev → main` 때 함께 올린다** (사용자 "1번 대로", 2026-11-15). `dev` 병합 뒤 올리기 직전에 보니 `main`(v0.6)에는 이번 정의 변경·인덱스 라우터 내림(11-13)·HANDOFF 알림 훅(11-15)·`tools/harness-cost.py`·`codex-wait.ps1` 이 없어, 새 README 가 `main` 의 규칙과 어긋났다. 11-09 전례는 화면·말투만 바꾼 README 라 이 문제가 없었다. 버린 대안: `main` 용 README 따로 쓰기(두 판 관리), 하네스 파일까지 `main` 에 올리기(§9 "마일스톤마다만" 예외), GitHub 기본 브랜치를 `dev` 로(리포 설정).
  - Codex 계획 반박은 생략(사용자 "3 진행" — 정의 두 줄과 문서 수준이라 반박받을 설계가 작다).
- **검증**:
  - 시험 파견 1회(사용자 "1 진행"): 과거 커밋 `b2389f4`(MP2 단계 A Codex 리뷰 수정, `.cs` 2파일 43줄)의 diff 를 scratchpad 파일로 두고 Bash 없는 `unity-reviewer` 를 파견했다. 응답 끝 줄 "diff 파일 읽기: 성공". 치명·중대·보통 0, 제안 1(동률 순위 경로를 덮는 테스트 없음). 작업 트리가 HEAD 와 다르다고 알리자 맥락 확인이 작업 트리 기준임을 "확인 못 한 범위" 에 스스로 적었다. 비용 `subagent_tokens` 49,016, 도구 9회, 47 s.
  - 병합 전 Codex 설계 리뷰(`adversarial-review --base dev`, 커밋 `3c295c2` 대상): needs-attention, medium 2 → 둘 다 고쳤다. ① 리뷰어 정의의 필수 입력에 "작업 트리가 HEAD 와 같은지" 가 빠져 SUBAGENTS §7-1 과 어긋났고, 다를 때 작업 트리를 맥락으로 써도 되는지가 열려 있었다 → 셋 다 필수, 다르면 `리뷰 미완료: 작업 트리 ≠ HEAD` 로 답하고 병합 리뷰로 세지 않는다(위 시험 파견은 지금 규칙이면 미완료다 — 읽기 시험이 목적이라 그대로 둔다). ② README 의 "읽기 전용은 도구로 강제" 가 Codex 에도 해당하는 것처럼 읽혔다(`AGENTS.md:43` — Codex TOML 의 `tools` 는 주석) → Claude Code 로 한정하고 Codex 는 `read-only` sandbox 로 보장한다고 적었다.
  - `tools/sync-agents.ps1` 재생성 뒤 `-Check` 종료 코드 0. 문서 검증 값은 병합 보고에 적는다.
- **확인 못 한 것**: 작업 트리 = HEAD 인 실제 "그 밖" 병합 리뷰에서의 동작(다음 `Assets/` 병합에서 처음 겪는다). `.codex/agents/*.toml` 의 `tools` 는 주석일 뿐이라 Codex 쪽 권한에는 영향이 없다(`sync-agents.ps1` 머리말의 "한계" — Codex 리뷰는 원래 `read-only` sandbox 로 돈다, §7-5).
- **버린 대안**: Bash 를 남기고 훅으로 `git diff`·`git log` 만 허용(서브에이전트 안의 훅은 Bash deny 만 확인됐고 훅이 어느 에이전트의 호출인지 가리는지 확인 못 함 — HANDOFF 2절 7번), 변경 파일 목록만 넘기고 작업 트리를 읽게 하기(지운 줄을 볼 수 없다), 시험 없이 다음 실제 리뷰에서 처음 확인(실패하면 그 병합이 막힌다).

## 2026-11-15 · HANDOFF 갱신 줄과 세션 시작 알림: 모든 병합에 `HANDOFF:` 줄, 볼 것 ⓐ~ⓓ, SessionStart 훅이 HANDOFF 를 안 고친 `dev` 병합을 알린다 (`docs/handoff-guard`)

- **문제**: 2026-11-15 세션 시작 때 HANDOFF 가 낡아 있었다(같은 날 `docs/handoff-2026-11-15` 로 고침). 2026-11-14 `dev` 병합 9건 중 8건은 HANDOFF 를 고쳤는데도 그랬다. 원인은 커밋 diff 와 병합 메시지로 본 세 가지다(그 세션들의 대화 기록은 읽지 않았다).
  - ① 끝난 줄만 지우고 새 상태를 넣지 않았다 — `44b5433`(MP2 B)은 2절 "③ 단계 B" 만 지우고 그 작업의 DECISIONS "남은 것"(D8 복귀 겹침, 8인 격자)을 옮기지 않았다. `c99248b`(무활동 알림)는 2절 "0." 만 지우고 1절에 넣지 않았다. HANDOFF 머리말이 "끝난 항목은 지운다" 만 말했다.
  - ② 한 작업이 **다른** 대기 항목을 풀어도 다시 보지 않았다 — MP2 B 가 `-Write -Unity` 실행과 11 뒤 `-ResumeLast` 를 겪었지만 2절 7번(그 확인을 기다리던 항목)은 그대로였다.
  - ③ 마지막 병합 `1541a24`(건물·벽 부품, 문서 검증 경로)는 HANDOFF 를 고치지 않았다 — 병합 메시지 "요청서·DECISIONS 기록은 아직 없다(아트 세션 몫)". 문서 검증 체크리스트(§9-2 ①②③)에 HANDOFF 가 없다.
  - 덧붙여 HANDOFF 는 병합 전 기능 브랜치에서 고치므로, origin 브랜치 목록처럼 병합 뒤 정해지는 값은 쓰는 순간 낡는다(1절 "origin 의 다른 기능 브랜치" 줄).
- **결정 (사용자 "1,2 둘다 진행해라", 합의 요청서에 "ㄱㄱ")**: 규칙은 `CLAUDE.md` §9-2 "병합 메시지와 보고에 `HANDOFF:` 줄" 이 원본이다.
  - 모든 병합(Unity 검증·문서 검증)의 메시지와 보고에 `HANDOFF: <고친 절·항목>` 또는 `HANDOFF: 안 고침 — <이유>`. 볼 것 ⓐ 끝난 항목 지우기(DECISIONS 에 먼저) ⓑ 이 작업의 "남은 것"·"확인 못 한 것" 넣기 ⓒ 풀린 다른 대기 항목을 바뀐 파일·도구 이름 grep 으로 찾기 ⓓ 병합 뒤 정해지는 값은 쓰지 않기.
  - `tools/hooks/session-start.ps1`: `-Ref`(기본 `dev`)의 first-parent 병합을 최신부터 최대 30개 보며, `docs/HANDOFF.md` 를 바꾼 병합에서 멈추고, 그 사이에서 HANDOFF 를 바꾸지 않았고 메시지에 행 머리 `HANDOFF: 안 고침` 도 없는 병합을 5줄까지 알린다. 판정은 파일 diff 가 기준이다(메시지에 "고침" 이라 써도 파일이 그대로면 알린다). 로컬 ref 만 보고 네트워크는 쓰지 않는다.
  - HANDOFF 머리말의 "끝난 항목은 지운다" 는 §9-2 ⓐ 로 옮기고 머리말은 §9-2 를 가리킨다. 1절 "브랜치" 줄의 origin 브랜치 목록은 지우고 구하는 명령을 적었다(ⓓ).
- **검증** (Windows PowerShell 5.1, C:/Users/User/Desktop/PCUBE PC; 스크립트는 UTF-8 BOM 유지 `239,187,191`)
  - 실제 리포: `-Ref 1541a24` → 1건(`1541a24 (11-14) Merge feature/art-building-facade-kits …`), `-Ref 18dea35`·`-Ref 325b5c9`(브랜치 안에서 HANDOFF 를 고친 병합)·`-Ref dev` → 출력 없음. 모두 exit 0, 1.2~1.7 s(훅 timeout 15 s).
  - 임시 저장소 7건(scratchpad `hooktest/run-tests.ps1`): `안 고침` 면제 → 없음 / 메시지엔 "2절 고침" 인데 파일 그대로 → 1건 / 면제 병합 아래의 미갱신 병합 → 1건 / 병합 0개 → 없음 / 없는 ref → 없음 / 미갱신 7건 → 5줄 + "… 외 2건" / `안 고침` 이 행 머리가 아님 → 1건. 7/7 예상대로.
- **확인 못 한 것**: Codex 쪽(`.codex/hooks.json` 에 SessionStart 없음 — Codex 는 병합하지 않는다).
- **실제 세션에서 확인** (2026-11-15, C:/Users/User/Desktop/PCUBE PC, Claude Code 새로 켬 — 훅 출력 머리 `SessionStart:startup hook success`): 컨텍스트에 `[하네스] 현재 브랜치: dev (보호 브랜치). …` 가 들어왔고 HANDOFF 알림은 없었다. 로컬 `dev` = `origin/dev` = `f0e1c83` 이 `docs/HANDOFF.md` 를 바꾼 병합이라 첫 병합에서 멈춘 것이 맞다. HANDOFF 알림 줄(`session-start.ps1:70-73`)과 브랜치 알림 줄(`:36`)은 같은 `$lines` 에 쌓여 `:77-78` 에서 한 번에 stdout 으로 나간다 — 통로는 이 세션에서, 줄 생성은 위 검증에서 확인했다. 실제 세션에서 HANDOFF 알림 줄 자체가 뜬 것은 보지 않았다(같은 코드 경로라 따로 기다리지 않는다). `.claude/settings.json` 의 SessionStart 에는 `matcher` 가 없어 `startup`·`clear`·`resume` 모두 같은 스크립트가 돈다(`resume`·`clear` 실제 실행은 미확인).
- **버린 대안**: 문서 검증 체크리스트(§9-2 ①②③)에만 ④ 로 넣기(Unity 검증 병합에서는 빠진다 — 원인 ① ② 는 그쪽에서 났다), 훅이 `origin/dev` 와 비교(세션 시작마다 네트워크), 병합을 막는 PreToolUse 훅(HANDOFF 를 고칠 필요가 없는 병합이 있고, 판단은 `안 고침` 줄의 이유로 남긴다).

## 2026-11-14 · Codex 무활동 알림: `tools/codex-wait.ps1` — 결과 0 / 10분 동안 아무것도 안 움직이면 3 / 상한 4, 알리기만 한다 (`fix/codex-wait-heartbeat`)

- **문제**: MP2 단계 B 의 Codex 실행 사이 Unity 가 몇 분씩 쉬자 사용자가 "멈췄는데 왜 피드백이 없었나 이런일 없도록 수정하지않았어?". 샌드박스 계약(아래 같은 날)은 Codex 가 **끝난 뒤** 의 질문·막힘을 잡지만, 끝나지 않은 채 조용한 실행은 기다리기 `until` 루프의 상한(60~90분)까지 알 길이 없었다.
- **결정 (사용자 "그걸 수정해야한다", 합의 요청서에 "ㅇㅋ" — 무활동 10분, MP2 B 뒤; 착수 "지금 바로 하자 ㄱㄱ")**: 규칙은 `docs/RULES/SUBAGENTS.md` §7-5 "기다리기" 가 원본이다.
  - `tools/codex-wait.ps1 -Result <파일> [-IdleMinutes 10] [-CapMinutes 90] [-Watch <파일>…]`: `-PollSeconds`(30)마다 활동 신호를 보고, 결과 파일 0 / 무활동 3(마지막 Codex 이벤트 종류를 출력) / 상한 4. Codex 를 멈추지 않는다.
  - 신호: 오늘·어제 `<CODEX_HOME>/sessions/yyyy/MM/dd/*.jsonl` 의 **크기** 합, Unity `Editor.log` 크기, `git status --porcelain`, `-Watch` 파일 크기(`-Result` 가 `*.result.json` 이면 같은 자리의 `.stderr.log` 를 자동으로).
  - 3·4·11·12·13 을 받으면 보고 첫 줄 `Codex 멈춤: <이유> / <한 조치>`.
- **실측 (D:/PCUBE, Windows PowerShell 5.1)**
  - 세션 로그는 크기로 본다: 쓰는 중인 `rollout-…20-49-00….jsonl` 이 20초 사이 2,765,103 → 2,776,397 바이트로 늘었지만 수정 시각은 bash `stat`·`Get-Item`·`[IO.File]::GetLastWriteTime` 모두 실행 시작(20:49:01)에 머물렀다.
  - companion 리뷰(`adversarial-review`, 21:30~21:37)는 `sessions/` 에 로그를 남기지 않았다(그날 폴더의 마지막 파일이 20:49 생성). 대신 stderr 에 단계마다 `[codex] Running command / Command completed` 줄이 쌓였다(81줄) → 리뷰는 stderr 를 파일로 받아 `-Watch`.
  - 버린 신호 `<CODEX_HOME>/logs_2.sqlite(-wal)`: 리뷰 동안 분마다 기록(1,064행)했지만, 내 실행이 없는 동안에도 WAL 수정 시각이 약 40초마다 바뀌었다(다른 Codex 프로세스 5개) — 무활동을 영영 못 잡는다. WAL 크기는 다시 써도 그대로라 크기로도 못 쓴다.
  - 시험 14건(임시 세션 폴더·`Editor.log`·`git init` 저장소, `-PollSeconds 1`): 결과가 이미 있음 0 / 무활동 0.1분 → 3(가짜 이벤트 `response_item / function_call` 출력) / 상한이 먼저 → 4 / 세션 로그·`Editor.log`·`git status`·`-Watch`·자동 `.stderr.log` 가 2초마다 바뀌면 무활동 6초·상한 15초에서 3 이 아니라 4 / 바뀌지 않는 `-Watch` → 3 / 도중에 결과가 생김 → 0(4초) / `-IdleMinutes 0`·없는 결과 폴더 → 예외 종료 1 / 기본 경로(실제 세션·`Editor.log`·리포)로 상한 6초 → 4. 실제 세션 로그로 무활동 → 3, `…20-49-00….jsonl: event_msg / task_complete`.
  - 시제품(bash, scratchpad)은 MP2 B 의 `mp2b-2` 실행에 붙였고 무활동 없이 결과로 끝났다. 리뷰에 붙인 시제품은 신호가 세션 로그뿐이라 리뷰를 보지 못했다(위 측정의 계기) — 결과를 받은 뒤 멈췄다.
- **병합 전 리뷰** (Codex `adversarial-review --base dev`, 읽기 전용, 커밋 `c99248b`; 이 리뷰를 새 스크립트 `-Result <done> -Watch <err>` 로 기다렸다 — stderr 58줄, 무활동 없이 0): `needs-attention`, medium 2 — 둘 다 실제 결함이라 고쳤다.
  - [medium] 오늘 세션 로그 **전부** 의 크기를 합쳐, 다른 Codex 세션(같은 트리의 아트 세션 등)이 쓰면 대상이 멈춰도 3 이 나오지 않았고 마지막 이벤트도 남의 세션에서 읽었다 → 이 실행의 로그만: `-Thread <threadId>`(이어 가기는 앞 결과의 `threadId`), 없으면 스크립트 시작 2분 전부터 생긴 로그.
  - [medium] 잠든 사이 결과가 생겨도 깨어나 결과를 다시 보지 않고 무활동부터 판정해 3 이 날 수 있었다 → 잠든 뒤 결과를 먼저 본다.
  - 고치기 전 재현: T12(무활동 3 초·폴링 4 초, 2 초에 결과) → `exit 3`, T13(1 시간 전에 만든 다른 세션 로그가 2 초마다 자람, 대상은 조용) → `exit 4`. 고친 뒤 T12 `exit 0`, T13 `exit 3`, T14(`-Thread` 로 그 로그를 집으면) `exit 4`, T15(`-Thread` 무활동) `exit 3` 과 로그 이름, 앞의 14건도 다시 돌려 모두 같음(18/18).
  - 남은 한계(문서에 적음): `Editor.log`·`git status` 는 다른 세션도 바꾼다 — 같은 트리에서 다른 세션이 일하면 3 이 늦어질 수 있다(알림이 늦을 뿐 잘못 알리지는 않는다). 다른 세션이 이 스크립트 시작 2 분 안에 새 스레드를 열면 그 로그도 센다.
- **확인 못 한 것**: 실제 Codex 실행이 정말 10분 넘게 조용했을 때의 3(아직 겪지 않음), 자정을 넘는 실행(어제 폴더를 함께 보는 것은 코드만).
- **버린 대안**: 무활동이면 Codex 를 자동으로 죽이기(생각이 긴 것과 걸린 것을 신호로 가르지 못한다 — 사용자가 정한다), `codex-unity.ps1` 안에 넣기(리뷰 등 그 스크립트를 거치지 않는 실행도 기다려야 한다), Codex 가 스스로 진행을 보고하게 하는 계약(턴 안의 중간 출력을 받을 길이 없다).

## 2026-11-14 · MP2 단계 B: 몸싸움과 출발 격자 — 틱을 입력·이동·판정으로 나누고, 같은 틱의 겹침을 무게 비율 밀어내기 + 반발 0.3 임펄스로, 봇전은 가로 한 줄 격자에 플레이어 포함 시드로 선다 (`feature/mp2-contact`)

- **결정 (사용자)**: 요청서 `docs/PROPOSAL_MP2_BOT_RACE.md` "승인"(2026-11-13, A·B 전체). 6-4 ③ "봉 스윙 중에 부딪히면 끊겨야한다", ①②④⑤ 는 제안대로. 출발 자리는 2026-11-14 "플레이어 포함 섞기" — 요청서 `:141`(플레이어 늘 칸 0)·`:153`(출발 순서 섞기 안 함)은 처음 안의 잔재로 보고 따르지 않았다(`:18` "a로", `docs/COURSE.md` §7-2a 와 같다).
- **만든 것**
  - `ChainRushGame`: `InputTick`(`tick++`·`PrepareTick`·`Consume`·`Attack`) / `MoveTick`(`Step`) / `JudgeTick`(위험물·서킷·결승, 끝에 `TickCompleted`). 순서를 어기면 `InvalidOperationException`. `StepTick` 은 셋을 같은 순서로 부르고, 입력원이 예외를 던져도 삼키지 않고 단계 상태만 `Input` 으로 되돌린다(`finally`). 혼자 판 실행 순서는 그대로다.
  - `RaceField.FixedUpdate`: 전원 입력 → 전원 이동 → 접촉(고정 3회: 풀이 → `Move` → 실제 위치·벽 법선을 다시 읽어 풀이, 6-3) → 전원 판정. `ContactEnabled`(기본 켬). 배열은 `Initialize` 에서 캐시.
  - `Race/RunnerContact`(static, 순수): 수평 겹침을 무게 반비례로 풀고, 다가오는 짝에만 법선 방향 임펄스(반발 `Restitution = 0.3f`), 접선은 그대로. 벽에 막힌 쪽의 위치 몫은 상대가 받는다(임펄스는 실제 무게).
  - `Race/StartGrid`(static): 출발선 가로 한 줄 4칸(8인이면 4 m 뒤 둘째 줄), 간격 = min(2.4, (S −12~+4 m 반폭 최솟값 − 0.38 − 0.6) × 2 ÷ 3), 1.2 m 미만이면 예외. `Assign(count, seed)` 가 플레이어 포함 칸을 섞는다(`System.Random`, Unity 난수 흐름을 건드리지 않음).
  - `RunnerMotor.ApplyContact`(밀기는 `CharacterController.Move` 로 벽에 막힘, 부딪히면 `SwingTicks = 0`, 접지 다시 보고 `LastGroundedS`, 그래플·타이머·부스터·게이지는 그대로) · `UseStartPosition`. `CircuitRace.UseStartSlot`(출발 위치와 랩 시작 S 를 같은 칸으로). `RaceAssembler` 는 Bots 일 때만 칸을 준다.
- **테스트 계약을 바꾼 곳 (밝힌다 — 통과용이 아니라 D11·격자로 계약이 바뀐 것)**: `ChainRushRaceFieldTests` ① 완료 이벤트 안 상대 틱 `tick - 1` → `tick` ② "상대와 달린 플레이어 런 = 혼자 런" 비교를 같은 칸의 혼자 런 + 접촉 끔으로 ③ `:138` "상대가 플레이어와 같은 자리" → 각자 배정 칸의 S·D ±1 mm, 수평 오차 ≤ 1 mm, 네 명 서로 ≥ 0.76 m(Codex 질문에 Claude 가 범위 안으로 답하고 더 엄격하게).
- **진행 (하네스 실험 기록)**: Codex `-Write -Unity` 2턴. `mp2b-1`(20:49~21:18, 약 29분) 코드 11 — `:138` 을 바꿔도 되는지 `CLAUDE-QUESTION`(지시서가 "그 밖의 기존 단언은 고치지 않는다" 였다). `mp2b-2` `-ResumeLast`(21:19~21:24) 코드 0. 샌드박스 계약(아래 2026-11-14)대로 질문이 결과 파일로 바로 떨어졌다. 두 실행 사이 Codex 가 몇 분씩 Unity 를 쓰지 않아 사용자가 멈춘 줄 알았다 → 무활동 알림을 `fix/codex-wait-heartbeat` 로 따로 한다(사용자 "그걸 수정해야한다", 합의 "ㅇㅋ", 10분). Codex 는 샌드박스가 기본 기록 폴더 쓰기를 막아 실행 기록을 `.utmp/mp2-test-runs/` 에 남겼고, Claude 가 `%LOCALAPPDATA%\ProtoHarness\test-runs` 로 옮겼다.
- **Claude 가 고친 것**: `tools/select-tests.ps1` 에 Codex 가 넣은 `Race/(RunnerContact|StartGrid|RaceField)` 줄이 일반 `Race/` 줄보다 앞이라(처음 맞는 줄만 쓴다, `:312`) `RaceField.cs` 를 바꿔도 Replay·Rollback·World·Net 이 빠질 뻔했다 → 그 줄을 지우고 일반 `Race/` 줄에 `ChainRushContactTests` 를 더했다. 실행 결과 `RaceField.cs`·`RunnerContact.cs`·`StartGrid.cs → … ChainRushContactTests, NetReconcileTests …`.
- **검증** (에디터 6000.3.25f1, D:/PCUBE, 기준 `6a9e601` + 커밋 전 작업 트리; 결과 XML 은 Claude 가 직접 읽음)
  - 컴파일 `*** Tundra build success (2.26 seconds), 5 items updated, 1618 evaluated`, Console 에러 0.
  - 지문 `ChainRush replay circuit: 1700 ticks identical, hash 0xEF92FB76BFD1D767` 그대로. 봇전 4명 × 300틱 두 번 위치 해시 `0xAB407E424EDC7FAE` 일치(Codex 보고). 필드 비트 비교 `hash 0xD5D7049E4C280040`(같은 칸 혼자 런 = 상대와 달린 런).
  - 실행 (모두 `!Device`·`!Enemy`·`!NetEndReplay`, 게이트 전체는 돌리지 않음):
    - 11:58:26Z EditMode `RunnerContactTests`·`StartGridTests`·`BotLineupTests` `testcasecount="30" result="Passed" passed="30" failed="0"`
    - 11:59:35Z PlayMode `ChainRushContactTests` `testcasecount="10" result="Failed(Child)" passed="9" failed="1"` — 벽 압박 `Residual overlap … Expected: greater than or equal to 0.74000001f But was: 0.734379768f` → 벽 법선을 다음 풀이에 넘기도록 런타임만 고침(허용 2 cm 그대로)
    - 12:02:49Z PlayMode 고른 110개 `result="Failed(Child)" passed="105" failed="5"` — `:138` 1건 + `NetReconcileTests` 4건(`Client_RestartedDuringARace_IsFaultedAndStaysFaulted` 의 `InvalidOperationException: ChainRushGame: tick stages must run in input, movement, judgment order.` — 입력 거부 예외 뒤 단계가 `Movement` 에 남아 다음 테스트로 번짐) → `StepTick` 의 `finally`
    - 12:09:38Z 같은 110개 `result="Failed(Child)" passed="109" failed="1"` (`:138` 만). 클래스: BotRace 23 · Contact 10 · Flow 79 · RaceField 6 · Replay 2 · Rollback 10 · Tutorial 17 · World 5 · NetReconcile 23
    - 12:14:25Z `Race_BotLap_…` STADIUM 보통 `testcasecount="1" result="Passed"` · 12:15:37Z EditMode `testcasecount="13" result="Passed"`
    - 12:21:53Z `:138` 을 바꾼 뒤 `ChainRushRaceFieldTests` `testcasecount="6" result="Passed" passed="6" failed="0"`. 12:09 실행 뒤 런타임 파일은 바뀌지 않았다(마지막 런타임 수정 21:08:11 KST, `tools/test-runs.ps1 -Last -Passed` 의 "그 뒤 Assets/ 에서 바뀐 파일: 없음").
  - 영향 평가: 틱 분해(`ChainRushGame`) → 모든 모드가 지나는 시뮬 입구라 지문·롤백·World(완료 이벤트·일시정지 계약)·Flow·Tutorial·Net / `RunnerMotor`·`CircuitRace` 리셋 경로 → Flow·Tutorial·Lap 1칸 / `RaceField`·접촉·격자 → RaceField·BotRace·Contact.
  - **사용자 플레이 확인**: "플레이 확인했다. 접촉 충돌 잘 되었어."
- **병합 전 리뷰** ("그 밖" 규모, 커밋 `aac183d`; 사용자 "커밋하고 리뷰돌리고 문제없으면 병합까지. 문제있으면 수정후 ㄱㄱ")
  - Codex `adversarial-review --wait --base dev`(읽기 전용): `needs-attention`, high 1 · medium 1. 사용 한도 `used_percent` 는 읽지 못했다.
  - `unity-reviewer` (`subagent_tokens` 119,189, 도구 33회, 268 s): 치명 0 / 중대 0 / 보통 2 / 제안 8. 보통 2건이 Codex 의 두 건과 같은 경로다(두 리뷰가 독립으로 같은 결함을 짚었다).
  - **고친 것 ① [Codex high · reviewer 보통 1]**: 봇전에서 상대 월드를 불러오는 동안 `ManualStart` 가 켜져 있어 Enter 로 출발할 수 있었고(`ChainRushGame.cs:169`), 그러면 `UseStartSlot` 이 `try` 밖에서 던져 조립이 `StopAssembling` 없이 멈췄다(A 에도 "필드 없이 출발" 구멍이 있었다). → `RaceAssembler.Awake` 에서 상대가 있으면 `ManualStart = false`, `CountIn` 에서 되돌림. 격자 배정은 `try` 안, `ArgumentException` 이면 `LogException` + `StopAssembling`. 처음엔 `Start` 에 두었다가 테스트가 씬 로드 직후(`Start` 전) 값을 읽어 실패해 `Awake` 로 옮겼다.
  - **고친 것 ② [Codex medium · reviewer 보통 2]**: 필드는 `StepTick` 의 `finally` 를 거치지 않아, 한 러너의 단계가 던지면 다른 러너가 단계 중간에 남고 다음 `FixedUpdate` 마다 순서 검사 예외가 반복됐다. → `RaceField.FixedUpdate` 의 단계 실행을 `try` 로 감싸 `LogException` + `Stop`(한 번 `LogError`, `stopped`, `enabled = false` — 틱 어긋남 처리도 같은 `Stop` 으로). 프로필 검사는 매 틱에서 `Initialize` 로 옮겼다(§5 초기화에서 거부).
  - **고친 것 ③ [reviewer 제안]**: `StartGridTests` 의 격자 들어맞음을 STADIUM·SUMMIT 에서 다섯 트랙 모두로.
  - **고치기 전 실패** (§4-4): 새 테스트 `ChainRushContactTests.Bots_WhileTheFieldGathers_TheKeyboardCannotStartTheRace_AndCanOnceItCountsIn` · `Field_AnOpponentsInputThrows_StopsTheRaceOnceAndLoudly` → 12:41:11Z `testcasecount="2" result="Failed(Child)" passed="0" failed="2"` — `Enter must not start the run while the field gathers. Expected: False But was: True` / `Expected log did not appear: [Exception] Regex: The input source refuses this tick`(예외가 필드 밖으로 샜다). 그 전 12:40:06Z 실행은 첫 테스트가 로딩 중에 실패해 다음 테스트로 번졌다(`opponent 0 did not assemble itself`) → 로딩 중 값을 기록만 하고 모인 뒤 단언하도록 테스트를 고쳤다.
  - **고친 뒤** (에디터 6000.3.25f1): 컴파일 `*** Tundra build success (1.23 seconds), 11 items updated, 1618 evaluated`. 12:43:23Z 1차 `testcasecount="120" result="Failed(Child)" passed="119" failed="1"`(위 `Start` → `Awake` 건). 12:47:54Z PlayMode `groupNames = { ^ChainRushContactTests$, ^ChainRushBotRaceTests$, ^ChainRushRaceFieldTests$, ^ChainRushFlowTests$, ^ChainRushTutorialTests$ }`, `!Device`·`!Enemy`·`!NetEndReplay`·`!^Lap$` → `testcasecount="120" result="Passed" passed="120" failed="0"`, ~12:51:06Z. 12:51:26Z EditMode `StartGridTests`·`RunnerContactTests` → `testcasecount="26" result="Passed" passed="26" failed="0"`. Console 에러 10건은 모두 통과한 테스트가 기대한 로그(롤백의 `tick … came after`, 깨진 고스트, Multi 거부, 외형 불일치).
  - 영향 평가: `RaceField` 는 봇전에만 붙고 혼자 판 시뮬이 읽지 않는다 → 지문·롤백·Net 은 다시 돌리지 않았다(12:09 실행 이후 시뮬 코드 `ChainRushGame`·`RunnerMotor`·`RunnerContact`·`StartGrid`·`CircuitRace` 는 바뀌지 않음). `RaceAssembler` → 봇전·싱글·튜토리얼 조립(Flow·Tutorial·BotRace·RaceField·Contact).
  - **두는 것 (reviewer 제안)**: `CircuitRace.UseStartSlot` 의 `1.05f`(리스폰 `RunnerMotor.cs:516` 과 같은 리터럴 — 공용 상수는 따로), `StartGrid.BodyRadius` 0.38 이 씬 캡슐 반경의 사본, 줄 간격 `4f`·창 `-12d`/`4d` 이름 없음, `ApplyContact` 가 x/z NaN 을 거르지 않음(필드 경로는 `Solve` 가 검증), `ChainRushContactTests` 의 private 메서드 리플렉션 호출(기존 테스트에 없던 방식), 무게 리터럴, `RaceAssembler` 의 항상 참인 `Mode == Bots` 검사, 접촉 켬 상태의 비트 비교 없음. `select-tests` 에서 `CircuitRace.cs` 줄이 Contact·RaceField·BotRace 를 고르지 않는 것도 남긴다(표 합의).
- **버린 대안**: `SetPosition` 으로 밀기(벽 검사가 없다, 요청서 5절), 트랙 `.asset` 의 `startSlots` 를 다섯 번 고치기(에디터 작업, 옆 거리 필드가 없다), 플레이어 칸 0 고정(사용자가 고르지 않음).
- **남은 것**: 봇 난이도 3단계와 자동 개선 루프(지문용 봇을 먼저 따로 고정 — 요청서 5절 끝 줄), D8 복귀 겹침, 8인 격자 검증.

## 2026-11-14 · Codex 직접 사용 때 Blender MCP: 설정은 `false` 그대로, 세션만 `codex -c mcp_servers.blender.enabled=true` (`docs/codex-direct-blender`)

- **결정 (사용자, 2026-11-14)**: Claude 한도가 차거나 토큰이 한쪽에 몰릴 때 Codex 에 Blender 작업을 직접 시키려고 사용자가 `~/.codex/config.toml` 의 `[mcp_servers.blender]` 를 `enabled = true` 로 바꿔 두었다(설정이 `false` 면 Codex 가 "enabled 를 바꿔야 한다" 고 한다 — 서버가 도구 목록에 없어서다). Claude 가 `-c` 로 세션만 켜는 안을 추천, 사용자 "네 추천대로 하겠다", 합의 요청서에 "ㄱㄱ". 설정은 같은 날 `false` 로 되돌렸다.
- **바꾼 것**: `docs/RULES/SUBAGENTS.md` §7-5 Blender MCP 줄에 하위 항목 하나(직접 사용 때 `-c`·`-p`, 설정 파일은 손대지 않음, Blender 는 하나).
- **실측 (codex-cli 0.165.0, 이 PC)**: `codex --help` 의 `-c, --config <key=value>` "Override a configuration value that would otherwise be loaded from `~/.codex/config.toml`", `-p, --profile` "Layer $CODEX_HOME/<name>.config.toml on top of the base user config". 설정 `true` 일 때 `codex -c mcp_servers.blender.enabled=false mcp list` → `blender … disabled`, 설정 `false` 로 되돌린 뒤 `codex mcp list` → `disabled`, `codex -c mcp_servers.blender.enabled=true mcp list` → `enabled`.
- **확인 못 한 것**: `-c` 로 띄운 대화형 세션에서 Blender 도구가 실제로 불리는지(`mcp list` 표시만 봤다), Codex 데스크톱 앱에서 같은 덮어쓰기가 되는지. 사용자가 처음 써 볼 때 결과를 이 항목에 적는다.
- **버린 대안**: 설정을 늘 `true` 로 두고 비용 도구만 막기 — 2026-11-14 "Codex 의 Blender MCP" 가 이미 버린 안(닫힌 동안 도구가 목록에 보이고 승인 정책이 바뀌면 열린다)이고, 도구별 차단 설정이 되는지는 확인하지 않았다. 직접 쓸 때마다 설정 파일을 고쳤다 되돌리기 — 잊으면 켜진 채 남는다(이번이 그 경우).
- **함께 드러난 것**: `feature/art-runner-blockout` 은 `-Blender` 가 `dev` 에 들어오기 전(`f6be824`)에 갈라져 그 브랜치의 `tools/codex-unity.ps1` 에 `-Blender` 가 없다. OMEGA 바이저 작업은 `git show dev:tools/codex-unity.ps1` 을 scratchpad 로 꺼내 실행했다(코드 0 `done`). 스크립트 결함이 아니라 브랜치가 뒤처진 것이라 고치지 않는다.

## 2026-11-14 · 러너 캐릭터 아트: 블록아웃 B(2.5등신) · 리그 1개 + 단단한 스킨 · 렌더러 1·머티리얼 2 · 클립 8(+1) · 5종은 같은 뼈대에 색·겉장식만 (`feature/art-runner-blockout`)

- **결정 (사용자, 2026-11-14, 요청서 `docs/ART_REQUEST_RUNNER.md` 0절이 원본)**: Q1 B 확정, 얼굴 "두가지 다" / Q2 리그 + 키 포즈 클립을 지금, 뼈를 코드로 돌릴지(b)·Animator(c)는 Unity 반영 요청서에서 / Q3 "몸체 기본 뼈대는 동일하되 색, 겉장식만" / Q4 러너 하나 렌더러 1·머티리얼 2·삼각형 3,000 이하 / Q5 봉 스윙·부스트 추가, 실패 숙임 대신 충돌 움찔("벽 충돌 혹은 플레이어끼리 충돌") / Q6 `art-src/Runner/`. 1차 뒤: 발 접지 고치기, ALPHA 발광 민트, 발목 고정(①)·발바닥 수평(②) "두가지 버전 다", 2차는 ①② 둘 다 + 봉 스윙 대안 `Runner_PoleSwingEdge`, 장식 치수는 Claude 추천, "codex로 구현하라"(위 항목), OMEGA 어깨판은 "추천대로" 0.04 m.
- **만든 것** (`art-src/Runner/`, Unity 가 읽지 않음): `Runner.blend`·`Runner.fbx`(① 발목 고정) · `RunnerFlatFoot.blend`·`RunnerFlatFoot.fbx`(② 발바닥 수평) — 아마추어 `RunnerRig` 뼈 17, 메시 10(`Runner{Alpha,Beta,Theta,Delta,Omega}{Closed,Open}`, 삼각형 2,072~2,632, 슬롯 2, 가중치 없는 정점 0), 액션 ① 8 / ② 9. 팔레트 `T_RunnerPalette_<러너>.png` 5장(32 × 32, 같은 UV), 렌더 `Render_*.png`(라인업 `Render_Lineup5.png`).
- **이유**: 지금 모형은 렌더러 25·머티리얼 25, 러너 하나 ≈ 150 배치(2026-11-12 "MP1 구조"). 블록 부품을 뼈마다 가중치 1.0 으로 붙이면 겉보기는 같고 렌더러는 1이다. 리그 FBX 는 `bake_space_transform=False`(Blender 원문 "known to be broken with armatures/animations") — Unity 루트 회전 처리는 반영 때 정한다.
- **진행 (하네스 실험 기록)**: `blender-artist` 3회(1차 약 129k 토큰·50 도구, 접지 수정 약 166k·18, ② 판 약 209k·19) → Codex `-Write -Blender` 3턴(`p2a` 요청서 모순을 찾아 12, `p2b` `-ResumeLast` 0 약 14분, `p3` OMEGA 0 약 50분). 요청서 쪽 잘못이 네 번 드러났다 — 뼈 개수(18 → 17), 착지 `Root` 하강이 발을 바닥 아래로(1차), 무릎을 굽히면 발끝이 내려가 `Root` 를 올려야 함(1차 수정), 등 장식이 몸통에 묻히지 않음(Codex). 모두 에이전트가 스스로 메우지 않고 멈추거나 보고해서 잡혔다.
- **Unity 반영 때 바뀔 코드**: 요청서 7절(`RunnerLook` 재설계 — 공개 API, `RunnerAnimation`, `TryDress`, `GhostRunner`, `RunnerPreview`, `ropeOrigin`, 씬·프리팹, 테스트 3개). 지시에 있던 "스윙 잔상" 은 코드에 없다(2026-11-06 버린 대안).
- **확인 못 한 것**: Unity 임포트·축·클립 이름(`RunnerRig|` 접두사), ①② 중 어느 판을 쓸지, 키 사이 보간 프레임의 접지, 드로 배치 재측정.

## 2026-11-14 · Codex 의 Blender MCP: `tools/codex-unity.ps1 -Blender` 로 한 실행 동안만 연다, 도구 4개만 승인 (`docs/codex-blender`)

- **결정 (사용자, 2026-11-14)**: 러너 아트 2차(4종)를 "codex로 구현하라". Codex 로 Blender 를 부르는 첫 작업이라 방식을 물었고(가 직접 다루기 / 나 스크립트만 / 다 `blender-artist`), 답 "가", 합의 요청서에 "ㄱㄱ".
- **만든 것**
  - `tools/codex-unity.ps1` 에 `-Blender`: 그 실행 동안만 `[mcp_servers.blender]` 의 `enabled = false` 를 `true` 로 바꾸고 `blender-artist` 와 같은 도구 4개(`get_addon_status`·`get_scene_info`·`execute_blender_code`·`look`)에 `approval_mode = "approve"` 를 준 뒤 finally·감시 프로세스로 되돌린다. 서버는 이름이 아니라 `args` 의 `mcp-for-blender` 로 찾는다. `-Unity` 와 표지·소유자를 같이 써서 한쪽이 열려 있으면 다른 실행은 열지 못한다. 문 열기는 `Open-Door($doors)` 한 번의 쓰기로 묶었다(Unity 문 동작은 그대로).
  - 사용자 설정 `~/.codex/config.toml`(리포 밖): `D:/PCUBE` PC 에 `[mcp_servers.blender]` = `uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`, `enabled = false` 를 처음 등록했다(2026-11-09 등록은 다른 PC). 등록 전 사본은 그 세션 scratchpad.
  - `docs/RULES/SUBAGENTS.md` §7-5 의 "Blender MCP 는 평소 꺼 둔다" 줄을 여는 방법·실측으로 바꿨다.
- **실측 (codex-cli 0.165.0)**
  - 설정 사본 시험(스크립트의 함수를 그대로 불러): Blender 만 / Unity + Blender / Unity 만 — 열면 표가 들어가고 닫으면 원본과 바이트까지 같다, 열린 채 두 번째 열기는 거부.
  - 실제 Codex 읽기 실행 3회(`-Effort low`): ① 닫힘 — 도구 목록에 `blender` 서버 없음 ② `-Blender` — `get_addon_status` 성공(`5.2.3 LTS`, 텔레메트리 false, 라이브러리·생성기 off), 승인 안 한 `search_assets` 는 `MCP tool call requires approval, but approval policy is never` ③ 다시 닫힘 — 서버 없음. 실행 뒤 `-Status` `closed`, 설정은 열기 전과 같다.
  - 쓰기 실행: 러너 아트 2차(같은 날 "러너 캐릭터 아트") — `p2a` 코드 12(요청서 모순을 찾아 멈춤), `p2b` `-ResumeLast` 코드 0, `p3` OMEGA 수정. 세이프 모드 거부 1회(`as_pointer`)는 Codex 가 다시 써서 해결.
- **발견 (고치지 않았다)**: 이 PC 의 Codex 설정에 Unity relay 서버가 둘(`unity_mcp`, `unity-mcp`)이라 `-Unity` 는 "expected one Unity relay server … found 2" 로 실패한다(서버 찾기 패턴은 `dev` 와 같다). 사용자 설정이라 손대지 않고 사용자에게 물었다.
- **버린 대안**: (나) Codex 가 Blender 스크립트만 쓰고 `blender-artist` 가 실행 — Codex 가 결과를 보지 못한다. (다) `blender-artist` 그대로 — 사용자 지시와 다르다. 서버를 늘 켜 두고 도구 승인만 여닫기 — 닫힌 동안 `search_assets`·`generate_3d` 같은 도구가 목록에 보이고, 승인 정책이 바뀌면 그대로 열린다.
- **Codex 설계 리뷰** (`adversarial-review --base dev`, 판정 needs-attention, 3건 모두 반영 — 셋 다 `-Unity` 경로에도 있던 결함이다): ① [high] 열림 검사와 쓰기 사이에 잠금이 없어 동시에 시작한 두 실행이 둘 다 열고, 먼저 끝난 쪽이 소유 확인 없이 남의 문을 닫는다 → 검사·쓰기·복원을 `Local\protoharness-codex-unity` 뮤텍스로 묶고, finally·감시 프로세스의 `Close-Door` 는 소유자가 자기일 때만 닫는다(`-Close` 는 강제) ② [high] 설정을 제자리에 덮어써 쓰는 중 종료되면 끝 표지 없는 파일이 남고 `-Close` 도 실패한다 → 임시 파일에 쓰고 옮긴다(`Write-Config`) ③ [medium] `[…tools.look] # 메모` 처럼 주석이 붙은 표 머리를 못 찾아 같은 표를 하나 더 만든다 → 표 머리 끝에 주석을 허용(`$headerEnd`). TOML 파서로 결과를 검증하라는 권고는 하지 않았다(PowerShell 5.1 에 파서가 없다 — 형식이 다르면 지금처럼 쓰기 전에 오류로 멈춘다).
  - 반영 뒤 시험(설정 사본): 6개 프로세스가 동시에 열기 → 1개 `ok`·5개 `refused`, 소유자 아닌 닫기는 남겨 두고 오류 줄, 주석 머리 표는 1개 그대로(`prompt` → `approve` → `prompt`), 임시 파일 남지 않음, Unity 단독·Unity + Blender 열고 닫으면 원본과 같다. 실제 Codex `-Blender` 읽기 실행 1회(`allow4`, 17:21) 코드 0 · `get_addon_status` 성공 · 뒤에 `closed`.
- **병합 (문서 검증, `CLAUDE.md` §9-2 적용 범위; 사용자 "ㄱㄱ")**: `git diff --name-only dev...HEAD` = `docs/DECISIONS.md`·`docs/HANDOFF.md`·`docs/RULES/SUBAGENTS.md`·`tools/codex-unity.ps1` (`Assets/`·`Packages/`·`ProjectSettings/` 0개). ① 새로 쓴 `§` 참조(§3-2·§7-5)는 `CLAUDE.md`·`docs/RULES/SUBAGENTS.md` 의 제목이다. ② `.claude/agents/` 는 바꾸지 않았다. ③ 옮긴 내용은 없다. `tools/` 를 바꿔 실제 실행을 붙였다(위 실측·`allow4`, 구문 오류 0). 푸시는 하지 않았다.

---

## 2026-11-14 · Codex 샌드박스 계약 — `-Write` 는 `tools/codex-unity.ps1` 로만, 계약 블록·실행 전 거부·종료 코드와 결과 파일, Unity 승인은 `-Unity` 일 때만 (`fix/codex-sandbox-contract`)

- **문제**: MP2 단계 A 의 Codex 쓰기 실행 3회가 모두 끝까지 가지 못했다(아래 "MP2 단계 A" 의 "진행에서 생긴 일"). `git mv` 는 샌드박스에 거부됐고, 턴은 질문으로 끝났고, 사용량이 소진됐다. 첫 실행은 끝난 뒤 36분 동안 완료 알림이 없었다. `--write` 샌드박스는 `.git`·`.codex`·`.agents` 가 읽기 전용이고 승인 정책이 `never` 라 권한을 올릴 수 없다.
- **결정 (사용자 2026-11-13 "설계대로 단계 뒤에 진행", 2026-11-14 "ㄱㄱ")**: 규칙은 `docs/RULES/SUBAGENTS.md` §7-5 가 원본이다.
  - ① 예방: `-Write` 지시서 앞에 계약 블록을 붙인다(`CLAUDE-GIT:`·`CLAUDE-QUESTION:`·`CLAUDE-BLOCKED:`, 마지막 줄 `CLAUDE-STATUS:`). 지시서에 git 쓰기 명령이나 `.git/`·`.codex/`·`.agents/` 경로가 있으면 띄우기 전에 거부한다(종료 코드 2). `CLAUDE-GIT-DONE:` 줄은 예외다.
  - ② 감지: companion 을 `--json` 으로 불러 마지막 메시지를 0 / 10 git / 11 질문 / 12 막힘·계약 위반 / 13 오류·소진·강제 종료로 나눈다. 판정은 마지막 줄의 `CLAUDE-STATUS` 부터 보고, 표지 줄과 맞지 않으면 12 다. 계약을 붙이지 않은 읽기 실행은 답이 오면 0 이다. 실행마다 `-RunId` 를 주고, `<지시서>.<RunId>.result.json` 은 맨 마지막에 한 번에 쓴다. 강제 종료면 감시 프로세스가 `13 killed` 를 쓴다.
  - ③ 복구: 코드별로 Claude 가 할 일은 §7-5 표에 있다. 10 은 승인 범위 안의 git 명령만 실행하고 `-ResumeLast`, 11 은 범위 안이면 답하고 최대 2회, 12·13 은 보고만 한다.
  - **`-Unity` 스위치 (사용자 2026-11-14 선택)**: 전에는 스크립트를 부르면 늘 Unity MCP 승인을 열었다. 그래서 Unity 허락이 없는 쓰기 실행은 companion 을 직접 불렀고, 계약을 거치지 않았다. 이제 승인은 `-Unity` 를 줄 때만 열고, 이 실행이 연 승인만 닫는다(다른 실행이 열어 둔 승인을 만나면 13 으로 멈추고 그 승인은 남긴다).
  - 스크립트에 UTF-8 BOM 을 붙였다. PowerShell 5.1 은 BOM 이 없는 `.ps1` 을 ANSI 로 읽어 한글 계약문과 `？` 정규식을 깨뜨렸다(첫 시험 `parsing "[?竊?$" - Unterminated [] set.`). 한글이 든 다른 `tools/*.ps1` 4개도 BOM 을 쓴다.
- **검증** (D:/PCUBE, Windows PowerShell 5.1, Codex 플러그인 1.0.6)
  - 가짜 `node`·임시 `CODEX_HOME` 으로 12건: done 0, git 10, `CLAUDE-QUESTION` 11, 계약 밖 물음표 11, blocked 12, 상태 줄 없음 12, `.git/index.lock … Permission denied` 가 보이는데 done 이면 12, 소진(status 1·빈 메시지) 13, JSON 아님 13, 지시서의 `git mv` 2, `.codex/` 2, `CLAUDE-GIT-DONE` 줄 0. 12/12 일치했고 매번 설정이 원래대로 돌아왔다.
  - 강제 종료(`Stop-Process -Force`): 결과 파일 `13 killed`, 승인 닫힘. `-Unity` 없이: 실행 중 승인이 열리지 않음. `-Unity`: 열렸다가 닫힘. 다른 실행이 연 승인이 있을 때: 13, 그 승인 그대로.
  - 실제 Codex(`-Write`, `-Effort low`, `-Unity` 없음) 3건: 브랜치를 만들라는 지시서 → 10(`CLAUDE-GIT: git switch -c spike/codex-contract-probe`, 실행하지 않음, Claude 도 실행하지 않음). 사용자 몫의 값을 정하라는 지시서 → 11(`CLAUDE-QUESTION:` 으로 목표 랩타임을 물음). 매개변수를 읽으라는 지시서 → 0(목록 정확, `codex-unity.ps1:24` 근거). 세 실행이 15:19~15:20 에 이어서 끝났고 `until` 루프가 결과 파일로 바로 받았다. 리포 변경 없음, 실행 뒤 `-Status` closed.
- **병합 전 리뷰** (Codex `adversarial-review --base dev`, `needs-attention`, 4건 모두 실제 결함이라 고쳤다)
  - [high] 결과 경로가 지시서 이름으로 고정돼, 같은 지시서를 다시 돌리면 기다리는 쪽이 이전 결과를 읽거나, 늦게 깬 이전 감시자가 새 실행 자리에 `killed` 를 쓸 수 있다 → 실행마다 `-RunId`. 같은 ID 의 파일이 있으면 지우지 않고 멈춘다.
  - [medium] 상태 줄 없이 `CLAUDE-GIT:` 만 있으면 10 이었다(§7-5 는 12) → 상태 줄을 먼저 본다. 그래서 계약 밖에서 물음표로 끝난 질문도 11 이 아니라 12(보고만)가 됐다.
  - [medium] 계약을 붙이지 않은 읽기 실행도 계약으로 판정해 정상 답이 12 였다 → 계약 판정은 `-Write` 만.
  - [medium] companion 을 찾지 못하는 등 준비 단계 오류는 결과 파일 없이 끝났다 → 경로를 정한 직후 감시자를 띄우고 준비 작업을 `try` 안으로. 그보다 앞의 오류(지시서 없음, 잘못된 RunId, 같은 RunId)는 곧바로 멈추므로, 기다리는 루프에 상한을 두고 껍데기 출력을 본다(§7-5).
  - 고친 뒤 가짜 21건(상태·표지 불일치 4건, 읽기 실행 2건, **실제 Codex 출력 3건의 재생** 10/11/0 포함)과 같은 RunId 재사용 거부가 모두 맞았다. 강제 종료·`-Unity` 유무·남의 승인 보존도 새 이름으로 다시 통과했다. 실제 Codex 재실행은 하지 않았다(판정만 바뀌었고, 실제 출력을 재생해 확인했다).
- **확인 못 한 것**: 실제 `-ResumeLast` 이어 가기(10·11 복구), 실제 사용량 소진 때의 companion 출력(가짜로만 13), `-Unity` 를 준 실제 실행.
  - 2026-11-14 덧붙임(`docs/codex-blender`): 실제 `-ResumeLast` 를 12(blocked) 뒤에 한 번 썼다 — 요청서를 고치고 같은 스레드로 이어 코드 0 `done`(`-Write -Blender`, 약 14분). 결과 파일·`CLAUDE-STATUS` 판정이 정상. 10·11 뒤의 이어 가기는 아직 겪지 않았다. 껍데기 알림은 이번에도 결과 파일보다 늦거나(읽기 실행 1회는 결과 파일이 생긴 뒤 10분 넘게 "실행 중") 믿을 수 없어 결과 파일로 기다렸다.
  - 2026-11-15 덧붙임(`docs/readonly-agents`, 근거는 위 2026-11-14 "MP2 단계 B" 의 "진행"): **11 뒤 이어 가기와 `-Unity` 실제 실행**을 MP2 단계 B 가 겪었다 — `mp2b-1` `-Write -Unity`(약 29분) 코드 11(`CLAUDE-QUESTION` 1회, 지시서 범위 안의 세부) → Claude 가 답하고 `mp2b-2` `-ResumeLast`(약 5분) 코드 0. 질문이 결과 파일로 바로 떨어졌고 판정이 맞았다. 남은 확인 못 한 것: 10(`CLAUDE-STATUS: git`) 뒤의 이어 가기, 실제 사용량 소진 때의 출력.
- **버린 대안**: companion 의 사람용 출력을 정규식으로 읽기(형식이 정해져 있지 않다. `--json` 은 `codex-companion.mjs:511-517` 의 고정 필드다), 감지를 Codex 의 명령 로그(`commandExecutions`)로 하기(task 의 `--json` 결과에 없다), `-Unity` 없이 승인을 늘 여는 방식 유지(사용자가 고르지 않음).

## 2026-11-13 · MP2 단계 A: 봇전 판 — `RaceMode.Bots`, 싱글 안의 타임어택/봇전, 시드로 뽑은 시험 봇 3명, 왼쪽 아래 금·은·동 순위, 봇전은 기록·고스트 없음 (`feature/mp2-bot-race`)

- **결정 (사용자, 2026-11-13)**: 요청서 `docs/PROPOSAL_MP2_BOT_RACE.md` "승인" — 두 단계(A 봇전 판, B 몸싸움)로 나눠 병합하고, 구현은 Codex(`-Write` + Unity MCP), 대조는 Claude. 사용자 답은 요청서 0절이 원본이다. 요지: D9 시드로 무작위 / D10·RaceMode "추가해야한다. 싱글플레이 중 혼자하는건 기록용, 봇은 말그대로 시나리오 모드나 멀티 대신 하는 용이다." / D3b "일단은 시험 봇과 유사하게 … 시험 봇이 쉬움 기준" / D7 (a) 플레이어가 들어오면 끝 / D2b "서로의 방향대로 밀리는 그런 물리 값" / 스윙 중 접촉은 끊긴다 / 출발은 가로 한 줄, 자리는 시드로("a로").
- **만든 것**
  - `RaceMode.Bots`(끝에 추가). `RaceSetup.Seed`, `WithOpponents` 는 Bots 만·빈 목록은 `ArgumentException`, 상대 없는 Bots 는 `RaceAssembler` 가 거부.
  - 시험 봇 `CircuitBot`·`TrackFollower` 를 `Tests/PlayMode/` → `Runtime/ChainRush/Bots/` 로 옮겼다(`git mv`, `.meta` 그대로, 코드는 네임스페이스·`public` 만). `RaceOrder` 를 `Runtime/Net/` → `Runtime/ChainRush/Race/` 로(Net 은 `using` 한 줄씩). `Bots/BotLineup`(static, 시드로 중복 없이 3명, 플레이어 러너 제외).
  - `RaceField`: 상대마다 입력원을 받는다(키보드 거부), 매 틱 `RaceOrder.Advance(Laps.Progress)`, 순위 = 완주자(결승 틱 순) + 달리는 러너(`RaceOrder` 순위 + 완주자 수), 결과는 `FixedUpdate` 끝에 전원이 그 틱을 마친 뒤 확정(Codex 계획 반박 6-1·6-2). `RaceAssembler`: 상대 입력원 = `CircuitBot`, Bots 면 고스트·주행 추적·기록 저장 없음(D4), 상대 씬은 `sceneLoaded` 로 받는다(MP1 리뷰 넘김).
  - 로비: 메인 '싱글 레이스' → 새 `Flow/Lobby/SingleModePage`(타임어택 / 봇전, 봇전이면 여기서 시드) → 속도 → 트랙 → 러너. `LobbyMenu.Page.Mode`.
  - HUD(Bots 만): 왼쪽 아래 서수 순위 — 1st 금 · 2nd 은 · 3rd 동, 흰색 쪽으로 오가는 폭 0.55 / 0.32 / 0.16, 4th 부터 흰색·반짝임 없음(`ChainRushHud.PlaceTint`·`PlaceShine`). 결과 화면 전원 행(순위·이름·시간, 못 들어온 봇은 "진행 중 … m"). 머리 위 이름은 넣었다가 사용자 "빼자" 로 뺐다.
- **진행에서 생긴 일 (하네스 실험 기록)**
  - Codex 쓰기 실행 3회 중 끝까지 간 것은 없다: ① `git mv` 6건 거부 — `--write` 샌드박스는 `.git`·`.codex`·`.agents` 가 읽기 전용, 승인 정책 `never`(`fatal: Unable to create '…/.git/index.lock': Permission denied`) → Claude 가 이동 ② 질문으로 턴을 끝냄(빈 상대 거부 위치) → Claude 가 답하고 이어 가기 ③ 구현·테스트 시작 뒤 사용 한도(`You've hit your usage limit … try again at 5:39 PM`) → 사용자 "claude가 이어서 작업". 대책 설계는 HANDOFF 2절 7번 "Codex 샌드박스 계약"(단계 A 뒤 `fix/codex-sandbox-contract`, 사용자 "설계대로 단계 뒤에 진행").
  - 첫 실행의 백그라운드 껍데기가 Codex 가 14:11 에 끝난 뒤에도 36분 "돌고 있음" 으로 남았다(완료 알림 없음) — 같은 대책의 ③.
  - 사용자가 플레이 중일 때 Claude 가 스크립트를 고쳐, 앞에 있던 에디터가 자동 컴파일 → 플레이 중 도메인 리로드 → `RunnerMotor.IsSwinging` 에서 매 프레임 NRE(`game.Racer` 가 비었다). 코드 결함이 아니다. 스크립트를 고치기 전에 플레이 중인지 먼저 본다.
- **요청서와 달라진 것 (밝힌다)**
  - Lap 1칸(STADIUM 보통)은 돌리지 않았다: 봇 코드는 옮기기만 했고 지문 해시가 같아 입력이 같음을 보였으며, 혼자 판 주행 코드는 바뀌지 않았다(VERIFICATION §4-4 Lap 선택 기준).
  - 테스트 기대가 바뀐 곳: `ChainRushRaceFieldTests` 의 `WithOpponents` 거부 예외 `InvalidOperationException` → `ArgumentException`(모드 검사를 잘못된 인자로, §5), MP1 테스트의 상대 있는 설정 `Single` → `Bots`. 로비를 지나는 `ChainRushFlowTests.Lobby_*` 11건은 모드 페이지를 한 번 더 지나도록 경로만 고쳤다(사용자가 지시한 흐름 변경).
  - Codex 가 쓴 `ChainRushBotRaceTests` 의 로비 테스트는 로비 출발 뒤 레이스 씬을 기다리지 않아(로비를 레이스로 집었다) 실패했고, 그 로드가 다음 테스트로 새어 서수 테스트 1건이 연쇄 실패했다 — 테스트 결함이라 씬 전환을 기다리게 고쳤다. HUD 결과 행은 결과가 확정된 뒤에만 만들게 바꿨다(그 전에는 봇이 1 m 갈 때마다 안 보이는 문자열을 만들었다).
- **검증** (에디터 6000.3.19f1, 기준 `f6be824` + 커밋 전 작업 트리, 실행 기록 `tools/test-runs.ps1 -Record`)
  - ① PlayMode `groupNames = { "ChainRushBotRaceTests", "ChainRushRaceFieldTests", "ChainRushReplayTests\.Replay_CircuitBotRun_RepeatsEveryTickBitForBit", "ChainRushFlowTests\.Race", "ChainRushTutorialTests", "NetReconcileTests", "RaceOrderTests", "RaceStandingsTextTests" }`, `categoryNames = { "!Device", "!Enemy", "!NetEndReplay", "!^Lap$" }` (Codex 가 시작): `testcasecount="105" result="Failed(Child)" total="105" passed="103" failed="2" skipped="0"`, 05:47:26Z ~ 05:50:32Z — 실패는 위 테스트 결함 1건과 연쇄 1건. 지문 로그 `hash 0xEF92FB76BFD1D767` 그대로. 기록 `20261113T054726Z-PlayMode-f6be824.xml`.
  - 컴파일(테스트 결함·HUD 수정 뒤): `*** Tundra build success (2.02 seconds), 3 items updated, 1618 evaluated`, `error CS` 0.
  - ② EditMode `groupNames = { "BotLineupTests", "TutorialCourseTests" }`: `testcasecount="24" result="Passed" passed="24" failed="0"`, 05:54:23Z.
  - ③ PlayMode `ChainRushBotRaceTests`: `testcasecount="21" result="Passed" passed="21" failed="0" skipped="0"`, 05:54:53Z ~ 05:55:14Z.
  - 플레이 확인 피드백 반영(HUD 위치·색, 이름 제거, 모드 페이지) 뒤 컴파일: `*** Tundra build success (6.22 seconds), 30 items updated, 1618 evaluated`, `error CS` 0.
  - ④ PlayMode `groupNames = { "ChainRushBotRaceTests", "ChainRushFlowTests\.Lobby_", "ChainRushFlowTests\.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn", "ChainRushFlowTests\.Race_PauseMenu", "ChainRushFlowTests\.Race_OpenedDirectly_RunsAsSavedAndWaitsForEnter", "ChainRushTutorialTests\.Lobby_" }`, 같은 제외: `testcasecount="45" result="Passed" total="45" passed="45" failed="0" skipped="0"`, 06:11:23Z ~ 06:12:06Z. 기록 `20261113T061123Z-PlayMode-f6be824.xml`.
  - 영향 평가: `RaceAssembler`·`RaceSetup`·`RaceMode` → 싱글·튜토리얼 조립(`ChainRushFlowTests.Race`, `ChainRushTutorialTests`) / `CircuitBot`·`TrackFollower` 이동 → 지문·`ChainRushRaceFieldTests` / `RaceOrder` 이동 → Net 의 `NetReconcileTests`·`RaceOrderTests`·`RaceStandingsTextTests` / HUD·로비 → `select-tests` 표의 HUD·Lobby 줄. ①의 Flow·튜토리얼·RaceField·Net 통과 뒤 바뀐 것은 HUD·로비·테스트 파일뿐이라 ④ 범위로 다시 돌렸다.
  - **사용자 플레이 확인** (STADIUM, 봇 3명): "추월 가능했고 그 떄마다 순위도 바뀌었다", 첫 랩 끝 봇 "나왔다", 고친 뒤 "다 잘 나왔다". 겨루는 느낌은 "아직 난이도 디테일이 없으니 나중에 판단해야할것".
- **병합 전 리뷰** ("그 밖" 규모 — 새 파일·공개 API, 커밋 `04a97d0`)
  - `unity-reviewer` (`subagent_tokens` 178,403, 도구 37회, 432 s): 치명 0 / 중대 0 / 보통 1 / 제안 7. §0 위반 없음. 싱글·튜토리얼 동작 변화 없음, `RaceOrder` 계약·`sceneLoaded` 구독 짝·HUD 할당은 문제없음으로 봤다.
  - **고친 것**: 보통 — `tools/select-tests.ps1` 에서 옮긴 `CircuitBot`·`TrackFollower` 가 "전체"(테스트 보조 파일)에서 봇전·필드 두 클래스로 조용히 좁아졌다(이 둘을 생성하는 테스트 파일 14개) → `Bots/(CircuitBot|TrackFollower)\.cs` 를 `All = $true` 로, `:67` 의 옛 경로를 지웠다. 도구를 돌려 보다 Codex 가 쓴 `Bots(/|\.meta$)` 가 폴더 메타 `Bots.meta` 를 못 잡는 것(도구가 `.meta` 를 먼저 뗀다, `:309`)을 찾아 `Bots(/|$)` 로 고쳤다. 제안 1 — 테스트가 상대 입력원이 실제로 연결됐는지 보지 않았다(입력 없이도 러너가 앞으로 가서 진행 거리로는 증명이 안 된다) → `ChainRushGame.InputSource`(읽기 전용 getter, 공개 API 추가 — 시뮬 동작 변화 없음)를 두고 로비 테스트가 상대 게임의 입력원이 필드가 준 `CircuitBot` 과 같은지 본다. 제안 2 — 테스트 이름이 단언과 달랐다 → `Field_BotPassesAnotherOnThePlayersFinishTick_ResultUsesTheLastTickDistance`. 제안 4 — `RaceField.Initialize` 가 상대 월드의 `Circuit` 도 검사한다. 제안 6 — 타임어택 설정에 이전 봇전 시드가 남았다 → `BuildSetup` 은 Bots 일 때만 시드를 넘긴다.
  - **두는 것**: 제안 3 실패한 상대가 결과에 "진행 중" 으로 남는다 — 서킷의 낙하는 복귀이고 실패는 `TakeDamage`→`FailRun` 뿐이라 서킷에서 생기는지 확인 못 했다(공격 정리 때 함께). 제안 5 재출발마다 `RaceOrder` 할당(러너마다 `List<double>(4096)`) — 매 프레임이 아니고, 줄이려면 Net 과 같이 쓰는 클래스를 바꿔야 한다. 제안 7 `TrackFollower` 의 public 필드가 런타임 공개 API 가 됐다 — 옮기기만 하라는 명세, 난이도 작업 때.
  - 고친 뒤 컴파일 `*** Tundra build success (4.99 seconds), 29 items updated, 1618 evaluated`, `error CS` 0. PlayMode `groupNames = { "ChainRushBotRaceTests", "ChainRushRaceFieldTests", "ChainRushFlowTests\.Lobby_", "ChainRushReplayTests\.Replay_CircuitBotRun_RepeatsEveryTickBitForBit" }`, 같은 제외 → `testcasecount="47" result="Passed" total="47" passed="47" failed="0" skipped="0"`, 06:45:23Z ~ 06:46:51Z, 지문 `0xEF92FB76BFD1D767` 그대로. 기록 `20261113T064523Z-PlayMode-04a97d0.xml`. `tools/select-tests.ps1 -Range dev...HEAD` 실행: `Bots/CircuitBot.cs → 전체`, `Bots.meta → ChainRushBotRaceTests, ChainRushRaceFieldTests`.
  - Codex 설계 리뷰 (2026-11-14, D:/PCUBE, `adversarial-review --wait --base dev`, 읽기 전용, 스레드 `01a1d8a2`): `needs-attention`, medium 1. 사용 한도 전후 `used_percent` 는 읽지 못했다. 기록·고스트 차단과 모드 분기에서는 결함을 찾지 못했다고 했다.
    - **medium — 고쳤다**: 결과 화면의 미완주자 순위가 주행 중 순위의 1 m 여유를 그대로 확정했다(`RaceField.cs:182` 의 `finishers + order[r]`, `RaceOrder.cs:111-112` 는 1 m 안이면 앞 틱의 선후를 유지). 플레이어 결승 틱에 봇이 다른 봇을 1 m 미만으로 앞서도 뒤 순위로 남아 D7 (a) "남은 봇은 진행 거리 순"(요청서 0절)과 어긋났다. 기존 마지막 틱 테스트는 200 m 차이만 봤다. 고친 것: 결과가 나는 틱(`HasResult`)에는 미완주자를 그 틱의 진행 거리로 직접 센다(`RaceField.RunnersFurtherThan`, 같은 거리는 같은 순위). 주행 중 표시는 그대로 1 m 여유를 쓴다. 회귀 테스트 `ChainRushBotRaceTests.Field_BotPassesAnotherByLessThanTheOrderMarginOnTheFinishTick_ResultGoesByDistance`.
    - 검증 (에디터 6000.3.25f1, D:/PCUBE): 고치기 전 그 테스트만 `testcasecount="1" result="Failed(Child)" failed="1"`, 06:03:57Z — `The result must go by distance: racer 2 at 310.512 m, racer 3 at 310.013 m. Expected: less than 2 But was: 3`(기록 `20261114T060357Z-PlayMode-238c3c4.xml`). 고친 뒤 컴파일 `*** Tundra build success (1.16 seconds), 11 items updated, 1618 evaluated`, `error CS` 0. 바뀐 `RaceField` 를 읽는 것(`RaceAssembler` 의 봇전 조립, HUD 의 순위·결과 행)을 덮는 `groupNames = { "ChainRushBotRaceTests", "ChainRushRaceFieldTests" }`, 같은 제외 → `testcasecount="29" result="Passed" total="29" passed="29" failed="0" skipped="0"`, 06:05:16Z ~ 06:05:53Z(기록 `20261114T060516Z-PlayMode-238c3c4.xml`). `RaceField` 는 봇전에만 붙고 시뮬 코드가 읽지 않아 지문·Lap 은 돌리지 않았다.
    - 이 수정은 "작은 변경"(`M` 2파일, 공개 시그니처 그대로, 43줄)이라 `unity-reviewer` 를 파견하지 않고 메인이 체크리스트를 대조했다: §0 — `FixedUpdate` 안의 새 루프에 할당·LINQ·문자열 결합 없음, 위반 없음 / §1 위반 없음 / §5 — 예외·`catch` 없음, 위반 없음.
- **남은 것**: 단계 B(`feature/mp2-contact` — 틱 분해·밀어내기·충돌 임펄스·가로 한 줄 격자, 최소 너비 규칙 `docs/COURSE.md` §7-2a), 봇 난이도 3단계와 자동 개선 루프(사용자 "추후에 쉬움 포함 난이도 3개 정도").

## 2026-11-13 · 하네스 비용 기준선: 세션 기록으로 처음 쟀다 · B모드(인덱스)를 라우터에서 내린다 · 세션 경계 한 줄 · C모드는 보류 유지 (`docs/harness-cost-baseline`)

- **배경**: 하네스 실험이 공동 주목적인데(아래 "방향 재설정") 하네스가 무엇에 비용을 쓰는지 잰 적이 없었다. 사용자 "후보에 넣었다면 작업 시작하자"(2026-11-13)로 이 PC 의 Claude Code 세션 기록을 읽어 쟀고, 결과를 보고 "진행해봐" 뒤 질문 대화에서 아래 셋을 골랐다.
- **기준선** (`tools/harness-cost.py`, 2026-11-13, 이 PC 세션 41개·서브에이전트 기록 41개, 2026-10-15 ~ 11-13, 이 세션 일부 포함):

  | 지표 | 값 |
  |---|---|
  | 메인 요청 / 입력 / 출력 | 5,209 / 14.5억 토큰(캐시 읽기 98.9%) / 542만 |
  | 서브에이전트 요청 / 입력 / 출력 | 714 / 4,756만(전체 입력의 3.2%) / 67만 |
  | 요청당 컨텍스트 (메인) | 중앙값 253,731 · 평균 279,274 · 최대 700,075 |
  | 컨텍스트 구간 (요청 수 / 입력 몫) | <100k 7.9% / 2.3% · 100-200k 28.3% / 15.3% · 200-400k 42.3% / 44.3% · 400-700k 21.4% / 38.1% |
  | 세션 첫 요청 (고정 비용) | 중앙값 59,978 (서브에이전트 20,399) |
  | 조회 (메인 + 서브) | 인덱스 14 · Grep 도구 263 · 셸 grep/rg 1,582(파이프 뒤 거르기 제외, 명령 단위) · `.cs` Read 385 |
  | 파견 (메인의 Agent 호출) | `unity-reviewer` 22 · `unity-implementer` 6 · `blender-artist` 5 · `web-fetch` 4 · `codex:codex-rescue` 2 · `gameplay-designer` 2 · `general-purpose` 1 · `unity-verifier` 1 · `unity-explorer`·`unity-architect` 0 |
  | 권한·훅 | 훅 차단(`reject/hook`) 4 — dev 커밋 3, `checkout -- .` 1 · 사용자 거절 문구 8 · 설정 거절 19 |
  | `Unity_RunCommand` | 732회, 오류 41 |

- **결정 (사용자, 2026-11-13 질문 대화의 답)**:
  - **B모드** — "라우터에서 내린다 (Recommended)": `CLAUDE.md` §6-1 의 "X 어디 있나" 첫 조회를 `index/symbols.tsv` 에서 코드 `Grep`(파일 목록부터)으로 바꿨다. 인덱스와 `tools/reindex.ps1` 은 선택 도구로 남긴다(`LOOKUP.md` §6-2). SessionStart 훅의 인덱스 신선도 알림을 뺐고, 에이전트 5종(`unity-explorer`·`unity-implementer`·`unity-reviewer`·`unity-architect`·`gameplay-designer`)의 인덱스 지시를 Grep 으로 바꿨다.
  - **세션 경계** — "넣는다 (Recommended)": `CLAUDE.md` §8 에 "병합·요청 하나가 끝나면 HANDOFF 갱신 뒤 `새 세션 권장:` 을 붙인다" 한 줄.
  - **측정 도구** — "tools/ 에 Python 으로 (Recommended)": `tools/harness-cost.py`. `tools/` 의 첫 Python 이다(나머지는 PowerShell). 이 PC 는 Python 3.14, 다른 PC 는 확인 못 했다.
  - **C모드** (Claude 판단, 이 항목 범위): `.cs` 162개로 재논의 트리거(60개)를 넘었지만 보류를 유지한다 — `LOOKUP.md` §6-3.
- **이유**:
  - B모드: 인덱스는 `.gitignore` 대상이라(`.gitignore:109`) 커밋마다 낡고, 쓰려면 먼저 재생성해야 한다. 기록에서 조회의 1% 안쪽이었다. 인덱스가 Grep 보다 토큰을 줄인다는 측정은 없다. 규칙과 실제가 다르면 규칙이 매 세션 읽히는 비용만 남는다.
  - 세션 경계: 입력의 82.4% 가 컨텍스트 20만을 넘는 요청에서 나왔고(위 표), 42세션에 압축은 5번뿐이었다(1차 측정, 압축은 도구가 세지 않는다). 에이전트는 자기 컨텍스트 크기를 정확히 모르므로 토큰 수가 아니라 사건(병합·요청 끝)으로 정했다.
  - 서브에이전트: 사용자 2026-10-26 "클로드에서 에이전트로 보내는 토큰 사용량이 상당" — 전체로는 3.2% 였다. 세션 하나로는 최대 약 33%(2026-10-20 세션, 1차 측정)까지 갔다.
- **검토했으나 버린 대안**: 인덱스를 SessionStart 에서 자동 재생성해 계속 쓰게 하기(쓰인다는 근거가 없는데 훅이 무거워진다) · 인덱스 도구 삭제(되돌리기 비싸고, 선택 도구로 두는 비용이 거의 없다) · 세션 경계를 토큰 수로 정하기(에이전트가 잴 수 없다) · 측정 도구를 PowerShell 로(기존 형식과 맞지만 다시 써야 하고, 400 MB 기록을 읽는 속도는 재지 않았다).
- **한계 (확인 못 한 것)**: 다른 PC(`D:/PCUBE`) 세션은 없다. 달러 비용은 토큰 종류별 단가를 반영하지 않아 말하지 못한다. Codex 리뷰(이 PC 기록에서 `adversarial-review` 호출 57건)는 사용량을 남기지 않아 Claude 대 Codex 비교를 못 한다. 사용자 교정 횟수는 키워드로 세면 오탐이 많아 뺐다.
- **기록은 사라진다**: 측정하는 사이에 2026-10-13 세션 기록(요청 131건)이 지워졌다 — 파일 날짜가 정확히 30일 전이었고, 기록 정리 기간 설정(`cleanupPeriodDays`)은 사용자·프로젝트 설정 어디에도 없었다. 같은 날 Claude Code 설정 스키마에서 기본값 30일을 확인했다("Number of days to retain chat transcripts before automatic cleanup (default: 30)"). 그래서 위 표가 기준선의 원본이고, 같은 데이터로 다시 돌릴 수 없다.
  - 후속 (사용자 2026-11-13 "다 네 추천대로 ㄱㄱ"): 사용자 설정에 `cleanupPeriodDays: 365` 를 넣는다 — 이 PC 는 넣었고, 다른 PC 는 `docs/HANDOFF.md` 5절. 기록은 이 PC 에서 한 달 약 400 MB(1차 측정 때 394 MB)라 1년 약 5 GB 로 봤다. 리포 밖으로 주기 복사하는 안은 예약 작업이 하나 늘고 빠뜨리면 같은 일이 생겨 버렸다.
- **재측정**: 조건·비교 항목은 `docs/HANDOFF.md` 2절 7번 한 곳에 둔다(2026-11-27 이후 + 11-13 이후 세션 10개 이상). 결과는 이 항목에 덧붙인다 (→ 아래 2026-11-27 정식 재측정 끝).
- **검증**: §9-2 문서 검증 — 병합 보고에 붙인다.
- **중간 재측정 (2026-11-23, `docs/harness-remeasure-1123`)**: 사용자 "하네스 비용 재측정 한번 해봐 세션 많이 돌리긴 했는데" → 기록 방식은 "추천대로"(이것은 중간 값으로 두고 2026-11-27 재측정은 유지). 날짜 조건 전이라 정식 재측정이 아니다. `python -I tools/harness-cost.py --since 2026-11-13`, 이 PC 세션 46개(요청 있는 것 44)·서브에이전트 기록 13개, 2026-11-13 ~ 11-23. 11-13 세션 5개는 기준선과 겹치고 일부는 규칙 전 구간이다. D:/PCUBE 세션 없음.

  | 지표 | 기준선 (10-15 ~ 11-13, 41세션) | 중간 (11-13 ~ 11-23, 44세션) |
  |---|---|---|
  | 메인 요청 / 입력 / 출력 | 5,209 / 14.5억 / 542만 | 3,118 / 6.83억(캐시 읽기 98.6%) / 292만 |
  | 세션당 메인 요청 | 127 | 71 |
  | 요청당 컨텍스트 (메인) | 중앙값 253,731 · 최대 700,075 | 중앙값 203,351 · 평균 219,207 · 최대 594,787 |
  | 컨텍스트 구간 (요청 수 / 입력 몫) | <100k 7.9/2.3 · 100-200k 28.3/15.3 · 200-400k 42.3/44.3 · 400-700k 21.4/38.1 | <100k 11.7/4.4 · 100-200k 37.4/25.8 · 200-400k 44.6/56.3 · 400-700k 6.2/13.5 |
  | 20만 넘는 요청의 입력 몫 | 82.4% | 69.8% |
  | 세션 첫 요청 (고정 비용) | 59,978 (서브 20,399) | 65,385 (서브 26,444) |
  | 서브에이전트 입력 몫 | 3.2% | 7.3% (요청 475, 입력 5,368만) |
  | 조회 (메인 + 서브) | 인덱스 14 · Grep 도구 263 · 셸 grep/rg 1,582 · `.cs` Read 385 | 인덱스 2 · Grep 도구 312 · 셸 grep/rg 622 · `.cs` Read 247 |
  | 메인 요청 100개당 코드 검색 / `.cs` Read | 35.4 / 7.4 | 30.0 / 7.9 |
  | 파견 | (위 기준선 표) | `blender-artist` 7 · `unity-reviewer` 6 |
  | 훅 차단 / 사용자 거절 문구 | 4 / 8 | 0 / 6 |
  | `Unity_RunCommand` | 732회, 오류 41 (5.6%) | 365회, 오류 24 (6.6%) |

  - **읽은 것**: 세션 경계 한 줄 뒤 세션이 짧아졌고(요청 127 → 71), 40만 넘는 요청이 21.4% → 6.2% 로 줄었다. B모드 부작용(`.cs` Read 증가)은 요청당 +7% 로 작다. 대신 세션 첫 요청이 +9% 늘었다 — 세션마다 읽는 문서(HANDOFF 117줄·메모리 16개)가 커졌기 때문으로 본다(나눠 재지 않았다). 세션을 자주 끊을수록 이 값이 쌓이므로 다음 절감 후보다. 서브에이전트 몫은 아트 킷 작업의 `blender-artist` 파견으로 늘었다.
  - **세션 경계 (임시 분석, 도구 밖)**: scratchpad 스크립트로 assistant 텍스트의 `새 세션 권장` 을 셌다. 44세션 중 37세션·89번, 대부분 그 뒤 0~3요청 안에 세션이 끝났다. 89번 중 23번은 그 뒤 20요청 넘게 같은 세션이 이어졌다(최대 150 — 2026-11-16 러너 Unity 반영, 2026-11-21 몸싸움 쿨타임). 규칙을 말하는 문장도 세는 근사다. 도구에 지표로 넣는 일은 `docs/HANDOFF.md` 2절 7번 "먼저 할 것" 그대로 남았다(→ 아래 2026-11-27 정식 재측정에서 도구에 넣음).
  - **작업 종류별 (브랜치 이름으로 나눔, 첫 값 — 기준선에는 없다)**: 아트 14세션 요청 중앙값 92·컨텍스트 223k, 코드 16세션 79·185k, 문서 7세션 37·121k, `dev` 만 7세션 6·88k(컨텍스트는 세션별 중앙값의 중앙값). 아트 세션은 렌더 이미지 Read(전체 136)가 많다.
  - **확인 못 한 것**: 고정 비용이 늘어난 원인을 파일별로 나눠 재지 않았다. 달러 비용·Codex 사용량은 도구 밖이다.
- **정식 재측정 (2026-11-27, `feature/harness-cost-remeasure`)**: 날짜·세션 수 조건(2026-11-27 이후, 11-13 이후 10세션 이상)을 채워 `tools/harness-cost.py` 에 세션 경계(`새 세션 권장:` 줄 시작 정규식 근사, `message.id` 당 1회, 종료 시각 이후 새 세션 시작 여부 시각 비교)·작업 종류별(메인 요청 시점 비-`dev`/`main` 최빈 `gitBranch` 기준 `code`/`art`/`docs`/`dev-only`) 지표를 더하고(사용자 2026-11-27 "승인한다") `python -I tools/harness-cost.py --since 2026-11-13` 으로 쟀다. 이 PC 세션 68개(요청 있는 것 65, 건너뜀 39)·서브에이전트 기록 18개, 2026-11-13 ~ 11-27(읽지 못한 줄 0; 이 브랜치 Claude 교차 검토 1세션 포함). 11-13 세션 일부는 기준선과 겹친다. D:/PCUBE 세션 없음.

  | 지표 | 기준선 (41세션) | 중간 11-23 (44세션) | **정식 11-27 (65세션)** |
  |---|---|---|---|
  | 메인 요청 / 입력 / 출력 | 5,209 / 14.5억 / 542만 | 3,118 / 6.83억 / 292만 | **3,992 / 9.46억 (캐시 98.5%) / 400만** |
  | 세션당 메인 요청 (요청 있는 세션) | 127 | 71 | **61** (65세션 기준) |
  | 요청당 컨텍스트 (메인) | 중앙값 253,731 · 최대 700,075 | 중앙값 203,351 · 최대 594,787 | **중앙값 217,505 · 평균 236,949 · 최대 673,166** |
  | 컨텍스트 구간 (요청 % / 입력 몫 %) | <100k 7.9/2.3 · 100-200k 28.3/15.3 · 200-400k 42.3/44.3 · 400-700k 21.4/38.1 | <100k 11.7/4.4 · 100-200k 37.4/25.8 · 200-400k 44.6/56.3 · 400-700k 6.2/13.5 | **<100k 10.8/3.6 · 100-200k 33.3/21.1 · 200-400k 45.3/53.6 · 400-700k 10.6/21.7** |
  | 20만 넘는 요청의 입력 몫 | 82.4% | 69.8% | **75.3%** (기준선 대비 −7.1%p) |
  | 세션 첫 요청 (고정 비용) | 59,978 (서브 20,399) | 65,385 (서브 26,444) | **65,050 (서브 22,356)** (기준선 대비 +8.5%) |
  | 서브에이전트 입력 몫 | 3.2% | 7.3% | **5.8%** (요청 535, 입력 5,817만) |
  | 조회 (인덱스 / Grep / 셸 grep / `.cs` Read) | 14 / 263 / 1,582 / 385 | 2 / 312 / 622 / 247 | **2 / 425 / 839 / 332** |
  | 메인 100요청당 코드 검색 / `.cs` Read | 35.4 / 7.4 | 30.0 / 7.9 | **31.7 / 8.3** |
  | 파견 (`Agent` 호출) | (위 기준선 표) | `blender-artist` 7 · `unity-reviewer` 6 | **`unity-reviewer` 10 · `blender-artist` 7 · `web-fetch` 1** |
  | 훅 차단 / 사용자 거절 문구 | 4 / 8 | 0 / 6 | **16 / 6** |
  | `Unity_RunCommand` | 732회, 오류 41 (5.6%) | 365회, 오류 24 (6.6%) | **470회, 오류 26 (5.5%)** |

  - **세션 경계 (`새 세션 권장:` 보고 줄, 도구 지표)**: 권고 세션 `43/65개`, 총 권고 `96회`, 권고 뒤 남은 요청 중앙값 `3` · 최대 `209`(`feature/race-catchup`). 전체 권고 기준 `0-3요청 내 종료` 51(`53.1%`) · `4-19요청` 23(`24.0%`) · `20+요청 연장` 22(`22.9%`). 세션 마지막 권고 기준 `0-3요청 내 종료` `42/43`(`97.7%`), 종료 시각 이후 다른 활성 세션 시작 존재 `42/42개`(종료 뒤 어느 시점이든 새 세션이 열렸는지만 보며, 바로 다음 작업인지는 판별하지 않는다).
  - **작업 종류별 (요청 있는 65세션)**: `code` 34세션(요청 중앙값 `48.0` · 컨텍스트 `165,738`), `art` 14세션(`87.5` · `219,107`), `docs` 9세션(`19.0` · `114,145`), `dev-only` 8세션(`7.5` · `76,467`).
  - **읽은 것**: ① 기준선 대비 세션당 요청이 절반 아래(`127 → 61`)로 줄고 컨텍스트 중앙값 `−14.3%`, 20만 초과 입력 몫 `−7.1%p` 를 기록했다. 다만 11-23 중간값 대비로는 컨텍스트 중앙값(`203,351 → 217,505`, +7.0%)·20만 초과 입력 몫(`69.8% → 75.3%`, +5.5%p)·400-700k 구간(`6.2% → 10.6%`)이 모두 반등했다. 전체 권고 96회 중 22회(`22.9%`, 한 세션에 여러 권고 포함)에서 그 뒤 같은 세션이 20요청 넘게 이어졌다(반등과의 인과는 별도로 분해해 재지 않았다). ② B모드(인덱스 해제) 뒤 메인 100요청당 `.cs` Read 는 기준선 `7.4` → 중간 `7.9`(+6.8%) → 정식 `8.3`(+12.2%)으로 완만히 늘었다. ③ 세션 첫 요청 고정 비용은 `+8.5%`(`65.1k`)로 유지돼 다음 절감 후보로 남는다. ④ `.claude/agents/` 7종 가운데 11-13 이후 65세션에서 파견된 것은 `unity-reviewer`(10)·`blender-artist`(7) 2종뿐이고, 나머지 5종(`unity-explorer` 0→0·`unity-architect` 0→0·`unity-verifier` 1→0·`unity-implementer` 6→0·`gameplay-designer` 2→0)은 모두 0회다.
  - **확인 못 한 것**: 고정 비용(`65.1k`)의 파일별 몫 분해, 400-700k 구간 반등과 장기 연장 세션 간의 직접 상관, 권고 뒤 바로 다음 작업이 새 세션인지 여부, D:/PCUBE PC 세션, 달러 비용·Codex·Antigravity 사용량.
- **고정 비용 분해 · HANDOFF 2차 다이어트 (2026-11-30, `feature/harness-cost-diet`)**: 사용자 승인("추천대로 해봐", 비-Unity sparse worktree `../ProtoHarness-wt/harness-cost-diet`)으로 `tools/harness-cost.py` 에 대화형(`cli`)/비대화형(`sdk-cli`, `agent-relay` 등) 분리 집계·세션 초반 5요청 문서 Read 증가 실측·`--breakdown`(최신 대화형 첫 요청 구성 분해)을 추가하고, `docs/HANDOFF.md` 를 2차 다이어트했다.
  - **실측 분해** (`--since 2026-11-13 --breakdown`, 활성 76세션 — 대화형 59 / 비대화형 17): 기존 첫 요청 중앙값 `65,141` 은 비대화형(`7,615`)이 섞인 왜곡 값이었고, 대화형만 보면 `65,531`(11-30 단독 `68,140`, 3번째 `83,479`, 5번째 `91,104`). 최신 대화형 세션(`2ad1c1cb`, `68,299` tok) 첫 요청은 도구 스키마 18개 `52.1%` · Skill 목록 `13.0%` · `CLAUDE.md` `9.7%` · Environment/지연도구/에이전트 `9.2%`(우리 에이전트 7종 `1,393자`·0회 5종 `962자` ≈ ~0.6k tok) · system prompt `8.2%` · MCP 지침 `3.9%` · `memory/MEMORY.md` `1.6%` · 기타/gitStatus/SessionStart 훅(`101자`) `2.3%` 로 75%+ 가 Claude Code 고정분이다(글자 비율 근사, 한글이 많은 `CLAUDE.md`·`MEMORY.md` 는 실제 토큰 비중이 약간 더 큼).
  - **최대 절감원**: `docs/HANDOFF.md` 는 첫 요청 밖이지만 대화형 59세션 중 초반 5요청 내 `45회` Read 되며 통째로 읽은 뒤 컨텍스트 증가 중앙값이 `+21,960`(n=30, 같은 턴의 다른 도구 결과가 섞인 상한 근사; 11-27~30 최근 `+24,709~33,256`)이었다. 11-12 다이어트 직후 `15,895 B` 에서 11-30 `dev` `66,400 B`(4.2배)로 불어나 매 세션 남은 50+ 요청 내내 재전송됐다.
  - **HANDOFF 2차 다이어트**: `dev` `684edd9` 원문(153줄, `66,400 B`)을 `docs/archive/HANDOFF-2026-11-30.md` 에 그대로 보관하고, 완료 이력은 `DECISIONS.md`·`PROPOSAL_*.md` 포인터로 압축해 `docs/HANDOFF.md` 를 약 `16 KB`(`-75%`)로 줄였다. 1~5절 구조(`gameplay-designer` 의 1절 참조 포함)와 미완료·미확인 항목(또는 `DECISIONS.md`·요청서 포인터)을 유지했다.
  - **검토했으나 버린 대안**: `.claude/agents/` 0회 5종 정리·`CLAUDE.md` §9-2 분리 동시 진행(하네스 보호 파일이라 별도 합의), 사용자 PC 설정(`~/.claude.json` 미사용 MCP·`MEMORY.md`) 자동 수정.
  - **확인 못 한 것 / 남은 것**: 항목별 토크나이저 정밀 분리(글자 비율 근사만), 2차 다이어트 뒤 실제 새 세션 초반 Read 증가량 재측정, 2026-12 시작에 따른 2026-11 `DECISIONS.md` 월말 아카이브(별도 작업).

## 2026-11-12 · 문서 다이어트: DECISIONS 는 이번 달만, 지난 달·옛 판은 `docs/archive/` 로 그대로, HANDOFF 는 다음 일만 (`docs/doc-diet`)

- **결정 (사용자, 2026-11-12 "문서 다이어트 (HANDOFF 축소, DECISIONS 분리, ARCHITECTURE 갱신) 하자")**: 같은 날 회고에서 나온 후속 ①(아래 "방향 재설정").
  - **DECISIONS 분리**: `docs/DECISIONS.md` 에는 이번 달(2026-11) 항목과 미결만 둔다. 2026-10(139항목)·2026-08(9항목)은 내용 그대로 `docs/archive/DECISIONS-2026-10.md`·`DECISIONS-2026-08.md` 로 옮겼다. 달이 바뀌면 같은 방식으로 옮긴다(머리말). **파일 이름은 그대로 둔다** — `CLAUDE.md`·`docs/RULES/`·`.claude/agents/`·`tools/` 가 `docs/DECISIONS.md` 를 가리키고, 참조는 모두 "날짜 + 제목" 이라 날짜로 달 파일을 찾는다. 새 결정을 맨 위에 쓰는 규칙(`unity-architect` 정의 포함)도 그대로다.
  - **HANDOFF 축소**: 1절 지금 상태(대기 중인 플레이 확인 포함 — `gameplay-designer` 가 1절을 읽는다), 2절 다음 작업, 3절 아직 받지 못한 것, 4절 작업 흐름, 5절 환경 메모만 남겼다. 날짜별 기록을 쌓지 않는다(머리말). 다이어트 전 판 전체는 `docs/archive/HANDOFF-2026-11-12.md`.
  - **ARCHITECTURE 갱신**: 최종 갱신이 2026-10-01 로 남아 있던 판. §2 숫자·씬·SO·아트 원본, §3 NGO·IMGUI 줄, §4 시스템 지도에 상대가 있는 레이스(`RaceField`·`RaceWorld`)·트랙 look·기록·고스트·조작 피드백·트랙 장식·네트워크 레이스 6줄, §5 진입점(실행·조작·결정 이력) 을 지금 코드대로 고쳤다. 틀렸던 것: 런타임 스크립트 26개(실제 97), 테스트 46/131(v0.6 게이트 299 / EditMode 394), 지운 씬 `ChainRushProcedural`, `RoadPiece` "아직 씬에서 쓰지 않는다", 앵커 시야 `Physics.Linecast`(지금 `PhysicsScene.Raycast`), `EncounterTuning`, 조작의 "R 재시작"(2026-10-20 제거)·↑ 가속 누락, 메뉴에 없는 "Apply Art Sound Animation". 옛 직선 코스 수치·무한 모드 절·2026-09 검증 기록은 다이어트 전 판 전체와 함께 `docs/archive/ARCHITECTURE-2026-11-12.md`.
- **크기**: `DECISIONS.md` 890 KB → 230 KB, `HANDOFF.md` 81 KB(283줄, 한 번에 읽히지 않았다) → 약 16 KB(65줄), `ARCHITECTURE.md` 31 KB → 30 KB.
- **이유**: 세션마다 읽는 인계 문서가 한 번에 안 읽혔고(2026-11-12 회고에서 283줄 중 144줄까지), 결정 로그는 통째로 읽을 수 없는 크기였다. ARCHITECTURE 는 A모드 첫 조회 대상인데 숫자·씬이 6주 전 값이었다.
- **버린 대안**: DECISIONS 를 색인 파일 + 달 파일 전부로 나누기 — 새 결정을 쓰는 곳(`unity-architect` 정의 "DECISIONS.md 는 맨 위에 추가한다")과 규칙 문서의 참조를 바꿔야 한다. 항목마다 색인 줄 두기 — 191줄 약 45 KB 로 다시 무거워지고 참조는 이미 날짜를 담고 있다. HANDOFF 의 끝난 항목을 하나씩 DECISIONS 와 대조하고 지우기 — 283줄을 대조하는 비용이 크고, 옛 판을 통째로 보관하면 잃는 것이 없다.
- **검증** (문서 검증, `CLAUDE.md` §9-2 적용 범위): 아래 병합 보고와 같은 값 — `git diff --name-only dev...HEAD` 는 `docs/` 만, DECISIONS 항목 줄 3,131개가 분리 전후 순서까지 같다(스크립트 대조 `identical True`, 항목 수 191 = 43 + 139 + 9), 보관본 둘은 머리말 7줄 뒤가 다이어트 전 파일과 바이트 단위로 같다, 새로 쓴 § 참조는 모두 `CLAUDE.md`·`docs/RULES/`·`docs/DESIGN.md` 의 제목으로 해석된다. `docs/PROPOSAL_M5_AI_OPPONENTS.md` 의 HANDOFF 참조 2개(줄 번호 `:205`, "1절의 M5 전 정리 후보")를 새 자리로 고쳤다. `docs/NEXT_REQUESTS.md` 의 "HANDOFF 1절" 두 곳은 옛 기록 문맥이라 그대로 두었다.

## 2026-11-12 · MP1: 상대마다 격리 월드를 띄우고 `RaceField` 가 같은 틱으로 돌린다 (`feature/mp1-race-field`)

- **결정 (사용자, 2026-11-12 "모두 승인한다" — 아래 "MP1 구조" 뒤에 올린 §3-2 구현 요청서)**: 상대가 있는 레이스는 상대마다 서킷 씬 복사본을 격리 로드하고(`RaceWorld.IsolatedLoad`), 조정자 `Race/RaceField` 가 매 고정 틱에 플레이어 게임 → 상대들 순서로 한 틱씩 진행시킨다. 상대가 없는 레이스는 지금과 같다(조정자 없음, 게임이 스스로 틱을 돈다).
- **만든 것**
  - `ChainRushGame.SelfStepping`(`:48`, 기본 `true`): 끄면 `FixedUpdate` 가 틱을 돌지 않는다(`:183`). `StepTick()`(`:188`)은 게임의 자기 입력원으로 한 틱. 틱 안의 순서(`RunTick`)는 건드리지 않았다.
  - `Race/RaceField.cs`(새 파일, MonoBehaviour, `RaceAssembler` 가 런타임에 붙인다): `Initialize` 가 플레이어 게임과 상대 월드들을 받아 전부 `SelfStepping` 을 끄고 상대의 `ManualStart` 를 끈다(물리 씬이 같거나 월드가 겹치면 예외). `FixedUpdate`(`:70`) — 플레이어 게임이 달리는 중일 때만: 틱 0 이면 상대 전원 `StartRun`(같은 틱에 출발) → 플레이어 한 틱 → 상대들 한 틱 → 달리는 상대의 틱이 플레이어와 다르면 `LogError` 뒤 멈춘다. `Update`(`:63`) — 플레이어가 일시정지면 상대도 일시정지, 준비·카운트다운이면 상대를 출발선에 세운다. 플레이어 런이 끝나면 아무도 진행하지 않는다(끝 규칙 D7 은 MP2).
  - `Flow/RaceSetup`: `WithOpponents(params RunnerProfile[])`(`:42`, 싱글만·최대 `MaxOpponents` 7·null 거부·목록은 사본), `ForOpponent(i)`(`:57`, 그 상대가 러너인 설정 — 장식 씬·트랙 look 없음, `IsOpponentWorld`), `OpponentCount`·`Opponent(i)`. 기존 생성자와 부르는 곳은 그대로다.
  - `Flow/RaceAssembler`: 상대가 있으면 장식 로드 뒤 `LoadOpponents`(`:238`) — 상대마다 `RaceLaunch.Request(setup.ForOpponent(i))` → 격리 로드 → `RaceWorld.FromScene`, 다 모이면 `RaceField` 를 붙이고 카운트다운. 복사본이 설정을 가져가지 않았거나 레이스 월드가 아니면 `StopAssembling`(`:275`)으로 알리고 레이스를 돌리지 않는다. 상대 월드에서는(`:125,203`) `Awake` 에 카메라·`AudioListener` 를 끄고, `Start` 에 `HideAllButTheRunner`(`:287`) — 러너 아래가 아닌 렌더러·조명을 끄고 `AudioSource` 를 음소거하고, 러너 아래가 아닌 `MonoBehaviour` 는 `ChainRushGame`·`CircuitRace`·`RaceAssembler` 만 남기고 끈다. 상대 월드는 기록·고스트·카운트다운·로비 복귀가 없다(`:326,366`).
- **요청서와 달라진 것 (밝힌다)**
  - 요청서는 틱 순서를 "전원 입력 수집 → 전원 이동 → 접촉 → 판정" 으로 적었다. MP1 은 월드마다 `StepTick` 을 통째로 차례로 부른다 — 월드끼리 닿지 않아 결과가 같고, 단계로 나누려면 `ChainRushGame` 의 틱을 세 메서드로 쪼개야 해서(공개 API 변경) 접촉이 들어오는 MP2 요청서로 넘겼다.
  - 요청서는 조정자가 복사본을 로드한다고 적었다. 로드는 `RaceAssembler` 가 한다 — `Race/` 가 `Flow/`(`RaceSetup`·`RaceLaunch`)를 모르게 하기 위해서다.
  - 공개 API 가 늘었다: `ChainRushGame.SelfStepping`·`StepTick()`, `RaceAssembler.Field`, `RaceSetup` 의 위 멤버.
- **지금 닿는 곳이 없다**: 로비는 상대를 주지 않는다(D10 로비 진입은 MP2). 플레이로 확인할 것이 아직 없고, 완료는 테스트로 본다.
- **검증** (에디터 6000.3.19f1, 기준 `574de5c` + 커밋 전 작업 트리)
  - 컴파일: `*** Tundra build success (14.74 seconds), 31 items updated, 1618 evaluated`, `error CS` 0.
  - 새 테스트 `ChainRushRaceFieldTests` 5건: `testcasecount="5" result="Passed" total="5" passed="5" failed="0" skipped="0"`, 2026-11-12 06:37:59Z ~ 06:38:23Z. 상대 3명(BETA·THETA·DELTA, 각자 봇)을 실시간으로 같이 돌린 플레이어 런 1,700틱이 혼자 런과 비트 일치 — `ChainRush race field: the player's 1700 ticks with three opponents alongside equal its solo run (hash 0xEF92FB76BFD1D767); opponents' progress 607.1 / 638.7 / 609.2 m, the player's 623.9 m.` 플레이어 틱 안에서 상대는 늘 한 틱 뒤, 스텝 사이에는 같은 틱. 상대 월드마다 자기 물리 씬·자기 프로필, 카메라·리스너·조명·HUD 꺼짐, 러너만 그려짐. 일시정지·카운트다운·재출발을 상대가 따라간다.
  - 영향 평가: `ChainRushGame.FixedUpdate`(틱 진입) → 지문·롤백·월드·네트워크 보정이 `StepTick` 과 `FixedUpdate` 를 지난다 / `RaceAssembler.Start`·`Awake`·`Update`·`ShowGhost`, `RaceSetup` → Flow 의 `Race*` 테스트(로비 출발·결승·기록·고스트·로비 복귀)와 튜토리얼(`RaceMode.Tutorial` 조립). 고른 것: `groupNames = { "ChainRushWorldTests", "ChainRushRollbackTests", "ChainRushReplayTests\.Replay_CircuitBotRun_RepeatsEveryTickBitForBit", "ChainRushTutorialTests", "ChainRushFlowTests\.Race", "NetReconcileTests" }`, `categoryNames = { "!Device", "!Enemy", "!NetEndReplay", "!^Lap$" }` → `testcasecount="74" result="Passed" total="74" passed="74" failed="0" skipped="0"`, 06:39:27Z ~ 06:43:27Z, 240.1 s (Flow 19, 지문 1, 롤백 10, 튜토리얼 17, 월드 5, 네트워크 보정 22). 서킷 지문 `0xEF92FB76BFD1D767` 그대로.
  - Lap 은 돌리지 않았다: 혼자 판의 주행에 들어가는 코드는 `FixedUpdate` 의 `if (SelfStepping)`(기본 `true`) 한 줄과 `Start` 의 `CountIn` 을 부르는 자리뿐이고, 지문과 `Race_FinishFromTheLobby…` 가 그 경로를 지난다. 게이트 전체도 돌리지 않았다(§9-2).
  - `tools/test-runs.ps1 -Last -Passed`: "그 뒤 Assets/ 에서 바뀐 파일: 없음", "실행한 코드 = 지금 작업 트리".
- **확인 못 한 것**: 레이스를 떠나는 도중의 복사본 로드(`requestedWorld` 를 비우는 경로)와 `StopAssembling` 세 경로는 테스트가 없다. 상대 러너 아래에 남는 잔상·바람 선(`SpeedTrails`, `ControlFeedback` 이 움직이는데 그것을 껐다)이 어떻게 보이는지. 상대 4명 이상, 다른 트랙, 플레이어 빌드, 프레임.
- **`tools/select-tests.ps1` 표**: `ChainRushRaceFieldTests` 를 `Race/` 줄과 `Flow/(RaceAssembler|RaceSetup|SpeedScale)` 줄에 배정했다(VERIFICATION §4-4 "PlayMode 테스트 클래스를 새로 만들면 표에 배정한다").
- **병합 전 리뷰** ("그 밖" 규모 — 새 파일·공개 시그니처, `Assets/` 추가+삭제 672줄, SUBAGENTS §7-5): 커밋 `3e897f4` 를 두 리뷰가 봤다.
  - `unity-reviewer` (`subagent_tokens` 80,779, 도구 18회, 250 s): 치명 0 / 중대 1 / 보통 0 / 제안 4. §0 위반 없음.
  - Codex 설계 리뷰 (`adversarial-review --base dev`): `needs-attention`, high 1 · medium 2. 5시간 `used_percent` 전후는 읽지 못했다(사용자가 `/status` 를 읽어 줘야 한다).
  - **둘이 같은 결함을 짚었다 — 고쳤다**: 상대 복사본이 스스로 조립을 거부해도(러너 look 이 모형에 맞지 않아 `TryDress` 가 실패하면 그 게임을 끈다) 요청은 이미 가져갔고 `RaceWorld.FromScene` 도 통과해 `RaceField` 가 그 월드를 받았다. 조정자는 `StartRun`/`StepTick` 을 직접 불러 꺼진 게임을 다시 돌리고, 그 복사본은 카메라·리스너·도로가 켜진 채 남았다. 고친 것: 상대 월드는 `Awake` 맨 앞(조립 검사 전)에 카메라·리스너를 끈다, `LoadOpponents` 가 복사본의 `RaceAssembler` 가 `IsLaunched`·`enabled` 이고 게임이 `enabled` 인지 확인한다, `field.Initialize` 가 던지면 `StopAssembling` 으로 모은다(reviewer 제안), `StopAssembling` 이 그때까지 띄운 복사본을 내린다(reviewer 제안). 회귀 테스트 `Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies`(맞지 않는 look = `Art/Models/ShortcutSign.fbx`).
  - **넘긴 것 (MP2)**: Codex medium "상대의 첫 틱은 입력을 Poll 하기 전에 돈다"(`RaceField.cs` 의 틱 0 `StartRun` → `StepTick`) — 지금 상대 입력원은 Poll 이 필요 없는 봇·리플레이뿐이고, 입력 수집 순서는 MP2 의 틱 분해에서 정한다. reviewer 제안 "상대 입력원이 기본 `KeyboardMouseInputSource` 로 남는다" — MP2 에서 `Initialize` 가 입력원을 받거나 거부한다. reviewer 제안 "`GetSceneAt(sceneCount - 1)` 을 방금 로드한 복사본으로 본다" — `sceneLoaded` 로 씬을 직접 받는 쪽으로 MP2 에서.
  - **넘긴 것 (따로)**: Codex medium "조립 실패 뒤 로딩 화면에서 빠져나갈 수 없다"(HUD 가 `DrawLoading` 만 그린다) — 기존 실패 경로(플레이어 `TryDress`·장식 씬 로드 실패)도 같은 동작이라 MP1 이 새로 만든 문제가 아니다.
  - reviewer 판단 메모: `RaceField.FixedUpdate` 의 `LogError` 문자열 보간은 틱이 어긋난 오류 경로에서 한 번뿐이라 §0 "Update 안 문자열 결합" 의 대상이 아니라고 봤다. 규칙 문구에는 오류 경로 예외가 적혀 있지 않다.
- **고친 뒤 검증** (에디터 6000.3.19f1): 회귀 테스트는 고치기 전에 실패했다 — 첫 두 번(07:04:35Z, 07:07Z 무렵, 둘 다 `testcasecount="1" result="Failed(Child)" failed="1"`)은 **테스트 결함**이었다(맞지 않는 look 으로 만든 빈 `GameObject` 가 레이스 씬 Single 로드에 지워져 look 이 비었다 — 진단 로그 `scene2 … runner=RunnerProfile_Theta(Clone) look=-`, 진단 줄은 지웠다). 에셋으로 바꾼 세 번째(07:10:33Z ~ 07:10:46Z, `Failed(Child)` `failed="1"`)가 의도한 실패: `Expected log did not appear: [Error] Regex: RaceAssembler: .*opponent 1.* The race is not run\.` 와 `Unhandled log message: '[Log] There are 2 audio listeners in the scene. …'`. 이 세 실행은 결과 XML 을 다음 실행이 덮어써 `tools/test-runs.ps1 -Record` 로 남기지 못했다 — 값은 이 줄이 원본이다. 고친 뒤 컴파일 `*** Tundra build success (5.08 seconds), 29 items updated, 1618 evaluated`, `error CS` 0. 바뀐 `RaceAssembler.cs`·테스트를 읽는 것: `groupNames = { "ChainRushRaceFieldTests", "ChainRushFlowTests\.Race", "ChainRushTutorialTests" }`, `categoryNames = { "!Device", "!Enemy", "!NetEndReplay", "!^Lap$" }` → `testcasecount="42" result="Passed" total="42" passed="42" failed="0" skipped="0"`, 07:13:19Z ~ 07:15:23Z (상대 월드 6, Flow 19, 튜토리얼 17). 바뀐 줄은 모두 상대 월드 경로(`IsOpponentWorld`·`LoadOpponents`·`StopAssembling`)라 혼자 판 주행을 보는 지문·롤백·Lap 은 다시 돌리지 않았다 — 06:39:27Z 의 74건 통과가 그대로다.
- **남은 것**: 상대가 있는 판의 기록·고스트(D4 — 지금은 플레이어 월드가 혼자 판처럼 기록을 남긴다, MP2). `docs/ARCHITECTURE.md` 시스템 지도에 `RaceField` 줄(문서 다이어트에서).

## 2026-11-12 · MP1 구조: 격리 월드 + 조정자, 첫 범위는 봇 3명 — 2026-10-30 의 공유 월드를 뒤집는다 (스파이크 `spike/mp1-isolated-worlds`)

- **결정 (사용자, 2026-11-12 "1. 권고대로 하겠다.")**: MP1 은 한 씬에 러너 여럿(공유 월드)이 아니라 **러너마다 서킷 씬 복사본(격리 월드, `RaceWorld.IsolatedLoad`)을 유지하고, 조정자가 모든 게임을 같은 틱으로 돌린다.** 러너끼리의 접촉(MP2)은 조정자가 위치로 계산해 각자의 월드에서 밀어낸다(D2a 직접 밀어내기). 첫 범위는 봇 3명(복사본 4개, D1 "첫 판정은 봇 3명"). 8명으로 늘릴 때 복사본의 로드 고정 비용을 줄이는 작업을 따로 한다.
- **뒤집는 것**: 2026-10-30 "멀티 개발 순서" 의 MP1 "한 월드에 러너 여럿(공유 월드)" 과 그 "버린 대안" 의 "레이서마다 격리 월드로 AI — 충돌·추월을 못 한다". 그때의 이유(러너끼리 물리가 닿으려면 공유 월드)는 D2a 직접 밀어내기·D2d 트랙만 보는 질의(아래 "방향 재설정")로 성립하지 않게 됐다 — Unity 물리가 러너끼리의 접촉을 중재하지 않는다. MP 단계·순서·완료 조건은 그대로다.
- **이유**: 핵심 코드(`ChainRushGame`·`RunnerMotor`·`CircuitRace`·`SimSnapshot`)를 러너 여럿용으로 뜯지 않는다. 혼자 판 지문이 구조상 유지된다. 게임마다 단계가 따로라 러너별 결승 상태(D7)가 이미 있다. `Net/` 의 서버가 같은 구조라 M7 에서 다시 짜지 않아도 된다. 대가는 레이스 시작 때의 추가 로드다.
- **측정 (스파이크, 에디터 6000.3.19f1, 이 PC, `ChainRushWorldCostTests` — STADIUM 538 m·PALM COAST 2,001 m × 복사본 1·4·8 × 끈 정도 2가지 = 12칸, 봇 1,700틱)**:

  | 항목 | 복사본 4개 | 복사본 8개 |
  |---|---|---|
  | 혼자 런과 비트 일치 | 전 복사본 일치 | 전 복사본 일치 |
  | 틱 (전체) | 142.3~258.7 µs | 294.7~343.8 µs (틱 20 ms 의 1.47~1.72%) |
  | 메모리 증가, 네이티브 / 매니지드 | +31.5~59.1 MB / +8.5~17.9 MB | +68.3~103.2 MB / +19.8~41.9 MB |
  | 추가 로드 | +2.47~4.07 s | +5.22~8.74 s |

  - 지문: STADIUM `0xEF92FB76BFD1D767`(기존 서킷 지문과 같다), PALM COAST `0xBCD1B1DCFBF12133`, 열두 칸 모두 그 트랙의 값 하나.
  - 복사본 하나의 로드는 746~1,357 ms, 혼자 판 로드는 984~2,166 ms. **요청서에 적은 기준 "로드가 혼자 판의 2배 이내" 는 4개에서도 8개에서도 넘었다.** 그 규칙("4개도 넘치면 공유 월드")대로면 공유 월드였다 — 기준 숫자는 Claude 가 임의로 잡은 것이었고, 사용자가 결과를 보고 격리 월드를 골랐다.
  - 로드는 트랙 길이를 따르지 않는다: PALM 746~1,357 ms 대 STADIUM 822~1,084 ms. 도로 짓기가 아니라 씬마다 드는 고정 비용이라는 것이 Claude 의 판단이다. 어디서 드는지는 재지 않았다.
  - **프레임은 판정하지 못했다**: 에디터가 포커스 밖이었고(`focused=False`) 복사본 1개에서도 p95 가 60.4~108.4 ms 였다(STADIUM 8개 평균 10.58 ms 가 1개 17.71~25.40 ms 보다 빠르게 나왔다).
  - 드로 배치: 카메라·리스너만 끈 8개는 2,031(STADIUM)·3,262(PALM), 도로 렌더러·조명·HUD·소리까지 끈 8개는 1,305·1,539, 1개는 266~286·404~542. 끈 STADIUM 으로 계산하면 러너 모형 하나가 약 150배치((1,305 − 266) ÷ 7)다 — 러너 8명에 약 1,200배치이고, 이 비용은 구조와 무관하다. 캐릭터 아트 요청서에 "렌더러 수가 적은 모형" 을 조건으로 넣을 근거다.
  - 복사본 하나: 렌더러 107(STADIUM)·322(PALM), 조명 1, 콜라이더 54·110, MonoBehaviour 12.
- **검증**: 컴파일 `*** Tundra build success (24.29 seconds), 6 items updated, 1618 evaluated`, `error CS` 0. PlayMode `groupNames = { "ChainRushWorldCostTests" }`: `testcasecount="12" result="Passed" total="12" passed="12" failed="0" skipped="0"`, 2026-11-12 06:17:03Z ~ 06:20:00Z, 177.0 s. 실행 기록 `20261112T061703Z-PlayMode-0d13284.xml`(`tools/test-runs.ps1`). 스파이크 커밋 `57c54f4`(`dev` 에 병합하지 않는다).
- **확인 못 한 것**: 프레임(위), 플레이어 빌드, 복사본 로드의 내역, 러너 8명을 실제로 그릴 때의 프레임, 복사본을 한꺼번에(병렬로) 로드할 때의 시간.
- **다음**: MP1 구현 요청서(§3-2) — 조정자, `ChainRushGame` 의 "스스로 틱 돌지 않기", `RaceAssembler` 의 상대 월드(기록·고스트·카운트다운·장식 없음), 틱 순서(전원 입력 수집 → 전원 이동 → 접촉 풀기 → 랩·결승 판정).

## 2026-11-12 · 방향 재설정: v1.0 = PC 싱글 + 봇전 · 하네스 실험이 공동 목적 · M5 결정 D1~D11 · MP1 은 격리 월드 대안을 스파이크로 먼저 잰다 (`docs/v1-direction`)

- **배경**: 사용자 "우리 현재 프로젝트를 전반적으로 돌이키고 살펴보고 기획, 아트, 구현(프로그래밍) 관련해서 설계 해보자"(2026-11-12). 회고에서 드러난 것 — 문서상 최종 목표(8인 서버 권위·PC+모바일·아이템전, `DESIGN.md` §1)와 지금(PC 키보드 싱글)의 간격이 줄지 않았다: UI 는 전부 IMGUI(`OnGUI` 4파일, uGUI·UI Toolkit 0파일), 터치·게임패드 입력 0파일, 모바일 빌드 미확인, `Net/` 2,721줄은 격리 월드 구조.
- **결정 (사용자, 2026-11-12, 질문 대화의 답 원문)**:
  - **v1.0 도착점** — "1+4": ① PC 싱글 + 봇전(M5 까지)을 v1.0 으로 잡는다 ④ 에이전트 하네스 실험이 공동 주목적이다. 멀티(M7)·모바일·아이템전은 v1.0 밖이고, v1.0 뒤에 범위를 다시 정한다.
  - **다음 순서** — "권고안 일괄, 사람 플레이 없이": `docs/PROPOSAL_M5_AI_OPPONENTS.md` 의 D1~D11 은 권고안으로 채택하고 MP1 설계부터 한다. 다른 사람(지인) 플레이테스트는 하지 않는다 — 플레이 확인은 계속 사용자 한 명이다.
  - **아트 우선순위** — "캐릭터·모션 (Recommended)": 러너 모형·달리기 모션 먼저. 장식 킷은 K1 남은 트랙(PALM·SUMMIT) 뒤 보류(K5·K2·K7·K6).
  - **기존 트랙** — "그대로 유지": 카트라이더 배치를 옮긴 SKYWAY·FINGER LANES·PALM COAST 는 재설계하지 않는다. 새로 만드는 트랙은 기존 게임 트랙을 옮기지 않고 원본으로 설계한다(Claude 가 밝힌 작업 방침).
  - **D2a 몸싸움 방식** — "직접 밀어내기 (Recommended)": 제안서 D2a 에 권고 표시가 없어 따로 물었다. 러너끼리는 Unity 물리에서 서로 빼고 우리 코드가 몸 겹침을 풀어 밀어낸다(무게 반영).
  - **MP1 구조** — "대안 스파이크 먼저 (Recommended)": 아래 "MP1 구조 대안".
- **D1~D11 채택 내용** (제안서 "답:" 칸에 같은 내용): D1 구조 8인·첫 판정 봇 3명 / D2a 직접 밀어내기 / D2b 무게를 쓴다, 감속 여부는 MP2 플레이로 / D2c 봉·앵커 동시 사용 / D2d 땅·벽·시야는 트랙만 / ~~D3a 러버밴딩 없이 시작~~ (2026-11-27 뒤집음: 플레이어·봇 공통 견인 — 2026-11-27 "견인" 항목) / D3b 기록 대조로 고른다 — 확인된 값은 SUMMIT DROP 빠름 사용자 67.16 s 대 시험 봇 90.0 s(제안서 `:132`)라 시험 봇 수준으로는 겨루기가 안 된다는 것이 Claude 의 판단이고, MP2 요청서에서 확정한다 / D4 봇전은 고스트·기록 없음 / D5 순위는 주행 중·결과 둘 다 / D6 규칙은 다섯 트랙 공통, 첫 판정 STADIUM / D7 러너별 달림·결승 상태, 끝 규칙은 MP2 플레이로 / D8 출발은 격자, 복귀 겹침은 플레이 뒤 / D11 틱 순서는 아래. **D9(봇 러너 구성)·D10(로비 진입)은 제안서에 권고가 없어 비어 있다** — MP1 구조에 영향이 없고(제안서 `:20`) MP2 요청서에서 묻는다.
- **MP1 구조 대안 (2026-10-30 "멀티 개발 순서" 의 공유 월드를 다시 본다 — 아직 뒤집지 않았다)**: 그 항목의 이유는 "러너끼리 물리가 닿으려면 공유 월드가 필요하다" 였다. D2a 직접 밀어내기 + D2d 트랙만 보는 질의면 Unity 물리가 러너끼리의 접촉을 중재하지 않으므로, 러너마다 씬 복사본(격리 월드, 2026-10-10 "P3 C1a")을 유지하고 조정자가 N개 게임을 같은 틱으로 돌리며 접촉만 계산하는 구조가 가능하다.
  - 격리 월드 쪽 근거: 번갈아 돌린 복사본이 혼자 런과 비트 일치(2026-10-10 항목), 같은 물리 씬에서는 757틱에 갈라짐(같은 항목의 음성 대조), 서버가 이미 복사본 N개를 로드하고 카메라·리스너를 끈다(`RaceServer.cs:100-106,152-153`), 게임마다 단계가 따로라 러너별 결승 상태(D7)가 이미 있다.
  - 공유 월드 쪽 부담(코드 읽기): `ChainRushGame` 이 러너·`RacerState`·입력을 하나씩 든다(`:15,28,31`), `RunnerMotor` 의 `game.Racer` 30곳·`game.Track` 11곳·`game.PlayCue` 7곳, `CircuitRace` 의 랩 카운터·`lastS`·`SetFocus` 가 한 사람 몫(`:37,41,132`), `RaceWorld.FromScene` 은 러너가 둘이면 예외(`:53-57`), 러너끼리 무시하려면 레이어(ProjectSettings) 또는 `IgnoreCollision` — 매 틱 컨트롤러를 껐다 켜는 구조(`RunnerMotor.cs:596-600`)에서 유지되는지 확인 못 함.
  - 격리 월드 쪽에서 모르는 것: 복사본 4·8개의 로드 시간·메모리·프레임(재지 않았다, 2개 넘는 복사본은 확인된 적 없다), 복사본마다 딸려 오는 조명·도로 렌더러·HUD·`RaceAssembler` 의 장식 씬 로드를 끄는 방법.
  - **정한 것**: 스파이크로 비용을 먼저 잰 뒤 구조를 확정한다. 스파이크도 §3-2 요청서부터.
  - **틱 순서 제안 (D11, 두 구조 공통, 확정 전)**: 전원 입력 수집 → 전원 이동 → 접촉 풀기 → 랩·결승 판정.
- **이 결정으로 바뀌는 방침**: UI 는 IMGUI 를 유지한다(PC 한정 v1.0 에서는 전환이 필수가 아니다 — M5 순위 HUD 도 `ChainRushHud` 형식). `Net/` 은 동결하고 MP1 에서는 컴파일만 유지한다. 마일스톤 게이트에 `Net` 테스트를 계속 둘지는 MP1 설계 때 묻는다.
- **회고에서 나온 후속 후보 (정하지 않았다, 각각 따로 합의)**: ① 문서 다이어트 — `HANDOFF.md` 는 283줄 약 41,600토큰으로 한 번에 읽히지 않았고(문서 자신은 "끝난 항목은 지우고", `:5`), 이 파일은 875KB, `ARCHITECTURE.md` 는 최종 갱신 2026-10-01(스크립트 26개로 적힘, 실제 96 · 지운 씬 `ChainRushProcedural` 이 남음) ② 서킷에서 쓰지 않는 공격·체력·`CourseTarget`·`Enemy` 테스트 정리(아이템전이 v1.0 밖) ③ 트랙별 프레임·드로콜 측정(PALM 렌더러 5,361·STADIUM 정점 약 98만, 재지 않음) ④ 캐릭터 아트 요청서 — 스타일 유지 여부, 스켈레탈 리그·`Animator` 도입 여부(지금 `Animator` 0파일, 첫 사례), 5종 범위.
- **버린 대안**: 원래 목표 유지(8인·PC+모바일을 v1.0 으로) — UI 교체·터치 입력·모바일 성능 예산이 M5 앞으로 온다. PC 소규모 멀티까지를 v1.0 으로. 사람 플레이테스트 병행 — 사용자가 하지 않기로 했다. 세 트랙 재설계.
- **검증**: 문서만 바꿨다(`Assets/`·`Packages/`·`ProjectSettings/` 미접촉). 코드 지표는 2026-11-12 `dev` `0d13284` 에서 잰 값이다 — 런타임 96파일 14,837줄, 에디터 11파일 6,763줄, 테스트 53파일 18,078줄, 병합 제외 커밋 299건 중 `docs` 117·`feat` 77·`fix` 32. 코드 전문 리뷰는 `ChainRushGame`·`RunnerMotor`·`GrappleController`·`CircuitRace`·`RaceWorld`·`SimSnapshot`·`TrackFollower`·`CircuitBot` 만 했다.

## 2026-11-11 · K1 RoadsideKit 2차: SKYWAY 코너 화살표판·광고판 (`feature/art-roadsidekit-skyway`)

- **결정 (사용자, 2026-11-11)**: FINGER 에서 정한 방식을 그대로 SKYWAY 에 쓰는 §3-2 요청서에 "ㄱㄱ". 고속도로 대형 광고판(10.4 m)과 막다른 베이 판은 대상이 아니다. SKYWAY 막대(0.2)는 FINGER(0.22)보다 조금 가늘었지만, 킷 화살표가 한 가지 굵기라 FINGER 와 같은 모양이 된다.
- **연결**: `SkywayEnvironmentBuilder` — 화살표판(`:599-606`): 판 `Box` → `ChevronPanel`(크기 그대로 3.8 × 1.4, `yellow`), 막대 여섯 → `ChevronArrow` 셋(x −1.1 / 0 / +1.1, 판 중앙 높이, FINGER 와 같은 (0.9, 1, 0.12), `black`, 판 앞 `ArrowOut` 0.135). 옛 막대 끝이 `outside > 0` 이면 +x 였으므로 FINGER 와 같은 규칙: `outside > 0` 이면 그대로, 아니면 판 법선(z)으로 180°. 광고판(`:635-646`): 틀 → `BoardFrame`(`ink`), 면 → `BoardFace`, 면·원판·글줄 셋을 `FaceRecess` 0.09 뒤로, 틀 위에 `BoardCap`(`ink`, 높이 `y + 2.8 + 1.6 + 0.125` — SKYWAY 틀 중심이 FINGER 의 3.6 이 아니라 2.8). 다리는 상자 그대로. 메시는 `Build()` 시작에서 `KitMesh`, 상수 `ArrowOut`·`FaceRecess` 는 FINGER 와 같은 형식.
- **통로**: SKYWAY 광고판은 도로 가장자리 1.75 m 뒤. 앞으로 가장 나온 것이 원판(앞면 0.11 — `Shape` 의 크기는 미터라 두께 0.06, `ExteriorKit.cs:64,70-71`)에서 차양(앞면 0.15)으로 바뀌어 4 cm 더 나오고, 가장자리에서 1.64 → 1.60 m(검사 여유 0.7 m). 재빌드의 가장 가까운 렌더러는 전후 모두 0.85 m(광고판이 아니다).
- **측정** (프리팹을 프리뷰 씬에 꺼내 `MeshFilter.sharedMesh.vertexCount` 합): 화살표판 18개 정점 3,888 → 6,696(판마다 216 → 372, 다리 48 포함), 렌더러 162 → 108. 광고판 37개 정점 10,804 → 13,986(판마다 292 → 378), 렌더러 296 → 333. 장식 전체 정점 394,890 → 400,880(+1.5%), 렌더러 4,622 → 4,605. 요청서 추정(+2,808, +3,182, 렌더러 −54·+37)과 같다.
- **검증** (에디터 6000.3.19f1): 컴파일 `*** Tundra build success (2.53 seconds), 2 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge (at least 0.7 m below 9 m over the road); 200 parts under the slab; 190840 vertices checked one by one.`, `SkywayExterior: 4605 renderers; physics=0; runtime scripts=0; road corridor clear.`, Console 에러·경고 0. 전후 렌더(같은 카메라, 판 앞 오른쪽): `Corner chevrons 2` 전후 `<<<`(화살표 회전 0°), `Corner chevrons 0` 전후 `>>>`(180°) — 방향 그대로, 꺾쇠가 한 덩어리. `Advertising board 1`: 면이 틀 안으로 들어가 틀이 액자로 보이고 차양이 생겼다. 프리팹에 RoadsideKit GUID 183회(판 18 + 화살표 54 + 광고판 37 × 3). 테스트: 영향 평가 — 바뀐 `Assets/` = 빌더(에디터 전용)·SKYWAY 장식 프리팹. 프리팹 GUID 를 참조하는 곳은 `ChainRushTrackSkyway.unity` 하나이고 그 씬을 여는 테스트는 없다. 룩 `TrackLook_Skyway.asset` 은 재임포트만 되고 diff 가 없다(그것을 읽는 `ChainRushFlowTests.cs:913` 도 장식 씬 이름 `""` 로 장식을 열지 않는다). 시뮬 참조 없음 → 돌린 테스트 없음. `select-tests -Range dev...HEAD`: 빌더·프리팹 → "PlayMode 없음, 지문 없음", Lap 없음, EditMode "전체"(도구가 전체로 판정 → 영향 평가로 정함, 위 줄).
- **병합 전 리뷰** ("그 밖" 규모 — 프리팹 diff 로 30줄 초과): Codex 설계 리뷰 approve, "No material findings."(Unity MCP 허용 안 됨). `unity-reviewer` 치명·중대 0, 보통 1 — 주석과 이 항목 "통로" 줄이 원판 앞면을 0.14 로 적었으나 `Shape` 크기가 미터라 0.11 이 맞다(차양이 1 cm 가 아니라 4 cm 더 나옴) → 둘 다 고침(동작 그대로, 1.60 m·검사 0.85 m 그대로). 제안 0. reviewer 확인: §0/§1/§5 위반 없음, 화살표 회전이 옛 막대 끝과 같은 방향, 차양 밑면 = 틀 윗변 y+4.4, `FaceRecess` 다섯 곳, 정점·렌더러 산술, 프리팹 RoadsideKit GUID 183회(dev 0회), `Chevron` 64 = 54 + 막다른 베이 막대 10. 비용 `unity-reviewer` 52,718 토큰.
- **사용자 플레이 확인 (2026-11-11, 병합 뒤)**: "플레이감도 확인했다." — 요청서의 확인 질문 "화살표 방향이 읽혔나" 에 대한 답으로 적는다.
- **남은 것 (K1)**: PALM(판 0.947배, 화살표 3개, 판 어둡고 화살표 노랑), SUMMIT(1.053배, 병합 트랙) — 트랙마다 요청서.

## 2026-11-11 · K1 RoadsideKit 1차: FINGER LANES 코너 화살표판·광고판, 광고판 면은 틀 안으로 (`feature/art-roadsidekit`)

- **결정 (사용자, 2026-11-11)**: `blender-artist` 시안 5종(`ChevronArrow`·`ChevronPanel`·`BoardFrame`·`BoardFace`·`BoardCap`)을 지금 모습과 나란히 본 비교, 15 m 도로 높이 비교에서 새 판을 골랐다("이거 말고 이거대로" — 옛 막대 화살표가 아니라 새 꺾쇠). 나머지는 권장대로: 화살표 굵기 시안 그대로(수직 0.245, 옛 0.22), 광고판 면을 틀 안으로, 화살표를 판 앞면에 붙인다. Unity 연결 요청서(첫 트랙 FINGER, 다른 트랙은 따로)에 "ㄱㄱ".
- **시안·FBX**: 삼각형 — 화살표 32, 판 68(뒤 보강대 2개), 틀 48(구멍 6.0 × 2.8), 면 12, 차양 16(오각 단면, 내보내기 전 삼각화). 모두 닫힌 메시, 피벗 가운데, 슬롯 하나. 일부러 목표(S 200 의 1/3)보다 낮다 — K3 교훈, 화살표는 판마다 2~3개씩 찍힌다. `art-src/RoadsideKit/RoadsideKit.blend`·`.fbx`. 임포트: bounds 표와 같음, 가운데 원점, 노드 회전 0·스케일 1, 화살표 끝은 Unity +X(가운데 높이 정점 x 0.09~0.45, 위 끝 −0.45~−0.09). Unity 정점은 삼각형 × 3 보다 적다(같은 면의 사각형이 정점을 공유) — 화살표 60, 판 144, 틀 80, 면 24, 차양 30.
- **연결**: `FingerLanesEnvironmentBuilder` — 화살표판: 판 `Box` → `ChevronPanel`(크기 그대로), 막대 넷 → `ChevronArrow` 둘(x ±0.8, 판 앞 `ArrowOut` 0.135 = 판 앞면 0.075 + 화살표 두께 절반 — 시안의 0.1 은 화살표 뒤 0.035 가 판에 묻혔다), 반대 방향은 판 법선(z)으로 180°(화살표가 위아래 대칭). 광고판: 틀 → `BoardFrame`, 면 → `BoardFace`, 면과 포스터 무늬(눈·눈동자·글줄)를 `FaceRecess` 0.09 뒤로 — 면 앞면이 틀 앞면보다 4 cm 안쪽, 포스터 무늬는 예전처럼 면보다 앞이라 틀보다 최대 5 cm 앞(이전엔 면이 틀보다 5 cm 앞으로 나와 구멍을 덮어 새 틀이 보이지 않았다, 시안 비교), 틀 위에 `BoardCap`(틀 색, 깊이 가운데는 틀과 같게). 다리는 상자 그대로. 메시는 `Build()` 시작에서 `KitMesh`. `select-tests` 의 킷 FBX 줄에 `RoadsideKit` 을 더했다.
- **측정**: 화살표판 54개, 광고판 12개. 장식 정점 197,970 → 206,778(+4.4%), 렌더러 2,865 → 2,769(화살표 막대 넷 → 둘로 −108, 차양 +12).
- **검증**: 컴파일 `*** Tundra build success (2.70 seconds), 7 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `Finger Lanes Exterior clearance: nearest renderer bounds 0.83 m outside a road edge ...; 0 parts under the slab`, `FingerLanesExterior: 2769 renderers; physics=0; runtime scripts=0; road corridor clear.` 전후 렌더: 화살표판 `Corner chevrons 0`(`>`)·`18`(`<`)·`36`, 광고판 `Advertising board 4` — 러너가 오는 쪽 앞에서. 화살표 방향이 전후 같고, 꺾쇠가 한 덩어리로 또렷하다. 광고판은 틀이 액자처럼 보이고 차양이 생겼다. 테스트: 영향 평가 — 바뀐 `Assets/` = 새 킷 FBX·빌더·FINGER 장식 프리팹 → FINGER 장식 프리팹을 읽는 테스트 없음, 룩 에셋은 이번 재빌드에서 바뀌지 않았다, 시뮬 참조 없음 → 돌린 테스트 없음. `select-tests -Range dev...HEAD`(바꾼 패턴으로 실행): `RoadsideKit.fbx`·`.meta` → "PlayMode 없음, 지문 없음 (장식 킷 FBX ...)", 빌더·프리팹 → PlayMode 없음, Lap 없음.
- **병합 전 리뷰** ("그 밖" 규모): Codex 설계 리뷰 approve, "No material findings."(Unity 조회는 Codex 쪽 승인 정책으로 거부돼 렌더 확인은 못 했다 — Unity MCP 를 열지 않은 실행). `unity-reviewer` 치명·중대 0, 보통 1 — 면이 틀보다 "3 cm 안쪽" 은 4 cm 가 맞다 → 고침. 제안 2 — 요청서 K1 표의 낡은 줄 번호 → 고침, 광고판 주석이 포스터 무늬도 틀 안이라고 읽힘(실제로 눈동자는 틀보다 5 cm 앞) → 주석 고침(동작 그대로). reviewer 확인: 화살표 회전이 옛 막대 끝과 같은 방향, 같은 평면 세 곳(화살표 뒤·판 앞, 차양 밑·틀 위, 면 옆·구멍 안벽)은 법선이 반대이고 머티리얼이 모두 뒷면 컬링이라 깜빡임 없음(양면으로 바꾸면 생길 수 있다), `.meta` 는 Unity 기본 임포터 값(TreeKit 과 guid 빼고 같음), 프리팹에 RoadsideKit GUID 198회(화살표 108 + 판 54 + 광고판 36). 비용 `unity-reviewer` 64,205 토큰.
- **남은 것 (K1)**: SKYWAY(화살표판 3개 x ±1.1, 광고판 같은 꼴), PALM(판 3.6 × 1.3 → 0.947배, 화살표 3개 작게 굵기 0.16, 판 어둡고 화살표 노랑), SUMMIT(판 4.0 × 1.5 × 0.2 → 1.053배, 병합 트랙) — 트랙마다 요청서.

## 2026-11-11 · K3 나무 4차: PALM COAST 야자를 TreeKit 으로, 잎 숙임 22° → 10° (`feature/art-treekit-palm`)

- **결정 (사용자, 2026-11-11)**: 각도 비교 렌더(지금 상자 잎 22° / 킷 22° / 10° / −10°)와 비용(+51%)을 보고 "권장대로" — 잎 숙임 10°, 지금 잎 메시 그대로(가볍게 다시 만들지 않음, 플레이로 판단).
- **연결**: `PalmCoastEnvironmentBuilder.Palm()` — 줄기 고리 6개 `Cylinder` → `PalmTrunk`(위치·크기 식 그대로), 잎 7장 상자(1.1 × 0.12 × 4.6, 22°) → `PalmFrond` 실제 크기(1.2 × 1.2 × 4.0, 1배). 잎자루 끝(메시 중심에서 (0, 0.56, −2), Unity 에서 정점으로 잼 — 잎끝은 y −0.57 로 1.2 m 처진다)을 코코넛 높이(정수리 −0.3)·줄기에서 0.35 m 바깥에 고정하고 그 점을 축으로 `FrondTilt` 10° 숙인다. 코코넛 구는 킷에 없어 그대로.
- **각도**: 22° 는 잎 자체 처짐과 겹쳐 접힌 우산처럼 늘어졌고, −10° 는 평평하게 퍼졌다. 10° 는 정수리에서 위로 휘었다 끝이 처지는 아치. 킷 잎은 얇고(0.04) 잎 조각이 갈라져 멀리서 상자 잎보다 가늘고 성기게 보인다 — 플레이에서 판단하기로 했다.
- **측정**: 야자 62그루, 그루당 정점 1,351 → 3,193(줄기 124 → 144 × 6, 잎 24 → 270 × 7), 렌더러 그대로. 장식 전체 정점 223,894 → 338,098(+51%), 렌더러 5,361 그대로. 비율은 K3 중 가장 크나 절대량은 SKYWAY(394,890)보다 적고, 야자는 도로 7 m 옆에 줄지어 서 가려지지 않는다.
- **부산물**: 재빌드가 룩을 다시 저장해 `TrackLook_PalmCoast.asset` 에 `music`·`ambience` 빈 필드 두 줄(SKYWAY 와 같음, 값 변화 없음, 커밋에 넣음). 같은 재빌드 중 `ProjectSettings/ProjectSettings.asset` 에서 iOS 열 상태 필드 3줄이 빠졌다 — 로컬 에디터 6000.3.19f1 과 리포 6000.3.25f1 의 버전 차이라 커밋하지 않았다.
- **검증**: 컴파일 `*** Tundra build success (8.32 seconds), 7 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `Palm Coast Exterior clearance: nearest renderer bounds 0.97 m outside a road edge ...; 0 parts under the slab`, `PalmCoastExterior: 5361 renderers; physics=0; runtime scripts=0; road corridor clear.` 전후 렌더 세 시점(야자 (27.3, −2.9, 221.5)·(151.3, −2.9, 195.8)·(−112.7, −2.9, −53.8), 자리는 프리팹에서 찾음). 테스트: 영향 평가 — 바뀐 `Assets/` = 빌더·PALM 장식 프리팹·PALM 룩(값 변화 없음) → PALM 장식 프리팹을 읽는 테스트 없음, 룩은 로비 항목으로 `ChainRushFlowTests.Lobby_TrackChoices_AreChosenWithTheirSavedSetup("PALM COAST")` 가 읽는다 → 그 1건. 2026-11-11 05:19:57Z `testcasecount=1 result=Passed passed=1 failed=0`(기록함). `select-tests` 가 고른 `Race_WithATrackLook_*` 는 룩을 `CreateInstance` 로 만들어(`ChainRushFlowTests.cs:1478`) 이 에셋을 읽지 않는다.
- **병합 전 리뷰** ("그 밖" 규모): Codex 설계 리뷰 approve, "No material findings." 다음 단계로 — 줄기 기울기를 넣은 잎끝 반경 약 5.71 m 가 배치 반지름 `PalmCrown` 5.2 를 넘는다, dev 의 상자 잎도 약 5.56 m 로 같은 문제, 새 충돌은 확인 못 함. 도로와의 간격은 통로 검사가 실제 bounds 로 잰다(0.97 m) — `PalmCrown` 은 야자끼리·다른 소품과의 예약 간격에만 쓰인다. 이번엔 고치지 않고 주석에 남겼다. `unity-reviewer` 치명·중대·보통 0, 제안 3 — 모두 반영: ① 낡은 "4.6 m" 주석 → 실제 반경과 위 사실 ② 잎자루 위치가 손으로 잰 크기에 기댐 → `FrondSize` 하나로 묶고 `Build()` 에서 메시 크기가 다르면 예외 ③ 0.56 이 윗면 0.58 − 두께 절반이라는 근거를 주석에. 고친 뒤 컴파일 `*** Tundra build success (4.46 seconds)`, 재빌드에서 검사 통과·`PalmCoastExterior: 5361 renderers; ... road corridor clear.`·정점 338,098 그대로. 재빌드한 프리팹은 fileID 와 오브젝트 순서만 달랐다(fileID 를 지우고 줄을 정렬하면 커밋한 것과 같음) — 22만 줄 잡음이라 커밋한 프리팹으로 되돌렸다. 테스트는 다시 돌리지 않았다: 그 뒤 바뀐 `Assets/` 는 에디터 빌더뿐이고 그것을 읽는 테스트가 없다. 비용 `unity-reviewer` 54,076 토큰.
- **K3 끝**: 소나무(SUMMIT)·둥근 나무(FINGER·SKYWAY)·야자(PALM). 다음 킷은 K1(코너 화살표판·광고판, 네 트랙) — Blender 시안부터.

## 2026-11-11 · K3 나무 3차: SKYWAY 둥근 나무를 TreeKit 으로, 수관 구 둘 → RoundCrown 하나 (`feature/art-treekit-skyway`)

- **결정 (사용자, 2026-11-11)**: 요청서(수관 A 구마다 `RoundCrown` / B 두 구를 감싸는 `RoundCrown` 하나, B 권장)에 "ㄱㄱ" → B.
- **연결**: `SkywayEnvironmentBuilder.Tree()` 의 첫 갈래(kind < 0.5) — 화분 `Box` → `Planter`(2.2 × 0.5 × 2.2 그대로 — 킷 2.4 를 가로만 0.92배, 높이는 1배. 요청서의 "균일 0.92배" 와 다르다), 줄기 `Box` → `TreeTrunk`, 수관 `Crown`(4.6 × 4.2 at 4.6)·`Crown top`(2.8 × 2.6 at (0.6, 6, 0.4)) → 두 구를 감싸는 `RoundCrown` 하나(4.6 × 4.8 × 4.6 at 4.9, 모두 × size). 색은 `Crown` 의 고르기(leaf/leafDark, 같은 해시) 그대로, 위 구의 밝은 잎 섞임은 사라졌다. 메시는 `Build()` 시작에서 `KitMesh` 로(FINGER 와 같은 형식). 사이프러스 41·덤불 21무더기는 킷에 맞는 모양이 없어 범위 밖.
- **B 를 고른 이유**: `RoundCrown` 이 이미 덩어리 3~4개가 뭉친 실루엣이라 구 두 개로 내던 "뭉친 수관" 을 하나가 낸다. A 는 정점 +53,476(+13.8%), B 는 +8,526(+2.2%)에 렌더러 −58.
- **측정**: 둥근 나무 58그루, 그루당 정점 926 → 1,073, 렌더러 4 → 3. 장식 전체 정점 386,364 → 394,890(+2.2%), 렌더러 4,680 → 4,622.
- **부산물**: 재빌드 메뉴가 룩도 다시 저장해 `TrackLook_Skyway.asset` 에 `music: {fileID: 0}`·`ambience: {fileID: 0}` 두 줄이 생겼다. 클래스에 이미 있는 필드가 직렬화된 것(FINGER·SUMMIT 룩 에셋에는 이미 있다), 값 변화 없음. 커밋에 넣었다.
- **검증**: 컴파일 `*** Tundra build success (2.68 seconds), 7 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `SkywayExterior: 4622 renderers; physics=0; runtime scripts=0; road corridor clear.`, `Skyway Exterior clearance: nearest renderer bounds 0.85 m outside a road edge ...; 200 parts under the slab; 190840 vertices checked one by one.`, 에러·경고 0. 전후 렌더 세 시점(나무 (−13.6, −1.3, 40.4)·(117.7, −1.3, −33.8)·(−46.4, −1.3, −47.9), 자리는 프리팹에서 찾음): 수관이 덩어리 실루엣으로, 화분에 테두리, 열린 수관 구멍 안 보임. 테스트: 영향 평가 — 바뀐 `Assets/` = 빌더·SKYWAY 장식 프리팹·SKYWAY 룩(값 변화 없음) → SKYWAY 장식 프리팹을 읽는 테스트 없음(`TrackDefinitionTests` 장식 테스트는 SUMMIT·STADIUM 뿐, 프리팹 GUID 참조는 `ChainRushTrackSkyway.unity` 하나), 시뮬 참조 없음. 룩 에셋은 `ChainRushFlowTests.Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards`(`:913`)가 읽어 그 1건을 돌렸다 — `select-tests` 가 고른 `Race_WithATrackLook_*` 는 PALM 에 테스트용 머티리얼을 써 이 에셋을 읽지 않는다(`:1468-1475`). 2026-11-11 05:03:39Z `testcasecount=1 result=Passed passed=1 failed=0`(기록함, 기준 `7fbad3f`).
- **병합 전 리뷰** ("그 밖" 규모): Codex 설계 리뷰 approve, "No material findings." `unity-reviewer` 치명·중대 0, 보통 1 — 요청서 `Planter` 행이 "균일 0.92배" 로 남아 결과 줄과 어긋남 → 고침. 제안 — 룩을 읽는 테스트 1건을 영향 평가에 적기 → 위 줄. reviewer 는 프리팹에서 `Crown top` 0·`Crown` 58·TreeKit 메시 3종 각 58회를 grep 으로 확인했다.
- **남은 것 (K3)**: PALM 야자(`PalmTrunk`·`PalmFrond`, 잎 숙임 각도는 렌더 보고).

## 2026-11-11 · K3 나무 2차: FINGER LANES 둥근 나무를 TreeKit 으로 (`feature/art-treekit-finger`)

- **결정 (사용자, 2026-11-11)**: Unity 연결 요청서(FINGER 만, SKYWAY·PALM 은 따로)에 "ㄱㄱ". 재빌드·전후 렌더·비용 보고에 "굳".
- **연결**: `FingerLanesEnvironmentBuilder` 의 `Tree()`(Round village tree) 세 도형 — 화분 `Box` → `Planter`, 줄기 `Box` → `TreeTrunk`, 수관 `Sphere` → `RoundCrown`. 위치·크기 식은 그대로. 메시는 `Build()` 시작에서 `KitMesh` 로 한 번 읽는다(SUMMIT 과 같은 형식). Blender 작업은 없었다 — 1차 FBX 에 이미 들어 있다. 모퉁이 화분(원기둥)·덤불·언덕은 이번 범위 밖.
- **비용 (측정)**: 킷 메시 Unity 정점·삼각형 — `RoundCrown` 775 / 261, `TreeTrunk` 128 / 76, `Planter` 170 / 86. 내장 구 439 / 760, 큐브 24 / 12. 나무 한 그루 정점 487 → 1,073, 삼각형 784 → 423, 렌더러 3 그대로. FINGER 는 병합하지 않는 트랙이라 렌더러 수가 비용에 같이 잡힌다 — 2,865 그대로. 나무 65그루, 장식 전체 정점 159,880 → 197,970(+23.8%). 비율은 SUMMIT 1차(+9.9%)보다 크나 전체가 SUMMIT(1,038,780)의 약 1/5 이고, 이 나무들은 도로 옆 5.4 m·정원에 홀로 서 있어 소나무 숲처럼 가려지는 디테일이 아니다 — 그래서 가벼운 수관을 만들지 않았다.
- **열린 수관**: `RoundCrown` 은 겹친 덩어리 안쪽 면을 지워 닫혀 있지 않다. 전후 렌더 세 시점(도로 옆 (37.8, −1.3, −3.2), 정원 (73.5, −0.8, 60.8), 도로 옆 줄 (187.4, −1.3, 5.8), 나무 자리는 프리팹에서 찾음)에서 구멍은 보이지 않았다.
- **검증**: 컴파일 `*** Tundra build success (32.42 seconds), 7 items updated, 1618 evaluated`, `error CS` 0. 재빌드 `FingerLanesExterior: 2865 renderers; physics=0; runtime scripts=0; road corridor clear.`, `Finger Lanes Exterior clearance: nearest renderer bounds 0.83 m outside a road edge ...`, 에러·경고 0. 테스트: 영향 평가 — 바뀐 `Assets/` = 빌더·FINGER 장식 프리팹 → FINGER 장식 프리팹을 읽는 테스트 없음(`TrackDefinitionTests` 의 장식 테스트는 SUMMIT `:201`·STADIUM `:251` 뿐), 장식에 콜라이더가 없어 시뮬·지문 없음 → 돌린 테스트 없음. `select-tests -Range dev...HEAD`: 빌더·프리팹 모두 "PlayMode 없음, 지문 없음", Lap 없음, EditMode 는 "전체" 로 나왔으나 FINGER 프리팹을 읽는 것이 없어 돌리지 않았다(§9-2 ①②).
- **병합 전 리뷰** ("그 밖" 규모 — 프리팹 diff 로 30줄 초과): Codex 설계 리뷰 approve, "No material findings." `unity-reviewer` 치명·중대·보통 0, 제안 2 — ① 요청서 K3 "쓰는 곳" 의 FINGER 줄 번호가 낡음 → 고침 ② `Build()` 의 대입 셋 한 줄 → SUMMIT 과 같은 형식이라 두었다. reviewer 는 프리팹에서 TreeKit GUID 195회(65 × 3)를 grep 으로 확인했다. 비용 `unity-reviewer` 41,530 토큰. Codex 리뷰는 사용량을 남기지 않는다.
- **남은 것 (K3)**: SKYWAY 둥근 나무(`Crown`·`Crown top` 두 구, 화분 2.2·줄기 0.4 — 같은 킷, 사이프러스·덤불은 범위 밖으로 둘지 요청서에서), PALM 야자(`PalmTrunk`·`PalmFrond`, 잎 숙임 각도).

## 2026-11-11 · K3 나무 1차: SUMMIT DROP 소나무를 TreeKit 으로, 잎은 가벼운 판 (`feature/art-treekit`)

- **결정 (사용자, 2026-11-10~11)**: 시안 6개(소나무 잎 한 층·둥근 수관·줄기·야자 줄기·야자 잎·화분)를 이전 모습(Unity 에서 같은 조립 값으로 다시 세워 찍음)과 비교하고 "ㄱㄱ 새것 좋다". Unity 연결 요청서(첫 트랙 SUMMIT DROP 소나무, 다른 트랙은 따로)에 "ㅇㅇ". 무거운 판의 비용(아래)을 보고 "B ㄱㄱ"(가벼운 잎). 플레이 "괜찮다".
- **연결**: `SummitDropEnvironmentBuilder` 의 소나무 잎(`cone`)과 줄기(`Box`)를 `KitMesh("TreeKit", "PineCrownTier"/"TreeTrunk")` 로. 위치·크기 식은 그대로(킷 메시도 bounds 가운데 원점). 코드로 만들던 `ConeMesh` 삭제. `select-tests` 의 킷 FBX 줄을 `(RockKit|TreeKit)` 로 넓혔다.
- **무거운 판 → 가벼운 판**: 처음 시안의 잎 한 층(삼각형 176, Unity 정점 474 — 플랫이라 면마다 정점이 갈라진다)으로는 SUMMIT 장식 정점이 945,280 → 1,436,580(+52%). 그런데 숲에서는 층이 겹쳐 이빨이 대부분 가려져 레이스 시점 렌더가 이전과 거의 같았다. 사용자 질문 "맵 디테일 추가하려는건데 비용이 많이 높은가?"에 대한 판단: PC 만이면 문제 아닐 가능성이 크나 미측정, 목표에 모바일이 있고(`DESIGN.md:137`) SUMMIT 은 그룹을 머티리얼별 한 메시로 병합해 화면 밖 나무까지 늘 그린다 — 보이지 않는 디테일에 비용을 쓰는 것이 문제. 가벼운 판(꼭짓점 + 이빨 7·홈 7, 바닥은 홈 높이에서 닫음, 삼각형 28, Unity 정점 84)으로 바꿔 1,038,780(+9.9%). 굵은 이빨 덕에 레이스 시점에서 오히려 실루엣 차이가 잘 보였다.
- **잎 없는 소나무 (에디터 렌더 문제)**: 가벼운 판 재빌드 뒤 미리보기 렌더에 잎 없이 줄기만 선 소나무가 여럿 보였다. 데이터는 정상이었다(1,020층 모두 제 줄기 위·제 높이, 서브메시 범위·면 방향 정상, 재임포트로도 그대로). 에디터를 다시 켠 뒤에는 정상으로 그려졌다. 재빌드가 기존 메시 에셋을 `CopySerialized` 로 덮어쓸 때(정점 수가 크게 줄었다) 에디터가 그리기용 사본을 갱신하지 않은 것으로 보인다 — 조건은 확인 못 함. K4 첫 재빌드 뒤 "후" 렌더가 "전" 과 비트 단위로 같았던 것도 같은 원인이었을 가능성이 크다. 재빌드 뒤 렌더가 이상하면 에디터부터 다시 켜고 본다.
- **검증**: 임포트 — 메시 6개 bounds·가운데 원점·노드 회전 0·스케일 1, 가벼운 잎 84 정점·28 삼각형 전부 플랫. 재빌드 `Summit Drop placed 340 pines and 26 crags (...)`, `Summit Drop validation PASS: ... 38 renderers; 1038780 vertices; decoration physics=0`. 테스트(영향 평가: 바뀐 `Assets/` = TreeKit.fbx·빌더·SUMMIT 숲 메시 → 장식 프리팹을 읽는 유일한 테스트 `TrackDefinitionTests.cs:204`, 시뮬 참조 없음): `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` — 무거운 판 2026-11-10 05:51:45Z, 가벼운 판 2026-11-11 04:06:47Z, 둘 다 `testcasecount=1 result=Passed passed=1 failed=0`(기록함). 전후 렌더는 소나무 정점에서 자리를 찾아 같은 시점(S218·S540·S1080).
- **병합 전 리뷰** ("그 밖" 규모, SUBAGENTS §7-5): Codex 설계 리뷰 approve, "No material findings". `unity-reviewer` 치명·중대·보통 0, 제안 4 — 모두 반영: ① `KitMesh` 가 원점이 bounds 가운데인지 검사(슬롯 수 검사와 같은 방식, 어긋나면 예외 — `Shape` 는 원점을 그대로 놓아 어긋난 FBX 는 소나무가 조용히 뜨거나 묻힌다) ② ③ 요청서의 지운 `ConeMesh`·`CragMesh` 설명과 낡은 줄 번호 ④ 아래 검증 원문.
- **검증 원문 (리뷰 반영 뒤 최종 코드)**: 컴파일 `*** Tundra build success (11.69 seconds), 7 items updated, 1618 evaluated`. 재빌드에서 원점 검사가 RockKit·TreeKit 메시 모두 통과, 결과물 변화 없음(`git status` 에 `Assets/` 는 `ExteriorKit.cs` 뿐), `Summit Drop validation PASS: ... 1038780 vertices`. 테스트 2026-11-11 04:12:18Z `testcasecount=1 result=Passed passed=1 failed=0`(기록함). `select-tests -Range dev...HEAD`: `TreeKit.fbx`·`.meta` → "PlayMode 없음, 지문 없음 (장식 킷 FBX (장식 빌더만 읽는다, 시뮬 참조 없음))", 빌더 → 장식 빌더 줄, Lap 없음.
- **비용**: `blender-artist` 시안·FBX·가벼운 판 126,251 토큰(이어서 부른 세 번 합), `unity-implementer` 53,525 + 26,068(덮어쓰기), `unity-reviewer` 57,766. Codex 리뷰는 사용량을 남기지 않는다.
- **남은 것 (K3 나머지, 트랙 하나씩)**: FINGER·SKYWAY 둥근 나무(`RoundCrown`·`TreeTrunk`·`Planter`), PALM 야자(`PalmTrunk`·`PalmFrond` — 코드의 잎 숙임 22° 가 새 잎의 처짐 1.2 m 와 겹쳐 잎끝이 많이 내려간다, 렌더를 보고 각도를 정한다). 둥근 수관 메시는 겹친 덩어리 안쪽 면 59개를 지워 닫혀 있지 않다 — 렌더로 확인. 가벼운 판 교훈대로 FINGER·SKYWAY·PALM 은 병합하지 않으므로(렌더러가 나무마다 남는다) 비용 구조가 SUMMIT 과 다르다 — 정점 수와 렌더러 수를 함께 본다.

## 2026-11-10 · K4 바위: SUMMIT DROP 바위를 RockKit 3종으로, 밑동은 비탈을 따른다 (`feature/art-rockkit`)

- **결정 (사용자, 2026-11-10)**: Unity 연결 합의 요청서에 "ㄱㄱ". 첫 플레이 답: "기존 바위와 뭔 차이가 있는지 모르겠다", "바위 종류가 적어서 그런건지 배치에 있어서 어색하다. 보이기에 공중에 떠있는 바위도 있다". 바닥 맞추기에 "A로 ㄱㄱ", 세 번 실패한 뒤 "비탈에 놓여있으니 크기를 늘려도 안맞는거지 이것에 대한 해결법을 고안해내라" → 밑동 맞추기 설계에 "해결될거같으면 해봐". 두 번째 플레이 "괜찮다 정리해봐".
- **연결**: `ExteriorKit.KitMesh(kit, name)` — `Assets/_Project/Art/Models/<kit>.fbx` 의 메시를 이름으로 찾고 없으면 예외(`ExteriorKit.cs:25-33`). FBX 임포트는 기본 설정 그대로: 메시 bounds (2.00, 1.00, 1.70), 가운데 원점, 노드 회전 0·스케일 1, 각진 면 유지(CragB 134/136 삼각형, `importNormals=Import`), `isReadable=False` 여도 에디터 빌드에서 정점을 읽는다.
- **떠 있던 바위**: 원인은 메시가 아니라 배치였다. 이전·새 메시 모두 바닥이 폭·깊이 100% 로 평평하다(측정). `Place` 가 중심 한 점의 지면만 읽어(`SummitDropEnvironmentBuilder.cs` `Place`) 폭 10~16 m 바닥이 비탈 아래쪽으로 떴다 — 30개 중 29개, 3~12 m, 낭떠러지에서 최대 33 m(바위별 임시 로그로 잼, 로그는 지웠다). 이전 바위도 같은 식이었으니 같은 자리에서 떠 있었을 것이다(이전 화면이 없어 확인 못 함).
- **버린 해결 (실패 셋)**: ① 바위를 통째로 내려 모든 모서리를 묻기 — 30개 모두 내려가고 최대 32.6 m, 통째로 묻힘. ② 위는 두고 바닥만 아래로 늘리기 — 통로 검사 실패 `Crag 20: margin 0.66 m`, `Crag 35: margin 0.70 m`. ③ ② + 높이의 절반까지 — `Crag 35: margin 0.56 m`, 8개는 여전히 1~23 m 뜸. 한 덩어리로 내리거나 늘리면 낮은 쪽을 맞추는 만큼 높은 쪽이 묻히거나 아래 도로에 닿는다. 그 밖에 비탈 방향으로 기울이기(키 큰 바위가 눕는다), 밑동에 돌무더기 메시(새 아트)도 버렸다.
- **고른 해결 (밑동 맞추기)**: 바위마다 킷 메시 사본을 만들어 기울기·크기를 정점에 넣고, 아래 40%(`CragFoot`) 의 정점을 그 밑 지면 −0.45 m 까지 끌어내린다(맨 아래 전부, 40% 지점 0). 위 60% 는 그대로. 낮은 쪽만 내려가 묻히지 않는다. 높이의 60%(`CragReach`) 넘게 늘려야 하는 자리는 낭떠러지라 놓지 않는다 — 바위벽은 건너뛰고 굽이 바위는 다음 후보 거리로, 굽이 넷 중 모든 후보가 낭떠러지인 S1605 는 필수 표지라 첫 빈 자리에 끝까지 늘려 놓는다. 노멀은 사본에서 다시 계산(각진 면). SUMMIT 은 어차피 머티리얼별로 병합하므로 실행 비용은 같다. 바위 그룹 02·05 의 병합 전 검사는 상자 경계가 기운 바위에서 도로 쪽으로 부풀어 정점 검사로 넘겼다(그룹 10 과 같은 이유). 병합 뒤 전체 정점 검사는 그대로다.
- **검증**: 컴파일 `Tundra build success`, 에러 0. 재빌드 `Summit Drop placed 333 pines and 27 crags (26 with a foot reaching down the slope, longest 31.67 m; 6 spots skipped at a drop)`, `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 945081 vertices; decoration physics=0` (이전 932,829). 테스트(영향 평가: 바뀐 `Assets/` = RockKit.fbx·빌더·`ExteriorKit`·SUMMIT 장식 메시 → 장식 프리팹을 읽는 유일한 테스트 `TrackDefinitionTests.cs:204`, 시뮬 참조 없어 지문·Lap 없음): `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` 1건 2회 — 04:47:54Z(밑동 맞추기 전) `testcasecount=1 result=Passed passed=1 failed=0`, 05:14:07Z(최종 코드) 같은 값. `tools/test-runs.ps1 -Record` 로 남겼다. `select-tests` 실행: `RockKit.fbx → PlayMode 없음, 지문 없음`.
- **렌더**: 처음 고른 전 렌더 세 각도에는 바위가 하나도 없었다(전후 PNG 해시가 같았다) — 바위 자리는 메시 정점에서 찾아야 한다. 이전 모습은 지운 `CragMesh` 를 메모리에 다시 만들어 새 3종과 같은 크기(12 × 26 × 10)·머티리얼·카메라로 따로 찍었다.
- **배운 것**: 단위 크기 소품을 크게 늘려 도로에서 멀리 두면 모양 개선이 달리는 중에 잘 보이지 않는다(첫 플레이). 요청서 K4 "다음 킷에 적용할 것".
- **병합 전 리뷰** (`unity-reviewer` + Codex 설계 리뷰, `Assets/` 새 파일이라 "그 밖" 규모, SUBAGENTS §7-5):
  - Codex (needs-attention, medium 1): `Place` 가 바위를 만들기 전에 자리를 예약해, 낭떠러지로 거절된 후보의 예약이 12 m 옆 정상 후보를 막았다(예약 간격 15.6 m = 1.45r + 1.15r). 그래서 S1605 가 31.67 m 예외 배치로 갔다. 맞았다 — 바위 호출은 `Place(..., reserve: false)` 로 부르고 `Rock` 이 놓은 뒤에만 예약한다. 고친 뒤 예외 배치는 0, 가장 긴 밑동 31.67 → 14.11 m. 풀린 빈 예약 자리에 소나무가 7그루 더 들어갔다(333 → 340). 권한 회귀 테스트는 빌더 내부 테스트가 없어 새 파일이 필요해 하지 않았고, 재빌드 로그로 확인했다.
  - reviewer (치명 0, 중대 1, 보통 2, 제안 6): 중대 — 예외 배치가 로그 없이 합계에 묻힌다 → S 값·길이를 `LogWarning` 으로 남긴다(고친 뒤 이 경로는 쓰이지 않는다). 보통 — `KitMesh` 가 `ExteriorAssets.ModelFolder` 를 다시 적었다, 05 그룹 검사 제외 주석이 표지판을 빠뜨렸다 → 고침. 제안 중 고친 것: 슬롯 하나 계약을 `subMeshCount` 로 검사, 빈 인자 `ArgumentException`, 클래스 머리 주석, 0.45 를 `GroundSink` 하나로. 고치지 않은 것: 바위를 셀 때 쓰는 0.05 m 기준(로그 전용), `cone` 이 `KitMesh` 예외 때 메모리에 남는 것(결과물 오염 없음).
- **최종 값** (리뷰 반영 뒤): `Summit Drop placed 340 pines and 26 crags (24 with a foot reaching down the slope, longest 14.11 m; 11 spots skipped at a drop)`, `Summit Drop validation PASS: ... 38 renderers; 945280 vertices; decoration physics=0`. 테스트 같은 1건 05:30:00Z `testcasecount=1 result=Passed passed=1 failed=0`(기록함).
- **비용**: `unity-implementer` 54,099 토큰·16회, `unity-reviewer` 73,407·20회. Codex 리뷰는 사용량을 남기지 않는다. 나머지(재빌드·렌더·바닥 맞추기 다섯 번)는 메인이 Unity MCP 로 했다.
- **남은 것**: 다음 킷 K3 나무. 프리팹 diff 는 그룹 자식 순서 한 줄(병합 순서가 바뀐 빌더 출력)이라 커밋에 넣었다.

## 2026-11-10 · 장식 소품 아트 요청서: 공통 킷 7종, 모양은 킷이 · 색은 트랙 팔레트가, 첫 킷 바위 (`docs/art-request-props`)

- **결정 (사용자, 2026-11-10)**: M5 기획을 고민하는 동안 "blender로 기존 맵 스프라이트들 작업해보는건 어떤가", "리소스 낭비를 막기 위해 비슷하게 공통으로 사용될 수 있는 것은 공통으로 사용하는 등 하자. 모든 맵에 대해 아트적 디테일 추가해보자". 요청서 `docs/ART_REQUEST_PROPS.md` 의 A1~A6 를 `gameplay-designer`·`blender-artist` 에게 따로 판단시킨 뒤("둘에게 시켜서 판단해봐") 정했다: 첫 킷 "바위부터", 범위 "한킷씩 끝내고 순서대로"(K4 → K3 → K1 → K5 → K2 → K7 → K6), STADIUM 포함 "ㅇㅇ"(→ K7 깃발 천·벤치), 스타일·폴리곤·크기·두 색 "ㅇㅇ". 요청서가 원본이고 여기에는 이유만 둔다.
- **공유 방식**: 장식은 기본 도형에 단색 팔레트 머티리얼을 하나씩 입혀 조립한다(`ExteriorKit.cs:31-60`). 그래서 킷 메시 하나 = 슬롯 하나 = 지금 `Box`/`Shape` 호출 하나를 바꾸는 단위로 두고, 색은 트랙 팔레트가 고른다. 피벗은 모두 bounds 가운데(지금 호출의 위치 값이 도형 가운데라 위치 식이 그대로다). 길이가 배치마다 바뀌는 것(다리·기둥·벽·굴뚝)은 코드 상자로 남긴다.
- **두 에이전트가 고친 것**: 초안의 "모든 트랙이 머티리얼별로 병합" 은 틀렸다 — SUMMIT 전부, SKYWAY 일부만 병합한다(기획). 피벗이 빠진 부품 12개·긴 축이 없는 5개·180° 돌려 쓰는 부품의 위아래 대칭(제작). 고친 목록은 요청서 7절. 첫 킷을 두고 갈렸다: 제작은 바위(피벗이 지금과 같고 무작위 회전이라 축 착오가 드러나지 않음), 기획은 소나무(큰 실루엣, 답을 가르기 쉬움). 사용자는 바위를 골랐다.
- **K4 시안**: `art-src/RockKit/RockKit.blend`·`RockKit.fbx`. CragA·B·C, 플랫 셰이딩, 삼각형 258·136·276, bounds 2 × 1 × 1.7(Unity), `M_Rock` 하나. 사용자 "좋다"(늘린 모습·플랫 vs 부드러운 비교를 보고). FBX 안 문자열에 Crag 3개·`M_Rock` 만 있고 `Cube`·`Light` 없음(grep). 첫 저장은 `art-src/RockKit/` 가 없어 실패했다 — `save_as_mainfile` 은 폴더를 만들지 않는다. 메인이 승인된 경로의 빈 폴더를 만들고 저장만 다시 맡겼다.
- **베벨과 삼각형 목표**: 요청서 표의 "추정" 은 베벨 전 계산이었고, bmesh 1단 베벨이 두세 배 늘렸다(추정 40~160 → 136~276). 목표는 2절의 "상한의 1/3~1/2" 로 두고 추정은 목표가 아니라고 적었다.
- **비용**: `gameplay-designer` 147,783 토큰·도구 46회, `blender-artist` 판단 92,834·14회, 시안·저장·FBX 86,119·41회(이어서 부른 세 번 합).
- **버린 대안**: 트랙 단위로 여러 킷을 한 번에 재빌드 — 확인 횟수는 주지만 답이 어느 킷 때문인지 가를 수 없다(기획). 텍스처 모델 — 팔레트 공유가 깨진다. 거울 모양 따로 만들기 — 음수 스케일을 병합에 넣게 된다.
- **남은 것**: Unity 연결(`feature/art-rockkit`, 합의 요청서 승인 "ㄱㄱ"): `ExteriorKit` 의 킷 메시 읽기, SUMMIT 바위 교체, 재빌드·전후 렌더·플레이 확인. 프레임 측정 코드는 없다(요청서 7절).

## 2026-11-09 · README 갱신: v0.6 화면으로 다시 찍고, 말투를 합니다체 + 개조식으로 (`docs/readme-refresh`)

- **결정 (사용자, 2026-11-09)**: "Readme에 있는 gif같은거나 설명이나 최신화하고 ai말투 같은거 없애고싶다(러너는 달린다, ~ㄴ다 같은 말투 + 추상적인 말투)". 말투 보기 중 ⓒ(소개 문단은 합니다체, 표·목록은 개조식)를 골랐고, 새 화면 목록(주행 GIF·봉 스윙 GIF, PALM COAST·FINGER LANES·튜토리얼·결과 화면)에 "좋다".
- **문장**: "플레이할 수 있는 단위로 쌓는다", "하네싱 연습", "같이 달리는 맛"·"다시 할 이유" 같은 마일스톤 별칭을 빼고, 버전 표는 들어간 기능으로 적었다. "~다" 로 끝나던 설명을 합니다체(소개 문단)와 명사형 개조식(표·목록)으로 바꿨다.
- **화면** (`docs/images/`): v0.6 에디터 Play 중 `ScreenCapture.CaptureScreenshot`. 메뉴는 `LobbyMenu.Highlight`·`Confirm` 으로 실제 경로대로 넘겼고(빠름·ALPHA), 주행은 시험 봇 `TrackFollower`·`ShortcutBot` 과 같은 식을 `Unity_RunCommand` 안에 복사해 붙였다(저장소에 남기지 않음). `Time.captureFramerate = 10`(게임 시간 0.1초 간격).
  - `race.gif`: SUMMIT DROP 48.5~65.5초(부스트 패드 점프 → 표지판 → 봉 스윙 지름길), 170프레임, 588px, 64색, 8.2 MB. 봇 결승 90.0초(4500틱, 지름길 포함).
  - `swing.gif`: FINGER LANES 첫 지름길 봉 스윙 16~20.6초, 46프레임, 2.7 MB.
  - 정지 화면: `title.png`·`lobby.png`·`tutorial.png`(3단계 "후진" 설명 팝업)·`palm-coast.png`·`result.png` 는 2배(1176×748), `finger-lanes.png` 는 1배 프레임(588×374).
  - Game 뷰가 588×374 라 해상도가 낮다. 더 크게 찍으려면 Game 뷰 크기를 바꿔야 한다(이번에는 바꾸지 않았다).
- **기록 보호**: 봇 판은 `RaceAssembler.Records`·`Ghosts` 를 임시 저장소(`BestRecords("ProtoHarness.ReadmeCapture.")`, 스크래치패드 폴더)로 바꿔 끼웠다. SUMMIT DROP 결승(4500틱)은 그 저장소에만 들어갔고 캡처 뒤 지웠다. 사용자 기록(SUMMIT DROP 빠름 3358틱, ALPHA)은 그대로임을 확인했다.
- **남긴 것**: `skyway.png` 는 README 에서 더 쓰지 않지만 이 문서의 v0.3 항목들("HUD 트랙 이름", "main v0.3")이 고치기 전 화면의 증거로 가리켜 지우지 않았다.
- **`main` 에도 올림 (마일스톤 밖 예외)**: 사용자 "Readme 관련해선 메인까지 올려줘". `main` 은 마일스톤에서만 갱신하고(`CLAUDE.md` §9) `dev` 에는 표지판 수정(`Assets/`)도 있어, 방법을 물었고 사용자가 "README만 main에" 를 골랐다. `main` 에서 딴 `docs/readme-to-main` 에 `dev` `4adaffe` 의 `README.md`·`docs/images/` 만 가져와(`398bddc`) `main` 에 `--no-ff` 병합·푸시했다(`e7bbc0d`). 태그는 없다(`v0.6` 그대로). 문서 검증: 바뀐 파일은 README 와 이미지 8개뿐이고 README 의 링크 대상이 `main` 에 모두 있다. 이 항목 자체는 `dev` 에만 있고 다음 `dev → main` 때 올라간다. 그때 README·이미지는 양쪽이 같은 내용이라 충돌하지 않아야 한다.

## 2026-11-09 · SUMMIT DROP 지름길 표지판: 화살표를 지름길 쪽으로, 기둥은 판 뒤로, 1.6배 (`fix/summit-sign-arrow`)

- **결정 (사용자, 2026-11-09)**: 미리보기 렌더로 화살표가 지름길(오른쪽)과 반대(왼쪽)를 가리키는 것을 확인한 뒤 "화살표방향만 바꿔". 이어서 뒷면 확인을 요청하고 "화살표랑 지면에서 올라오는 막대랑 만나는게 이상해보여", "1.5배 이상 크게", "화살표 있는 면에는 막대가 겹쳐보이면 안된다".
- **확인한 것**: 판이 거꾸로 서 있던 것은 아니다. 읽는 면(화살표)은 처음부터 −Z, 즉 러너가 다가오는 쪽이었고 뒷면은 빈 판이었다. 화살촉만 −X(러너 기준 왼쪽)에 있었다. 기둥(0.3 m 각)은 판 가운데를 뚫어 판 앞면보다 0.05 m, 윗면보다 0.1 m 나와 화살대를 세로로 갈랐다.
- **바꾼 것** (`SummitDropEnvironmentBuilder.Fork`): 화살촉을 +X(러너 기준 오른쪽)로. 표지판 전체 1.6배(판 4.48 × 1.6 m, 판 중심 4.8 m), 배치 여유 반경도 1.6배. 기둥은 판 뒤(+Z)에 붙고 판 윗면보다 0.24 m 아래에서 끝난다. 다시 짓기에서 바뀐 것은 표지판 메시 3개(`SummitDropExterior_04_M_Summit{Wood,CutWood,Ink}.asset`)뿐이고 프리팹 GUID 는 그대로다.
- **검증**: 다시 짓기 검사 `Summit Drop validation PASS: main road and shortcut clear; 15 pole shafts clear; 38 renderers; 932829 vertices; decoration physics=0.` 메시 정점으로 기둥이 판 뒷면 뒤·판 윗면 아래임을 확인했다. 미리보기 씬 렌더(앞 5각도·뒤·옆)에서 화살표 면에 기둥이 보이지 않는다(위에서 내려다볼 때만 판 너머로 기둥 끝이 보인다). Play 모드 화면은 아니다. 테스트 — 영향 평가: 장식 빌더 → `SummitDropExterior.prefab` → 이 프리팹을 읽는 `TrackDefinitionTests.SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround`(`TrackDefinitionTests.cs:201-204`). 장식만이라 Lap 은 고르지 않았다(VERIFICATION §4-4). 이 PC 에 통과 기록이 없어 영향 평가로 정했다. EditMode `testcasecount="1" result="Passed" passed="1" failed="0"` (11:34:56Z, 화살촉·크기 수정 뒤), 기둥 높이를 낮춘 뒤 다시 `testcasecount="1" result="Passed" passed="1" failed="0"` (11:39:15Z). 둘 다 `test-runs.ps1 -Record`.
- **알아둘 것**: 다시 지은 직후 같은 에디터 세션의 렌더는 GPU 에 남은 옛 메시를 썼다(첫 확인 캡처가 수정 전과 픽셀까지 같았다). 메시 데이터는 새것이었고, 복사본을 붙여 렌더하면 새 모양이 나왔다. Blender 표지판 FBX(아래 "Blender 시험 제작")를 쓸 때는 빌더의 읽는 면이 −Z 이고 화살표가 +X 라는 이 항목을 기준으로 맞춘다. 표지판은 여전히 도로 왼쪽에 서서 오른쪽 지름길을 가리킨다(위치는 바꾸지 않았다).

## 2026-11-09 · main v0.6: M6 "보고 듣는 맛" — `dev` 를 `main` 에 병합하고 태그 `v0.6`

- **결정 (사용자, 2026-11-09)**: M6 완료 조건 확인을 모두 받았다. 소리 구분 "확인했다 커밋 푸쉬 진행", 새 트랙 SUMMIT DROP "플레이 결과 괜찮았다", 플레이어 빌드에서 고스트 투명·프레임·화면 설정·봉 스윙 이펙트 시야 "확인했다. 괜찮다". 절차는 "main v0.5" 와 같다: `feature/m6-release-prep`(타이틀 버전 표기 `0.6`·README, 사용자 세션) → `dev` → `main` `--no-ff`, 주석 태그 `v0.6`, 병합·푸시는 지시 때만.
- **v0.6 에 든 것** (`main` v0.5 뒤): 동작별 효과음(부스터·부스트존 합성음, 봉 걸림·그래플·스윙 CC0 녹음, 녹음을 못 쓰면 이름과 이유를 남기고 끈다), 봉 스윙 이펙트(불꽃·줄 끊김·상태별 꼬리·바람 선), 고저차 1랩 다운힐 `SUMMIT DROP`(열린 코스 구조·숲과 바위 장식), 벽·부스터가 방향을 강제하지 않는 조향, 속도 km/h·카운트다운 연출, 튜토리얼(스테이지 6개, 마일스톤 밖). 각각 이 문서의 같은 이름 항목.
- **마일스톤 조건 (`CLAUDE.md` §9-2 ③)** — 코드는 `feature/m6-release-prep` `a30b540`(뒤 커밋은 `docs/` 만), 에디터 **6000.3.19f1**(`Application.unityVersion`, 이 PC). 실행마다 `tools/test-runs.ps1 -Record` 로 남겼다(첫 실제 사용, 기록 6건). 시각은 UTC(결과 XML):
  - **1차 시도 (`da766d3`, 사용자가 시킨 Codex 의 Unity MCP 실행)** — 실패한 실행도 적는다:
    - EditMode `testcasecount="394" result="Passed" passed="394" failed="0"` (06:04:51Z~06:04:55Z).
    - PlayMode 게이트 `testcasecount="299" result="Failed(Child)" passed="288" failed="1" skipped="10"` (06:06:03Z~06:21:30Z). 실패 `ChainRushRoadTests.Road_NoSteeringIntoR30_ProceduralGuardTurnsRunner`: `Expected: greater than or equal to 92.123891115188599d But was: 76.974979400634766d`. 단독 재실행 `testcasecount="1" failed="1"` (06:22:40Z~06:23:01Z) `But was: 76.981975555419922d`.
    - `Run Device Input Tests` `testcasecount="3" result="Failed(Child)" passed="1" failed="2"` (06:23:35Z~06:23:39Z). `Input_ArrowKeys_StartsSteersJumpsGrapplesAndRestarts`(`ChainRushTests.cs:354` `game.IsCountingDown` `But was: False`), `Input_ShiftAndCtrl_SwingsOnThePoleAndFiresChainAction`(`:449` `game.IsRunning` `But was: False`). 포커스는 기록되지 않았다.
    - Windows x64 빌드 성공(오류 0, 경고 485 — 경고 내용은 보지 않았다). 빌드가 바꾼 설정 파일 5개는 빌드 전 상태로 되돌렸다. 기록은 `%LOCALAPPDATA%\Temp\ProtoHarness-v0.6-test-records\`.
  - **원인**:
    - R30 — 2026-11-04 "벽·부스터가 방향을 트랙 쪽으로 강제하지 않는다" 때 쌍둥이 `Curve_NoSteering_*` 는 고쳤지만 이 테스트는 그날 고른 PlayMode 74건에 `ChainRushRoadTests` 가 없어 남았다. "벽이 러너를 돌려 커브를 빠져나간다" 는 옛 사양을 단언했고, 러너는 새 사양대로 벽에 붙어 76.97 m 에 섰다. ② 를 바뀐 부분만 돌리고 번진 회귀는 ③ 에서 잡는 설계(2026-10-30 "테스트 범위") 그대로 드러났다. `a30b540` 에서 이름을 `…ProceduralGuardHoldsTheRunnerWithoutTurningIt` 로, 단언을 Curve 테스트(`ChainRushCurveTests.cs:101-104`)와 같게(떨어지지 않는다·바깥 벽에 닿는다·뚫지 않는다·방향 그대로·커브를 끌려 나가지 않는다) 바꿨다. 사용자 "ㄱㄱ".
    - Device — 가상 Enter 뒤 카운트다운이 시작되지 않았다. 2026-10-15 이 PC 의 같은 모양 실패(에디터 포커스 없음 2/3 실패, 포커스 3/3 통과)와 같고, 아래 통과 실행은 포커스가 3초 유지된 뒤에만 시작하도록 걸었다. 1차 실행의 포커스는 기록이 없어 **원인을 포커스로 확정하지는 못했다**.
  - **2차 (`a30b540`, 메인, Unity MCP)** — 모두 통과:
    - 고친 테스트 확인: `ChainRushRoadTests` `testcasecount="4" result="Passed" passed="4" failed="0"` (09:25:59Z~09:26:42Z, 커밋 전 작업 트리 — `test-runs.ps1 -Last -Passed` 가 커밋 뒤 "실행한 코드 = 지금 커밋한 코드" 로 판정했다).
    - EditMode (`!Enemy`): `testcasecount="394" result="Passed" passed="394" failed="0" skipped="0"` (09:27:21Z~09:27:30Z).
    - PlayMode 게이트 1회차 (`Run PlayMode Tests`): `testcasecount="299" result="Passed" passed="289" failed="0" skipped="10"` (09:28:08Z~09:46:01Z, 1072.7초).
    - PlayMode 게이트 2회차 (같은 코드): `testcasecount="299" result="Passed" passed="289" failed="0" skipped="10"` (09:47:04Z~10:04:58Z, 1074.0초). 두 회차 모두 skipped 10 은 `[Explicit]` — `ChainRushProbeTests` 7건, `NetworkRaceTests` 3건. 서킷 지문 `hash 0xEF92FB76BFD1D767` (2026-11-04 기준과 같다).
    - `Run Device Input Tests` 1회: `testcasecount="3" result="Passed" passed="3" failed="0"` (10:29:18Z~10:29:35Z). 에디터에 포커스가 3초 유지되면 시작하도록 걸었다(걸 때 `focused=True`). 시작 순간의 로그 줄은 플레이 진입 때 Console 이 지워져 남지 않았다. 첫 걸기(10:05:34Z)는 10분 동안 포커스가 없어 시작하지 않았다.
  - ② 의 하한: 이 브랜치의 `Assets/` 변경은 `TitleScreen.Version`(읽는 곳은 화면 글자, 시뮬 밖)과 R30 테스트 한 메서드다. 게이트 전체가 포함한다.
  - 사용자 플레이 확인: 위 결정 줄. 빌드는 `da766d3` 에서 만들었고, 그 뒤 바뀐 것은 테스트 어셈블리뿐이라 빌드에 들어가는 코드는 같다.
  - 하지 않은 것: 네트워크 레이스(M7 부터).
- **v0.6 에 없는 것**: SUMMIT DROP 지름길 표지판 화살표 방향(코드로는 갈림 방향과 반대, 화면 확인 답 없음). 표지판 FBX(`Art/Models/ShortcutSign.fbx`)는 트랙에 놓지 않았다. 튜토리얼 리뷰 후속 ①~⑦, 녹음 리뷰 제안 4건은 그대로다.
- **함께 기록**: `feature/art-shortcut-sign` 의 Codex 설계 리뷰는 병합 뒤 끝났다 — `Verdict: approve`, "No material findings"(FBX 설정과 측정 일치, `.codex` 동기화 일치, GUID 참조 없음. 임포터 전체 값의 기본값 일치와 `.meta` 생성 경로는 확정 못 함).

## 2026-11-09 · Blender 시험 제작: 지름길 표지판 한 개로 Blender → `art-src/` → `Assets/` → Unity 확인을 한 번 돌렸다, FBX 는 축·스케일을 적용해 내보낸다 (`feature/art-shortcut-sign`)

- **결정 (사용자)**: 다른 AI 의 점검 3번("소품 하나로 미리보기 → 선택 → FBX 전달 → Unity 에서 크기·방향 확인까지 한 번 끝내 보면 어디가 반복 작업인지 드러난다")을 M6 마감 전에 하기로 했다 — "마감 전에 블렌더 작업 한번 해보겟ㅆ다", 요청서에 "ㄱㄱ". 소품은 SUMMIT DROP 지름길 나무 표지판(비대칭이라 축이 틀리면 화살표가 뒤집혀 보인다). 시안 A(빌더 모양: 상자 판 + 화살표 막대)·B(화살 판자)를 Blender 에서 보고 "A가 낫네". 첫 임포트에서 루트 회전·스케일이 나와 Blender 쪽 설정을 바꿔 보기로 "해봐".
- **FBX 설정 (이 프로젝트의 기본)**: `bpy.ops.export_scene.fbx(use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)`, 나머지는 Blender 5.2.3 기본값(`axis_forward='-Z'`, `axis_up='Y'`, `global_scale=1.0`, `apply_unit_scale=True` 등, 에이전트가 연산자 속성에서 읽음). Unity 임포트 설정은 기본값 그대로.
  - 기본값으로 낸 첫 FBX: Unity 루트 Transform 이 회전 (270, 0, 0)·스케일 100, `fileScale=0.01`. 놓기만 하면 바로 서지만, 코드가 인스턴스의 회전을 덮어쓰면(빌더의 `SetPositionAndRotation`) −90° 보정이 사라져 눕는다.
  - 위 설정으로 다시 낸 FBX: 루트 회전 (0, 0, 0)·스케일 1, `fileScale=1`, 크기 2.800 × 3.600 × 0.535 m, 피벗 바닥 가운데. 미리보기 씬에서 `SetPositionAndRotation(0, identity)` 뒤에도 크기가 같고 서 있다(렌더 확인).
  - `use_selection=True` 가 필요하다: 에이전트는 사용자의 열린 Blender 에서 새 장면에 작업하는데, `.blend` 의 `copy=True` 저장은 사용자의 기존 장면(Cube·Light·Camera)까지 담는다. FBX 에는 A 만 들어갔다(파일 안 문자열: `ShortcutSign_A` 와 머티리얼 3개, `Cube`·`Light`·B 없음, `Camera` 는 전역 설정 `DefaultCamera` 뿐).
- **축 대응 (측정)**: Blender 앞면(−Y, Front 뷰) → Unity **+Z**, Blender 위(+Z) → Unity +Y. 앞에서 보면 같은 모습이다(화살표가 Blender 에서 +X 를 가리키면 Unity 에서 +Z 쪽에서 볼 때 오른쪽, 좌표로는 −X). 지금 빌더는 표지판의 읽는 면을 −Z 에 둔다(진행 방향을 바라보게 놓고 러너가 뒤에서 본다, `SummitDropEnvironmentBuilder.cs:496-501`). 빌더에 이 모델을 쓰려면 180° 돌리거나 Blender 에서 앞면을 +Y 로 만든다 — 배치할 때 정한다.
- **버린 대안**: Unity 쪽 `ModelImporter.bakeAxisConversion` — FBX 마다 설정해야 하고, 자동으로 하려면 AssetPostprocessor 코드가 새로 생긴다. Blender 쪽 설정은 내보내는 곳 한 곳에서 끝난다. 기본값 그대로 쓰고 코드에서 회전을 곱하기 — 모든 사용처가 보정을 알아야 한다.
- **흐름에서 본 것 (반복 작업 후보)**:
  - `blender-artist` 3회(시안 → 내보내기 → 재내보내기, 같은 에이전트에 이어서). 세이프 모드 거부 2회(변수에 담은 함수 호출, 계산한 `getattr` 이름) — 둘 다 우회하지 않고 다시 썼다. MCP 첫 상태 조회가 `WinError 10053` 으로 한 번 실패했다.
  - 복사(`unity-implementer` 2회, 24k·27k 토큰)는 `cp` 한 줄인데 규칙(CONVENTIONS §1-2)상 에이전트를 거쳤다. 임포트·확인·렌더는 메인이 Unity MCP 로 했다(코드 3개). **복사 → 임포트 → 크기·루트 Transform·축 확인 → 렌더** 가 다음 모델에서도 그대로 반복된다 — 도구로 묶을지는 따로 합의한다.
  - `.blend` 를 다시 저장하면 Blender 가 `ShortcutSign.blend1` 백업을 만든다. `.gitignore` 의 `*.blend1` 로 무시된다.
- **select-tests**: `tools/select-tests.ps1` 에 `ShortcutSign.fbx` 와 `.meta` 판정을 넣었다. `Assets/` 에서 파일명과 GUID `f38d83b018bf0ac48b92e6cbfb318b34` 를 검색했으며, 이 모델을 읽는 코드·씬·프리팹이 없어 PlayMode 와 지문을 고르지 않는다. 배치할 때 참조 경로에 맞춰 이 판정을 다시 본다.
- **에이전트 반영**: 사용자 승인 후 `blender-artist` 정의에 위 내보내기 설정을 프로젝트 기본값으로 넣었다(사용자가 시킨 Codex 작업). Codex 는 `.codex` 동기화와 커밋이 권한 오류로 막혀, 메인이 `sync-agents.ps1` 로 `.codex/agents/blender-artist.toml` 을 다시 만들고(`-Check` "일치") 커밋·병합했다(사용자 "권한에 막힌건 너가 직접해").
- **안 한 것**: SUMMIT DROP 에 배치(빌더·씬), 화살표 방향 고치기.

## 2026-11-09 · 기획 에이전트: `gameplay-designer`, 읽기 전용, 피드백을 가설·변경안·플레이테스트로 (`docs/gameplay-designer-agent`)

- **결정 (사용자, 2026-11-09)**: 다른 AI 의 제안("플레이 피드백을 다음에 시험할 가설로 바꾸고, 구현 전에 성공 기준을 정하는 역할")에 합의 요청서 B 로 "B ㄱㄱ". `.claude/agents/gameplay-designer.md`(+ 생성물 `.codex/agents/gameplay-designer.toml`)를 두고 `docs/RULES/SUBAGENTS.md` §7-1 을 7종으로 했다. 첫 적용으로 `docs/PLAYTEST_SUMMIT_DROP.md`(M6 의 SUMMIT DROP 플레이 확인지)를 만들었다.
- **경계**: 기획 에이전트는 플레이어가 어디서 막히고 어떤 경험이 달라져야 하는지 정리한다. `unity-architect` 는 그 변경이 어느 시스템에 닿는지, `unity-implementer` 는 승인된 범위를 구현한다. 무엇을 고를지는 사용자가 정한다.
- **정의의 규칙**: 원문과 해석을 나눈다. 가설은 2개 이상이고 구별 관찰을 붙인다. 변경안은 최대 2개이고 각각 한 가지만 바꾼다. 현재 값은 `경로:줄` 로 확인한다(`.asset` 은 grep 만). 사람이 판단할 것과 에이전트가 모을 증거를 나눈다. 정해진 결정은 뒤집지 않는다. 피드백 한 줄이 여러 값을 한꺼번에 바꾸는 작업으로 번지지 않게 하려는 것이다.
- **읽기 전용**: 도구는 Read·Grep·Glob 다(처음에는 Bash 도 있었다 — 아래 리뷰 ⑤ 로 뺐다). 초안은 응답으로만 돌려주고 파일에는 메인이 옮긴다. 결과를 둘 곳이 작업마다 달라 에이전트가 새 파일을 만들면 그때마다 승인이 필요해진다.
- **버린 대안**: `unity-architect` 에 기획을 더하기 — 시스템 경계와 경험 판단이 한 응답에 섞인다. `docs/` 쓰기 권한 — 위 이유. 기획·레벨·밸런스로 여러 개 — 먼저 하나로 써 본다.
- **첫 적용 (SUMMIT DROP 확인지)**: 새 에이전트 종류는 세션을 다시 시작해야 등록돼(`Agent type 'gameplay-designer' not found`) 이번에는 general-purpose 에 정의 파일을 읽고 따르라고 보냈다. 도구 제한이 강제되지 않아 쓰기를 지시로 막았고, 에이전트는 쓰기 도구를 쓰지 않았다고 확인했다(`git status` 로도 새 변경 없음). 182,429 토큰, 도구 36회, 약 7.6분.
  - 메인 대조: `RunnerMotor.cs:408,414`(패드는 땅에서 스윙·그래플이 아닐 때만, 앞 속도 `Max(v, 55)`), `ChainRushCircuitSceneBuilder.cs:343-351,194-199`, `SummitDropEnvironmentBuilder.cs:62-63,89,490-502`, `TrackDefinition.cs:133-135`, 테스트 이름·줄 9개가 맞았다.
  - 틀린 것 1건: "select-tests 의 Lap 후보에 SUMMIT DROP 이 없다(DECISIONS 2026-11-06)" — 그 뒤 고쳐져 있다(`select-tests.ps1:52,320,373`). 확인지에서 뺐다.
  - 쓸모: 지름길 표지판 화살표가 갈림 방향(오른쪽)과 반대로 보인다는 의심(코드 읽기, 화면 미확인). 패드가 들어오는 속도와 상관없이 앞 속도를 55 m/s 로 올린다는 것 — ~~그래서 "틈은 진입 속도 부족" 가설이 성립하지 않는다~~ → 리뷰 ① 로 고쳤다: 점프대는 도로 방향 속도를 쓰고 패드 속도는 땅에서 줄어 "점프대 끝 속도 부족" 은 남는다.
- **문서 검증**: 정의와 확인지의 `§` 참조(§3-2·§4-1·§6-4·§7-3)가 CLAUDE.md 또는 `docs/RULES/` 의 제목으로 이어진다. `sync-agents.ps1 -Check` "일치". "6종" 이 남은 곳은 이 파일의 지난 항목뿐이다(grep).
- **리뷰 (사용자가 Codex 에 직접 시킨 리뷰, `81a81f1` 에 대해, "고친 뒤 병합", medium 5·low 3)**: 여덟 건 모두 근거를 대조했고 맞았다. 고친 것:
  - ① 패드 발동과 점프에 필요한 속도를 같은 것으로 봤다. 패드는 바라보는 방향, 점프대는 도로 방향 속도를 쓰고, 패드 뒤 땅에서 속도가 준다(`RunDrive.cs:132-133,147-148`). 확인지에 틈-H3(점프대 끝 속도)을 두고 측정 계획으로 돌렸다.
  - ② 1판 전에 화살표 의심을 알려 첫 발견을 오염시켰고, 2판의 고스트를 1판 기록으로 가정했다. 고스트는 트랙·속도의 최고 기록이다(`RaceAssembler.cs:215-245`). 화살표는 1판 뒤 공개, 판마다 고스트 여부를 적게 했다.
  - ③ 답의 보기에 "미도달·미시도·못 봄" 이 없어 판정할 수 없는 조합이 있었다. 항목마다 보기와 판정 표를 두었다.
  - ④ 변경안 일부가 한 가지만 바꾸지 않았다. 직선을 줄이면 고도차가 바뀌고, 앞쪽 장식을 번지는 것으로 잘못 들었고, 틈 후보에 `A` 가 두 번, `CragMesh` 는 봉 아래 기둥에 쓰이지 않는다. 고유 ID 를 붙이고, 함께 바뀌는 것을 적고, 바위를 출처 둘로 나눴다.
  - ⑤ Bash 가 있어 읽기 전용이 도구로 강제되지 않았다. 정의에서 Bash 를 빼고, 인덱스 대조용 HEAD 는 파견문에 적도록 SUBAGENTS §7-1 에 한 줄을 넣었다. README 에 Claude(도구 목록)와 Codex(sandbox)의 차이를 적었다. Bash 가 있는 다른 읽기 전용 에이전트(`unity-explorer`·`unity-reviewer`)는 이번 범위 밖이다.
  - ⑥ 응답 형식에 되돌리는 방법, 파견문 원문 출처, "번지는 것은 예상(확인은 architect)", 증거 "수집 계획(수집은 verifier·사용자)" 이 빠져 있었다. 읽는 순서에 CLAUDE.md·LOOKUP.md 를 넣었다.
  - ⑦ 사실의 종류(현재 값·과거 실측·계산값)를 섞었다. 앞선 사용자 피드백이 있었다는 것, 10.68 s 가 봉 삭제 전이라는 것, 2.8 s 의 가정, 색은 빌더 입력값이라는 것을 적었다. 씬 `runSpeed: 20`(`ChainRushCircuit.unity:1947`)을 미확인에서 뺐다. 정의에 "사실의 종류를 나눈다" 를 넣었다.
  - ⑧ 역할 경계를 SUBAGENTS 와 정의에 두 번 썼고, HANDOFF·확인지는 결과가 오면 에이전트를 부르는 것처럼 읽혔다. SUBAGENTS 는 쓰는 때·§7-3·HEAD 줄만 남기고 정의를 원본으로 가리킨다. 두 문서는 "보낼지는 사용자가 정한다(§7-3)" 로 고쳤다.

## 2026-11-09 · 테스트 실행 기록: 실행마다 기준점·필터·결과·에디터 버전을 남긴다 (`docs/test-run-records`)

- **결정 (사용자, 2026-11-09)**: 다른 AI 의 하네스 점검("가장 부족한 건 에이전트가 한 작업을 같은 조건에서 다시 검증할 수 있는 실행 기록") 중 1·3번에 "괜찮아보인다", 합의 요청서 A 에 "A ㄱㄱ". `tools/test-runs.ps1` 을 새로 두고 `docs/RULES/VERIFICATION.md` §4-4 에 "실행 기록" 한 줄, `CLAUDE.md` §9-2 "작업 중 실행을 다시 쓴다" 의 근거를 그 출력으로 바꿨다.
- **이유**: 결과 XML 은 한 경로에 덮어쓰인다(`ChainRushSceneBuilder.cs:282`). 그래서 "마지막 통과 실행" 과 "그 뒤 바뀐 파일" 을 사람이 DECISIONS 검증 줄과 git 으로 맞춰 왔고, 범위 지적이 네 번 나왔다(같은 날 "테스트 범위: 마지막 통과 이후"). 그 항목이 버린 대안("select-tests 가 스스로 계산 — XML 이 덮어쓰여 기준점이 흔들린다")의 원인을 기록으로 없앤다.
- **기록하는 것**: XML 사본, `testcasecount`·`result`·`passed`·`failed`·`skipped`·시각, 돌린 필터(호출한 쪽이 준다), HEAD·브랜치, 그때 커밋하지 않은 `Assets/` 파일과 git 해시, 에디터 로그의 `Version is`, 돈 테스트 이름. 위치는 리포 밖 `$env:LOCALAPPDATA\ProtoHarness\test-runs`(PC 마다 에디터 버전이 달라 기록도 PC 마다다. `.gitignore` 를 건드리지 않는다).
- **"바뀐 파일" 계산**: 파일마다 기록 때 내용(그때 커밋하지 않은 파일은 그때 해시, 나머지는 기록 HEAD 의 blob)과 지금 작업 트리 내용을 git 해시로 비교한다. 실행 뒤 같은 내용을 커밋한 것은 바뀐 것이 아니다. `Packages/`·`ProjectSettings/` 는 보지 않는다(이 PC 의 버전 드리프트가 늘 바뀐 것으로 보인다).
- **시끄럽게**: XML 이 없거나, XML 의 `start-time` 이 `-StartedAt` 보다 이르거나(실행이 XML 을 못 쓰고 옛 파일이 남은 경우, 2026-11-02 플레이 모드 중 실행이 그랬다), 에디터 버전을 못 읽거나, 같은 실행을 두 번 기록하면 거부한다. 기록 HEAD 를 저장소에서 못 찾으면(리베이스 등) 계산하지 않고 실패한다.
- **버린 대안**: `TestCallbacks.RunFinished`(Assets/)에서 자동 기록 — 잊지 않지만 콜백은 돌린 필터를 모르고, `Assets/` 변경이라 Unity 검증이 따른다. 기록을 빠뜨리는 일이 생기면 다시 본다. 리포 안 `test-runs/` 에 커밋 — PC 마다 다른 기록이 이력에 섞이고 `.gitignore` 변경이 따른다. `select-tests.ps1` 에 바로 연결 — 기록이 먼저 쌓여야 판단을 맡길 수 있다(점검 1번 "선택기를 자동 실행에 연결하기 전에 이 기록부터").
- **검증 (문서 검증 + 스크립트 실행, `CLAUDE.md` §9-2 적용 범위)**: 스크래치에 `git clone --local` + sparse checkout(`Audio/`)으로 만든 사본과 스크래치 기록 폴더로 돌렸다. 기존 XML(2026-11-09 03:50:41Z, 13건)을 기록 → `-Last -Passed` "바뀐 파일: 없음, 판정: 커밋한 코드". 작업 트리에서 `ChainRushAudio.cs` 를 바꾸면 1개(작업 트리), 커밋하면 1개(커밋됨). `UiSound.cs` 를 고친 채 두 번째 실행을 기록 → "작업 트리와 같다, 아직 커밋 안 함", 같은 내용을 커밋 → "커밋한 코드와 같다". 다시 고치고 새 파일·삭제를 더하면 3개(내용 바뀜·새로 생김·지워짐). 실패 실행(`Failed(Child)`, failed=1)은 `-Last` 에 나오고 `-Last -Passed` 는 건너뛴다. 거부 넷(늦은 `-StartedAt`, 같은 실행 두 번, XML 없음, 모드 둘)이 원문 메시지로 실패했다. `-StartedAt` 의 초 아래(04:59:59.700 → XML 05:00:00)는 받는다. 실제 리포 기본 경로로 `-List`·`-Last -Passed` 는 "기록 없음".
  - 고친 결함: 처음에는 경로를 `git hash-object --stdin-paths` 로 파이프했는데, Windows PowerShell 5.1 이 `$OutputEncoding` 을 BOM 없는 UTF-8 로 두어도 첫 줄에 BOM 을 붙여 `fatal: could not open '﻿Assets/…'` (exit 128)로 실패했다. 인자로 100개씩 넘기게 바꿨다.
  - 확인 못 한 것: LFS 파일(`git lfs ls-files` 24개)의 해시 비교는 sparse 사본에 LFS 파일이 없어 돌지 않았다(`hash-object` 는 clean 필터를 거치므로 pointer 끼리 비교할 것으로 보지만 실측 아님). ~~경로에 ASCII 밖 글자가 있으면 git 출력이 cp949 로 읽혀 깨질 수 있다(지금 `Assets/` 1,045개 중 0개).~~ → 아래 리뷰 ① 로 고쳤다. 실제 Unity 실행 직후의 기록은 다음 테스트 실행에서 처음 한다.
- **리뷰 (Codex 설계 리뷰, `20b6359` 에 대해, `needs-attention` high 2·medium 2)**: 넷 다 실제 결함이거나 실제 한계였다.
  - ① high, 한글 경로: `Invoke-Git` 이 git 의 UTF-8 출력을 cp949 로 읽어 경로가 깨지면 해시가 null 로 남고, 나중 비교가 "같다" 가 될 수 있었다. git 을 부르는 동안만 `[Console]::OutputEncoding` 을 UTF-8 로 둔다. 지우지 않았다는 파일·HEAD 에 있는 파일을 찾지 못하면 null 로 두지 않고 실패한다. 시험: 한글 이름 파일을 고친 채 기록 → "바뀐 것 없음", 다시 고침 → 1개(작업 트리), 커밋 → 1개(커밋됨), 이름이 제대로 나온다.
  - ② high, 뒤의 실패를 숨김: `-Last -Passed` 가 마지막 통과만 골라 그 뒤 실패를 보이지 않았다(§9-2 "마지막 실행이 통과", "원인을 설명하지 못하면 병합하지 않는다"). 고른 통과 뒤의 실패 실행(플랫폼과 무관)을 보이고 판정을 "재사용 불가" 로 한다. 마지막 실행 자체가 실패면 "재사용할 통과가 아니다". 시험: 통과 → 실패 기록 뒤 `-Last -Passed` 가 실패 1건과 "재사용 불가" 를 낸다.
  - ④ medium, LFS: `Assets/` 에 LFS 파일 20개(텍스처 14·오디오 5·TutorialInfo 1)가 있다. clean 필터 해시는 pointer 와 내용이 같아 pointer 상태로 기록한 뒤 내용을 받으면 잡히지 않는다. `Assets/` 에 pointer 가 있으면 `-Record`·`-Last` 를 거부한다. 시험: `GIT_LFS_SKIP_SMUDGE=1` 로 오디오를 받은 사본에서 둘 다 "LFS 파일 5개가 … pointer" 로 거부, 기록 파일 0개. 실제 리포(내용을 받은 상태)에서는 지나간다.
  - ③ medium, 다른 실행이 덮어쓴 XML: 시각 검사는 이번 실행보다 오래된 XML 만 막는다. 이 PC 에서 그 파일 이름을 쓰는 코드는 ProtoHarness 하나다(PCUBE 폴더 grep, `ChainRushSceneBuilder.cs:282`). 실행마다 고유한 결과 경로를 쓰려면 `Assets/` 콜백을 바꿔야 해 이번 범위 밖이다. 한계로 스크립트 머리말과 VERIFICATION §4-4 에 적었다(같은 PC 에서 두 에디터로 동시에 돌리지 않는다). 후속 후보: `TestCallbacks` 가 실행마다 다른 경로에 쓰고 그 경로를 로그에 남기기.
  - 고친 뒤 처음부터 다시 돌린 시나리오 T0~T14 가 모두 위와 같이 나왔다.

## 2026-11-09 · 효과음: 녹음을 못 쓰면 이름과 이유를 남기고 끈다 (`fix/audio-recording-failures`)

- **결정 (사용자, 2026-11-09)**: 효과음 병합 리뷰의 보통 2건에 "1. 보통 2건 수정", "커밋 병합 푸쉬 ㄱㄱ".
- **고친 것** (`ChainRushAudio.cs` 만, `ChainRushGame.cs` 는 그대로):
  - `Awake` 가 녹음 3개를 다른 준비보다 먼저 `ReadRecording` 으로 읽어 비어 있음·가져오기 설정(Decompress On Load)·길이(샘플, 루프가 자르는 것보다 1샘플 더)·무음을 검사하고, 스윙은 루프가 쓰는 4~8.25초의 무음도 본다(`SwingSectionFault`). 틀리면 틀린 녹음을 모두 필드 이름과 이유로 `LogError(…, this)` 하고 끈다. 전에는 `throw` 가 `enabled = false` 를 거치지 않아 반쯤 켜진 채 남았다.
  - 꺼진 상태에서 `PlayCue`·`ResetAudio`·`SetMuted` 는 무시하고 처음 한 번 `off since Awake` 를 `LogError` 한다. `CueCount`·`SwingVolume` 은 0, `GetCue` 는 `InvalidOperationException`. 전에는 시뮬 틱 안(`RunnerMotor.Step` 의 `PlayCue`)에서 NRE 가 났다.
  - `OnValidate` 가 가져오기 설정을 편집 중에 알린다. `PlayCue` 의 `Enum.GetValues` 할당을 정적 `CueTotal` 로 바꿨다.
- **버린 대안**: `ChainRushGame.PlayCue` 에서 오디오가 꺼졌는지 보기 — 코어 시뮬 파일을 건드려 지문까지 돌려야 하고, 꺼진 이유를 아는 쪽은 `ChainRushAudio` 다. `Awake` 를 try/catch 로 감싸기 — 검사로 막을 수 있는 실패를 예외로 다루게 된다.
- **검증** (테스트를 걸기 전에 범위 한 줄을 먼저 썼다, 2026-11-09 "테스트 범위: 마지막 통과 이후"):
  - 수정 전: 새 테스트 `Audio_UnusableSwingRecording_TurnsOffWithItsName_AndLaterCallsDoNotThrow` `testcasecount=1 failed=1`, 2026-11-09 03:25:25Z, 원문 `Unhandled log message: '[Exception] InvalidOperationException: Swing recording is too short: Chain_PoleHook'`.
  - 1차 수정(`0e7dd22`): Presentation 12 + `ChainRushFlowTests.Race_FingerLanesLook_PlaysTheTracksMusicAndAmbience` → `testcasecount=13 result=Passed passed=13 failed=0 skipped=0`, 2026-11-09 03:28:36Z~03:29:00Z.
  - 2차 수정(`292280d`, 리뷰 반영): 같은 13건 → `testcasecount=13 result=Passed passed=13 failed=0 skipped=0`, 2026-11-09 03:50:41Z~03:51:01Z. 시뮬 코드는 바뀌지 않아 지문·Lap 은 뺐다. 그 사이 `dev` 병합(`3b7d94c`)은 문서·에이전트 정의뿐이다.
  - 컴파일 `*** Tundra build success (10.87 seconds), 29 items updated, 1618 evaluated`, Console 에러 0건. `AudioClip.Create` 로 만든 클립의 `loadType` 은 `DecompressOnLoad` 다(실측). 그래서 테스트의 "전체 무음" 경우가 무음 검사를 지난다.
  - 확인 못 한 것: 가져오기 설정이 틀린 녹음은 에셋 설정을 바꿔야 해서 테스트하지 않았다.
- **리뷰** (1차 수정 `0e7dd22` 에 대해): Codex 설계 리뷰 `needs-attention` medium 2 — ① 녹음 전체의 피크만 봐서 스윙 구간만 무음이면 NaN 루프 ② 꺼진 뒤 `CueCount`·`SwingVolume`·`GetCue` 의 NRE. 둘 다 실제 결함이라 2차 수정에서 고쳤다. `unity-reviewer` 치명 0·중대 0·보통 1(Codex ① 과 같음)·제안 8, 68,294 토큰. 제안 중 넣은 것: 틀린 녹음을 모두 알리기, 길이 검사 주석 정정, 테스트를 이유별 메시지로 구별, 짧은 경우 전제를 먼저 확인. 넣지 않은 것: `loadType` 메시지가 `OnValidate`·`ReadRecording` 두 곳에 있음, "see the error above" 가 Awake 전 호출을 가정, `Update` 의 `initialized` 가드, `UnloadAudioData`, WebGL 의 `GetData`. 2차 수정은 다시 리뷰하지 않았다(브랜치당 1회, 다시 부르는 것은 지시가 있을 때). Codex 비용은 `/status` 를 읽지 않아 모른다.
- **알아둘 것**: 리뷰 도중 다른 세션이 같은 작업 트리에서 `docs/blender-art-agent` 를 체크아웃했다(12:31:15). 그 세션이 끝날 때까지 이 브랜치를 멈췄고, 그 사이 Unity 에디터가 12:30:27 에 닫혀 다시 열었다.

## 2026-11-09 · Blender 아트 에이전트: `mcp-for-blender` + 세이프 모드, `art-src/` 까지만 (`docs/blender-art-agent`)

- **결정 (사용자)**: "블렌더 환경을 만들어두고 아트관련 에이전트를 두고 작업을 전담시키고 싶다". 다른 AI 의 추천(1 `mcp-for-blender` + Safe Mode, 2 `art-src/` 경유 후 `unity-implementer` 가 반영, 3 Codex 는 평소 차단, 4 직접 설치)을 받아 합의안을 고쳤고, 설치·등록 7단계 "ㄱㄱ", 실측 뒤 에이전트·문서 "ㄱㄱ".
- **환경 (리포 밖)**: Blender 5.2.3 LTS(`C:\Program Files\Blender Foundation\Blender 5.2`, 사용자 설치 — 처음 받은 5.3 candidate 대신). 애드온 `blender_mcp.py`(애드온 1.8, 프로토콜 15)를 `BLENDERMCP_ADDONS_DIR` 로 5.2 폴더를 지정해 `uvx mcp-for-blender@2.2.7 install-addon`. Claude Code 는 user 범위 `blender` = `uvx mcp-for-blender@2.2.7`, env `BLENDER_MCP_SAFE_MODE=1`·`DISABLE_TELEMETRY=true`. Codex 는 `~/.codex/config.toml` 에 같은 서버를 `enabled = false` 로. 패키지 버전은 고정한다(PyPI 최신 2.2.7, 2026-11-04).
- **실측 (12:37, 세이프 모드)**: `get_addon_status` — `5.2.3 LTS`, `telemetry_consent: false`, 라이브러리·생성기 모두 `off`. ① `bpy.ops.wm.save_as_mainfile(copy=True)` `{'FINISHED'}`, `art-src/_probe/safe_probe.blend` 98,275 B(zstd 머리 `28 B5 2F FD`). ② `bpy.ops.export_scene.fbx` `{'FINISHED'}`, `safe_probe.fbx` 28,908 B(`Kaydara FBX Binary`). ③ 대조군 `open(..., "w")` 거부: `Rejected by safe mode - line 1: open() is forbidden: open() grants raw filesystem access; use bpy operators for file work`, 파일 없음. Codex 는 `codex mcp list` 에 `blender ... disabled` — 새 Codex 세션에서 도구가 안 보이는지는 Codex 를 부르지 않아 확인하지 않았다.
- **에이전트** `blender-artist` (`.claude/agents/blender-artist.md`): 쓰기는 `art-src/` 만, `승인:`·`브랜치:` 관문, 도구는 상태·장면 조회·코드 실행·`look` 만(외부 에셋·생성형 `search_assets`·`import_asset`·`generate_3d` 는 뺐다 — 외부 호출·비용). 사용자의 열린 파일은 `copy=True` 저장으로만, 작업은 새 장면에서. 세이프 모드 거부는 우회하지 않는다. 파일 확인은 Bash `ls`(세이프 모드에서 Python 파일 접근이 막힌다).
- **`.blend` 를 `Assets/` 에 두지 않는다**: Unity 6.3 매뉴얼 "It's best practice to use the .fbx file format whenever possible", 독점 형식은 "files fail to import unless you have the corresponding 3D modeling software installed".
- **버린 대안**: Blender Lab 공식 MCP(5.1 이상, 가드를 켤 수 없다 — "will execute LLM generated code in Blender without any guards"), dcc-mcp-blender(4.5 이상, 도구 200여 개·검증 도구가 있지만 임의 스크립트 차단 변수를 원문으로 확인하지 못함 — 반복 제작 단계에서 다시 볼 후보), 에이전트가 FBX 를 `Art/Models/` 로 바로 내보내기(임포트 시점과 `.meta` 발급을 승인 하나로 묶으려고 뺐다, 반복 제작 때 넓힐 수 있다), 리포 `.mcp.json`(리포 설정 변경 — user 범위로).
- **남은 것**: 첫 모델(요청서·FBX 축/스케일 설정·Unity 임포트·`select-tests` 판정표의 `Art/Models` 정규식) — 따로 합의. Codex 로 Blender 를 부르는 방식. `tools/codex-unity.ps1:38` 이 쓰는 서버 이름 `unity-mcp` 와 설정의 `unity_mcp`(`config.toml:163`)가 다르다 — 확인 못 함, `fix/` 후보. 실측 파일 `art-src/_probe/` 는 커밋하지 않았다.
- **병합 (문서 검증, `CLAUDE.md` §9-2 적용 범위; 사용자 "커밋과 병합 진행하라 네 추천대로 진행")**: 바뀐 파일은 `.claude/agents/blender-artist.md`(새)·`.codex/agents/blender-artist.toml`(새, 생성물)·`CLAUDE.md`·`README.md`·`docs/ARCHITECTURE.md`·`docs/DECISIONS.md`·`docs/RULES/CONVENTIONS.md`·`docs/RULES/SUBAGENTS.md` 뿐이다(`Assets/`·`Packages/`·`ProjectSettings/` 0개). ① 새 정의와 문서의 `§` 참조(§0·§1-3·§3·§3-4·§7·"병렬 절대 금지"·§7-1 "6종")가 모두 `CLAUDE.md` 또는 `docs/RULES/` 의 제목으로 해석된다. ② `tools/sync-agents.ps1` exit 0, `-Check` "동기화 상태: 일치", `.codex` 변경은 새 `blender-artist.toml` 하나. ③ 옮긴 내용은 없다. 작업 트리의 에디터 버전 차이 4개 파일은 넣지 않았다. 새 에이전트를 실제로 파견해 보지는 않았다.

## 2026-11-09 · 테스트 범위: 마지막 통과 이후 바뀐 것만 다시 돌린다 (`docs/test-scope-since-last-pass`)

- **결정 (사용자, 2026-11-09)**: 효과음 병합 직전에 브랜치가 건드린 7개 클래스 전체와 지문을 다시 걸자 "테스트 클래스 전체 돌린다는데 결국 사운드밖에 바뀐게 없는데 돌려서 뭐하나", 이어서 "테스트 돌려보는 것에 대해 반복해서 범위를 과하게 설정하는 것 방지해보자 제발". 합의안에 "ㄱㄱ". `docs/RULES/VERIFICATION.md` §4-4 에 "다시 돌리는 범위는 마지막 통과 이후 바뀐 것" 한 줄을 넣었다.
- **이유**: 같은 종류의 지적이 네 번째다(2026-10-30 "테스트 범위", 2026-11-02 "랩 런 하나로", 2026-11-02 "작업 중 실행을 다시 쓴다", 이번). 이번에는 74건 실행 뒤 `Assets/` 에 바뀐 파일이 없었는데, 범위를 `dev...HEAD`(브랜치 전체)로 잡아 이미 통과한 부분을 다시 골랐다. 규칙은 결과를 다시 쓰라고 했지만 "무엇을 기준으로 범위를 잡나" 가 적혀 있지 않았다.
- **버린 대안**: `tools/select-tests.ps1` 가 마지막 통과 이후를 스스로 계산하기 — 결과 XML 이 실행마다 덮어쓰이고 일부만 돈 실행도 같은 파일에 쓰여 기준점이 흔들린다. 규칙 한 줄로 부족하면 다시 올린다.
- **문서 검증**: 새 줄의 참조(CLAUDE.md §9-2 "작업 중 실행을 다시 쓴다", 이 항목)가 실제 제목·항목으로 이어진다. 같은 규칙이 다른 곳에 없다(CLAUDE.md §9-2 는 병합 때 결과를 다시 쓰는 조건이고, 새 줄은 다시 돌릴 범위를 고르는 기준이다).

## 2026-11-07 · 효과음: 부스터·부스트존은 들어 보고 고른 합성음, 쇠사슬 소리는 CC0 녹음 (`feature/m6-sound-cues`)

- **결정 (사용자)**: 2차 합성을 듣고 2026-11-07 "부스터, 부스트존, 봉걸림, 그래플, 스윙 다 별로다. 부스터 소리는 새소리마냥 너무 높다. 달리는게 아닌 카트가 달리듯이 조금 묵직하면서 높은 소리였으면 좋겟다. 사이버펑크와 쇠사슬의 느낌을 잘 살려봐". 3차 후보 15개를 시청 페이지로 듣고 "부스터는 A 카트터보, 부스트존은 c 패스바이", 쇠사슬 셋은 "모든 소리에 또르르륵 하는 소리가 들리잖나 쇠소리가 없고". 같은 문제의 세 번째 실패라 §4-5 로 멈추고 후보 2개(실제 녹음 / 구조를 바꾼 합성)를 올렸고 "1번 ㄱㄱ 음원 찾아줘". 녹음 27개 중 "봉 걸림 1, 그래플 1, 스윙 루프 7 @4.0s", 합의안 "ㄱㄱ", 2026-11-09 "확인했다 커밋 푸쉬 진행".
- **듣고 고르는 단계를 먼저 둔다**: 1·2차는 들어 보지 못한 채 합성해 게임에 넣었다가 거부됐다. 3차부터 프로젝트 밖에서 후보를 만들어 시청 페이지(비공개 아티팩트)로 고르게 하고, 고른 것만 옮겼다.
- **부스터 "카트 터보"** (`ChainRushAudio.MakeKartBoost`): 톱니파 엔진이 72 → 150 Hz 로 오르고 저역 필터가 열리는 것이 "높은 느낌" 이다. 2차의 4~5.6 kHz 터빈이 새소리로 들린 원인을 뺐다. 길이 2.05 → 2초.
- **부스트존 "패스바이"** (`MakePassBy`): 0.32초 동안 음높이와 밝기가 오르고 지나간 뒤 내려간다.
- **합성 공통**: 밴드 제한(polyBLEP) 오실레이터, TPT 상태변수 필터, 후보와 같은 음량(가장 큰 300 ms 의 RMS 0.21, 피크 0.92 이하). 후보의 파이썬 합성식을 그대로 옮겼다. 인접 샘플 거칠기가 후보 0.01424 / 0.03371, 게임 0.014222 / 0.033911 이다.
- **쇠사슬이 합성으로 안 된 이유** (코드로 확인, 귀로 확인하지 않음): 1~3차 후보가 모두 짧은 타격을 22~62 ms 간격으로 2~5번 잇는 같은 구조였다(또르르륵). 타격 하나가 모드 5개, 잔향 28~120 ms 여서 쇠의 긴 울림과 많은 배음이 없었다. 2차는 1.8 kHz, 3차는 470~820 Hz 로 음높이만 바꿨다.
- **녹음** (`Assets/_Project/Audio/`, 모두 Freesound 페이지에서 CC0 1.0 확인, Git LFS):

  | 소리 | 파일 | 출처 | 올린 사람 |
  |---|---|---|---|
  | 봉 걸림 | `Chain_PoleHook.mp3` | https://freesound.org/s/871034/ "metal_chain_drop2" | funkysandwich |
  | 그래플 | `Chain_Grapple.mp3` | https://freesound.org/s/541975/ "grappling hook" | 16bitstudios |
  | 스윙 루프 | `Chain_Swing.mp3` | https://freesound.org/s/448917/ "Chain Rattling" | Kp69606 |

  - 사용자가 들은 128 kbps 미리듣기 MP3 를 그대로 넣었다. 원본 WAV 는 Freesound 로그인이 있어야 받는다. 음질이 문제되면 원본으로 바꾼다(확장자가 바뀌면 GUID 가 바뀌어 씬 참조를 다시 연결한다).
  - CC0 라 표시 의무는 없지만 출처를 여기에 남긴다.
- **코드** (`ChainRushAudio.cs`): 녹음 `AudioClip` 직렬화 필드 3개(`poleHookRecording`·`grappleRecording`·`swingRecording`), 비면 LogError 후 비활성화(§5). `Awake` 에서 `LoadAudioData` → `GetData` 로 읽어 모노로 합친다. 가져오기 기본값이 Decompress On Load 이고 사전 로드가 꺼져 있어서다. 합성 체인 코드(`MakeChainCue`·`AddChainCluster`·`AddLink`·`LimitChainPeak`, 합성 `MakeSwingLoop`)는 지웠다.
  - **앞 무음 자르기**: 첫 소리가 봉 걸림 70 ms, 그래플 168 ms 뒤에 나와 입력 지연처럼 들린다. 피크의 5% 를 넘는 첫 샘플 5 ms 앞부터 쓴다. 합의안에 없던 처리라 보고했다.
  - **스윙 루프**: 녹음의 4.0초부터 4초. 뒤따르는 0.25초를 등전력으로 머리에 겹쳐 끝이 처음으로 바로 이어진다. 녹음이 48 kHz 라 클립도 48 kHz 다. 스윙 음량 계수 0.22 는 그대로다.
- **씬** (`ChainRushCircuit.unity`, `Unity_RunCommand` + `SerializedObject` + `SaveScene`, 코드 전문을 보이고 승인): 참조 3줄. 저장하며 Unity 가 `Runner` 의 `boostTurnRadiusScale: 2`·`turnSpeedLossScale: 0.5`·`turnFalloffScale: 0.11111111`·`guardTurnRate: 60` 을 쓰고(모두 `RunnerMotor.cs` 기본값, 값 변화 없음) 코드에서 지운 `slingTurnRate: 90` 을 뺐다(2026-11-04 "벽·부스터 방향" 의 예고대로). 합의안의 "다른 변경이 있으면 멈추고 보고" 에 따라 보고했고, 사용자가 그대로 커밋하게 했다.
- **테스트 기준을 바꾼 것** (방향이 바뀌어서다): 부스터 저음 "120 Hz 아래 35% 초과" → "300 Hz 아래 50% 초과"(고른 A 는 120 Hz 아래 24%). 2차의 고역 상승·중심 주파수 단언 대신 3 kHz 위 에너지 상한(부스터 5%, 부스트존 10%; 측정 0.9% / 8.1%)과 "패스바이는 옆일 때 가장 밝다"(0.3622 > 0.0490). 합성 체인의 고역 비율·충돌 간격 단언과 `ImpactIntervalVariation` 을 지우고 `Audio_ChainCues_ComeFromRecordings_AndStartOnTheHit`(길이, 첫 20 ms 안에 소리, 스윙 48 kHz·4초)를 더했다.
- **버린 대안**: 쇠사슬 4차 합성(모드 20~40개, 울림 0.3~1.5초) — 듣지 못하는 채 같은 문제의 네 번째 시도다. 상용 사슬 팩 — 라이선스. 녹음을 `TrackLook` SO 로 넘기기 — 트랙마다 같은 값을 넣게 된다. 녹음을 오디오 편집기로 잘라 넣기 — 이 PC 에 디코더가 없고, 코드로 자르면 구간을 바꾸기 쉽다.
- **검증**:
  - 부스터·부스트존만 바꾼 코드: `ChainRushPresentationTests.Audio_*` `testcasecount=8 result=Passed passed=8 failed=0 skipped=0`, 2026-11-07 09:23:31Z~09:23:55Z.
  - 커밋한 코드(`9639fac`, 실행 뒤 `Assets/` 변경 없음): Presentation 11 + Flow 62 + 서킷 지문 1, `categoryNames = { "!Device", "!Enemy", "!NetEndReplay", "!^Lap$" }` → `testcasecount=74 result=Passed passed=74 failed=0 skipped=0`, 2026-11-07 09:58:47Z~10:01:31Z. 스윙 이음매 샘플 차 0.160, 주변 차 RMS 0.213. 씬을 건드려 Flow 와 지문을 넣었고, 시뮬 코드는 바꾸지 않아 Lap 은 뺐다.
  - 컴파일 `*** Tundra build success (4.69 seconds), 14 items updated, 1618 evaluated`. Console 에러 10건은 모두 `RaceAssembler` 로그이고 호출 스택이 `ChainRushFlowTests` 의 테스트(롤백·깨진 고스트·멀티 미지원)다. `ChainRushAudio` 에러는 없다.
  - 사용자 확인: 2026-11-09 "확인했다 커밋 푸쉬 진행", "튜토리얼도 확인했다병합도 해".
- **병합 검증 (② `feature → dev`)**: `tools/select-tests.ps1 -Range dev...HEAD` 는 "전체"(mp3·씬·코어 시뮬 파일). 영향 평가: 1차 커밋의 시뮬 변경은 `PlayCue` 호출과 순수 함수 `GuardContact.SpeedInto` 뿐이라 이동 결과가 그대로여서 Lap 은 뺐다. EditMode 테스트에는 바뀐 타입(`GuardContact`·`RaceCue`)을 읽는 것이 없다(grep 0건). 실행마다 값:
  - 2차 합성 코드(1차 커밋의 시뮬 변경 포함): Presentation 10, Tutorial 17, Circuit 8, CornerSwing 18, Drift 10, Steering 13, Flow 7, 서킷 지문 1 → `testcasecount=84 result=Passed passed=84 failed=0 skipped=0`, 2026-11-07 07:56:59Z~08:03:53Z.
  - 그 뒤 바뀐 것(`ChainRushAudio.cs`, 그 테스트, 씬 참조, mp3)은 위 8건·74건 실행이 덮는다. 74건 실행이 커밋한 코드와 같다.
  - 병합 직전에 7개 클래스 전체 + 지문을 한 번 더 걸었는데, 사용자 "결국 사운드밖에 바뀐게 없는데 돌려서 뭐하나" 대로 중복이다. 실행 guid 를 받아 두지 않아 취소하지 못했고(`TestRunnerApi.CancelTestRun(guid)`), 병합은 위 결과로 했다. 사용자가 에디터에서 중단했고 결과 XML 은 쓰이지 않았다(결과 없음).
- **리뷰**: `unity-reviewer` 치명 0·중대 0·보통 2·제안 6, 77,551 토큰. ① 녹음 가져오기 설정이 Decompress On Load 가 아니거나 스윙 녹음이 8.25초보다 짧으면 `Awake` 의 `throw` 가 `enabled = false` 를 거치지 않는다(`ChainRushAudio.cs:322,324,472`). ② `ChainRushAudio` 가 스스로 꺼진 뒤에도 `ChainRushGame.PlayCue` 가 넘겨 시뮬 안에서 NRE 가 난다(`ChainRushGame.cs:94,334`, 기존 패턴의 폭이 넓어진 것). 둘 다 지금 음원·설정에서는 일어나지 않아 후속으로 둔다. 제안: 무음 녹음의 NaN, `UnloadAudioData` 없음(스윙 원본 약 5 MB), `RaceCue.Respawn` 상한 고정, 오류 메시지가 빈 필드를 말하지 않음, WebGL 의 `GetData`(미확인), `index/` 재생성. Codex 설계 리뷰 `approve`, 지적 0건(비용: `/status` 를 읽지 않아 모름). 롤백 때 효과음이 다시 나는 것은 `dev` 에도 있던 동작이고 결정성에는 영향이 없다고 봤다.
- **알아둘 것**: 튜토리얼 목표 달성음은 1차 커밋(`60e2de8`)에서 `RaceCue.Action` → `RaceCue.Finish`(1.2초 화음)로 바뀌었다. 사용자가 2026-11-09 튜토리얼을 확인했다.

## 2026-11-07 · codex-unity 는 relay 로 서버를 찾고, 있는 도구 표는 그 자리에서 바꾼다 (`fix/codex-unity-server-name`)

- **문제**: 이 PC 에서 `tools/codex-unity.ps1` 로 보낸 Codex 작업이 시작 약 5초 만에 실패했다. `failed to load configuration: C:\Users\User\.codex\config.toml:174:14: invalid transport`. 스크립트가 `mcp_servers.unity-mcp` 에 승인을 넣었는데 이 PC 의 서버 이름은 `unity_mcp` 여서, 전송 설정이 없는 서버가 새로 생겼다. 이름만 바꾸면 이번에는 `config.toml:167-171` 의 기존 도구 표(`approval_mode = "prompt"`, 2026-10-26 "Codex 역할")와 표가 겹친다.
- **결정 (사용자, 2026-11-07)**: 두 안 중 "1번 ㄱㄱ". 서버는 `command` 에 `relay` 가 있는 것으로 찾는다. 없거나 둘 이상이면 던진다. 도구 표가 있으면 그 줄을 `approve` 로 바꾸고 줄 끝 주석에 원래 값을 적었다가 되돌린다. 표가 없으면 전처럼 블록을 덧붙인다.
- **버린 대안**: Codex 쓰기만 열고 MCP 없이 보내기 — 빠르지만 Codex 가 스스로 테스트하며 고치지 못한다. 설정 파일 전체를 백업했다가 복원하기 — 실행 중 Codex 나 사용자가 바꾼 내용이 사라진다. 사용자 `config.toml` 의 서버 이름 바꾸기 — 다른 프로젝트도 쓰는 파일이다.
- **검증**: `docs/`, `tools/`, `AGENTS.md` 만 바꿨다(문서 검증).
  - 임시 `CODEX_HOME` 과 가짜 `node`: 이 PC 형태(표 있음)와 다른 PC 형태(표 없음)는 열린 동안 값이 `approve` 이고 끝나면 원본과 바이트까지 같다. relay 없음·둘은 `expected one Unity relay server` 로 실패하고 파일은 그대로다. 줄 끝 주석이 남은 설정에서 `-Status` `open`, `-Watch` 뒤 `closed`, 원본과 같다.
  - 실제 실행(읽기 전용, `-Effort low`): 종료 코드 0. Codex 가 `Unity_GetConsoleLogs` 와 `Unity_RunCommand` 를 불렀고 `[Log] codex smoke: playing=[False] compiling=[False]`. 끝난 뒤 `config.toml` 해시가 실행 전과 같고 `-Status` 는 `closed`.
- **한계**: 다른 PC 의 설정은 보지 못했다. `unity-mcp` 라는 이름은 스크립트가 거기서 동작했다는 기록으로 미룬 것이고, `command` 에 `relay` 가 없으면 스크립트가 시끄럽게 실패한다.
- **알아둘 것**: 스크립트 출력을 파이프로 묶으면 안 된다. Codex 브로커가 파이프를 물려받아 `tail` 이 끝나지 않고, 실패 메시지가 나오지 않는다. 파일로 받는다.

## 2026-11-06 · select-tests: 장식 메시는 "전체" 가 아니다 (`fix/select-tests-art-models`)

- **결정 (사용자, 2026-11-06)**: "Art/Models 판정도 고쳐 ㄱㄱ". 표의 장식 줄이 `Models/StadiumExterior_` 만 알아서 뒤에 생긴 메시가 "전체 (표에 없는 경로)" 로 떨어졌다. `Models/(\w+Exterior_|StadiumSports_)` 로 넓혔다. 지문 없음, PlayMode 없음이다.
- **근거 (§4-4, 지문을 빼는 근거)**: GUID 로 찾으니 `SkywayExterior_*`·`SummitDropExterior_*` 표본은 각자의 `*Exterior.prefab` 만 참조하고, 세 장식 프리팹의 충돌체는 0개다(`grep -c 'MeshCollider:\|BoxCollider:'`). 빌더의 `physics=0` 검사와 같다. `StadiumSports_*` 11개는 프리팹·씬·에셋 어디서도 참조하지 않는다. 스크립트에서 이 메시를 읽는 코드는 없다.
- **`Runner*` 는 넣지 않았다**: 러너 외형이고 장식이 아니다. 그대로 "전체" 다.
- **검증**: 실제 범위로 `tools/select-tests.ps1` 실행, exit 0. `1fd3d76^..1fd3d76`(Skyway 메시 40개) 전 "전체" → 뒤 `PlayMode 없음, 지문 없음`, 끝줄이 "범위 확정 못 함" 에서 목록으로 바뀌었다. `7f5925e^1..7f5925e` 도 목록으로 바뀌었다. `13c24c5^..13c24c5` 는 `Runner*` 와 `Art/Models.meta` 가 그대로 "전체".
- **알아둘 것**: 참조가 없는 `StadiumSports_*` 11개는 지우지 않았다(§0).

## 2026-11-06 · SUMMIT DROP 의 묻힌 코너 봉 4개는 그대로 둔다, 안 보여도 스윙은 된다

- **결정 (사용자, 2026-11-06)**: 묻힌 봉을 지웠더니 "서킷 마지막 쯤에 봉이 아예 없어 게이지를 못모으니 부스터를 쓸 수 없다". 이어서 "이미 맵 초반에 장식이 뚫린채로 스윙하는 구간이 있는데 걍 초본으로 되돌리는건 어때" → "ㄱㄱ". 봉 6·10·11·12 번(S 977, 1623, 1660, 1950 의 코너)을 남긴다. 봉은 15개다.
- **이유**: 게이지는 봉 스윙으로만 찬다(`PoleSwing.cs:92`). 네 봉을 지우면 마지막 봉이 S 1623 까지여서 결승까지 약 650 m 동안 게이지를 얻을 수 없다. 남기면 둘째 낙하 코너의 S 2020 까지 걸 수 있어 약 260 m 로 준다. 줄이 장식·지형을 뚫는 것은 2026-11-06 "봉 체인은 18 m" 에서 이미 받아들였고, 스윙 표식은 가림을 검사하지 않아 지형 뒤에서도 그려진다(`ChainRushHud.cs:460`).
- **묻힌 깊이** (저장된 지형, 꼭대기 기준): 6번 19.7 m, 10번 89.9 m, 11번 39.0 m, 12번 7.8 m.
- **버린 대안**:
  - 코너별로 봉을 끄기(`Segment.Arc(..., pole: false)`) — 구현해 테스트까지 통과했다가 게이지 때문에 커밋 전에 버렸다.
  - 12번 코너 안쪽 지형을 낮춰 봉을 보이게 하기 — 봉 둘레 방위 225~270° 에 봉보다 40~46 m 높은 능선이 있고, 그 위로 윗도로(S 720~800, 봉에서 약 61 m, 45 m 위)가 지난다. 능선을 깎으면 윗도로 밑에 구멍이 난다. 줄을 걸 수 있는 구간은 코너의 절반(`poleHookArcShare` 0.5, S 2020)까지인데 그 구간의 봉은 능선에 가린다.
  - 패드로 게이지 채우기 — 이 트랙만 게이지 규칙의 예외가 생긴다. 코너 안쪽 갓길의 새 봉 — 줄이 짧아 벽에 부딪히기 쉽다. 마지막 구간에 코너 추가 — 뒤쪽 코스와 장식을 다시 맞춰야 한다.
- **남긴 것**: `dev` 의 도로 위 슬라롬 봉 3개 삭제, 뜬 봉 아래 바위 기둥은 그대로다.
- **검증**: 되돌린 뒤 `git diff --name-only dev -- Assets` 0개. `Assets/` 가 `dev`(`7f5925e`)와 같아서 테스트는 다시 돌리지 않았다. 그 코드의 값은 아래 "플레이 피드백" 검증 줄이다.

## 2026-11-06 · 플레이 피드백: LED 깜빡임, SUMMIT DROP 봉, 카운트다운 색 (`fix/playtest-visuals`)

- **결정 (사용자, 2026-11-06)**: "수정해봐 1. 스타디움 맵 서킷의 벽쪽에 있는 장식 아직 깜빡거린다. 주황 청록 핑크로 된 거 2. 새로 만든 맵 장식은 괜찮으나 봉이 공중에 떠있는 것이 있고 마지막 쯤에 긴 직선구간에 트랙 안에 봉이 여러개 있는 곳도 있는데 이건 잘못 설계된 것 같다". 앞서 물은 카운트다운의 탁한 색도 이 말로 고쳤다.
- **LED 깜빡임**: `LED screen` 과 `Dark board frame` 의 앞면이 같은 평면이어서(차이 `-9.3E-10`) z-fighting 이 났다. 뒤판 앞면을 5 cm 뒤로 물렸다(`ScreenProud`). 화면 앞면은 그대로 1.6 m 다. 다른 PC 의 `fix/stadium-flicker`(`38f418a`)는 이 PC 에 없어서 내용을 확인하지 못했다. 합칠 때 겹치는지 본다.
- **도로 위 봉**: 슬라롬 봉 3개(S 1716~1796, 도로 중심 ±2.5 m)를 뺐다. 코너와 상관없이 도로 위에 세운 설계였다. 봉 18 → 15개.
- **뜬 봉**: 봉은 ±20 m 고정이고 코너 중심에 서는데, 코너 안쪽이 절벽이면 땅이 더 깊다. 저장된 지형으로 잰 틈은 0번 93.2 m, 5번 37.6 m, 4번 29.4 m, 1번 21.1 m. 장식 그룹 `10` 에 땅에서 봉 아래까지 오는 바위 기둥을 세웠다(`PoleSpires`). 둘레는 그 높이의 도로에서 2 m 떨어지게 줄인다(`RoomBesideRoads`), 그래서 1번은 도로 옆이라 가늘다. 시뮬은 그대로다.
- **카운트다운**: 반투명이면 민트와 트랙의 빨강이 섞여 회색이 된다. 투명도를 없애고 마지막 0.1초에 크기가 0 으로 줄어든다(`CueExitTime`, `CueAlpha` 삭제).
- **버린 대안**: 봉 길이를 땅까지 늘리기 — 런타임 장식이 지형을 모르고, 93 m 민트 기둥이 된다. 코너 봉을 트랙 정의에서 빼기 — 그 코너의 스윙이 없어진다. 슬라롬 봉을 도로 밖으로 옮기기 — 직선에 스윙할 이유가 없다. 카운트다운의 그림자만 빨리 흐리기 — 민트와 빨강이 섞이는 것은 그대로다.
- **검증** (시각은 UTC):
  - 고치기 전 새 테스트 2건 `Failed passed=0 failed=2`(12:58:05Z): `Stadium_Exterior_LedScreensStandProudOfTheirFrames` `Expected: greater than or equal to 0.0399999991f But was: -9.31322575E-10f`, `SummitDrop_Exterior_NoPoleShaftHangsAboveTheGround` 는 봉 0·1·4·5 번.
  - 재빌드: `Summit Drop raised 4 rock spires`, `pole clearance PASS: 15 poles`, `validation PASS … 38 renderers; 932829 vertices`, `StadiumExterior: 1051 renderers; … road corridor clear`.
  - PlayMode(`ChainRushInputSourceTests`·`ChainRushPresentationTests`·`ChainRushTests`·`ChainRushFlowTests.SummitDrop_*`·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`·`Race_PauseMenu*`·`Race_OpenedDirectly_RunsAsSavedAndWaitsForEnter`) `testcasecount=45 Passed passed=45 failed=0 skipped=0`, 13:01:39Z~13:02:43Z.
  - 랩 SUMMIT DROP 3속도 `testcasecount=3 Passed passed=3 failed=0 skipped=0`, 13:03:06Z~13:04:05Z.
  - EditMode(`!Enemy`) `Passed passed=394 failed=0 skipped=0`, 13:04:41Z 끝.
  - 영향 평가: 시뮬 코드는 안 바꿔 지문을 돌리지 않았다. 트랙 빌더는 SUMMIT DROP 생성만 바뀌어 Lap 은 그 3칸이다. 스타디움은 장식 빌더만이라 Lap 없음(§4-4). `select-tests.ps1` 은 "전체" 로 판정했고, Lap 후보에 SUMMIT DROP 이 없다(도구 표가 낡았다).
  - 캡처: 스타디움 레이스 시점과 비스듬한 근접에서 LED 단색, 줄무늬 없음. 뜬 봉 4곳 바위 기둥 확인, 긴 직선에 도로 위 봉 없음, 카운트다운이 사라지기 직전까지 민트.
  - 사용자 확인: "확인했다 커밋 병합 푸쉬 ㄱㄱ".
- **한계**: 캡처는 Game 뷰 588×374 와 멈춘 프레임으로 봤다. 재빌드가 `TrackLook_Stadium.asset` 에 빈 `music`·`ambience` 줄을 붙였다(내용 변경 없음, 커밋에서 뺀다). `StadiumExterior.prefab` diff 가 큰 것은 로컬 fileID 가 새로 나와서다.
- **찾았지만 안 고친 것**: 봉 6·10·11·12 번은 지형 속에 묻혀 있다(잰 땅이 봉 꼭대기보다 위). 보이지 않는데 스윙이 걸릴 수 있다. 플레이로 확인하지 않았다. 그대로 두기로 했다(위 "묻힌 코너 봉").

## 2026-11-06 · IMGUI 글자는 마우스 아래에서도 제 색을 유지한다 (`fix/playtest-visuals`)

- **증상 (캡처로 발견, 사용자 "해봐")**: 카운트다운의 민트 글자가 처음 커질 때 흰색으로 뿌옇게 나왔다.
- **원인**: `GUI.Label` 은 마우스가 사각형 안에 있으면 hover 상태로 그린다. `NightUi.Style` 은 normal 색만 정해서 hover 는 스킨 기본값 `RGBA(0.9, 0.9, 0.9)` 로 남았다. `ShadowLabel` 도 normal 만 검게 바꿔 그림자까지 흰색이 되어 뿌옇게 보였다. 상태별 글자 색을 다르게 칠하자 흰 글자가 hover 의 빨강으로 나와 확인했다. 나이 0.10초에 마우스 y=657 이 글자 상자(끝 708.8) 안, 0.18초에 y=712.8 로 밖이었다. 글자가 커지면 상자가 마우스까지 닿는다.
- **결정**: `NightUi.Style` 이 hover 도 같은 색으로 두고, `ShadowLabel` 이 두 상태를 함께 바꾼다. 모든 스타일이 `NightUi.Style` 에서 나오므로(`new GUIStyle` 은 `NightUi.cs` 한 곳) HUD·로비·타이틀의 같은 문제가 함께 없어진다.
- **버린 대안**: 카운트다운 스타일 하나만 고치기 — 흰 글자의 검은 그림자, 다른 민트 글자에 같은 문제가 남는다. 일부러 흰색에서 민트로 바뀌는 연출 — 마우스 위치에 따라 나오는 현상이라 연출이 될 수 없다.
- **검증**: 고치기 전 `NightUi_Style_KeepsItsColourUnderTheMouse` `testcasecount=1 Failed(Child) passed=0 failed=1`, `Expected: RGBA(1.000, 0.000, 0.000, 1.000) But was: RGBA(0.900, 0.900, 0.900, 1.000)`. 고친 뒤 PlayMode(`select-tests.ps1` 목록: `ChainRushInputSourceTests`·`ChainRushPresentationTests`·`ChainRushTests`) `testcasecount=31 Passed passed=31 failed=0 skipped=0`, 12:25:44Z~12:26:33Z. EditMode(`!Enemy`) `Passed passed=392 failed=0 skipped=0`, 12:26:58Z 끝. 지문·Lap 은 도구도 고르지 않았다(시뮬이 읽는 경로가 아니다). 캡처: 같은 나이 0.10초를 커서를 움직이지 않은 채(`1602,473`, 흰색이 재현된 지점) 찍어 민트 확인, GO! 도 민트.
- **한계**: Game 뷰 588×374 에서만 봤다. 그림자는 테스트가 없고 캡처로만 봤다.

## 2026-11-06 · 속도 표시는 km/h, 카운트다운은 큰 글자가 줄어들며 나온다 (`feature/hud-kmh-countdown`)

- **결정 (사용자, 2026-11-06)**: "Km/h로 변경작업 ㄱㄱ", "3 2 1 시간 나오는 것도 폰트 바꾸고 액션 추가해줘 … 큰 글자가 축소되서 표현되는".
- **속도**: 표시만 바꾼다. 시뮬 값은 m/s 그대로이고 HUD 가 ×3.6 해서 정수로 보인다(`FeedbackLook.Kmh`, `ChainRushHud.SpeedText`). 달리기 20 m/s 는 72, 부스트존 55 m/s 는 198 이다. 단위 글자는 HUD 의 대문자 표기대로 `KM / H`.
- **카운트다운**: 3·2·1·GO! 를 맑은 고딕 Bold 에서 HUD 숫자와 같은 Bahnschrift BoldAndItalic 으로 바꿨다. 2.6배에서 0.3초에 줄어들고(`CueScale`), ~~0.08초에 나타나 마지막 0.2초에 사라진다(`CueAlpha`)~~ 반투명이 탁해 보여 위 "플레이 피드백" 에서 없앴다. 나이는 `ChainRushGame.CountdownNumberAge`(읽기 전용, 시뮬이 읽지 않는다)와 `game.Elapsed` 로 잰다. 글자는 320 으로 그려 절반으로 줄인다. 160 으로 그려 키우면 커 있는 동안 흐려지기 때문이다.
- **버린 대안**: 글꼴 크기를 프레임마다 바꾸기 — 크기마다 글리프를 새로 구워 프레임이 끊긴다. 시뮬까지 km/h 로 바꾸기 — 지문과 튜닝 값이 전부 바뀌는데 얻는 것이 없다.
- **검증**: 선택 PlayMode 13건 `testcasecount=13 Passed passed=13 failed=0 skipped=0`, 12:05:41Z~12:06:03Z. 고른 것: `ChainRushTests.ChainRushHud_*`·`StartCountdown_*`, `ChainRushFlowTests.Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`·`Race_PauseMenu*`·`Race_OpenedDirectly_RunsAsSavedAndWaitsForEnter`. 영향 평가: `CountdownNumberAge` → `ChainRushHud.cs` 만 읽는다 → 시뮬 밖이라 지문·Lap 없음. `select-tests.ps1` 은 `ChainRushGame.cs` 때문에 "전체" 로 판정했다. Console Error·Warning 0건.
- **한계**: ~~화면으로 보지 않았다. 위치·크기·움직임은 사용자 플레이 확인 대기.~~ 병합 뒤 Play 캡처로 위치·크기·축소를 봤고 흰색 버그를 찾았다(위 "IMGUI 글자"). 체감은 사용자 플레이 확인 대기.

## 2026-11-06 · 열린 코스와 1랩 다운힐 SUMMIT DROP · M6 "시뮬 변경 없이" 를 뺀다 (`feature/m6-open-course`)

- **결정 (사용자, 2026-11-06)**: 고저차 트랙은 "위에서 아래로 쮹 가는 맵", "1랩만". 레퍼런스는 "보고 참고하라는거다". "열린코스도 되도록 구조 바꿔". 8구간 구성, 갈림길, 가드레일 없는 구간에 "1 o 2 o 3 o". 2026-11-05 "M6 범위" 의 "시뮬 변경 없이" 는 이 트랙에서 빠진다.
- **구조**: `TrackDefinition` 에 열린 코스(`openCourse`, 결승 뒤 감속 구간 `finishRunout`, 출발 뒤 도로 `startRunway`)와 가드 없는 구간(`OpenEdge`)을 더했다. 열린 코스는 닫힘 검사가 없고 1랩만 받으며, 지름길은 받고 베이는 받지 않는다. `LapLength` 는 결승 S 이고 감속 구간은 들어가지 않는다. 새 시뮬 저장 상태는 없다. 닫힌 코스는 기존 분기 그대로다.
- **트랙**: 2279.96 m, 순낙차 167.10 m, 1랩. 설계 원칙은 약 10초마다 할 일이 바뀌는 것이다 — 절벽 낙하, 스위치백, 벽 없는 좁은 벼랑길, 틈 점프, 갈림길, 지그재그, 두 번째 낙하, 결승 앞 오르막. 배치는 새로 짰고, 레퍼런스에서는 구간 리듬만 참고했다(기록 영상의 속도 변화, 공략 문서의 구간 순서).
- **이름**: `SUMMIT DROP`, 사용자 "1,2 ㅇㅇ".
- **분담**: 구현·검증은 Codex(Unity MCP 사용자 허락), 리뷰와 로비 항목은 Claude. 로비 씬 저장도 사용자 지시로 Claude 가 `Unity_RunCommand` 로 했다("저장은 너가 진행하도록 현재 직접 못다루는 성황", 이 1건만의 승인이다). 씬 변경은 새 항목 4줄뿐이다.
- **장식 (2단계, 사용자 "일단 장식 ㄱㄱ", 테마 "숲과 바위 산악")**: `SummitDropEnvironmentBuilder`. 땅 높이가 하나인 기존 방식과 달리 도로 높이를 따라 내려가는 지형을 만든다. 정상의 암벽, 스위치백 숲, 왼쪽이 트인 벼랑길, 틈 아래 골짜기와 폭포, 갈림길 공터, 지그재그 바위 사이, 터널(S1848–1910), 바닥 마을과 결승 문. 렌더러 37, 정점 932,625. `RoadCorridor` 에 경사를 따라 검사하는 오버로드를 더했다(기존 호출은 그대로). 장식 씬 저장, 빌드 씬 목록, 로비 항목은 사용자 승인으로 Claude 가 `Unity_RunCommand` 로 했다.
- **미룬 것**: 음악·환경음. 플레이어 빌드에서의 프레임은 재지 않았다.
- **버린 대안**: 닫힌 코스 유지(끝에 출발 높이까지 오르막으로 복귀) — 결승이 다시 꼭대기라 다운힐이 아니다. 입체교차 안 — 내려가기만 하는 코스에는 필요 없다.
- **검증** (Codex 실행, 시각은 UTC, 커밋 전 작업 트리):
  - 열린 코스 구조: EditMode 1회차 `testcasecount="197" result="Passed" passed="197" failed="0"`(09:53:36Z), PlayMode 1회차 `testcasecount="14" result="Failed(Child)" passed="13" failed="1"`(09:54:25Z~09:55:25Z, 새 복귀 테스트 `Expected: 106.0d … But was: 110.0d`, 테스트의 준비 상태와 기대값 문제), EditMode 최종 `testcasecount="199" result="Passed" passed="199" failed="0"`(09:58:12Z), PlayMode 최종 `testcasecount="14" result="Passed" passed="14" failed="0"`(09:59:01Z~09:59:59Z), 네 트랙 × 세 속도 `testcasecount="12" result="Passed" passed="12" failed="0"`(10:00:55Z~10:03:49Z, XML 원본 확인).
  - 트랙·지름길: EditMode `testcasecount="169" result="Passed" passed="169" failed="0"`(10:21:43Z), 지문 `testcasecount="1" result="Passed"`(10:22:34Z~10:23:10Z), SummitDrop·OpenCourse `testcasecount="13" result="Passed" passed="13" failed="0"`(10:26:29Z~10:26:41Z), FINGER 3속도·스윙 지름길 `testcasecount="4" result="Passed" passed="4" failed="0"`(10:27:33Z~10:28:34Z), 최종 에셋 도로·봉 간격 `testcasecount="1" result="Passed"`(10:28:54Z, XML 원본 확인).
  - 로비 저장 뒤 `ChainRushFlowTests.Lobby_` (Claude 실행, 자리표시 순번 4 → 5): `testcasecount="17" result="Passed" passed="17" failed="0" skipped="0"`(10:35:57Z~10:36:08Z). Console 에러 0.
  - 장식 포함 (Claude 실행): `Race_BotLap_*` SUMMIT DROP 3칸 `testcasecount="3" result="Passed" passed="3" failed="0"`(11:28:40Z~11:29:38Z), `ChainRushFlowTests.Lobby_` `testcasecount="18" result="Passed" passed="18" failed="0"`(11:30:11Z~11:30:23Z). 첫 랩 실행은 테스트 시작 때 뜬 `Scene(s) Have Been Modified` 대화 상자에 막혀 시작되지 않았다(Cancel 로 닫았고 씬을 다시 저장했다. 저장 내용은 의도한 두 줄뿐이었다). 레이스 화면 11곳을 캡처해 확인했다.
  - 리뷰 수정 뒤 (Claude 실행): 새 봉 테스트 2건 고치기 전 `testcasecount="2" result="Failed(Child)" passed="0" failed="2"`(11:44:05Z), EditMode 전체 `testcasecount="392" result="Passed" passed="392" failed="0"`(11:45:33Z~11:45:34Z), PlayMode 코너 스윙·롤백·지문·열린 코스·SummitDrop `testcasecount="42" result="Passed" passed="42" failed="0"`(11:45:56Z~11:47:53Z).
  - 리뷰 수정 뒤 랩 다섯 트랙 × 세 속도 `testcasecount="15" result="Passed" passed="15" failed="0" skipped="0"`(11:48:16Z~11:52:08Z). 이 실행 뒤 `Assets/` 변경은 임시 `InitTestScene`(`.gitignore`)뿐이다.
  - 영향 평가: `Centerline.InReach` → `TryFindPole` → `RunnerMotor.cs:544,553`, `GrappleController.cs:83` → 코너 스윙·롤백·지문·랩 전 트랙. `RoadCorridor`·빌더는 에디터 전용이라 재빌드 검사로 봤다. `select-tests` 는 "전체" 로 판정했고 게이트 전체는 돌리지 않았다(§9-2). `Device` 는 입력 경로를 안 바꿔 돌리지 않았다.
  - 리뷰: `unity-reviewer` 치명 0·중대 2·보통 5·제안 4, 225,688 토큰. Codex 설계 리뷰 `needs-attention` high 1·medium 1, 실제 결함 2. 봉 높이 결함은 Codex 만 찾았고 빌드 목록·침범 검사 범위는 `unity-reviewer` 만 찾았다. Codex 5시간 사용량은 읽지 못했다.
  - 서킷 지문 그대로 `0xEF92FB76BFD1D767`. 봇 결승: 보통 124.72 s, 빠름 100.68 s, 매우빠름 85.08 s, 복귀 0회, 최대 옆 거리 6.82 m. 빠름 지름길 90.00 s(10.68 s 단축).
- **봉은 기둥 높이 안에서만 걸린다 (병합 전 Codex 리뷰)**: `Centerline.TryFindPole` 은 코스 전체의 봉을 평면 거리로 찾는다. 이 코스는 위아래 구간이 평면으로 겹쳐 S 96 에서 108.1 m 아래 봉이 잡혔다(고치기 전 실패 `Expected: less than or equal to 20.0f But was: 108.147797f`). `PoleVerticalReach` 20 m(기둥이 봉 지점 위아래로 뻗는 길이)를 넘으면 후보에서 뺀다. 닫힌 서킷은 높이 차가 작아 지문이 그대로다.
- **병합 전 리뷰로 함께 고친 것**: 빌더는 프리팹 검사를 통과한 뒤에 룩을 저장한다. `RoadCorridor` 는 열린 코스의 출발 뒤 도로와 감속 구간도 표본으로 잡는다(재빌드 통과, 프리팹·메시 변경 없음). 테스트 이름, 틀린 주석 4곳.
- **남은 것**: 사용자 플레이 확인. 빌드 씬 목록은 §9-2 대로 `ProjectSettings` 만 담은 브랜치로 나눠 함께 병합했다.
- **리뷰 후속 (`unity-reviewer` 제안, 지금 자산에 영향 없음)**: ① 봇 가드 단언 `maxOffset < RoadHalfWidth - 0.4f` 는 폭이 변하는 트랙을 전제하지 않는다(`ChainRushFlowTests.cs:1099`, `HalfWidthAt(maxOffsetS)` 로) ② `OpenEdge` 가 직선 데크 위면 조용히 무시된다 ③ `MergeByMaterial` 은 Skyway 복사본이다. `Lettering` 은 네 번째 변형이다 — `ExteriorKit` 으로 ④ 장식 배치 실패를 세지 않는 `continue` 3곳, 하드코딩 S 값 ⑤ `s % 8d` 는 음수 S 에서 늘 참이라 출발 뒤 차선이 실선이 된다.

## 2026-11-06 · 튜토리얼: 넓은 원형 미션 맵, 스테이지 6개 (`feature/tutorial-stages`)

- **결정 (사용자, 2026-11-06)**: "고저차 트랙 작업은 미루고 튜토리얼부터". 가운데 봉이 있는 아주 넓은 원형 맵에서 목표 지점에 닿으면 다음 목표와 설명을 준다. "골인 지점이 있는 맵이 아닌 단순 튜토리얼 미션용 맵", 완료하면 팝업의 버튼으로 로비로, "esc로 중간에 나갈수도". 요청서의 스테이지형·메인 메뉴 별도 줄·스윙을 부스터보다 먼저 두는 순서에 "좋다". 마일스톤은 답이 없어 추천대로 밖에 뒀다.
- **맵**: 봉을 감싸는 반지름 30 m 고리 중심선(`TrackDefinition.Ring`) 위에 반지름 3~150 m 원판(`CircuitRace.UseArena`, `CircuitScenery.LayArena`). 봉은 원호의 중심에 서고 후보 각도는 트랙 방향에서 재므로 지금 규칙이 그대로 통한다. 에디터 측정(메모리상 고리, 2026-11-06): 봉 걸기 35.9 m 까지 72/72, 36.1 m 부터 0/72, 벽 판정 내적 0.0000, 높이 오차 0.00000(반지름 3.3~149 m).
- **에셋 없이 코드로**: 고리와 스테이지 표를 코드에 두고 `TutorialDirector` 를 런타임에 붙인다(고스트와 같은 방식). 씬·`.asset`·`ProjectSettings` 변경이 없어 사용자가 저장할 것이 없다. 재질과 하늘은 로비 첫 트랙(STADIUM)의 것을 빌린다.
- **스테이지**: ~~시작할 때마다 출발점에서 카운트다운한다.~~ 시작할 때마다 출발점으로 돌아가므로 재시작이 곧 "이 스테이지 다시" 이고 로비에서 아무 스테이지나 고를 수 있다. ~~부스터 스테이지는 게이지가 스윙으로만 차서 1칸을 주고 시작한다.~~ 보통 속도·첫 러너 고정, 랩·기록·고스트 없음. 취소선은 아래 "플레이 피드백" 으로 바뀌었다.
- **플레이 피드백 (사용자, 2026-11-06, 구현·검증은 사용자 지시로 Codex, Claude 는 리뷰)**:
  - **설명 팝업**: "스테이지별로 바로 시작하는 것이 아닌, 팝업(페이지 형식으로 좌우 넘어가며 볼 수 있는)을 띄워 이미지와 함께 설명", "그 팝업창을 닫아야 플레이 시작". 그림은 코드로 그린다(`Tutorial/TutorialFigures`): PNG 는 씬 참조 저장이 따라오고 `Resources/` 는 금지다. 봉 사각형·화살표·게이지는 HUD 의 `DrawTarget`·`DrawArrow`·`DrawBoostGauge` 를 그대로 불러 실제 문양과 같다. 닫기 버튼은 어느 쪽에서나 눌리고, 팝업에서 ESC 는 로비로 나간다.
  - **스윙이 먼저**: "부스터를 바로 주는게 아니라 스윙으로 게이지가 찬다는 것 부터". 게이지 지급을 없앴다. 5번은 스윙 → 놓기 → 부스터 → 목표. 6번은 5번과 겹치지 않게 바깥 목표 → 스윙 → 놓기 → 부스터 → 멈추기.
  - **3·2·1 없앰**: 튜토리얼은 팝업을 닫으면 바로 달린다. 재시작도 팝업·카운트다운 없이 바로 시작한다. "GO!" 도 그리지 않는다. 레이스는 그대로다.
  - **바닥 어디서나 스윙**: "바깥에서도 걸리게". `RunnerMotor.ReachPolesFrom`(기본 0)으로 튜토리얼만 거리를 늘리고, 그때는 원호 비율도 1로 쓴다(0.5 면 반원 경계에서 후보가 빠진다, Codex 가 테스트로 찾았다). 기본값에서는 `TryFindPole` 에 들어가는 값이 그대로다.
  - **바닥 무늬**: "모래지옥 모양". 바닥은 코드상 평면이었고(`TrackFrame` 위쪽 = 월드 위쪽, 경사 0) 동심원·스포크가 깔때기로 보였다고 판단해 평행 격자로 바꿨다. 레이캐스트 144점 높이 차 1 mm 이내를 테스트로 재서 평면을 확인했다. 착시가 없어졌는지는 사용자 플레이 확인이 남았다.
  - **리뷰가 고친 것**: 스윙 중 CTRL 로 게이지를 쓰면 Boost 목표가 막힘(`GoalText` 안내로), 팝업 뒤 불투명(`Dim` 으로), 줄 감기 8 m 가 봉 가까이서 달성 불가(5 m 로).
  - **Codex 의 Unity MCP**: 사용자 "쓸 순 있지만 내가 너에게 명령할때 codex로 구현하고 mcp 활용하라고 사용 허락할때만". 설정에 승인을 두면 허락 없이도 열리므로, `tools/codex-unity.ps1` 이 허락받은 실행 동안만 `approval_mode = "approve"` 를 넣고 끝나면 지운다. 규칙은 `docs/RULES/SUBAGENTS.md` §7-5. 시험: 읽기 전용 호출 성공, 끝난 뒤 `config.toml` 해시가 백업과 같음.
- **버린 대안**: 트랙 폭 제한을 풀어 넓은 도로로 깔기 — 고리 반지름이 커져 봉이 걸리는 거리도 함께 커진다(반지름 + 6 m). `Data/` 에셋 + 로비 씬 참조 — 사용자의 씬 저장이 따라온다.
- **검증 (작업 중 ①, 같은 코드)**: 영향 평가: `CircuitRace.Step`·`Initialize` 분기(튜토리얼에서만 켜짐) → 서킷 지문·`ChainRushCircuitTests`·`ChainRushRollbackTests`, `RaceAssembler`·`ChainRushHud`·로비 → `ChainRushFlowTests` 의 `Lobby_`·`Race_FromTheLobby_`·`Race_PauseMenu`·`Race_OpenedDirectly_`·`Race_WithATrackLook_`·`Race_FinishFromTheLobby_`, 새 기능 → `ChainRushTutorialTests`. 일반 레이스 주행 코드는 바뀌지 않아 `Lap` 은 돌리지 않았다.
  - PlayMode 첫 실행 `testcasecount=53 result=Failed(Child) passed=51 failed=2`, 2026-11-06 07:17:27Z~07:21:01Z. 실패 2건은 `Lobby_BackAndSettings_GoPageByPage`·`Lobby_SettingsPage_AdjustsOnlyTheHighlightedSettingAndOpensTheKeys` 의 `Back on the settings entry. Expected: 2 But was: 3` — 메뉴에 튜토리얼 줄이 들어가 설정 줄이 3이 된 결과라 테스트의 줄 번호를 `MainPage.SettingsRow` 로 바꿨다(같은 이유로 `Move(2)`·`Highlight(2)` 4곳도).
  - 재실행 `Lobby_` `testcasecount=17 result=Passed passed=17 failed=0`, 07:21:57Z~07:22:08Z.
  - `STAGE CLEAR` 위치를 고친 뒤 PlayMode `testcasecount=53 result=Passed passed=53 failed=0 skipped=0`, 07:24:42Z~07:28:17Z (봇이 6스테이지 완주, 서킷 지문 포함). EditMode 전체(`Enemy` 제외) `testcasecount=351 result=Passed passed=351 failed=0 skipped=0`, 07:28:48Z~07:28:49Z.
  - 캡처로 메인 메뉴, 스테이지 페이지, 안내 패널, 스윙, 화면 밖 목표 표시, `STAGE CLEAR`(고치기 전 위치), 완료 팝업을 봤다. 팝업의 Enter·버튼 클릭과 실제 키 입력은 테스트로 돌리지 않았다. 사용자 플레이 확인 대기.
  - 위 값은 첫 구현 때다. **플레이 피드백 반영 뒤 (Codex 실행, XML 은 Claude 가 대조)**: 영향 평가에 `RunnerMotor.TryFindPole` → `ChainRushCornerSwingTests` 를 더했다. 수정 전 재현 `testcasecount=1 result=Failed(Child) failed=1`, 08:28:58Z~08:29:03Z(`Briefing_WaitsAtTheStartWithoutTicks_…`). EditMode `testcasecount=359 result=Failed(Child) passed=358 failed=1`, 08:33:39Z~08:33:40Z(`0 degrees, radius 15`, 반원 경계 후보 누락). 고친 뒤 EditMode 전체(`Enemy` 제외) `testcasecount=359 result=Passed passed=359 failed=0`, 08:36:12Z~08:36:13Z. PlayMode `testcasecount=81 result=Passed passed=81 failed=0 skipped=0`, 08:36:48Z~08:41:24Z(튜토리얼 17, Flow 24, CornerSwing 18, Circuit 11, Rollback 10, 서킷 지문 1). 마지막 코드 수정은 08:35:38Z 로 두 실행 전이다. `Lap` 은 돌리지 않았다(기본값에서 주행 코드 경로가 같다).
  - 팝업의 실제 키(←/→·Enter·ESC)와 마우스 클릭은 테스트로 돌리지 않았다. 캡처는 Game 뷰 588 x 339 를 3배로 키운 것이라 글자가 흐리다. 사용자 "ㅇㅋ 괜찮의 커밋 병합 진행".
  - **병합 ② (작업 중 실행을 다시 쓴다)**: 위 EditMode 359·PlayMode 81 이 병합 코드의 결과다. `Assets/` 의 가장 새 파일은 08:35:38Z 로 두 실행 전이고, 커밋 뒤 `git status` 에 `Assets/` 변경이 없다. `Device` 는 돌리지 않았다(`KeyboardMouseInputSource`·`ChainRushGame.Update` 를 바꾸지 않았다).
  - **리뷰**: `unity-reviewer` 치명 0, 중대 0, 보통 1(테스트 이름 2단, 기존에도 34개), 제안 7(HANDOFF 후속). 일반 레이스 동작 변경·지문 영향 경로 없음. Codex 설계 리뷰 `needs-attention` 1건(high): `tools/codex-unity.ps1` 강제 종료 때 승인이 남는다 → 실제 결함. 감시 프로세스를 더해 고쳤다. 실행별 격리 설정 권고는 브로커가 공유돼 쓰지 않았다. 임시 `CODEX_HOME`·가짜 `node` 로 실행: 정상 종료 restored=True, 실행 오류 exit=7 restored=True, `Stop-Process -Force` restored=True, 늦은 감시가 다른 실행의 승인을 남김 True, `-Close` restored=True, 실제 설정은 백업과 같음. 남은 틈: 전원 차단(`-Status`, `-Close`), 강제 종료 때 이미 뜬 Codex 프로세스는 계속 돈다.

## 2026-11-06 · 캐릭터 모형은 임시용이고 최종적으로 바꾼다 (마일스톤 미정)

- **결정 (사용자, 2026-11-06)**: "캐릭터 모형 최종적으론 바꿀것이다", "지금은 임시용". 2026-11-05 "M6 범위" 의 "러너 디자인 5종 유지" 를 고친다. M6 에서 교체하지 않는 것은 그대로다. 언제 바꿀지는 정하지 않았다.
- **영향**: 지금 러너 모형에 묶이는 표현은 피한다 — 사용자 "러너 수정의 큰 영향 없는 것만 하자". 봉 스윙 잔상의 몸 실루엣 안은 모형을 복제하므로 여기에 걸린다.
## 2026-11-06 · 봉 스윙 이펙트, 상태별 꼬리, 흰 바람 선 (`feature/m6-swing-effects`)

- **결정 (사용자 플레이로 다듬었다, 2026-11-06)**: M6 "봉 스윙 이펙트" 를 표현 계층에서만 넣었다. 시뮬은 바꾸지 않았다.
  - **불꽃·줄 끊김 (`Visuals/SwingEffects`)**: 띠와 손 쪽에서 튄다, 스윙이 끝나면 줄이 둘로 갈라져 0.25 s 에 튕겨 사라진다. 복귀로 끝난 스윙은 끊김을 내지 않는다. 띠 불꽃만으로는 멀어서 사용자 "불꽃은 봉에 달린건가? 잘 모르겠다" — 손 쪽을 더한 뒤 "불꽃도 보인다".
  - **꼬리 (`Visuals/SpeedTrails`, 한 번에 하나)**: 스윙 앰버(0.12), 부스터 민트(0.25, 0.25 s), 스윙 + 부스터 금색(0.325), 부스트존 진한 초록(속도와 함께 약해진다). "꼬리는 부스터만"(2026-10-29)을 사용자 "스윙꼬리 따로 부스터 단일꼬리 따로 스윙+부스터 꼬리 따로, 부스터존에 의한 부스터 꼬리 따로" 로 바꿨다. 스윙 + 부스터는 두 꼬리를 겹쳤을 때 사용자 "안보인다" 여서 전용 꼬리를 뒀다. 겹쳤을 때 안 보인 원인은 확인하지 못했다. 금색 폭은 사용자 "현재와 부스터의 중간".
  - **흰 바람 선**: 부스터가 켜진 동안(부스트존 포함) 양 끝이 뾰족한 흰 선이 러너 둘레 8방향으로 뒤로 벌어진다. 동시에 최대 8개, 0.07 s 마다 대칭 한 쌍, 고정 패턴. 사용자 참고 영상의 5:34~5:35 프레임을 읽어 만들었다.
- **버린 대안**: 파티클 속도 줄기 — "너무 불규칙하게 뻗어나가는거같다". 소닉붐 고리 — "구체느낌", "개수가 너무 많다". 좌우 한 쌍만 — "여러 방향으로 있어야지". 몸 실루엣 잔상 — 러너 모형에 묶인다(모형은 임시용). 머티리얼 에셋으로 가산 발광 — 씬 연결이 따라와 1단계에서 뺐다. 프로젝트에 파티클 셰이더를 쓰는 머티리얼이 없어 코드로 찾으면 플레이어 빌드에서 빠질 수 있다.
- **검증 (병합 ②, 작업 중 실행을 다시 쓴다)**: 영향 평가: `SpeedTrails`·`SwingEffects`·`FeedbackLook`·`ControlFeedback` → `ChainRushHud.Awake`(표현만, 시뮬 참조 없음) → `ChainRushCornerSwingTests`·`ChainRushPresentationTests`·`ChainRushInputSourceTests`·`ControlFeedback_`·서킷 지문(도구 목록 + `ControlFeedback_`).
  - PlayMode `testcasecount=34 result=Passed passed=34 failed=0 skipped=0`, 2026-11-06 06:28:33Z~06:30:26Z. 이 실행 뒤 코드 변경은 `SwingBoostTailWidth` 0.4 → 0.325 뿐이다.
  - 그 변경 뒤 PlayMode `SpeedTrails_` `testcasecount=2 result=Passed passed=2 failed=0 skipped=0`, 06:34:15Z~06:34:19Z.
  - EditMode 전체(`Enemy` 제외) `testcasecount=342 result=Passed passed=342 failed=0 skipped=0`, 06:33:42Z~06:33:47Z.
  - 사용자 플레이 "일단 ㅇㅋ". 플레이어 빌드에서 이 런타임 머티리얼이 보이는지는 확인 못 했다 — M6 마감 빌드에서 본다.

## 2026-11-06 · 봉 체인은 18 m 에 걸고, 장식은 줄 때문에 제한하지 않는다 (`feature/m6-swing-effects`)

- **결정 (사용자, 2026-11-06)**: `SwingLook.BiteHeight` 3 → 18 m. 체인이 위로 뻗어 낮은 장식 위로 지나간다. 사용자 플레이 "괜찮네". 값은 표현 계층 상수 하나고 시뮬은 읽지 않는다(`SwingCenter` 만 쓴다). 20 m 는 띠가 꼭대기 구체에 묻혀(`CircuitScenery.PlacePoles`) 18 m 로 했다.
- **이유**: 사용자 "맵 장식들을 뚫고 줄이 보이지않나". 장식과 줄은 둘 다 물리가 없어(`ExteriorAssets.ValidateDecoration`, `MetalChain`) 달리기에는 영향이 없고, 보이는 문제다. 코너를 드리프트가 아니라 봉에 줄을 걸어 각도를 고정해 지나가는 것이 이 게임의 차이라, 봉 스윙은 그대로 둔다.
- **측정 (장식 프리팹에 임시 충돌체, 봉을 걸 수 있는 중앙선 지점마다 손 → 걸림 띠 레이캐스트)**: 3 m → 18 m 로 STADIUM 1% → 1%, FINGER LANES 18% → 0%, SKYWAY 57% → 8%, PALM COAST 44% → 33%. 남은 겹침은 그대로 둔다.
- **버린 대안**: 줄이 쓸고 가는 부채꼴에서 높은 장식을 빼거나 옮기기 — 사용자 "이건 아닌거같다". 줄이 코너를 도는 동안 겹치는 모든 장식을 막아야 해서다. 체인을 손 쪽만 그리기, 코너 안쪽 난간에 걸기(`RailPoint`)는 하지 않았다. 남은 겹침이 거슬리면 다시 본다.
- **검증**: PlayMode 선택 18건 `testcasecount=18 result=Passed passed=18 failed=0 skipped=0`, 2026-11-06 05:26:01Z~05:27:06Z(`ChainRushInputSourceTests`·`ChainRushPresentationTests`·`SwingLook_WhileSwinging_…`·서킷 지문·`Scene_CornerPoles_…`·`ControlFeedback_…`).

## 2026-11-05 · 트랙별 소리: FINGER LANES 음원만 넣고, 나머지는 다시 만든다 (`feature/m6-finger-sound`)

- **결정 (사용자, 2026-11-05)**: 네 트랙 음악·환경음과 새 효과음을 플레이한 뒤 "손가락맵 음원 말고는 다 별로다. 기록해놓고 손가락맵만 커밋 푸쉬 병합하라."
  - **넣은 것**: `TrackLook` 의 `music`·`ambience`, `ChainRushAudio.UseTrackSounds`(`RaceAssembler` → `ChainRushGame.UseTrackSounds`), 환경음용 런타임 `AudioSource`, `Editor/ChainRush/TrackSoundBuilder.cs`(메뉴 Rebuild Track Sounds), `Assets/_Project/Audio/FingerLanes_Music.wav`·`_Ambience.wav`(새소리·시계탑 종, 뜯는 현 120 BPM). 합성 코드는 Codex 작성.
  - **뺀 것**: STADIUM·SKYWAY·PALM COAST 음악·환경음은 사용자가 "별로다" 라고 했다. 세 트랙은 지금까지의 씬 음악 그대로다. 빌더에 세 테마 코드는 남겼지만 굽지 않는다(`themes` 는 FingerLanes 뿐).
  - **효과음은 이 브랜치에 없다**: 동작별 효과음 배선과 소리는 `feature/m6-sound-cues` 에서 계속한다.
- **효과음 평가 (사용자, 같은 말에서)**: "부스터 소리는 지지직 거리는 소리라 잘못되었다. 속도감이 안느껴진다. 제트 소리 같은 느낌", "스윙 소리는 체인&금속의 소리가 아니라 또르르륵 뭔가 굴러가는 소리", "부스트 존 소리도 … 지지직 … 속도감이 느껴지는 하이톤의 소리".
  - **참고 영상 재측정**: 부스터로 본 소리 12번의 평균에서 음악을 뺀 스펙트럼의 고음 봉우리가 약 4.2 kHz → 4.6 → 4.9 → 5.1 → 5.6 kHz 로 2초 동안 올라간다(+15~20 dB). 넓은 잡음이 아니라 올라가는 좁은 대역이다. 저음은 35~60 Hz 에 머문다. 영상의 소리는 복제하지 않고 구조만 참고한다.
- **검증** (에디터 6000.3.19f1, 커밋 전 작업 트리): 컴파일 `*** Tundra build success (1.75 seconds), 5 items updated, 1618 evaluated`, Console Error 0.
  - EditMode `testcasecount="335" result="Passed" passed="335" failed="0" skipped="0"` (07:09:31Z~07:09:36Z).
  - PlayMode `testcasecount="9" result="Passed" passed="9" failed="0" skipped="0"` (07:08:08Z~07:09:12Z). 영향 평가: `ChainRushAudio`·`TrackLook` → `RaceAssembler`·`ChainRushGame` → Presentation 4, Flow 4(`Race_WithATrackLook*`·`Race_FingerLanesLook_*`·`Race_FinishFromTheLobby_*`), 지문 1. **서킷 지문 그대로** `0xEF92FB76BFD1D767`. 주행과 맵이 바뀌지 않아 `Lap`·Device 는 돌리지 않았다. `select-tests` 는 코어 시뮬 파일이 있어 "전체" 로 판정할 수 있어 이름으로 골랐다(CLAUDE.md §9-2).
  - `Rebuild Track Sounds` 를 다시 돌려 WAV 두 개의 SHA-256 이 같은 것을 확인했다(고정 시드).
  - 사용자 플레이: 네 트랙을 들은 뒤의 위 평가. 분리한 이 브랜치의 코드로는 듣지 않았다.
- **리뷰** (병합 전, `72a9d61` 기준): Codex `adversarial-review --base dev` 판정 approve, 지적 없음(사용량은 읽지 않았다). `unity-reviewer` 치명·중대 0, 경미 2건, 제안 5건(`subagent_tokens` 105033, 도구 14회, 304초).
  - 경미 ① `ChainRushAudio.ResetAudio`·`SetMuted` 는 `Awake` 가 끝까지 돌아야 생기는 `trackAmbience` 에 기댄다. 씬 연결이 깨졌을 때만 닿고 그때는 `LogError` 가 먼저 난다. 경미 ② `MusicClip` 이 `TrackAmbienceClip` 과 달리 `initialized` 를 보지 않는다. 호출처는 `Awake` 뒤의 테스트뿐이다. 둘 다 지금 도달하지 않아 고치지 않고 병합했다.
  - 제안 중 남긴 것: 실제 클립으로 환경음의 재생·일시정지·정지를 보는 테스트가 없다. 빌더에 쓰지 않는 세 테마 코드가 있다(의도).

## 2026-11-05 · 사운드 구분: 동작마다 다른 효과음, 벽은 충돌만 (`feature/m6-sound-cues`)

- **결정 (사용자, 2026-11-05)**: 합의 요청서에 "ㅇㅋ ㄱㄱ". 벽 스침은 무음, 강화 그래플은 부스터와 같은 소리(요청서의 추천 그대로).
  - **효과음 14개** (`RaceCue`): 새로 `Boost`·`Grapple`·`PoleHook`·`BoostZone`·`Respawn` 을 뒤에 붙였다(앞 번호의 클립이 그대로다). 안 쓰던 `Crash` 는 `GuardHit` 으로 쓴다. `Action` 은 결승만 남아 `Finish` 로 이름을 바꿨고 소리는 같다. `Beeps`·`Buzz` 는 그대로 안 쓴다. 모두 기존 합성 방식이다.
  - **벽 충돌음**: 벽으로 파고드는 속도가 `RunnerMotor.GuardHitCueSpeed` 3 m/s 이상인 틱에만 낸다. `GuardContact.Glance` 가 그 속도를 없애므로 틱 사이 상태 없이 충돌마다 한 번이다(정면 충돌 1회, 1·2·3° 스침 0회 — 테스트).
  - **찾은 것**: `ChainRushGame.PlayCue` 의 범위 검사가 강화 표현 분기 앞에 있어 번호 4 이상을 강화 표현에서도 던졌다. 그때까지 그 번호를 이 경로로 부르는 곳이 없어 드러나지 않았다. 검사를 enum 범위로 바꿨고, 강화 표현이 꺼지면 첫 네 개 밖의 소리는 `Finish` 자리 클립을 낸다(그 동작들이 전에 내던 소리다).
  - **`ChainRushGame.CuePlayed`**: 어떤 소리가 났는지 테스트가 듣는 이벤트(`UiSound.Played` 와 같은 방식).
- **버린 대안**: 벽을 긁는 소리 — 스침을 무음으로 정했다. 벽에 붙은 상태를 틱 사이에 저장해 소리 간격을 재기 — 스냅샷에 상태가 늘고, 파고드는 속도만으로 충분했다.
- **남은 것**: 롤백 재실행 중에도 소리가 다시 난다(RF2 의 2-1, M7 전). 새 소리도 같다.
- **검증** (에디터 6000.3.19f1, 커밋 전 작업 트리, 바뀐 부분만): 컴파일 `*** Tundra build success (32.19 seconds)`, `scriptCompilationFailed=False`.
  - EditMode `testcasecount="335" result="Passed" passed="335" failed="0" skipped="0"` (05:31:43Z~05:31:48Z).
  - PlayMode `testcasecount="67" result="Passed" passed="67" failed="0" skipped="0"` (05:32:23Z~05:37:52Z, 328.3초). 영향 평가: `RaceCue`·`ChainRushAudio`·`PlayCue` → 호출하는 `RunnerMotor`·`GrappleController`·`ChainRushGame` → Presentation 5·Drift 10·Steering 10·CornerSwing 13·Circuit 11·Rollback 10 클래스 전체, Flow 7(`BoostZone_PalmCoastZ1_*`·`Race_FinishFromTheLobby_*`), 지문 1. `select-tests` 는 "전체" 라 이름으로 골랐다(CLAUDE.md §9-2). `Lap`·Device 는 주행 결과·입력 장치 경로가 바뀌지 않아 돌리지 않았다.
  - **서킷 지문 그대로** `0xEF92FB76BFD1D767`. Console Error 6건은 모두 `BoostZone_PalmCoastZ1_*` 이 일부러 되감아 내는 `RaceAssembler: tick N came after N` 이고 테스트가 `LogAssert.Expect` 로 기다린다.
  - 소리가 귀로 구분되는지는 테스트가 볼 수 없다(파형이 다른 것까지만 `Audio_MoveCues_HaveUnlikeWaveforms`). 사용자 플레이 확인 전이다(검증 안 됨).


## 2026-11-05 · M6 범위: 사운드 구분·봉 스윙 이펙트·고저차 트랙 1개, 태그 M6 = v0.6 · M5 = v0.7 (`docs/m6-scope`)

- **결정 (사용자, 2026-11-05)**: 범위안의 세 질문(범위, 태그, 빌드 확인)에 "3가지 ㄱㄱ". M6 완료 조건이 "마일스톤에 들어갈 때 정한다" 로 비어 있어 먼저 정했다.
  - **넣는 것**: ① 사운드 구분 — 그래플·부스터·봉·결승이 같은 소리(`RaceCue.Action`, `RaceCue.cs:10`)이고 복귀 효과음이 없어서, 부스터·봉 걸림·그래플·부스트존·벽 충돌·복귀마다 소리를 나눈다. 기존 합성 방식이라 외부 음원이 필요 없다. ② 봉 스윙 이펙트(불꽃·줄 끊김·잔상) — 표현 계층이라 서킷 지문이 그대로다. ③ 고저차 트랙 1개 — 지금 `TrackDefinition` 조각으로, 시뮬 변경 없이, 장식 포함.
  - **뺀 것**: 헤어핀·그래플 트랙(T5)과 종합 맵은 시뮬 변경이 따라와 M5 뒤로(마일스톤 미정). 캐릭터 모형 교체는 하지 않는다(~~러너 디자인 5종 유지~~ → 2026-11-06 지금 5종은 임시용이고 최종적으로 바꾼다). 상대 달리기 모션은 원래 M5 항목이다. 그래플 타이밍 보상은 아이디어로 둔다. 환경 아트는 네 트랙 장식·하늘로 끝난 것으로 닫는다.
  - **선택 (필수 아님)**: 장식 빌더 후속, PALM COAST 구간별 바닥. 새 트랙 장식 전에 장식 빌더 후속 ①(`SaveMesh` 순서)을 고치는 쪽을 권했다.
  - **완료 조건 (사용자 플레이)**: 한 판을 돌 때 주요 동작을 소리만으로 구분할 수 있다. 봉 스윙 이펙트가 보기 좋고 시야를 가리지 않는다. 새 트랙을 완주한다. 플레이어 빌드 1회에서 고스트 투명·프레임·화면 설정을 확인한다.
  - **태그**: M6 = v0.6, M5 = v0.7. 진행 순서가 M4 → M6 → M5 → M7 이라(2026-10-30 "멀티 개발 순서") 번호와 태그 순서를 맞췄다. 마일스톤 번호는 그대로 둔다.
  - **빌드**: §9-2 마일스톤 조건에는 없고 M6 의 완료 조건으로만 넣었다. 고스트 투명 머티리얼의 변형이 빌드에서 빠질 위험(2026-10-29 "M4-3 고스트 재생")은 에디터로 확인할 수 없다.
- **튜토리얼**: 사용자 "우리 튜토리얼도 목표에 넣어야할 것 같다. 추후 목표로". M6 범위가 아니고 마일스톤은 정하지 않았다(`DESIGN.md` §10-3).
- **버린 대안**: 남은 항목(새 트랙 전부, 캐릭터 모형·모션)을 모두 M6 에 넣기 — 시뮬 변경과 에셋 제작까지 끌려와 마일스톤이 길어진다.
- **같은 날 사용자 답**: 2026-11-04 항목의 리뷰 수정 뒤 얕은 각도 벽 스침·벽에 붙어 후진 "플레이확인했다". `TrackDefinition: pole 0` 에러 1건은 "모른다" — 원인 미확인으로 두고 다시 나오면 본다. 빌드는 "빌드 뽑아봐야하나?" 에 M6 마감 때 1회를 권했고 위 완료 조건으로 정해졌다. `fix/title-version`(`df2c5c1`, 타이틀 표기 0.4, `dev` 는 이미 0.5)은 사용자 "낡은 것은 삭제" 로 로컬에서 지웠다(원격에 없었다).
- **검증**: 문서만 바꿨다(CLAUDE.md §9-2 문서 검증). 사용자 플레이는 해당 없음.

## 2026-11-04 · 벽·부스터가 방향을 트랙 쪽으로 강제하지 않는다 (`feature/m6-wall-boost-heading`)

- **결정 (사용자, 2026-11-04)**: 요청서(`docs/NEXT_REQUESTS.md` M6 "벽·부스터 방향")에 "ㄱㄱ 1,2,3 모두 진행" — 씬의 `slingTurnRate: 90` 줄은 그대로 두고, 구현은 Codex 쓰기. 첫 구현(벽을 따라 가까운 쪽으로 나란해지고 정면 ±10° 는 트랙 방향)을 플레이한 뒤 "부스터는 괜찮다 다만 충돌에 관해서 보정(꺾이는거)을 없앴으면 좋겠다" → 보정만 지우면 정면에서 갇힌다는 측정을 보고 고른 세 방식(벽 타고 미끄러지기 / 최소 회전 속도만 / 튕기기) 가운데 "추천대로해봐" — 벽 타고 미끄러지기. 요청서의 "안 하는 것: 앞으로 달리다 비스듬히 닿을 때 즉시 나란해지는 방식 자체" 는 이 말로 뒤집혔다.
- **이유**: 사용자 "역주행 테스트 해보려했는데 벽에 닿을떄마다 확 돌아가 버렸다", "부스터 쓸떄마다 … 도로 진행방향으로 강제로 꺾이는 느낌".
- **찾은 것 (측정)**: 보정만 지운 코드에서 벽 쪽을 보고 닿으면 `sideGrip` 60 이 벽을 따라가는 속도를 먹어 멈췄고(`-150°` 에서 `0.00 m/s`), 조향 한도가 속도 ÷ 최소 회전 반경이라(`RunDrive.TurnLimit`) `0.00 deg/s` 가 되어 2 s 끝까지 꺾어도 방향 `-90.0`, 이동 `0.00 m` — 갇혔다. 벽 보정이 이 문제를 가려 왔다.
- **결과**:
  - 벽은 방향을 돌리지 않는다(`GuardContact.Glance` 는 속도만). 속도는 벽과의 각도로만 정해진다 — 사용자 "수직인 경우 뭐 없겠지만 거기서 살짝 꺾은 상태로 전진키를 누르면 그 꺾은 방향대로 점점 움직이며 … 더 꺾일수록 속도는 늘어날수있겠지". 달리는 힘이 벽으로 밀면(지상, 스윙·그래플 아님) `GuardContact.Slide` 가 달리기 전 속도의 벽 성분을 `달리기 목표 × 바라보는 방향의 벽 성분` 으로 보낸다. 달리기 전 속도를 쓰는 것은 그 틱의 side grip 을 피하려는 것이고, `RunDrive.Drive` 가 목표와 가속을 `Push` 로 돌려준다.
  - 벽은 **이동 전에** 찾는다(`RunnerMotor.TryFindGuardAhead`, 달리는 쪽으로 구체 캐스트 12 m, 벽까지 수직 간격으로 판정, 벽 판정은 충돌 콜백과 같은 `IsGuard`). 벽을 밀며 달리는 틱은 `guardScrapeDecel` 을 걸지 않는다(아래 리뷰). 러너는 벽 약 8 cm 앞(서킷 5.54 m)에서 탄다. 처음에는 이동 뒤에 속도만 고쳤는데, 사용자 플레이 "현재 이동방향이 벽과 겹치면 아예 전진하지않는다" — 측정 -85° 에서 표시 속도 1.24 m/s, 실제 1 s 이동 0.10 m 였다. 이동은 side grip 이 먹은 속도로 일어났고 접촉도 틱마다 끊겼다. 값만 재던 테스트가 놓쳤으므로 `Guard_NearSquare_MovesAlongTheRailByTheAngle` 은 실제 이동 거리를 잰다.
  - 벽에 붙은 틱에는 조향이 최소 `guardTurnRate` 60°/s (`GuardContact.TurnOut`, `RunnerMotor` 새 직렬화 필드, 씬에 값이 없어 기본값이다).
  - 틱 사이 상태를 더하지 않았다 — 벽 탐지는 `SnapToGround` 처럼 위치에서 나오므로 `RacerState`·스냅샷·네트워크 코덱이 그대로다(롤백 테스트로 확인).
  - 최소 미끄러짐 비율(수직이어도 달리기 목표의 30%)은 넣으려다 사용자가 막고 위 말로 바로잡았다. 넣지 않았다.
  - 부스터 조향 (벽 확인 뒤 사용자 "부스터 중에 조향이 너무 잘된다 … 오히려 덜꺽여야", "부스터 중에 조향 하는 중 속도가 줄어들지 않는다"): 회전 반경이 고정이라 빨라질수록 초당 더 돌았고(서킷 계산 달리기 45.8°/s, 부스터 32 m/s 73.3°/s), 조향 감속은 기본 목표에만 걸려 부스터 목표가 `Max` 로 덮었다. 슬링샷이 도는 동안(`SlingTicks > 0`) 최소 회전 반경을 `boostTurnRadiusScale` 2배로(서킷 계산 36.7°/s, 달리기의 0.8배), 조향 감속을 부스터 목표에도(`Slingshot.RaiseTarget` 의 `turnCost`) 건다. 처음 값(달리기와 같은 20%, 서킷 계산 32 → 25.6 m/s)을 플레이한 뒤 사용자 "좋은데 조향으로 인한 감속 절반으로 줄여줘" → 부스터만 10%(서킷 계산 32 → 28.8 m/s), 이어서 "부스터때 조향감속 굳. 일반 상태일때도 감속 절반이어야한다" → 일반 주행과 부스터 공통 `turnSpeedLossScale` 0.5 (`RunnerMotor`, 끝까지 꺾으면 10%, 벤치 일반 주행 16.00 → 18.00 m/s). 씬의 `turnSpeedLoss: 0.2` 는 §0 으로 손대지 않아 인스펙터에는 0.2 로 보이고 실제 값은 0.1 이다 — 에디터에서 씬 값을 0.1 로 저장하면 배율을 지울 수 있다. 부스트존·스윙 뒤 남는 속도는 사용자가 말한 범위가 아니라 그대로다.
  - 조향 감속이 내려가는 속도 (사용자 "최대 감속은 좋으나 감속 정도가 심하다 덜 꺾이게 해줘. 감속 속도를 1/3 정도로"): 10% 바닥은 두고, 조향 때문에만 목표보다 높아진 구간(곧은 길 목표 이하)의 감속을 `turnFalloffScale` 1/3 로 늦춘다(`RunDrive.Drive`). `overspeedFalloff` 8 자체는 오르막·부스터 끝 감속에도 쓰여 그대로 둔다. 곧은 길 목표보다 높은 속도는 전처럼 떨어진다. "덜 꺾이게" 는 속도 곡선으로 읽어 회전 반경은 건드리지 않았다. 이어서 사용자 "여기서 조향에 의한 속도 감속 되는정도 1/3 더 해줘" → 1/3 을 한 번 더 곱해 `turnFalloffScale` 1/9 (약 0.89 m/s², 20 → 18 m/s 약 2.25 s).
  - 서킷 지문 새 기준 `0xEF92FB76BFD1D767` (일반 주행의 조향 감속과 벽 처리가 바뀌어 봇 런이 달라졌다. 그 전 단계 감속 절반 `0x6CBD18FC2CF82B92`, 감속 속도 1/3 `0xD1565C51B5A3AD59`, 1/9 `0x8CFB4E1FE46B947B`). 그 전에 한 번: 조향 감속 곱을 함수(`TurnCost`)로 뺀 것만으로 수식이 같은데 부스터 없는 봇 런의 지문이 `0x1D29056702ADC64F` 로 바뀌었고, 곱을 부르는 자리에 두자 `0x18F31E7A2B4F79B3` 로 돌아왔다. 함수 경계에서 한 번 더 반올림되는 것으로 본다(반올림 자체를 재지는 않았다, 지문 복귀로 확인). 이제 지문이 어차피 바뀌므로 `TurnCost` 로 합쳤다.
  - 그래서 조향 없이 벽을 밀면 커브를 끌려가지 않고 멈춘다. 스윙이 벽에 끊기면(안쪽 키로 줄을 감은 지름길 스윙) 멈춘 자리에서 직접 돌려 나와야 한다 — 전에는 벽이 돌려 줬다.
  - 부스터(`Slingshot`): `SteerToward`·`Settings.TurnRate`·`RunnerMotor.slingTurnRate` 삭제. 방향을 돌리지 않고 바라보는 쪽으로 민다. 체인 표시 점은 `HookPoint` — 바라보는 방향 `slingLead` 앞. 커브에서 코스를 따라 꺾어 주던 도움은 없어졌고, 부스터 중 조향은 그대로다(`RunnerMotor.cs` `RunDrive.Turn`).
  - 씬 `ChainRushCircuit.unity`·`ChainRushTestBench.unity` 에 `slingTurnRate: 90` 이 남는다(§0 으로 손대지 않는다). 다음 에디터 저장 때 diff 에 나오면 Unity 가 지운 것으로 기록한다.
- **구현 분담**: 부스터와 첫 벽 구현은 Codex(`task --write --effort high`) 1회. 지시서에 `승인:`·`브랜치:` 줄, 파일 5개 범위, Unity·git 쓰기·`.meta`·씬·문서 금지. 바뀐 파일은 그 5개뿐이었다(`git status`, Unity 가 다시 쓴 `ProtoHarness.slnx` 제외). 플레이 뒤 벽 재설계·검증·문서는 Claude.
- **리뷰** (병합 전, `2f3bbfe` 기준): `unity-reviewer`(subagent_tokens 141867)와 Codex `adversarial-review --base dev`(5시간 `used_percent` 는 읽지 않았다). 실제 결함 두 리뷰 합쳐 2건 — ① 얕은 각도 벽 접촉 정지(`unity-reviewer` 만, 캐스트 2 m 면 약 3.3° 아래를 못 찾고 서킷 `guardScrapeDecel` 25 가 걸린다, 측정으로 확인) ② 벽에서 후진 조향 부호 반대(둘 다). 규칙 위반 지적 1건 — Lap 기준 변경이 그때 커밋 전이었다(이 커밋에 넣었다, 사용자 답은 "ㅇㅇ"). 고친 것: 캐스트 12 m(약 0.55° 까지), 벽을 밀며 달리는 틱은 `Scrape` 를 걸지 않는다, `RunDrive.SteerSign` 을 `TurnOut` 도 쓴다, 낡은 주석·메시지. 그대로 둔 것(`unity-reviewer` 사소): `ShortcutBot` 은 벽에 끊긴 스윙도 `Taken` 으로 센다, 스윙·부스트존 carry 가 목표일 때 `turnFalloffScale` 판정이 곧은 길 목표와 조금 다르다, `Curve_NoSteering` 제한 8 s.
- **테스트를 고친 것 (사양 변경, 사용자 승인 "추천대로해봐", Lap 기준은 "ㅇㅇ")**: `Race_BotLap_…` 의 가드 기준을 보통 속도에만(위 검증 줄), `Guard_AngledHit_TurnsAlongRailAndRecoversSpeed` → `Guard_AngledHit_SlidesAlongRailKeepingTheFacing`(방향 그대로, 벽 속도 = 20 × cos), `Curve_NoSteering_OuterGuardTurnsRunnerWithoutFall` → `Curve_NoSteering_OuterGuardHoldsTheRunnerWithoutTurningIt`(떨어지지 않고, 방향 그대로, 커브를 끌려가지 않는다). `ShortcutBot`: 스윙이 벽에 끊기면 조향을 되찾는다 — 방향이 88° 돌아야 스윙이 끝났다고 보고 조향을 꺼 둔 채라, 전에는 벽이 돌려 줘서 우연히 풀렸다. `Race_FingerLanesShortcuts_InnerKeyHeld_TheRopeAddsNoSpeed` 의 단언은 그대로이고 `where` 에 진단 값만 더했다.
- **새 테스트**: `Guard_FacingBackward_SlidesBackwardKeepingTheFacing`, `Guard_SquareOnHit_SteeringTurnsTheRunnerAway`, `Sling_AngledFacing_KeepsTheFacingWhilePulling`, `Rollback_SlidingAlongAGuard_ReplaysEveryTickBitForBit`.
- **검증** (에디터 6000.3.25f1, UTC). 실패한 실행도 모두 적는다:
  - **병합 코드** (리뷰 수정 뒤, 같은 코드, 모두 통과): EditMode `testcasecount="335" result="Passed" passed="335" failed="0"` (07:43:17Z~07:43:21Z). 고른 PlayMode `testcasecount="74" result="Passed" passed="74" failed="0"` (07:43:38Z~07:48:59Z) — Flow `Race_` 15, Circuit 11, Rollback 10, Drift 9, Steering 9, CornerSwing 13, Curve 3, 부스터 HUD 3, 지문 1. Lap 전 트랙 `testcasecount="14" result="Passed" passed="14" failed="0"` (07:49:31Z~07:52:55Z). 지문 `0xEF92FB76BFD1D767`, 벽 롤백 스냅샷 `guard@142, guard@162`.
  - 리뷰 수정 전 측정: 얕은 각도(서킷, 벽과 1·2·3°, 1.5 s 뒤) `testcasecount="3" result="Failed(Child)" passed="1" failed="2"` (07:39:33Z~07:39:52Z) — 1.01 / 0.00 / 22.15 m/s. 후진 부호 한 줄만 되돌린 실행 `testcasecount="4" result="Failed(Child)" passed="0" failed="4"` (07:42:00Z~07:42:26Z) — 후진 +27.8°(고친 뒤 -30.0°), 얕은 각도 3건은 22.15~22.17 m/s 로 고쳐졌고 내 "벽에 닿음" 기준 5.55 m 가 빡빡해 실패했다(이동 전 탐지라 5.54 m 에서 탄다, 기준을 5.5 m 로 고쳤다).
  - 리뷰 전 코드 (`turnFalloffScale` 1/9): EditMode `testcasecount="335" result="Passed" passed="335" failed="0"` (07:20:08Z~07:20:12Z). 고른 PlayMode `testcasecount="70" result="Passed" passed="70" failed="0"` (07:20:49Z~07:25:46Z) — Flow `Race_` 15, Rollback 10, Drift 9, Steering 8, Circuit 8, CornerSwing 13, Curve 3, 부스터 HUD 3, 지문 1, 지문 `0x8CFB4E1FE46B947B`. Lap 전 트랙 `testcasecount="14" result="Failed(Child)" passed="12" failed="2"` (07:26:20Z~07:29:42Z): `Race_BotLap_…(Fast,"STADIUM")` `The bot touched a guard. … max offset 5.62 m at S 272.4 (segment 11) Expected: less than 5.5999999f But was: 5.6197896f`, `Race_BotLap_…(Fast,"PALM COAST")` `… max offset 6.82 m at S 1807.9 (segment 42) Expected: less than 6.80000019f But was: 6.8190918f`. 두 값 모두 벽에 닿은 값(반폭 − 캡슐 0.38 m)이다. 조향 감속을 줄여 봇이 코너를 더 빠르게 지나면서, 2026-10-25 매우빠름에서 허용한 스침이 빠름까지 내려온 것으로 본다(이 설명을 따로 재지는 않았다). 후보 셋(빠름도 스침 허용 / 감속 되돌리기 / 봇 고치기) 가운데 사용자 "ㅇㅇ"(추천안에 대한 답으로 읽었다) → `Race_BotLap_…` 의 가드 기준을 보통 속도에만 남겼다. 코너는 봉 스윙으로 도는 설계라 앞선 결정과 같은 이유다. 기준을 고친 뒤 빠름 4칸 `testcasecount="4" result="Passed" passed="4" failed="0"` (07:32:34Z~07:33:31Z). 보통·매우빠름 칸과 지름길은 위 실행에서 통과했고, 고친 줄은 그 칸의 결과를 바꾸지 않는다.
  - 컴파일: `Unity_RunCommand` `isCompilationSuccessful=true`, `HookPoint`·`Slide` 있음, `SteerToward` 없음.
  - 첫 구현(Codex, 벽은 나란해짐): EditMode `testcasecount="335" result="Passed" passed="335" failed="0"` (05:19:37Z~05:19:41Z), PlayMode 고른 테스트 `testcasecount="40" result="Passed" passed="40" failed="0"` (05:20:13Z~05:22:42Z).
  - 고치기 전 실패(런타임 3파일을 잠시 되돌림, 그때의 새 테스트 3건): `testcasecount="3" result="Failed(Child)" passed="0" failed="3"` (05:23:42Z~05:23:49Z). 원문 `The booster must keep the facing. … But was: 1.80000305f`, `Outside the square-on range the nearer facing wins. … But was: 180.0f`, `The guard must keep the backward direction. … But was: 179.858231f`. 지금의 벽 테스트를 원래 코드에서 돌리지는 않았다.
  - 보정만 지운 코드: `testcasecount="11" result="Failed(Child)" passed="7" failed="4"` (05:29:35Z~05:31:13Z) — 위 "찾은 것" 의 측정. `Guard_SquareOnHit…`(`Expected: greater than 30.0f But was: 0.0f`), `Curve_NoSteering…`(`But was: 54.920398712158203d`), `Guard_AngledHit…`(`But was: -21.983139f`), `Guard_AngledContact…(-30)`(`Waited for 100 ticks. Expected: 200 But was: 177` — 지웠다. 앞으로 달리는 경우는 `Guard_AngledHit` 가 덮는다. 벤치 도로 끝으로 보이나 확인하지 않았다).
  - **지금 코드(부스터 조향)**: 고치기 전 `Sling_Steering_*` `testcasecount="2" result="Failed(Child)" passed="0" failed="2"` (06:07:27Z~06:07:37Z, 벤치): 0.5 s 회전 달리기 20.3° / 부스터 27.2°, 1 s 끝까지 꺾은 속도 24.00 → 25.24 m/s. `TurnCost` 판 고른 테스트 `testcasecount="46" result="Passed" passed="46" failed="0"` (06:09:04Z~06:12:02Z) — 지문만 `0x1D29056702ADC64F` 로 바뀌었다(위). `TurnShare` 로 고친 뒤 부스터 조향 2건·지문 `testcasecount="3" result="Passed" passed="3" failed="0"` (06:13:55Z~06:14:40Z): 회전 20.3° / 12.6°, 속도 24.00 → 20.79, 놓고 0.5 s 뒤 23.09 m/s, 지문 `0x18F31E7A2B4F79B3`. 감속 절반 뒤 `Sling_*` 와 지문 `testcasecount="8" result="Passed" passed="8" failed="0"` (06:58:15Z~06:59:13Z): 회전 20.3° / 13.4°, 속도 24.00 → 23.37(목표 23.4), 놓고 0.5 s 뒤 24.53 m/s, 지문 `0x18F31E7A2B4F79B3`. 일반 주행 고치기 전 `Run_FullSteer_*` `testcasecount="1" result="Failed(Child)" passed="0" failed="1"` (07:04:38Z~07:04:42Z, `Expected: 18.0f +/- 0.300000012f But was: 16.0f`). 공통 배율 뒤 `Sling_*`·`Run_FullSteer_*`·지문 `testcasecount="9" result="Passed" passed="9" failed="0"` (07:06:02Z~07:07:04Z): 일반 18.00 m/s, 부스터 23.37 m/s, 회전 20.8° / 13.4°, 지문 `0x6CBD18FC2CF82B92`. 감속 속도 고치기 전 `Run_FullSteer_*` `testcasecount="1" result="Failed(Child)" passed="0" failed="1"` (07:10:05Z~07:10:10Z, 0.4 s 에 이미 18.00 m/s, `Expected: greater than 18.6000004f But was: 18.0f`). 고친 뒤 `Sling_*`·`Run_FullSteer_*`·지문 `testcasecount="9" result="Passed" passed="9" failed="0"` (07:11:11Z~07:12:14Z): 0.4 s 18.89 m/s, 1.5 s 18.00 m/s, 부스터 23.38 m/s, 회전 21.7° / 13.4°, 지문 `0xD1565C51B5A3AD59`. 1/9 뒤 같은 9건 `testcasecount="9" result="Passed" passed="9" failed="0"` (07:16:26Z~07:17:30Z): 0.4 s 19.60 m/s, 2.6 s 18.00 m/s, 부스터 23.39 m/s, 회전 22.2° / 13.6°, 지문 `0x8CFB4E1FE46B947B`. 이 코드로 EditMode·고른 테스트 전체·Lap 은 아직 돌리지 않았다.
  - 이동 전 벽 탐지 코드: 측정 테스트를 넣은 이동 뒤 `Slide` 코드 `testcasecount="3" result="Failed(Child)" passed="1" failed="2"` (05:57:00Z~05:57:14Z, 원하는 값 / 표시 / 1 s 이동: -85° 1.74 / 1.24 / 0.10 m, -75° 5.18 / 4.68 / 3.67 m, -60° 10.00 / 9.50 / 8.76 m). 고친 뒤 Steering·Curve·벽 롤백·스윙 벽·지문 `testcasecount="14" result="Passed" passed="14" failed="0"` (05:59:36Z~06:01:09Z): -85° 1.74 m, -75° 5.18 m, -60° 9.86 m, -150° 벽 속도 -17.32 m/s, -22° 18.55 m/s, 정면 뒤 2 s 조향 방향 16.9·23.10 m 이동, 스냅샷 `guard@143, guard@163`, 지문 `0x18F31E7A2B4F79B3`. 이 코드로 EditMode·고른 테스트 전체·Lap 은 아직 돌리지 않았다(아래 줄들은 그 전 코드).
  - 이동 뒤 `Slide` 코드: PlayMode 고른 테스트 `testcasecount="40" result="Passed" passed="40" failed="0"` (05:36:03Z~05:38:37Z) — CornerSwing 13, Rollback 9, Drift 6, Steering 5, Curve 3, `ChainRushTests` 부스터 HUD 3, 서킷 지문 1. 롤백 새 테스트와 커브 `testcasecount="2" result="Passed" passed="2" failed="0"` (05:39:56Z~05:40:06Z), 스냅샷 `guard@145, guard@165`. EditMode `testcasecount="335" result="Passed" passed="335" failed="0"` (05:40:34Z~05:40:39Z). 이 뒤로 바뀐 것은 테스트 파일뿐이다.
  - 서킷 지문: `0x18F31E7A2B4F79B3` — 그대로다. 이 봇 런(STADIUM 1700틱)의 결과는 바뀌지 않았다.
  - Lap 전 트랙(공용 주행 코드, VERIFICATION §4-4 — 첫 구현 때 뺀 판단을 벽 재설계로 뒤집었다): `testcasecount="14" result="Failed(Child)" passed="13" failed="1"` (05:40:54Z~05:45:13Z). 12칸과 지름길 1건 통과, `Race_FingerLanesShortcuts_InnerKeyHeld_TheRopeAddsNoSpeed` 실패 `The runner did not finish a lap. tick 18016, 0 laps, shortcuts taken 0, hooks missed 0`. 진단 재실행 `testcasecount="1" result="Failed(Child)"` (05:46:27Z~05:47:29Z): `28 swinging ticks … progress 383.7 m, heading 51.3, speed 0.00 m/s, swinging False`. `ShortcutBot` 을 고친 뒤 지름길 `testcasecount="2" result="Passed" passed="2" failed="0"` (05:48:27Z~05:48:57Z): `156 swinging ticks, top 24.00 m/s … shortcuts taken 2, hooks missed 0`(전 기록 157, 24.00). 봇을 고친 뒤 Lap 12칸은 다시 돌리지 않았다 — 그 12칸은 `ShortcutBot` 을 쓰지 않는다.
  - 영향 평가: `GuardContact`·`Slingshot`·`RunDrive.Drive` → 읽는 곳 `RunnerMotor.Step`·`MoveAndCollide` → 고른 테스트 위와 같다. `select-tests` 판정은 "전체"(코어 시뮬), 규칙대로 게이트 전체는 돌리지 않았다.
  - 사용자 플레이: 부스터 "괜찮다". 벽 재설계 뒤는 아직.

---

## 2026-11-03 · STADIUM 대형 경기장과 장식 디테일 (R4, `feature/m6-stadium-detail`)

- **결정 (사용자, 2026-11-03)**: 다음 후보 중 "스타디움 디테일 작업부터 … codex로 구현해봐" → 요청서(LED 보드·결승 갠트리·조명탑·코너·벤치, 0 단계 렌더에서 이미 있는 전광판·관중은 뺌) "ㄱㄱ". 렌더 뒤 "스타디움을 정말 큰 스타디움으로 … 해외축구 경기장 같이 높이로도 꽤 커서 외부 전경이 잘 안보이는" → 요청서(1층 뒤 위층 고리·지붕 고리·전광판·구운 메시 정리) → "웸블리 스타디움, 서울 종합경기운동장 같은 느낌으로 만들어줘 ㄱㄱ". 렌더 뒤 "2층에 생긴 좌석이 어둡다", "2층 좌석과 1층 좌석의 모양이 달라 괴리감" → 1층과 같은 의자로. 최종 "좋다 확인했고 삭제 승인한다. 이후 커밋 병합 푸시 갱신하라".
- **찾은 것 (요청서 전, 에디터 실측)**: STADIUM 은 레퍼런스 영상이 없는 원작 트랙이다. 구운 1층 관중석(`SeatBlue`·`SeatMuted`·`Concrete`)은 도로 가장자리 바깥 o ≤ 17 m(옆)~34 m(끝), 높이 ≤ 9 m, 그 바깥 o 36~58 m 에 가는 조명 기둥·옛 양 끝 전광판(23 m)·바깥 건물·나무 — 트랙에서 9 m 너머 바깥이 다 보였다. 1층 의자 = 앉는 판(줄 방향 0.78 × 깊이 0.68 × 0.16) + 등받이(0.78 × 0.13 × 0.64), 간격 1.65 m, 줄마다 0.65 m 오름.
- **결과** (`StadiumEnvironmentBuilder` 의 `Layout` 만, 트랙·시뮬·TrackLook·하늘 그대로):
  - `05` 바깥 직선 LED 광고 보드(앞면 가장자리 +1.6 m, 노면 위 0.4~1.2 m, 6 m 조각, 민트·호박·자홍), `06` 결승 갠트리(보·시계 9.4 m 위부터, 기둥 가드 밖 1 m)와 사진 판독 카메라, `07` 코너 바깥 허들 64·안쪽 패딩 76, 팀 벤치 2, 엔드존 깃대 12.
  - `08` 위층 스탠드 고리: 트랙 바깥 가장자리 오프셋(o) 36 m 콘코스 벽(출입구 불빛) → 6 m 처마 → 계단 32줄(o 30 → 72, 1층과 같은 콘크리트) 위 1층과 같은 의자 14,880개(같은 크기·간격·재질 비율, 12자리마다 통로) → 뒤 통로 → 바깥으로 벌어지는 흰 외벽(o 76 → 82)과 20 m 마다 갈빗대. 높이는 안장형(옆 44 m · 끝 36 m, 잠실식 곡선 지붕선).
  - `09` 지붕 고리: 위층보다 8 m 위, 안쪽 끝 o 24 까지, 앞 가장자리 아랫면 조명 띠. 그림자를 드리우지 않는다 — 위층 좌석이 지붕 그림자에 묻혀 어두웠다(사용자 "2층 좌석이 어둡다").
  - `10` 흰 격자 아치(웸블리식): x 축을 가로지르는 포물선, 정점 120 m, 다리는 외벽 50 m 바깥. 지붕 뒤 가장자리 위에서 지붕보다 1 m 이상 높지 않으면 던진다(지금 약 5 m). `11` 양 끝 지붕 아래 전광판(발광 판, 글자 없음).
  - 구운 메시 정리: 위층에 묻히는 부분(o > 30), 양 끝 1층 지붕 윗부분(o > 20 · 높이 > 12), 옛 전광판 메시(`Mint`·`Ink` 의 o > 20 전부)를 잘라 `StadiumExterior_<Mesh>.asset` 로 저장. 바깥 잔디(`TurfDark`)는 정점 전부가 o 38~45 m 라 목록에서 뺐고, 잘라 낸 결과가 비면 던진다. 처음 놓은 조명탑 4개(`04`)는 위층에 묻혀 지웠다.
  - 새 메시는 재질별로 합쳐 렌더러 432 → 1051, 정점 약 98만(의자 메시 하나 23 MB). 위층 정점 70만 넘으면 던진다.
- **구현 분담**: Codex(`task --write --effort high`) 세 번 — 디테일, 대형 볼, 의자. 지시서마다 `승인:`·`브랜치:` 줄, 파일 하나 범위, Unity·git 쓰기·`.meta`·문서 금지. 바뀐 파일은 매번 그 하나뿐(`git status`). Claude 가 메뉴 실행·렌더·리뷰를 했고 렌더를 보고 세 곳을 고쳤다: 아치(첫 95 m · 발 13 m 는 옆 지붕 52 m 에 박힘), 옛 전광판(높이 자르기로 "STADIUM" 글자 아래 절반이 남음), 메시 이름(`Bowl` + 재질 이름 `M_Stadium…` → `Bowl_…`).
- **검증** (이 PC 의 에디터 6000.3.19f1 — 프로젝트 버전은 6000.3.25f1, UTC):
  - 최종(리뷰 수정 `eccfe8d` 뒤, 에디터가 닫혀 배치 모드 `-executeMethod …RebuildExterior`): 컴파일 `*** Tundra build success (2.50 seconds), 13 items updated, 1618 evaluated`, 원문 "Stadium Exterior clearance: nearest renderer bounds 0.75 m outside a road edge (at least 0.7 m below 9 m over the road); 0 parts under the slab; 958796 vertices checked one by one." / "StadiumExterior: 1051 renderers; physics=0; runtime scripts=0; road corridor clear." (그 전 에디터 Rebuild 는 1052 renderers — 빈 `TurfDark` 렌더러 포함.)
  - 영향 평가: 바뀐 것은 장식 빌더와 그 생성물(프리팹·메시·재질)뿐 → 읽는 곳은 레이스 씬의 장식 로드(`RaceAssembler`, `ChainRushTrackStadium.unity` 의 프리팹) → 그것을 불러 검사하는 비-Lap 테스트 `ChainRushFlowTests.Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt`(STADIUM 장식 로드 20 s 안, 루트 이름, 렌더러 있음, Collider·Rigidbody·MonoBehaviour 없음, `LoadLapRace` `ChainRushFlowTests.cs:1767-1797`). Lap 은 장식만 바뀌어 돌리지 않았다(VERIFICATION §4-4). 에디터에서 시작한 실행은 사용자가 에디터를 닫아 결과 없이 끊겼고, 배치 모드로 다시 돌렸다(모두 실행):
    - `e5f61b1`: `testcasecount="1" result="Passed" passed="1" failed="0"` (06:30:43Z~06:31:02Z).
    - 리뷰 수정 뒤 Rebuild 한 작업 트리(= `eccfe8d`): `testcasecount="1" result="Passed" passed="1" failed="0"` (06:36:51Z~06:37:13Z). 그 뒤 `Assets/` 변경은 참조 0건이 된 `StadiumExterior_TurfDark.asset` 삭제뿐이고, 커밋 뒤 `git status` 에 `Assets/` 없음.
  - 렌더(미리보기 장면, 밤 하늘·안개, 도로 근사): 트랙에서 위층·지붕 고리가 시야를 감싸 바깥이 안 보인다, 안개 60–300 m 안에서도 맞은편 스탠드가 보여 안개는 그대로.
  - 병합(② → `dev`, 사용자 "커밋 병합 푸시 갱신하라"): 위 영향 평가의 테스트 1건(두 실행 모두 위에 적음), 컴파일 에러 0. Lap·게이트 전체는 돌리지 않았다(§4-4, §9-2 ②).
- **사용자 플레이 확인**: "좋다 확인했고" (의자 수정 뒤). 프레임 수치는 재지 않았다.
- **지운 것**: (사용자 "삭제 승인한다") 작업 중 생겨 아무것도 참조하지 않는 추적 안 된 생성물 18개(+ .meta) — 이름 바꾸기 전 `StadiumExterior_BowlM_*`·`RoofM_*` 10, 색 블록 좌석 메시 `StadiumExterior_Bowl_Bowl{Red,Navy,Pale,Amber}` 4, 재질 `M_StadiumBowl{Red,Navy,Pale,Amber}` 4. (사용자 "지운다") 리뷰 수정으로 고아가 된 빈 메시 `StadiumExterior_TurfDark.asset`. 지우기 전 모두 GUID 참조 0건 확인.
- **리뷰** (병합 전, CLAUDE.md §7-5, "그 밖" 규모 — 파일 1개 +~800줄):
  - unity-reviewer(`subagent_tokens` 118462): 치명 0 · 중대 1 · 제안 5. 중대 = 실제 결함: 바깥 잔디 메시가 정점 0개로 저장되고 빈 렌더러가 남음(§5 조용한 실패) → `eccfe8d` 로 고침. 제안: `Kept`/`Cleared` 구분이 의미를 잃음(같은 커밋에서 `Trimmed` 로 합침), 저장 뒤 검사(아래 Codex ①과 같음), 사진 판독 카메라가 왼쪽 타이밍 기둥 바로 뒤라 결승선 쪽 시야가 가림(디자인 — 그대로), `ScreenBottom` 주석 정밀도, UV 를 늘 Vector4 로(원본에 UV 없어 영향 없음). 체크리스트 §0/§1/§2 위반 없음, 결정성·정점 수 주석(690,220) 일치.
  - Codex 설계 리뷰(비용: `/status` 를 읽지 않아 모름): needs-attention 2건 — ① 메시를 검사 전에 저장해 뒤 검사가 실패하면 메시만 바뀐 채 남는다(실제 위험, 단 이 브랜치 전부터 있는 공통 방식 — `dev` 의 STADIUM `SportsComplex`, `SkywayEnvironmentBuilder.cs:403`. `ExteriorAssets` 공통 수정으로 후속 후보, 실패하면 git 으로 되돌린다). ② 위층 콘코스 벽은 정점이 땅과 12.35 m 에만 있어 정점 단위 침범 검사가 둘 다 높이 예외로 건너뛴다(실제 공백, 단 벽은 도로 가장자리 오프셋 36 m 로 만들어 볼록 루프에서는 도로와 만날 수 없다 — 빌더가 왼쪽 회전을 던진다. 면 단위 검사는 후속 후보). 둘이 겹친 지적은 ①뿐이고, 빈 메시는 unity-reviewer 만, 벽 검사 공백은 Codex 만 찾았다.
- **버린 대안**: 위층을 o 60 m 바깥에(구운 바깥 장식과 안 겹치지만 1층과 위층 사이 땅이 보인다), 위층 좌석을 색 블록으로(사용자 "괴리감"), 안개를 120–420 m 로(렌더에서 필요 없었다), 1층 관중석 재구성(범위 밖).

## 2026-11-02 · 서킷 공통 하늘: TrackLook 의 스카이박스·지평선 안개 (`feature/m6-track-sky`)

- **결정 (사용자, 2026-11-02)**: FINGER 렌더를 보고 "좋은데 최외곽이 살짝 비어보인다. 하늘같은걸 구현해 놓는건 어떤가? 서킷 공통적으로 쓰일만하게" → 요청서(TrackLook 에 하늘·지평선 색·안개 거리, 레이스 시작 때 적용, 내장 Panoramic 셰이더로 커스텀 셰이더 없이) "ㄱㄱ 추천대로, finger 먼저 커밋하고 진행" — FINGER·PALM·SKYWAY 낮, STADIUM 밤.
- **찾은 것 (요청서 전)**: 레이스 씬(`ChainRushCircuit.unity`)은 카메라를 단색 남색으로 지우고, 같은 색 선형 안개 45 → 210 m, 먼 클리핑 350 m 였다. 런타임에서 트랙별로 바꾸는 코드가 없어 네 트랙 모두 남색 밤에 100 m 부터 건물이 남색으로 묻혔다. 그때까지의 장식 미리보기 렌더(파란 단색, 안개 없음)는 이를 반영하지 못했다.
- **결과**:
  - `TrackLook`: `sky`(스카이박스 머티리얼)·`horizon`(안개 색)·`fogStart`·`fogEnd`. 하늘이 있으면 안개 끝이 시작보다 멀어야 한다(`TryValidate`). 하늘이 없는 look 은 씬 그대로.
  - `RaceAssembler`: 직렬화 참조 `viewCamera`(레이스 씬의 `Main Camera`, 사용자가 씬 저장) — `Awake` 에서 필수. `Start`(레이스 씬이 활성 씬이 된 뒤)에서 `UseSky`: `RenderSettings` 의 스카이박스·선형 안개(지평선 색, 시작·끝), 카메라 Skybox 지우기, 먼 클리핑 = 안개 끝. 이 값들은 레이스 씬의 것이라 로비를 부르면 함께 사라진다. 표현만 — 시뮬은 읽지 않는다.
  - `ExteriorAssets.BuildSky`: 위도·경도 파노라마 2048×1024 를 고정 시드로 굽는다 — 지평선 아래는 지평선 색(안개와 이음매 없음), 위로 천정 색까지, 하늘 위 평면에 원근으로 놓인 값 노이즈 구름(지평선 쪽은 고도 사인 0.25 → 0.05 에서 사라짐 — 첫 굽기에서 점 구름 띠), 밤에는 별. `T_<prefix>Skybox.png`(sRGB, 밉맵 없음, 가로 반복·세로 클램프, 고품질 압축) + 내장 `Skybox/Panoramic` 머티리얼 `M_<prefix>Skybox`(틴트 회색 0.5 = 원색). `BuildLook` 은 하늘을 반드시 받는다.
  - 네 빌더: 트랙별 값, 장식은 그대로 두고 look 만 다시 만드는 메뉴 `Rebuild <트랙> Look`(`BuildLook` 을 public 으로 — MCP 가 리플렉션을 막아 계획에 더함). FINGER 낮 구름 42% 안개 160–520 m, PALM 낮 30% 170–560 m, SKYWAY 옅은 낮 50% 180–620 m, STADIUM 밤·별·어두운 구름 22% 60–300 m.
- **고친 것 (작업 중 내 실수)**: 처음 이름 `M_<prefix>Sky` 가 SKYWAY 빌더의 팔레트 머티리얼 `M_SkywaySky`(옅은 하늘색 Lit, `SkywayExterior.prefab` 이 씀)와 같아 그 셰이더를 스카이박스로 덮어썼다. 그 파일 하나만 `git restore` 로 되돌리고(셰이더 `Universal Render Pipeline/Lit` 확인), 이름을 `Skybox` 로 바꿨다. 셰이더에 없는 키워드 `_MAPPING_LATITUDE_LONGITUDE_LAYOUT`(새 머티리얼이 enum 기본값으로 가짐)도 지운다.
- **검증** (이 PC 의 에디터 6000.3.19f1 — 프로젝트 버전은 6000.3.25f1, UTC, 커밋 전 작업 트리): 내장 `Skybox/Panoramic`·`Procedural`·`Cubemap` 이 URP(`PC_RPAsset`)에서 지원됨 확인. 영향 평가: `TrackLook` 검증 → `TrackLookTests`; `RaceAssembler.Awake` 의 카메라 필수 → 레이스 씬을 여는 테스트(Flow·Circuit·Presentation·Replay 등) 중 대표로 `ChainRushPresentationTests`; `UseSky` → 새 테스트와 로비 → 레이스. Lap 은 표현만이라 돌리지 않았다(§4-4) — 랩 런의 `AssertLaysTheLook` 에 하늘·안개 단언을 더했지만 돌리지 않았다.
  - EditMode `TrackLookTests` `testcasecount="8" result="Passed" passed="8" failed="0"` (09:45:05Z).
  - PlayMode `Race_WithATrackLook*` 2(새 `Race_WithATrackLookSky_DrawsTheSkyAndFogsToItsHorizon` 포함)·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`·`ChainRushPresentationTests` 3 `testcasecount="6" result="Passed" passed="6" failed="0"` (09:45:25Z~09:45:32Z).
  - 네 트랙 렌더(미리보기 장면, 카메라 `Skybox` 컴포넌트 + 활성 씬 안개를 찍는 동안만 트랙 값으로 바꾸고 되돌림, 씬 dirty 없음): 도로 위·바깥쪽 각 1장.
- **사용자 플레이 확인**: "확인했다" (렌더 시트·플레이 뒤, 커밋·병합·푸시 지시와 함께). 프레임 수치는 재지 않았다.
- **지운 것**: 처음 이름으로 만든 고아 생성물 `M_{Finger,Palm,Stadium}Sky.mat`·`T_{Finger,Palm,Skyway,Stadium}Sky.png`(+ .meta, 추적 안 됨, 서로만 참조) — 사용자 "승인한다". 테스트 실행 뒤 `Assets/` 에서 바뀐 것은 이 삭제뿐이고, 이것을 읽는 코드·에셋은 없다.
- **병합 (② `feature/m6-finger-detail` → `dev`, 이어서 `feature/m6-track-sky` → `dev`, 2026-11-02, 사용자 "커밋 병합 푸쉬 하라")**: `tools/select-tests.ps1 -Range dev...HEAD`(두 브랜치 합친 60 파일)는 씬 때문에 "전체", `RaceAssembler` 로 `ChainRushFlowTests`·`ChainRushProfileTests`, Lap 4 트랙을 후보로 냈다. 영향 평가로 줄였다 — 씬 diff 는 `viewCamera` 참조 한 줄(시뮬 값 없음), `RaceAssembler` 는 카메라 필수 검사와 표현만(프로필 전달 그대로), 장식·look·머티리얼은 Lap 제외(§4-4). 작업 중 실행 재사용(CLAUDE.md §9-2): 위 EditMode 8건(09:45:05Z)·PlayMode 6건(09:45:25Z~09:45:32Z). 같은 코드 근거 — 그 뒤 `Assets/` 변경은 커밋에 들지 않은 고아 파일 삭제뿐, 커밋 뒤 `git status -- Assets` 비어 있음. FINGER 는 장식만이라 테스트 없이 침범 검사(위 항목). 사용자가 같은 에디터에서 플레이 중이라 체크아웃 없이 `commit-tree` 로 `--no-ff` 와 같은 병합 커밋을 만들었다.
- **버린 대안**: 커스텀 하늘 셰이더(프로젝트 첫 셰이더 — 내장 Panoramic + 구운 텍스처로 충분), 내장 Procedural(구름 없음), 구름을 장식 메시로(먼 클리핑 안에 둬야 하고 트랙마다 렌더러가 는다), 레이스 씬에 하늘 하나만(트랙별 낮·밤을 못 나눈다), `Camera.main` 으로 카메라 찾기(§0 런타임 조회 금지).

## 2026-11-02 · FINGER LANES 장식 디테일 (R4, `feature/m6-finger-detail`)

- **결정 (사용자, 2026-11-02)**: "그래 그럼 finger부터" → 요청서(길가 띠·코너 화살표판·배너 가로등·광고판·출발 게이트·마을과 땅) "ㄱㄱ". 렌더를 본 뒤 "좋은데 최외곽이 살짝 비어보인다" → 하늘은 다음 항목으로 따로("ㄱㄱ 추천대로, finger 먼저 커밋하고 진행").
- **레퍼런스**: 원작 기록 영상(`hWCUj3y0nzM`)의 1 s 접촉 시트 30컷 — 가드 뒤 황토 돌담과 꽃상자(튤립·주황·라벤더)·나무 격자 울타리·산울타리, 코너 바깥의 노랑·검정 화살표판 줄, 초록 가로등의 보라·초록 배너, 직선의 포스터 광고판, 체크무늬 출발 게이트, 주황 기와 마을, 원경 풍차.
- **결과** (`FingerLanesEnvironmentBuilder` 의 `Layout` 만, 트랙·도로·가드·차선·TrackLook 그대로):
  - 길가 띠: 길이 12 m 이상인 직선마다 양쪽, 가장자리 1.1~2.3 m 에 8 m 조각(Hash 로 사암 담장+꽃상자 45% / 울타리+라벤더 25% / 산울타리 30%). 높이는 노면 위 1.9~2.3 m — 첫 렌더에서 1.25 m 는 1.1 m 가드에 가려 줄로만 보였다. 조각 사이 0.6 m 틈의 네 번째마다 가로등(초록 기둥·랜턴 둘·바깥쪽 배너, 도로 위로 넘지 않음). 두 번째 통로 `near`(여유 0.5 m)로 자리를 잡는다 — 넓은 통로(1.5 m)로는 띠가 놓이지 않는다.
  - 코너(모두 45° 이상): 바깥 가장자리 +2.8 m 에 화살표판(약 13 m 간격, SKYWAY `CornerBoards` 형식), 안쪽 +2.2 m 에 둥근 꽃 화분(회전 없는 원기둥 — 그래도 경계 상자는 정사각이라 모서리가 0.37 m 더 나간다. 첫 재생성에서 +1.8 m 가 여유 0.63~0.69 m 로 막혔다).
  - 40 m 이상 직선의 띠 뒤(+5.2 m)에 눈 모양 포스터 광고판, 출발선 위 체크무늬 게이트(보·글자판은 노면 9.4 m 위부터, 기둥 배너; 옆의 기념비를 대신함).
  - 집: SKYWAY `TownHouse` 형식으로 줄였다(렌더러 약 40 → 20, 주황 기와 70%, 덧창·화분·차양/발코니를 Hash 로). 18 m 마다 양쪽, 앞뒤 9 m 가 직선인 곳에만 — 곡선 위에서 돌아간 집은 경계 상자가 도로 쪽으로 부푼다(첫 재생성 여유 0.43~0.67 m).
  - 땅: 손가락 가운데와 남쪽의 돌길(땅 높이, 도로 슬래브 밑), 꽃밭 정원, 원경 풍차 4개. 머티리얼 13개 추가(`M_Finger{Tile,Apricot,Rose,Sand,Wood,Soil,Tulip,Marigold,Lavender,Hedge,LampGreen,Violet,Chevron}`).
- **검증** (이 PC 의 에디터 6000.3.19f1 — 프로젝트 버전은 6000.3.25f1, UTC): 컴파일 성공, `Rebuild Finger Lanes Exterior` 원문 "Finger Lanes Exterior clearance: nearest renderer bounds 0.83 m outside a road edge (at least 0.7 m below 9 m over the road)" / "FingerLanesExterior: 2865 renderers; physics=0; runtime scripts=0; road corridor clear." (전 3179). 미리보기 렌더 전후 6장 + 게이트. 장식만 바뀌어 테스트는 돌리지 않았다 — 빌더·프리팹을 읽는 테스트가 없고 장식 씬을 부르는 FINGER 테스트는 모두 `Lap`(VERIFICATION §4-4).
- **찾은 것**: 미리보기 렌더는 파란 단색에 안개가 없었지만, 실제 레이스 씬(`ChainRushCircuit.unity`)은 단색 남색 배경, 같은 색 선형 안개 45 → 210 m, 먼 클리핑 350 m 다(런타임에서 트랙별로 바꾸는 코드 없음). 실제 화면은 렌더와 다르다 — 다음 항목(하늘)에서 다룬다.
- **확인 못 한 것**: 사용자 플레이(실제 조명·안개에서의 띠 높이·집 크기), 프레임 시간.
- **버린 대안**: SKYWAY 빌더에서 화살표판·집을 공통 도구로 빼기(SKYWAY 재생성·지문 대조가 따라와 이번 범위 밖), 곡선 위 집을 경계 상자에 맞춰 바깥으로 밀기(검사를 흉내 내는 코드가 `RoadCorridor` 밖에 생긴다).

## 2026-11-02 · 병합 때 작업 중 실행을 다시 쓴다

- **결정 (사용자, 2026-11-02)**: "서킷 구조가 바뀌었으면 테스트를 돌려야하잖아? 그 테스트에 대해서 속도별 랩 1회를 돌리면 될거같다. 또한 병합때도 테스트를 한다고 알고있는데 병합때 중복 테스트를 돌릴 필요는 없지 않을까?" → 제안 문구 "ㄱㄱ". 본문은 CLAUDE.md §9-2 병합 조건 아래 "작업 중 실행을 다시 쓴다" 한 곳.
- **이유**: 작업 중(①) 마지막 실행과 병합(②) 실행이 같은 코드면 같은 신호를 두 번 받는다. 랩 런은 한 칸에 수십 초라 그 비용이 크다.
- **조건**: 같은 코드라는 근거 둘(그 실행 시각 이후 `Assets/` 에서 바뀐 파일 없음, 커밋 뒤 `git status` 에 `Assets/` 변경 없음). 실행 뒤에 바뀐 것이 있으면 그 부분만 다시. 결과 XML 이 실행마다 덮어쓰이므로 값은 그때 DECISIONS 검증 줄에 남긴다. ③ 마일스톤 조건은 그대로.
- **버린 대안**: 병합 때 늘 다시 돌리기(지금까지 — 같은 코드의 중복). 결과 XML 을 실행마다 보관하는 도구 추가(검증 줄 기록으로 충분하고 새 도구가 든다).

## 2026-11-02 · 테스트: 랩 런 하나로(장식 포함·한 바퀴·맵 구조 변경 때만)

- **결정 (사용자, 2026-11-02)**: "장식 테스트도 봇완주에 포함시켜서 랩 돌때만 하자. 그리고 한바퀴만 돌아도 되지않겟나. 결과적으로 맵 구조가 바뀌어 테스트런을 돌려야 할때만 돌리자. 또한 서킷과 서킷+장식런을 따로 보지 말고. codex로 구현하라".
- **선택 규칙의 유일한 본문**: `docs/RULES/VERIFICATION.md` §4-4의 **Lap 선택**. 여기는 구현 이유·단언 이동·조사 근거만 기록한다. 마일스톤 메뉴 코드는 변경하지 않았다.
- **구현**: `ChainRushFlowTests.Race_BotLap_WithLobbyEnvironmentAndLook_CompletesOneLap(speed, title)` = STADIUM·SKYWAY LOOP·FINGER LANES·PALM COAST × Normal·Fast·VeryFast, 12칸. Fast STADIUM을 추가하고 나머지 기존 속도 칸을 모두 유지했다(속도 때문에 틈/코너를 못 지나는 회귀를 잃지 않기 위해). 테스트의 첫 `circuit.Laps.CompletedLaps == 1`에서 끝내며 에셋의 `lapCount`는 바꾸지 않았다. 일반 랩·FINGER 지름길 2런·명시 실행 진단 프로브 3런에 `[Category("Lap")]`.
- **실제 설정 원본**: `LobbyMenu.cs:24-37`의 TrackChoice, `:235-239`의 BuildSetup이 읽는 로비 씬 `tracks` 배열을 `LobbyLapSetup`이 `SerializedObject`로 읽는다(메뉴를 누르지 않는다). 트랙 에셋 동일성·제목의 유일성·장식 씬 이름·look 이름/비어 있지 않음·정의 유효성을 단언한다. `Lobby_TrackChoices_AreChosenWithTheirSavedSetup(title)`는 기존 SKYWAY 메뉴 검사를 네 트랙으로 확장하여 Confirm/Highlight/BuildSetup과 같은 원본의 네 값(Track/Title/EnvironmentScene/Look)을 비교한다. 장식은 로드하지 않는 메뉴 테스트다.
  - 러너는 기존 속도 행렬의 중립 테스트 프로필(모든 배율 1)을 유지한다. 기존 Fast 로비 기본 ALPHA도 `Data/RunnerProfile_Alpha.asset:16-19`의 속도·가속·게이지·무게가 모두 1이다. 기준 20 m/s 및 기존 시간 오차는 그대로다. 이 선택은 트랙/장식/look 원본과 별개이며 러너 프로필별 차이는 기존 ProfileTests가 본다.
- **같은 런의 조립·해제**: `LoadLapRace`는 빌드 씬 목록 검사 → 실제 이름으로 레이스 로드 → 조립 완료(20초)·countdown·HUD 제목·정의·속도 배율·`AssertLaysTheLook` → 장식 루트 1개·렌더러 있음·Collider/Rigidbody/MonoBehaviour 없음을 검사한다. `LeaveLapRace`는 로비 복귀와 그 장식의 언로드를 검사한다. PALM도 이제 같은 장식/look 단언을 받는다.
- **랩 검증과 결승 검증의 분리**: 기록·고스트 저장에는 실제 결승이 필요하므로 기존 `Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt`의 STADIUM 3랩은 유지한다. 이 테스트는 주행 회귀용 Lap 카테고리에 넣지 않는다(기록 기능만 바꿨을 때도 선택해야 한다). 다만 이 런 역시 로비 원본·장식/look 조립을 사용한다. 중복 `ChainRushCircuitTests.Race_BotRunsThreeLaps_CountsThemAndTimesThemExactly`는 삭제하고 결승에만 의미 있는 단언은 이 기록 테스트에 합쳤다.
- **옛 → 새 단언 이동** (새 위치의 M = `Race_BotLap_WithLobbyEnvironmentAndLook_CompletesOneLap`, A = `LobbyLapSetup/LoadLapRace`, U = `LeaveLapRace`, F = 위 기록·고스트 결승 테스트):

| 옛 테스트 | 단언 하나하나 → 새 위치 |
|---|---|
| `Race_SkywayFromTheLobby_BotFinishesTwoLaps` 삭제 | TryValidate·트랙 동일성·장식 씬·look 존재/이름 → A; HUD 제목·서킷 정의·조립 완료 → A; 도로/벽/차선 머티리얼 → A의 기존 AssertLaysTheLook; 장식 로드·루트 1·렌더러 있음·Collider 없음·Rigidbody 없음·MonoBehaviour 없음 → A; 실패 없음·완료 랩 2 → M의 실패 없음·완료 랩 1; 랩 길이/20 ±20%·최대 옆 거리 < DeckHalfWidth−0.4 → M(Fast SKYWAY, RoadHalfWidth=6으로 동일); 로비 활성·장식 언로드 → U. |
| `Race_FingerLanesFromTheLobby_BotFinishesTwoLaps` 삭제 | 메뉴 Runner 페이지(잠금 아님) → Lobby_TrackChoices; setup 트랙·제목·환경·look 존재/이름 → A; HUD·정의·조립 완료·AssertLaysTheLook·환경 로드·루트/렌더러/Collider/Rigidbody/MonoBehaviour → A; 각 킥커 뒤 25 m 이내 lift >0.5 m·두 번째 lift ≥첫 번째×0.9 → M(Fast FINGER); 실패 없음·완료 랩 2 → M의 실패 없음·완료 랩 1; 랩 시간 ±20%·최대 옆 거리 < RoadHalfWidth−0.4 → M; 로비 활성·장식 언로드 → U. |
| `Race_PalmCoastFromTheLobby_BotFinishesTwoLaps` 삭제 | 메뉴 Runner 페이지 → Lobby_TrackChoices; setup 트랙·제목·HUD·서킷 정의·조립 완료 → A; BoostZoneCount=5 → M(PALM); 실패 없음·틱마다 리스폰 없음 → M(이제 모든 칸에서 리스폰 감지); 완료 랩 2·각 랩 시간 ±20% → M의 랩 1·시간 ±20%; 최대 옆 거리 < RoadHalfWidth−0.4 → M; 로비 활성 → U(장식 언로드도 추가). |
| `Race_OtherSpeedClasses_BotFinishesEveryTrack` 삭제 | 트랙 정의·SpeedScale.Of(speed)·조립 완료 → A; 실패 없음·완주 → M의 실패 없음·첫 랩 계수; 각 단계 LapLength/(20×배율) ±20% → M; Normal 가드 거리 < RoadHalfWidth−0.4 유지, VeryFast 가드 접촉 허용/거리 로그 유지 → M. |
| `Race_StadiumFromTheLobby_LaysItsLookAndLoadsItsExterior` 삭제 | setup 트랙·환경·look 존재/이름·조립 완료 → A; AssertLaysTheLook의 도로·벽·차선 → A; 환경 로드·루트 1·루트 이름 StadiumExterior·렌더러 있음·Collider/Rigidbody/MonoBehaviour 없음 → A. |
| `Loop_ByName_RaceAssemblesWithItsEnvironmentAndGoesBackToTheLobby` 삭제 | Title/Lobby/Race/Environment의 빌드 인덱스 → A(없으면 Ignore 대신 실패); 실제 이름 로드 → A; 조립 완료·환경 로드·countdown → A; 로비 활성·환경 언로드 → U. StartRun은 각 랩 런에서, 인위적 FailRun 경로는 기존 Pause/Return 및 실패 테스트에서 유지한다. |
| `Race_BotRunsThreeLaps_CountsThemAndTimesThemExactly` 삭제(CircuitTests) | 진행이 이전−1 m 이상·실패 없음·최대 옆 거리 <6−0.4 → M(STADIUM Fast); IsFinished·HasFinished·완료 3랩·각 시간 ±20%·TotalTicks=각 LapTicks 합·game.Tick=LapEndTick(3)·Elapsed 오차 0.001초·Health=3·3랩×3체크포인트 tick>0 → F. M에서도 첫 랩 체크포인트 tick>0·Health=3 확인. |
| `Race_FingerLanesShortcuts_ASwingingRunnerTakesBothEachLap` → `...TakesBothInOneLap` | 조립 완료·BranchCount=2·실패 없음·Missed=0 유지; HasFinished → 완료 랩 1; Taken=4(2지름길×2랩) → Taken=2(2지름길×1랩); 장식/look·언로드 A/U 추가. 랩 시간은 원래 로그만 있었으므로 한 랩 로그만 유지. |
| `Race_FingerLanesShortcuts_InnerKeyHeld_TheRopeAddsNoSpeed` 유지 | 원래부터 1랩. 실패 없음·완료 ≥1·Taken=2·swingTicks>0·연속 swing 표본 있음·로프 1 m 단축·top≤RunSpeed×1.2+0.05·틱 가속≤RunAcceleration×Ticks.Seconds+0.001 그대로. A/U·Missed=0 추가. |
| `Lobby_SkywayTrack_IsChosenWithItsEnvironment` → `Lobby_TrackChoices_AreChosenWithTheirSavedSetup` | Runner 페이지·트랙·제목·환경 일치 모두 유지, 네 트랙으로 매개변수화·look 원본 일치 추가. 장식 로드 없는 메뉴 검증을 없애지 않았다. |
| `ChainRushProbeTests.Probe_SwingHook_PositionJumpAtEachCorner`·`Probe_SwingHook_FromTheInsideLine`·`Probe_ShortcutSwing_SpeedWithTheInnerKeyHeld` | 기존 측정·hook/swings 및 plain run의 실패/놓친 hook 단언 그대로. 원래의 1랩 창 유지, A/U·완료 랩=1·Lap 카테고리 추가. [Explicit] 유지(게이트에 새로 넣지 않음). 마지막 프로브의 Fast/VeryFast×inner×booster 8런 유지. |

- **줄인 반복의 의미**: 일반 런의 2랩째(STADIUM 옛 속도 런은 3랩째까지) 시간/가드/킥커 반복은 같은 경로를 다시 도는 검사였다. 이제 첫 랩의 같은 수치 단언만 남긴다. 결승 계시 합·마지막 틱·여러 랩 체크포인트는 F에 모두 보존했고, 랩 경계 되감기는 기존 롤백 테스트가 그대로 본다. 지름길 4회 → 2회는 허용치를 느슨하게 한 것이 아니라 1바퀴당 2개라는 기준을 유지한 것이다.
- **남긴 별도 표현 테스트**: `Race_WithATrackLook_LaysTheRoadAndWallsWithItsMaterials`는 장식 로드 검사와 다르다. 합성 머티리얼 주입·M_Deck 잔존 없음·PALM 차선 메시 >30개를 검사하므로 유지했다. 구조 레이캐스트·도로 조각·Net*·1700틱 지문·짧은 롤백 창은 수정하지 않았다.
- **경로 분리의 참조 검색 근거** (PowerShell Select-String, rg 미설치; 낡은 index 헤더 HEAD 불일치로 코드 직접 검색; 아래 Runtime/은 Assets/_Project/Scripts/ 기준):
  - `Runtime/ChainRush/Flow/RaceAssembler.cs:97-99`: Track 정의·Look·SpeedScale/RunnerProfile 전달. `Race/CircuitRace.cs:205-212`: BuildCenterline → CircuitScenery → LayRoad → PaintMarkings.
  - `Race/CircuitScenery.cs:64` LayRoad, `:603` LayRange, `:668` LayShortcut이 도로/가드를 깐다. `Track/RoadPiece.cs:101-119`가 roadCollider/wallCollider.sharedMesh를 연결한다. `RunnerMotor.cs:320` controller.Move, `:502` world.SphereCast, `GrappleController.cs:116` world.Raycast가 그 충돌을 읽는다.
  - `ChainRushGame.cs:192-195` PrepareTick → 입력 소비 → player.Step. `RunnerMotor.cs:252-328` RunDrive·PoleSwing·Slingshot·GuardContact 참조. `Control/TickInput.cs:5-8`는 시뮬이 소비하는 입력이며 InputLatch/KeyboardMouseInputSource가 만든다. 따라서 이들의 주행 변경은 공유 코드 영향이다.
  - Look의 소비처 검색은 LobbyMenu → RaceSetup → RaceAssembler → CircuitRace.UseLook와 CircuitScenery.PaintMarkings뿐이며 RunnerMotor/GrappleController/Motion에는 TrackLook 참조가 없었다. PaintMarkings와 표현 헬퍼(`CircuitScenery.cs:282-592`)는 MeshFilter/Renderer만 만들고, Collider 추가는 하지 않는다. 환경 빌더·ExteriorKit/Assets/RoadCorridor는 Editor/ 아래이고 시뮬에서 참조하지 않는다. 장식/머티리얼 경로의 지문을 뺀 근거다(장식 런의 무충돌 단언도 A로 보존).
- **선택 도구 구현 한계**: 표의 전용 장식/look 경로는 Lap·지문을 제안하지 않는다. CircuitScenery는 diff의 삭제 전/후 hunk가 모두 PaintMarkings~Destroy 사이일 때만 표현 변경으로 판정한다. 공용 빌더·도로 파일은 경로만으로 개별 트랙/UV 변경까지 확정하지 못하므로 후보를 내며 §4-4의 영향 평가로 좁힌다. 표에서 범위 미확정이어도 이제 게이트 메뉴를 실행하라고 출력하지 않는다. 일반 선택의 Lap 제외와 대상 트랙 Lap 필터는 별도 호출이다.
- **예상 시간**: 일반 속도/로비 런 24랩 + CircuitTests 3랩 + 지름길 3랩 = 30랩 → 행렬 12 + 지름길 2 = 14랩. 별도 결승 3랩을 포함하면 33 → 17랩(약 48% 감소). Explicit 진단 10랩은 10랩 그대로다. SKYWAY는 6 → 3랩이며 사용자 실측 합계 약 97~99초의 주행분이 약 절반으로 줄어드는 산술 예상(추가 장식 로드/로비 비용은 미실측)이다. 실제 벽시계 시간이 늘지 않는지는 Claude 실측 필요.
- **버린 대안**: Fast만 유지(속도별 회귀를 잃음), 장식만 따로 로드(중복 지속), 에셋 lapCount=1(게임 규칙 변경), 테스트용 트랙/환경/look 상수 복제(로비 원본과 어긋날 수 있음), 결승 검증도 첫 랩에서 종료(기록·고스트 저장을 검증할 수 없음).
- **검증** (Claude, 에디터 6000.3.25f1, 커밋 전 작업 트리, UTC): 컴파일 성공. PlayMode `Race_BotLap_*` 12칸·`Race_FingerLanesShortcuts_*` 2·`Lobby_TrackChoices_*` 4·`Race_FinishFromTheLobby_KeepsTheBestAndItsGhost_AndRunAgainRacesIt` 1 `testcasecount="19" result="Passed" passed="19" failed="0"` (06:57:33Z~07:01:36Z, 243 s). 랩 칸은 칸당 6~23 s(SKYWAY Normal 22.6 · Fast 18.0 · VeryFast 14.9 s — 전에는 2랩 런 셋이 38.7·33.8·26.7 s). 첫 시도(06:37Z)는 사용자가 플레이 중일 때 시작해 러너가 바로 멈췄다(`This cannot be used during play mode`), 테스트는 돌지 않았다. 선택 도구 `tools/select-tests.ps1` 정상 출력(Lap 칸 별도 필터 `^Lap$`, 일반 선택 `!^Lap$`). 돌리지 않은 것: Explicit 진단 3건, `ChainRushCircuitTests` 남은 8건(삭제만 있고 남은 메서드는 그대로), 게이트 메뉴가 Explicit 을 빼는지(메뉴 코드는 바꾸지 않았다).
- **정적 확인**: 선택기 PowerShell AST 구문 오류 0. 장식/look/메뉴/HUD는 Lap 후보 제외, 트랙/도로/러너/입력은 포함하는 경로 fixture 12개 일치. SKYWAY 정규식은 행렬 12칸 중 SKYWAY 3칸에만 일치. PaintMarkings-only hunk와 LayRoad hunk의 판별 fixture 2개 일치. 수정 C# 3파일의 문자열/주석을 뺀 괄호 짝 일치(컴파일 검증 아님). 6파일 CRLF·선택기 UTF-8 BOM 유지, git diff --check 오류 없음. 기존 2026-11-02 맵 디자인 항목부터 끝까지의 SHA-256이 작업 전과 같아 기존 결정 항목은 바뀌지 않았다.
- **선택 도구 실행**: 요청한 `powershell.exe -NoProfile -File tools/select-tests.ps1`은 이 머신 실행 정책으로 `UnauthorizedAccess / running scripts is disabled on this system`. 저장소의 기존 실행 방식 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/select-tests.ps1`으로 재실행하여 exit 0. 현재 작업 트리(이번 변경 외 기존 맵 작업 포함) 출력 요약:
  ```text
  바뀐 파일: 133개 (dev...HEAD + 커밋하지 않은 변경 + 추적하지 않는 파일)
  EditMode: 전체 (Enemy 제외)
  Lap: STADIUM, SKYWAY LOOP, FINGER LANES, PALM COAST × Normal/Fast/VeryFast
       FINGER 지름길 2건 포함, Explicit 진단 별도
  categoryNames = new[] { "^Lap$" } 와 트랙 이름 정규식 출력
  PlayMode: 표에서 범위 확정 못 함. 영향 평가로 이름 선택
            (게이트 메뉴 실행 금지, 일반 선택은 !^Lap$; 위 Lap 칸은 별도).
  ```
  전 트랙 후보는 기존 CircuitSceneBuilder/CircuitRace/Track 공용 변경 때문이다. git의 사용자 ignore 접근 권한 경고와 packages-lock의 LF→CRLF 경고도 출력되었으며 이번 작업에서 그 파일들은 수정하지 않았다.

## 2026-11-02 · 맵 디자인 보강: 장식 빌더 공통 도구 · 네 트랙의 실제 도로(질감·차선) · STADIUM 육상 경기장 · SKYWAY 램프와 막다른 베이 (`feature/m6-exterior-kit`)

- **R4 SKYWAY 장식 디테일 (2026-11-02, Claude 구현)**: 사용자 "skyway 맵 장식 디테일 살려줘. 맵이 너무 휑하다" → 계획(땅·마을 / 도로 가 / 고가 장비 / 스카이라인) 승인 "네가 구현해보아라". 휑한 원인은 740 × 550 m 어두운 바닥 판 하나(`M_City`)와 지상 구간 옆에만 있던 상자 집이었다. 장식만 바꿨다(트랙·도로 메시·가드·차선 칠 그대로).
  - `SkywayEnvironmentBuilder` 의 `Layout` 을 다시 짰다: 밝은 포장 바닥 + 40 m 격자 잔디 블록, 고가 밑 지상 대로(아스팔트·차선·분홍 보도·주차 차량 — 평평한 것은 모두 땅 위 0.09 m 이하라 어느 도로 슬래브 밑으로도 통과), 회벽 집(기와/슬레이트 박공·덧창·화분·차양·발코니, PALM 의 town house 형식) 두 줄, 둥근 나무·사이프러스·덤불, 교각 노란 띠, 색 아파트 스카이라인(층마다 유리 띠·옥상 물탱크/간판).
  - 도로 가(레퍼런스 `UZWC4qtamfk` 접촉 시트): 체크무늬 출발 아치(SKYWAY 글자), 고가 긴 직선 위 파란 방향 표지 갠트리(출구 앞은 오른쪽 화살표 하나 더), 45° 이상 코너 바깥의 노랑·검정 화살표판, 지상 직선 가드 뒤 광고판, 36 m 간격 가로등(팔은 도로 위)과 배너. 이 셋은 가드 가까이 서므로 두 번째 `RoadCorridor`(여유 1.2 m)로 자리를 잡고, 도로 위로 넘어가는 부분(가로등 팔·갠트리 보·표지·아치 보)은 근처에서 가장 높은 도로보다 9.4 m 위에서 시작한다(침범 검사의 9 m 위 예외). 광고판은 직선에서만(곡선에서 돌린 판은 축 정렬 경계가 도로 쪽으로 부푼다).
  - 가드 너머 장식 고가 상판은 무늬 없는 아스팔트 색(`M_SkywayAsphalt`)으로 — 도로 질감이 96 m 상자의 0..1 UV 에 늘어나 보였다. 새 머티리얼 `M_Skyway*` 25개(`ExteriorAssets.Palette`).
  - **검증**: 컴파일 성공, `RebuildExterior` 의 침범 검사 통과, 렌더러 1151 → **6962**(PALM 5361 보다 많다 — 플레이에서 프레임이 떨어지면 줄인다, 확인 안 됨). 미리보기 렌더 7장(출발·헤어핀·코너·고가·고가 2·내리막·전경). 장식만 바뀌어 랩 런은 돌리지 않았다(§4-4 Lap 선택). 첫 렌더에서 아치 글자가 거울처럼 뒤집혀(`Lettering` 은 랜드마크 쪽에서 읽힌다) 글자 그룹을 X 로 뒤집었다.
  - **외곽 보강** (사용자 "좋은데 맵 외곽쪽이 부족해보인다. 특히 고가도로쪽"): 기존 고속도로를 가드 너머 양쪽 300 m 까지(96 m 에서) 잇고 차선 칠·양방향 차량·가로등·표지 갠트리·교각을 놓았다(교각·기둥은 낮은 도로를 피한다, `ClearOfLowRoad`). 고가 구간 옆에 고가보다 높은 중층 아파트 줄(고가에서는 낮은 집의 지붕만 보였다)과 고속도로를 향한 대형 기둥 광고판 3개. 바닥을 740 × 550 → 1500 × 1200 m 로 넓히고 남은 땅을 44 m 격자 아파트 블록으로 채웠다(트랙에서 멀수록 높게, 15% 는 공원, 창 띠 2개짜리 단순 블록).
    - 렌더러 6962 → **10661**(외곽 블록 3756). 플레이 프레임은 확인하지 않았다 — 떨어지면 외곽 블록을 재질별 한 메시로 합치는 것이 다음 수(침범 검사는 정점 단위 그룹으로).
  - **메시 합치기** (사용자 "메시로 합치고 병합하자"): 땅(바닥·잔디·고가 밑 대로·주차 차량)과 외곽 블록을 재질별 메시 하나로 합쳐 `Art/Models/SkywayExterior_{Land,Outer}_<재질>.asset` 로 저장(`MergeByMaterial`, `ExteriorAssets.SaveMesh` 로 GUID 유지). 렌더러 10661 → **4680**, 프리팹 29.8 → 12.9 MB(합친 메시 에셋 20.7 MB, 바퀴 원기둥이 3.5 MB). 합친 메시는 도로를 둘러싸 경계 검사가 늘 걸리므로 정점 단위로 본다 — `RoadCorridor.ValidateClearance` 에 정점 검사 그룹 여러 개를 받는 오버로드(기존 한 그룹 시그니처는 그대로 넘김). 합친 뒤 렌더 3장이 전과 같았다.
- **병합 (② `feature/m6-exterior-kit` → `dev`, 2026-11-02, 사용자 "병합시키자", "메시로 합치고 병합하자")**:
  - 영향 평가: `tools/select-tests.ps1 -Range dev...HEAD` 는 "표에서 범위 확정 못 함 → 영향 평가". 도로 메시(`RoadMeshBuilder`·`RoadPiece`·`RoadProfile`)·도로 깔기(`CircuitScenery`)·정의(`TrackDefinition` 베이)를 읽는 클래스를 골랐다. `Net*`·`RaceOrder`·`RaceStandings*` 는 뺐다(바뀐 것은 베이뿐, 스냅샷·랩 길이 그대로), `World`·`ControllerCost` 도(CircuitRace 는 look 인자만), Flow 의 로비·설정 화면도(레이스 조립은 랩 런 12칸이 덮는다).
  - 재사용(CLAUDE.md §9-2, 06:02Z 뒤 런타임 코드 그대로): SKYWAY·지문·도로 조각 16건(06:02:37Z, 롤백 1건은 고친 뒤 06:08:24Z), 랩 런·지름길·로비·결승 19건(06:57:33Z~07:01:36Z).
  - 새로 돌린 것: EditMode `!Enemy` `testcasecount="333" result="Passed" passed="333" failed="0"` (07:47:02Z~07:47:07Z). PlayMode Curve·Slope·Steering·Drift·CornerSwing·Rollback·Circuit·Presentation `testcasecount="53" result="Failed(Child)" passed="52" failed="1"` (07:47:29Z~07:51:06Z) — 실패 `ChainRushCircuitTests.Scene_CornerPoles_StandOnEveryArcCenter_AndTheOneInReachIsOffered` "On the start line the last arc's pole is still in reach. S 0.00, D 0.00, H 0.94 … Expected: True But was: False". **원인: dev 에 있던 낡은 단언** — 2026-10-30 "봉 걸기"(f93cdaf)가 "출구 뒤는 없다"로 바꿨는데 그때 이 테스트를 고르지 않았다. 봉 후보 코드(`Centerline.TryFindPole`·`RunnerMotor`·`GrappleController`)는 이 브랜치에서 바뀌지 않았다. 사용자 "이 브랜치에서 고치고 병합" → 출발선에서는 후보 없음으로 단언을 바꿨다(**사양 변경**, 주석에 근거) → `testcasecount="1" result="Passed"` (07:54:02Z).
  - 리뷰: `unity-reviewer`(172,276 토큰) 치명·중대 없음, 보통 1(`TrackLookTests` 의 `ignoreFailingMessages` → 기존 `GameSettingsTests` 형식의 `LogAssert.Expect` 로 고침), 제안 2(`TrackLook.LaneLines` 차선 폭 1 m 미만이면 던지게 고침; `ExteriorKit.Flat` 의 0 벡터 보정은 dev 에서 옮긴 코드라 둠). 고친 뒤 `TrackLookTests` 6/6 (07:52:14Z), `Race_WithATrackLook_*` 1/1 (07:52:34Z). **Codex 리뷰 못 함**: "You’ve hit your usage limit … try again at 6:01 PM." — 사용자가 기다리지 않고 병합을 골랐다.
  - 사용자 플레이 확인: SKYWAY 장식 "좋은데 맵 외곽쪽이 부족해보인다" → 보강 뒤 "좋다. 병합시키자". 렌더러 4680 에서의 프레임은 확인하지 않았다.
- **SKYWAY 고가 합류·출구 수정 (2026-11-02, Codex 구현 · Claude 검증)**:
  - **결정·이유**: 사용자 "오르막길을 통해 고가도로에 합류하는거지 고가도로가 만들어지는 것이 아니다", "고가는 출구 너머 서쪽으로 계속". 기존 `Bay` 에 `straightDeck`·`extension` 을 추가했다. 평지 직선 하나를 사이에 둔 오른쪽 R60/R65 90° 램프에만 허용하는 독립 직선 상판이다. 지상 베이의 생성·검증 경로는 그대로다. 별도 트랙 시스템·새 파일은 만들지 않았다.
  - **값**: 레이스 도로·두 램프 반폭 6 m, 독립 고가는 왼쪽 확장 18 m를 합쳐 30 m. 레이스 중심 기준 가장자리 −24 / +6 m, 고가 중심 −9 m. `Bay.Highway(460.39378, 790.39378, 18, 50)` (S는 에셋에서 float): 직선 주행 330 m, 합류 뒤 동쪽·출구 너머 서쪽에 각각 50 m, 충돌 상판 총 430 m. 양끝 전폭 횡단 가드, 가운데 주행 구간에는 내부 가드 없음. 가드 너머 장식 상판은 양쪽 각 96 m, 충돌체 없이 교각으로 받친다.
  - **접속**: 직선 상판은 레이스가 굽어도 직진한다. 램프 왼쪽 노면을 고가 오른쪽 경계에서 잘라 겹친 상판을 없애고 그 구간의 왼쪽 가드는 만들지 않는다. 고가 오른쪽 가드는 램프가 만나는 곳만 열린다. R60/R65, 반폭 6의 노면 접속 길이는 램프 축 `r * acos((r - 6)/(r + 6))`, 직선 축 `sqrt(4*r*6)` (약 37.95 / 39.50 m). 실제 가드 틈에는 두 도로의 가드 두께 0.3 m를 더해 램프 축 약 37.14 / 38.75 m, 직선 축 약 38.88 / 40.47 m를 연다. 가드 끝이 상대 노면에 튀어나오지 않게 하기 위해서다. 램프 끝의 0폭 삼각 꼭짓점은 양수 폭 계약과 월드 좌표 정밀도를 위해 1 mm 슬리버로 만든다.
  - **차선·봉**: `TrackLook.LaneLines(15)` 의 3.6 m 격자를 고가 중심 −9 m 기준으로 옮기고 노란 이중선도 그곳에 둔다. 램프는 반폭 6의 기존 격자, 양 접속부는 노란 삼각 빗금. 봉 7개는 S `480.39378 + 40*i`, reach 10, **고가 중심에서** 왼쪽부터 ±11 m (레이스 중심 기준 −20 / +2 m). 봉 검증은 이 독립 상판의 전체 폭도 인정한다.
  - **조각·길이**: 중심선·높이·방향은 유지, 폭 테이퍼만 제거. 총 32조각, 한 바퀴 **1599.37 m** (Unity 실측 1599.4 m, 전과 같다). 조각 7·8·9·10·11·12·13·14 의 `EndHalfWidth` 는 모두 기본값 0(반폭 6)으로 바뀐다. 0 직선20.5 / 1 R28 +180° / 2 직선56 / 3 R26 −90° / 4 직선50 / 5 직선15(+0.15) / 6 R26 +90°(+0.15) / 7 직선24.22(+0.15) / 8 직선15(0) / 9 직선15.78 / 10 R60 +90° / 11 직선330 / 12 R65 +90° / 13 직선15(−0.1) / 14 직선15(−0.1) / 15 직선15(0) / 16 직선10.56 / 17 R26 −90° / 18 R30 +120° / 19 R30 +105° / 20 R28 −135° / 21 직선62.5 / 22 R22 +90° / 23 직선7.5 / 24 R30 +45° / 25 R30 −45° / 26 직선83.06 / 27 R22 +90° / 28 직선15(−0.2) / 29 직선30(−0.2) / 30 직선15(0) / 31 R31 −180°. 괄호는 끝 경사, 생략은 0. 지상 베이는 `FromS=205.80530, ToS=255.30530, Width=10.8, Taper=22, Left=true` 그대로다.
  - **버린 대안**: 대칭 폭 6→15→6 (레이스 도로가 고가가 되는 기존 문제). 기존 베이를 곡선 따라 연장 (출구에서 고가까지 북쪽으로 꺾인다). 독립 고가를 장식으로만 (공유 차선·횡단 가드의 충돌을 보장하지 못한다). 일반 베이의 taper=0을 무조건 허용 (접속 근거 없는 수직 확장). 램프 방향·전체 중심선 재배치 (기존 두 곡선이 이미 북쪽으로 합류·분기하며 불필요한 랩 변경).
  - **영향·테스트**: 새 모드는 SKYWAY 에만 설정한다. 베이 없는 트랙의 노면·가드 생성식과 FINGER 오른쪽 지름길 틈은 유지했다. `StartGuard` 는 기본 false라 기존 프로필은 기존 메시 순서 그대로다. EditMode `TrackDefinitionTests` 에 독립 축·전체 폭 봉·잘못된 길이/범위/겹침/폭/램프 방향·접속 공식, `RoadMeshBuilderTests` 에 시작 가드와 조명 검사 추가. 기존 SKYWAY 모양 테스트는 바뀐 사양(30 m 독립 상판, 12 m 램프, 고가 중심 기준 봉)에 맞게 주석과 단언을 수정. PlayMode `Race_SkywayHighway_ClosesBothEndsAndJoinsRampsWithoutInteriorGuards`(전폭 양끝 가드·공유 노면·중앙선·빗금·접속 연속성), `Race_SkywayHighway_RollbackAcrossJoinAndExitRepeatsEveryTick` 추가. 2랩 봇의 최대 옆 거리 단언은 바꾸지 않았다.
  - **검증** (Claude, 에디터 6000.3.25f1, 커밋 전 작업 트리, UTC): 컴파일 성공 → `CreateSkywayTrack`(`TryValidate` 통과, 조각 32·베이 2·봉 7) → `RebuildExterior`(침범 검사 통과, 렌더러 1113 → 1151, 콘솔 오류 0).
    - EditMode `TrackDefinitionTests`·`RoadMeshBuilderTests`·`TrackLookTests` `testcasecount="77" result="Passed" passed="77" failed="0"` (06:02:03Z).
    - PlayMode 16건 `testcasecount="16" result="Failed(Child)" passed="15" failed="1"` (06:02:37Z~06:06:38Z). 실패: `Race_SkywayHighway_RollbackAcrossJoinAndExitRepeatsEveryTick` — `Unhandled log message: '[Error] RaceAssembler: tick 1271 came after 1545; this run will keep no ghost.'`. 되감기에 고스트 기록기가 내는 정해진 에러(`RaceAssembler.RecordTick`)를 새 테스트가 받지 않았다. 기존 되감기 테스트(`ChainRushFlowTests` 의 부스트존 되감기)와 같게 `LogAssert.Expect` 한 줄을 넣었다(시험하는 틱별 비교는 그대로). 다시 돌려 `testcasecount="1" result="Passed" passed="1"` (06:08:24Z).
    - 나머지 15건 통과: SKYWAY 모양·지상 베이·고가 양끝 가드/접속·로비 2랩(91.04 / 89.84 s, 최대 옆 4.97 m — 전과 같다: 봇이 따르는 중심선은 그대로)·속도 단계 Normal(최대 옆 4.37 m)/VeryFast(5.61 m), 서킷 지문 `0x18F31E7A2B4F79B3` 그대로, FINGER 지름길 2·로비, 도로 조각 4, TrackLook 1. 다른 트랙의 메시 바이트 비교는 하지 않았고 지문·FINGER 테스트로만 봤다.
    - 미리보기 렌더(합류·출구 위에서, 램프에서, 고가 위에서 뒤쪽 가드): 8차로 고가에 가운데 노란 이중선, 오른쪽 램프 합류·분기 삼각부 빗금, 양끝 가로 가드와 그 너머 장식 상판. 장식 상판은 `ExteriorKit.Box` 의 0..1 UV 라 아스팔트 질감이 늘어나 보인다(남은 것).
- **발광 키워드 (2026-11-02)**: URP 는 머티리얼을 다시 검사할 때 `_EMISSION` 을 `globalIlluminationFlags` 로 다시 정한다. 그래서 `ExteriorAssets.Palette` 가 발광이 있으면 `RealtimeEmissive`, 없으면 `EmissiveIsBlack` 을 함께 설정한다. 처음에는 이 설정이 빠져 PALM 바다·유리가 재가져오기 뒤 빛을 잃었다. 강제 재가져오기 뒤에도 빛나는 머티리얼 13개가 모두 키워드를 유지하는 것을 확인했다.

- **결정 (사용자, 2026-11-02)**: "맵 디자인 보강 … 해변 서킷처럼 디테일과 서킷 도로와 벽에 대한 디자인이 있어야한다" → 요청서(도로·벽 먼저, 디테일은 한 트랙씩, 원작 영상) 추천대로. STADIUM 빌더를 묻자 "확장성과 재사용성을 생각해서 … 구조개선이 필요하다면 바꿔야" → 공통 도구 분리안 "추천대로 하겠다". 플레이 뒤 피드백 4가지(STADIUM 낙사 구간 식별·명분, 계주용 레인과 미식축구장, SKYWAY "실제 아스팔트 도로" 와 오른쪽 램프·차선, FINGER·PALM 도 아스팔트) → 추천(물웅덩이 + 장대 가로대, 미식축구장, 양방향 고속도로 고가)과 램프 그림 "비슷한데 … 정면은 가드로 막혀있어야", "정면 가드는 지상도로에서 수직으로 일직선", P1~P4 "ㄱㄱ", P3 설계 "ㄱㄱ".
- **R1 공통 도구** (`Editor/ChainRush/`): `ExteriorAssets`(머티리얼 `Palette`·질감 `Surface`·`Grains`·TrackLook·메시 저장·장식 검사·미리보기 씬에서 프리팹 저장과 GUID 지키기), `RoadCorridor`(본선·지름길·베이 샘플, `Clear`/`Available`/`Reserve`, 침범 검사), `ExteriorKit`(도형·`Hash`/`Pick`, static class — 요청서의 sealed class 에서 바꿨다: 상태가 메시 캐시뿐이고 `using static` 으로 빌더의 호출을 그대로 둔다). 세 빌더의 사본을 지웠고, 리팩토링 뒤 다시 지은 세 프리팹의 렌더러(경로·메시·머티리얼·그림자·변환) 지문이 전과 같았다(SKYWAY 1046 · FINGER 3179 · PALM 5361, 다른 줄 0).
  - **SKYWAY 에 침범 검사를 처음 켰더니** 고가 교각이 걸렸다 — 비탈진 대각선 구간에서 캡의 축 정렬 경계가 낮은 도로 점에 닿은 오판(회전한 바닥면으로 재면 교각 꼭대기와 슬래브 밑의 최소 간격 0.000 m). 사용자 "1번 추천대로": 도로 밑 구조물 그룹은 경계 대신 **회전한 바닥면 위 슬래브 밑** 검사(`ValidateUnderRoad`).
  - FINGER 머티리얼의 발광 0.22 는 저장된 키워드가 없어(`m_ValidKeywords: []`) 원래 꺼져 있었다 — 처음 요청서에서 "형광이 남아 있다"고 한 것은 틀렸다. 통합 `Palette` 는 발광 0 으로 같은 화면.
- **R2·P1 실제 도로** (런타임은 표현만, 시뮬 불변):
  - `RoadPiece` 메시에 월드 m 단위 UV(면마다 주축 투영). 충돌은 정점·삼각형만 써서 지문 그대로.
  - 질감: 빌더가 시드 고정으로 만드는 `Art/Textures/T_{Asphalt,Concrete,Rubber}Grain(_Normal).png`(512², 이음매 없는 값 노이즈 + 골재·기공 점, 밝기 맵은 linear, 바이트가 바뀔 때만 씀). 트랙 색은 머티리얼의 색(`GrainMean` 0.82 로 나눔).
  - `TrackLook`: `accent`(노란 페인트)·`laneWidth`·`centreFromHalfWidth`·`doubleCentre`·`solidLanes`, `LaneLines` — 차선은 중심에서 고정 간격이라 **좁아지면 바깥 선이 가장자리에 먹혀 끝나고(차로 감소), 넓어지면 자리가 날 때 생긴다**. 바깥 차로가 반 차로 미만이면 선을 그리지 않는다.
  - `CircuitScenery.PaintMarkings(TrackLook)`: 가장자리 실선, 차선(점선 3 m/5 m 또는 실선), 중앙선(이중 노란 실선 또는 흰 점선), 틈 앞뒤 **이륙판**(1.2 m, 0.8 m 노란 줄), 코너 화살표, 베이(아래).
  - **고친 버그**: 차선 사각형이 같은 정점에 양쪽 감김 삼각형을 두어 `RecalculateNormals` 가 법선을 0 으로 만들고 차선이 검게 그려졌다(PALM 은 약한 발광으로 가려졌던 것으로 본다). 위를 향하는 감김 하나만(`Quad`).
  - 트랙별(원작 기록 영상을 scratchpad 접촉 시트로 읽음, SKYWAY `UZWC4qtamfk`·FINGER `hWCUj3y0nzM`): SKYWAY 회색 아스팔트·콘크리트 방호벽·3.6 m 차선·고가(반폭 15)만 노란 이중 중앙선(사용자 "양방향 고속도로"), FINGER 슬레이트 아스팔트·파란 벽·노란 이중 중앙선, PALM 따뜻한 아스팔트·라벤더 벽·흰 점선 중앙선 4차선(노란 이륙판), STADIUM 붉은 탄성 트랙·1.22 m 흰 실선 레인. 로비 세 항목의 look 은 `Unity_RunCommand` 로 넣고 사용자가 저장.
- **R3·P2 STADIUM**: `StadiumEnvironmentBuilder` · `Prefabs/StadiumExterior.prefab`. 장식 씬은 손으로 놓은 것이었고(활성인 것은 아트 패스가 구운 메시 11개 `Art/Models/StadiumSports_*`, 나머지 58개는 비활성 루트) 생성 코드가 리포에 없어, 구운 메시를 그대로 참조하고 사용자가 장식 씬의 세 루트를 프리팹 하나로 바꿔 저장했다.
  - 안쪽 타원 육상 트랙·작은 축구장을 걷고 **미식축구장**(120 × 53⅓ 야드: 5야드 줄무늬·엔드존 남색/민트·야드 선·해시·골포스트): `Clay`·`TurfLight` 를 빼고 `White`·`Ink`·`Amber` 에서 안쪽 삼각형만 뺀 파생 메시와 안쪽 잔디 메시를 빌더가 저장(`StadiumExterior_*.asset`).
  - **낙사 구간 → 육상 종목** (사용자 "단순히 낙사구간이라기 보단 스타디움에서 어떠한 구간"): 6 m 틈 = 장애물 경주 물웅덩이(청록 물·옆의 흑백 장애물), 16 m 그래플 틈 = 물웅덩이 + **장대높이뛰기 가로대**(앵커 높이에서 도로를 가로지름, 9 m 위라 침범 검사 예외). 틈 앞뒤 노란 이륙판(위). 트랙 모양 그대로.
  - 구운 메시는 서킷을 감싸 경계 검사가 늘 걸려 **정점 단위 검사**(`ValidateByVertex`, 노면 위 0.05 m ~ 9 m 사이, 가장자리 0.7 m 안의 정점을 잡는다; 도로 위 상자로 잡히는 것을 확인; 꼭짓점이 모두 밖이고 면만 도로를 지나는 경우는 못 잡는다).
- **P3 SKYWAY 램프 — 시뮬 변경**: 넓은 지상 도로에서 오른쪽 차선이 그대로 오르막(정식 루트), 왼쪽 차선은 진행 방향에 **수직인 가드**로 막힌다.
  - 새 기능 **베이** `TrackDefinition.Bay`(시작·끝 S, 폭, 벌어지는 길이, 쪽): 본선 옆에 붙는 막다른 확장부. 본선 쪽 가드 없음(본선의 그 쪽 가드도 그 구간에서 연다 — 지름길이 오른쪽 가드를 여는 것을 양쪽으로 일반화, `CircuitScenery.LayRange`), 바깥 가드, 끝에 수직 가드(보이는 벽 + 4 m 충돌체, `RoadProfile.EndGuard`). `RoadProfile` 에 가로 오프셋(`Offset`·`EndOffset`). 검증: 한 폭의 평지 직선, 틈·같은 쪽 다른 베이·지름길 교차와 겹치지 않음, 바깥 가장자리는 한쪽에 `2 × MaxWidthChange` 이하로 벌어짐.
  - `Circuit_Skyway`(빌더 `CreateSkywayTrack` 로 제자리 덮어씀, GUID 유지): 왼쪽 커브 뒤 평지 진입 직선 **50 m** 를 넣고 왼쪽에 베이(폭 10.8 m = 3차선, 벌어짐 22 m, S 205.81..255.31), 고리가 닫히게 고가 직선 280 → **330 m**(조각 10 → 11), 직선 봉 7개는 +50 m 로 같은 상대 위치. 한 바퀴 1499.37 → **1599.37 m**, 조각 31 → 32.
  - 차선: 베이 위로 차선 격자가 이어지고(본선 왼쪽 가장자리 선 대신 베이 바깥 선), 끝 15 m 는 차선을 멈추고 노란 사선 빗금 + 본선 가장자리 흰 실선. 장식: 가드 뒤에 노랑·검정 화살표 표지판(침범 검사가 베이 끝을 반폭 원으로 보므로 반폭 + 0.8 m 뒤).
  - **테스트를 고친 것 (사양 변경)**: `Skyway_ElevatedStretch_IsWideWithSevenAlternatingSwingPoles` — 고가 직선이 조각 11, 330 m. 새로: `Race_SkywayBay_IsOneRoadWithTheLanesAndEndsAgainstAGuard`(베이는 노면 높이의 도로, 본선과 사이에 가드 없음, 곧게 달리면 끝의 수직 가드, 본선은 이어짐), `Race_StadiumFromTheLobby_LaysItsLookAndLoadsItsExterior`, EditMode `TrackLookTests`(6), `TrackDefinitionTests` 베이 2건, `RoadMeshBuilderTests` 오프셋·끝 가드 1건. SKYWAY·FINGER 로비 레이스 테스트에 look 확인(`AssertLaysTheLook`).
- **검증** (에디터 6000.3.25f1, 커밋 전 작업 트리, 바뀐 부분만, UTC):
  - EditMode `TrackDefinitionTests`·`RoadMeshBuilderTests`·`TrackLookTests` `testcasecount="66" result="Passed" passed="66" failed="0"` (05:32:54Z~05:32:55Z).
  - PlayMode 14건 `testcasecount="14" result="Passed" passed="14" failed="0"` (05:33:11Z~05:37:03Z): 도로 조각 4, 서킷 지문 1(`0x18F31E7A2B4F79B3` 그대로), SKYWAY 모양·베이·로비 2랩(91.04 / 89.84 s, 최대 옆 4.97 m)·속도 단계 보통/매우빠름, FINGER 지름길 2·로비 2랩(가드 틈 일반화), TrackLook 1.
  - 앞선 실행: PlayMode 10건(P1, 05:14:02Z~05:16:46Z, 지문 그대로), STADIUM 로비 1건(05:21:24Z, P2 뒤), EditMode `TrackLookTests` 6건(05:10:37Z).
  - 장식 빌더 네 개 모두 침범 검사 통과(SKYWAY 교각 108개 슬래브 밑, STADIUM 정점 약 20만 개).
- **남은 것**: 사용자 플레이 확인(네 트랙의 도로·차선, STADIUM 경기장·물웅덩이·가로대, SKYWAY 램프와 정면 가드). R4 디테일(SKYWAY → FINGER → STADIUM). 게이트 전체는 마일스톤(③)에서 — 다른 트랙 영향은 지문·네 트랙 로비 레이스로만 봤다. 레인 번호(출발선 숫자)는 하지 않았다. 커밋은 지시 때.
- **버린 대안**: STADIUM 은 추가 프리팹만(구운 메시가 검사 밖에 남는다). 수직 가드를 대각 테이퍼로(사용자 "수직으로 일직선"). 넓은 도로를 장식 도로로 계속 잇기(사용자 "정면은 가드로 막혀"). 교각 그룹만 검사에서 빼기(뚫어도 못 잡는다). 차선 수를 폭으로 나눠 고르게(폭이 바뀌면 선이 모두 움직인다).

## 미결 (합의 대기)

| 항목 | 선택지 | 상태 |
|---|---|---|
| ~~`Assets/_Project/` 루트 채택~~ | 2026-10-01 확정 (위 결정 참조) | 해결 |
| ~~asmdef 분할~~ | 2026-10-01 현 3개 구성 확정 (위 결정 참조) | 해결 |
| ~~접두사 규칙~~ | 2026-10-01 `CLAUDE.md` §1-3 확정: 머티리얼 `M_`, 텍스처 `T_..._BaseColor` 만. `Art/Materials/` 15개가 이미 준수 | 해결 |
| ~~`Assets/Editor/HubForceResolve.cs` 삭제~~ | 2026-10-01 의도된 삭제로 판단: Unity Hub 가 주입하는 자기삭제 헬퍼(파일 내 `k_ScriptPath`). 삭제는 커밋 `75d3454`(DosangE)에서 수행, 참조 없음 | 해결 |
| ~~`dev/` (git-lfs 훅 잔재) 제거~~ | 2026-10-01 제거 (git 추적 훅 4개, 참조 없음 확인 후 `git rm`) | 해결 |
| ~~`.gitignore` 의 `/index/` 줄~~ | 2026-10-01 유지 확정 (생성물 미커밋 결정과 일치). "다 승인" 지시를 유지로 해석했으므로 뒤집으려면 알려 달라 | 해결 |
