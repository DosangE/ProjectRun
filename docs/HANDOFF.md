# 다음 작업 지시서 (인계)

> **다음 세션이 이어받을 일만 적는다.** 규칙은 `CLAUDE.md` 와 `docs/RULES/`, 결정 이력은 `docs/DECISIONS.md`·`docs/archive/DECISIONS-*.md`, 설계는 `docs/DESIGN.md`, 구조는 `docs/ARCHITECTURE.md` 가 원본이다.
> 이 문서는 구현 승인이 아니다. 다음 작업도 §3-2 합의 요청서부터 시작한다. 갱신 절차(ⓐ~ⓓ)와 `HANDOFF:` 줄은 `docs/RULES/BRANCHING.md` §9-2.
> 끝난 일의 수치·검증·브랜치 이름은 여기 쓰지 않는다. `DECISIONS.md` <날짜> 로 가리킨다. 아래 날짜는 모두 그 항목이다.
> 옛 판 보관: `docs/archive/HANDOFF-2026-11-12.md`(1차), `HANDOFF-2026-11-30.md`(2차), `HANDOFF-2026-12-23.md`(3차, 완료 요약과 선택 항목의 원문).

## 1. 지금 상태 (2026-12-29)

- **마일스톤**: **v0.7 (M5)**·**v0.7.1**(`main` 태그 끝, `git log --merges -1 main`). **v1.0 = PC 싱글 + 봇전(M5 까지), 하네스 실험 공동 주목적** — UI 는 IMGUI 유지, `Runtime/Net/` 은 v1.0 에서 컴파일만(M7 작업은 9번), 멀티(M7)·모바일·아이템전은 v1.0 밖(2026-11-12 "방향 재설정"). 다음 태그 **v0.8 = M7 멀티 재개**(열 때 v1.0 범위 재확인, `docs/DESIGN.md` §5-1).
- **보존 브랜치·스태시**: origin 현황은 `git fetch --prune` 뒤 git 으로 구한다. 미병합 보존: 로컬 `spike/mp1-isolated-worlds`(8인·프레임 재측정용). D:/PCUBE `stash@{0}` "MP2a 중복 구현"(불필요 시 삭제). 큰 작업 전 다른 PC 에 미푸시 작업이 있는지 사용자에게 묻는다.
- **플레이 확인 대기** (`gameplay-designer` 가 이 절을 읽는다). 2026-12-09 일괄 확인("다 확인했다. 문제 없었어")에 들지 않은 것만 남긴다:
  - **보안 2단계 5항목** (`docs/PROPOSAL_SECURITY_2.md:265-270`): 검증 트랙 내보내기→봇전 열림, JSON 손 편집→타임어택만+LogError 1건, 재내보내기→봇전 복구, 긴 지름길 타임어택 완주→기록 저장, 업데이트 전 검증 트랙→미검증+LogError.
  - **멀티 HUD**: 결승한 상대가 미니맵에서 빠지는지(2026-12-28 확인 때 결승 전에 나와 보지 못했다. 자동 시험 없음).
  - **결과와 한 판 더(6-c)**: 완주 → 결과 → 한 판 더 → 같은 대기실, 사람 둘 이상이 함께 누르기.
  - **로비 접속(6-a)**: 주소 칸에 한글 입력기로 치기.
  - **PC 두 대(7-a)**: 이 PC 의 `%LOCALAPPDATA%\ProtoHarness\GameBuild` 를 다른 PC 에 복사 → `race-server.ps1` 로 서버 → 두 PC 가 로비로 접속 → 완주 → 함께 한 판 더. 끝나면 두 PC 의 `Player.log` 에서 `RACE-CLIENT-DONE` 의 `knownInputCorrections=0`(순서와 합격선은 `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-24 (4) 6). 달리는 동안 게임의 메모리도 읽는다.
  - **러너 Phase A 화면**: 로비·레이스의 바이저 반사와 봉 스윙 전환(2026-12-21).
  - 봇: 드래프트 추월 1차·견인(부스터 없는 스윙·같은 실력 추월)의 개별 관찰, FINGER Easy(지름길 미사용).
  - 트랙: FINGER 1단계 주행 여부, PALM 트랙 조명 실제 레이스·마을 바닥 붉기, SUMMIT 지름길 표지판 화살표 방향(해당 작업 때 묻는다).
  - 화면: `Goal` 그림 빛기둥과 `GOAL` 글자 겹침·가장자리 잘림(P3, 선택), 미니맵 트랙 선 10 px·`Tab` 키·앱 재실행 뒤 자리 유지.
  - 2026-10 미답(조작 변경 뒤 재질문은 사용자 몫): SKYWAY 2랩·고가 슬라럼, 코너 중간 Shift·후진 중 봉 걸림, ↓ 후진·스윙 중 ↑, 그래플 구간(`GrappleController.minHangHeight` 1.05), 다른 러너 매우빠름·STADIUM 고스트.

## 2. 다음 작업 (각각 §3-2 요청서부터, 사용자가 고른다)

0. **마일스톤 선택**: v0.8(M7 멀티, 9번) vs 싱글 다듬기(1~8번). M6 에서 뺀 헤어핀·그래플 트랙·종합 맵은 마일스톤 미정(`docs/DESIGN.md` §5-1).
1. **봇전·드래프트·견인 후속 (시뮬/봇)** — Phase A~C-4·Easy 프리셋·드래프트 추월은 끝(`docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, 2026-12-07·12-08, 수치 `docs/BOT_TUNING_LOG.tsv` 회차 25~32). 다음 후보:
   - **사용자 플레이 개선 요청 (2026-12-28 멀티 4-b 직접 플레이 후)**: ① 조향에서 미끌리는 느낌이 강한 것 개선 ② 드래프트 범위 조절(플레이어가 작아 범위가 작으면 추월하기 힘듦) ③ 멀티에서 뒤처진 플레이어 보정 강화(현재 `RaceFieldCore` 견인이 켜져 있으나 체감·강도 재검토 필요).
   - `SUMMIT Hard` 잔여 `draftBoost` 끊김 34건, 난이도 폭·봇 성향. 끊김 증가는 플레이에서 거슬리지 않아 쿨타임 튜닝은 열지 않았다 — 끊김 수를 기준으로 쓰려면 시드 잡음 폭부터 잰다.
   - 미확인: 드래프트 수치(12 m·쿨타임 표시·이탈 0), PALM 틈 점프·SKYWAY 겹침 실주행, 밝은 트랙 바람 선, 소리 청취, 과거 리비전(`13134f6`·회차 22 이전 PALM) 대조.
   - 리뷰 보류: `[Explicit]` 진단 `BotLapBenchTests.cs` 4건(다음 봇 진단 때), `RaceBot.cs`·`RaceField` 구체 타입 캐스팅, `GuardContact.TurnOut` 60 °/s 유지, 스윙 쿨타임 전체 시도 재검토.
2. **러너 캐릭터 Phase B** (`docs/PROPOSAL_RUNNER_FOLLOWUP.md`, Phase A 결과는 2026-12-21): 열린 얼굴(`RaceAssembler.openFace`) 로비 UI(`N3`), Blender 후속(OMEGA 어깨 패드 스키닝 — `PoleSwing`·`GrappleHang` 에서 흉부 관통, 발 미끄럼 2.6~2.9배, 왼쪽 봉 미러 클립 `N4` + `Runner.controller`/런타임 분기). 미확인: 플레이어 빌드 `Complex Lit` `_CLEARCOAT` 배리언트(`docs/PROPOSAL_PERF_PROFILE.md` Phase B 또는 마일스톤 빌드).
3. **아트·조명 후속** (`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md` A1~A5 확인 후 착수, `docs/ART_REQUEST_PROPS.md`, 2026-11-20·12-07):
   - 소품·킷: SUMMIT 지름길 표지판 `Beam("Arrow")` 킷 교체, `FacadeKit` 차양·발코니 미연결, `BuildingKit` 5종 처분, K2·K7·K6 보류, K10·K11 두고 온 항목(2026-11-20).
   - 조명: TestBench 앰비언트(`ChainRushSceneBuilder.cs:185`), PALM 타워 벽 질감, 요청서 Phase 2·3. 해 방향 스키마는 보류.
4. **프레임 측정 후속 — 보류** (사용자 2026-12-07 "후속으로 미룬다". 끊김·로딩이 거슬릴 때 다시 연다. `docs/PROPOSAL_PERF_PROFILE.md`, 2026-12-05·06·07):
   - 최적화 후보: 봇전 로딩(씬 로드 프레임 1.5~3.3 s, 복사본 3개 각 0.44~0.59 s, GC 65~73 MB), SKYWAY `16 Ground streets`(CPU +1.6 ms·GPU +1.9 ms), SUMMIT 봇전 p99 30 ms, 공통 GC 21 KB/프레임·`GUI.Repaint` 1.5~3.2 ms(에디터 몫 미분리).
   - 미니맵: `Graphics.DrawMeshNow` 로 draw 줄이기(필요성부터 사용자 결정), 실제 HUD 경로의 쿼드 18개 분할 확인, `dt` p50 기준이 벤치 잡음(±0.7 ms)보다 좁음, 벤치 `frames swinging` 앞 구간 누락. 미확인: 마커로 재지 않은 미니맵 비용이 있는지(PALM `GUI.Repaint` p99 ON−OFF `+0.6 ms` 가 잡음인지 마커 밖 비용인지).
   - HUD: `GUI.Label` 문자열 할당·`GUIContent` 캐시, `DrawDraftWind` 블록 182→364 의 영향.
   - Phase B: 플레이어 빌드·D:/PCUBE PC(미니맵 GC 0 B·`Sprites/Default` 포함·공통 GC·GUI). 벤치는 에디터를 앞에 두고 `testNames` 로 돌린다.
5. **쓰지 않는 코드 정리** — 끝(2026-12-04). 남은 것: `NetRemoteTests.cs:244` 옛 주석(선택, Unity 검증 브랜치에서).
6. **작은 후속** — 6건 끝(2026-12-01). 남은 것(`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md` Phase 2 에 통합): FBX 복사→임포트→확인→렌더 도구(렌더러·정점 수 표시), `ShortcutSign.fbx` 트랙 배치.
7. **하네스·규칙 후보 (`.claude/`·`tools/` 별도 합의)**:
   - **하네스 재설계 (2026-12-23 조사, 각각 §3-2 부터)**: 새 모델 알림(모델 ID·자동 파견 규칙·Tier 문턱 재검토는 끝 — `DECISIONS.md` 2026-12-23).
   - **자동 파견 시범 — 3/5회** (`unity-explorer` 1, `unity-verifier` 2 — 둘 다 확인용 파견. 되묻기 1(일부러 승인을 뺀 거부 확인)·재작업 0). 2026-12-23 기준이고 현재 횟수는 `tools/harness-cost.py --since 2026-12-23` 으로 센다. 5회가 되면 유지·되돌림을 사용자에게 묻는다(`docs/RULES/SUBAGENTS.md` §7-0).
   - `select-tests.ps1`: D4 가 드러낸 표 누락 후보(`ChainRushHud`·`RaceField`·`TrackDefinition`·`RunnerAnimation`·`CircuitRace`·`RaceLaunch`·`BestRecords`·`GhostFiles`) 정리(선택, 2026-12-21·22). `NetFieldPredictionTests` 는 네트워크·봇 규칙에만 넣었다 — 이 시험이 읽는 트랙 데이터(`Circuit_*.asset`)·`RaceSetup`·`RaceLaunch` 의 규칙에는 없다(Codex 2026-12-25, 넣으면 그 파일을 고칠 때마다 약 100초가 더 든다).
   - `unity-verifier`: EditMode 실제 작업 시범 1회 끝(2026-12-08 "Phase C-2") — 유지·되돌림은 몇 회 더 쌓은 뒤 판정. **미실증**: 미저장 에셋을 둔 상태에서 PlayMode 사전 확인이 실행을 막는지 — 다음 메인 PlayMode 때 1회 확인한다(러너가 미저장 에셋 전체를 저장한다, CLAUDE.md §0, 2026-12-21).
   - `harness-cost.py`: 알려진 한계 2건(백그라운드 `&`·하이픈 heredoc 표식, 2026-12-08). 첫 요청 54k 는 Claude Code 계정 메모리 기능 때문이고 그대로 둔다(2026-12-23 "하네스 잔여 정리"). 미확인: 켜진 계기(버전·계정 설정), 그 전 38k→41k.
   - Orca: 구현 병렬 2단계 요청서(`docs/PROPOSAL_PARALLEL_IMPL_PHASE2.md`), Phase 3 뒤 `커밋: 허용` 실제 파견 재실증. 다른 PC·옛 sparse 트리는 `dev` 를 받아야 `sub-launch.ps1` 설정 비교를 통과한다.
   - Antigravity: 시범 ②(다음 아트 킷 렌더 검수 1건), `.agents/` 정의(시범 뒤), `docs/RULES/CODEX-AGY.md` 의 "확인 못 한 것".
   - Codex: 실제 사용량 소진 원문은 얻었다(2026-12-25 "묶음 2-d-1", 래퍼 종료 코드 13). `jobId` 특정 방법, `codex-unity.ps1` 10 뒤 `-ResumeLast`·sparse 사용, `codex-wait.ps1` 무활동(3)·자정 넘김, `codex -c mcp_servers.blender.enabled=true` 실호출.
   - 훅·래퍼 미실증(2026-11-28·12-04·12-06): 훅 실패 동작·`onFailure: block`, SessionStart `resume`·서브에이전트 훅, `Invoke-GitQuery` 타임아웃, linked 트리 `agy-run` 위반 탐지·`-Role fix`·`-Resume`, `agent-relay` 타임아웃·`is_error=true`, 파견 기록 자리가 폴더인 경우, TOCTOU 한계.
   - 테스트: 키를 누르는 시험 7개를 창 포커스와 무관하게 — 구현·검증했고 커밋 전이다(`fix/key-input-tests`, `docs/PROPOSAL_M7_MULTIPLAYER.md` 8-26 (7)). 남은 것: 커밋, 리뷰, 병합. `Device` 시험 4개를 병합 조건에 다시 넣을지는 v0.8 전체 실행 뒤에 정한다. `Device` 테스트 미실행 원인(다음 마일스톤 XML 로 확인), `Token refresh` 경고가 실제로 날 때 `TestLogs.AssertNoUnexpected()` 통과 확인과 음성·LogType 테스트 제안(2026-12-21).
   - 보류: 큰 셸 출력 규칙(D6), Codex·agy 세션 초기 로드 실측, cowork 플러그인 스킬 2종 숨기기.
8. **사용자가 적은 기능·콘텐츠 후보** (범위·순서는 각각 §3-2 요청서에서):
   - **맵별 장식 보충** — 5트랙 1차 끝. 남은 것:
     - SUMMIT(덤불 각·풀 색·소품 크기/밀도·이정표 방향), FINGER(s300 민벽 옆면·나무 간격·2단계 안쪽 땅/잔디), SKYWAY(도로 옆 빈 포장·잔디 블록·고가 아파트 옆면·바퀴 정점) — 2026-11-21·22.
     - PALM(2026-12-01): 3단계 후보 마을 뒤 빈 바닥, 바위섬 2개뿐, 다리 2 위 코너 화살표판이 바다 위(`CornerBoards` 가 땅을 보지 않음), 항구 배가 거의 안 보임. 미확인 — 플레이어 빌드·봇전 상대 월드·프레임(정점 855,540).
     - STADIUM(2026-12-03): 게임 실행 화면 `drawCalls`/`verts` 미확인.
     - 장식 저장(`ExteriorAssets.SavePrefab`): 새 메시 고아·하나만 복원 실패 경로 미실증, 자동 테스트 없음, 재질 0개면 병합 메시가 참조 없이 남음.
   - **UI·이펙트** (`docs/PROPOSAL_UI_VISUAL_FIXES.md`): 플레이 종료 뒤 `Deleting invalid font reference.` 10건 원인 — 정적 조사 끝, 재현 5단계 확보(2026-12-21 "러너 … Phase A" 병행 작업). 그 조사의 전제(정적 글꼴 없음, 화면이 글꼴을 없앤다)는 6-f 에서 둘 다 바뀌었다. 경고가 아직 나는지부터 다시 본다. 몸 발광(선택).
   - **미니맵** (2026-12-04): 범위 밖 상대·고스트 제외 테스트, 지름길·고가 deck·갭 점선 실제 캡처.
   - **보안** — 1·2단계 끝(2026-12-18·21). 남은 것: 플레이 확인(1절), 플레이어 빌드 저장 경로, 1단계 미반영 1·2·3·5·6·8·9번, 지름길 접속부 직선 절단·공간 교차 지름길 메모. 멀티 수신 경계는 9번.
   - **서킷 제작기** — 1단계·2-A·2-B·2-C 끝, 사용자 확인 끝(2026-12-10). 남은 것:
     - 플레이어 빌드의 `persistentDataPath` 가 에디터와 같은지(마일스톤 빌드 때). 릴리스 빌드에 `"트랙 제작 (DEV)"` 메뉴가 없는 것은 확인했다(2026-12-29 "묶음 7-a").
     - 제작기 Look 목록과 로비 Look 이 어긋나면 내보낸 트랙이 로비에서 잠기는데 내보낼 때 경고가 없다(지금은 5개 일치). 커스텀 트랙 정의는 해제하지 않는다(레이스마다 최대 1개). `[Explicit]` 벤치·프로브는 플레이어 폴더를 읽는다.
     - 미확인: 폴더 읽기 실패·접근 거부, 도메인 리로드를 끈 설정, 슬라이더 범위 밖 값, `JsonUtility` 타입 오류. 리뷰 제안 미반영 6건("서킷 제작기 1단계" 의 "안 한 것").
   - **에디터 툴** — Track Tour 1단계·Quick Start 끝(2026-12-09, 12-23). 남은 것:
     - **Look 적용 미리보기 렌더 캡처** (`docs/PROPOSAL_LOOK_CAPTURE.md`): 4절 `TrackLook` 임시 적용 + `RenderSettings` 복구를 다각도 PNG 도구로(agy 시각 검수·6번 FBX 도구 공용). Track Tour 2단계 `TrackLook` 토글(`docs/PROPOSAL_TRACK_TOUR.md`)과 함께.
     - Quick Start 미확인: 도메인 리로드를 끈 출격, 컴파일 에러 상태에서 시작 → 되돌림 경고, `EnteredPlayMode`↔첫 씬 `Awake` 순서, `LaunchDirect` 가드 테스트(선택). 클래스 이름은 `QuickLaunchWindow` 그대로(바꾸려면 `.meta` 이동 합의).
     - **공통 주의 · 보류**: 새 툴마다 `select-tests.ps1:69` 위에 전용 규칙 추가 필요, EditMode 가 Editor 어셈블리를 참조하지 않아 계산 로직은 런타임 순수 클래스에 둔다. 보류 — 주행·봇 튜닝 창(씬 값 §0 · `BotTuning` 코드 전용 규칙), TrackLook·사운드 편집기(빌더 코드가 원본이라 재빌드 시 덮임), 고스트 분석기(보안 v2 는 2026-12-18 끝 — 다시 열 수 있다), 러너 포즈 프리뷰어(2번 러너 요청서와 함께 판단).
9. **M7 (v1.0 밖, 다시 열 때 볼 것)**: 설계 요청서 초안 `docs/PROPOSAL_M7_MULTIPLAYER.md`(구현, M1~M6 확정, M7 미정)·`docs/PROPOSAL_M7_SECURITY.md`(보안, B1~B3 확정·B4·B5 미정) — 0단계 기준선은 끝났다(`DECISIONS.md` 2026-12-23 "M7 0단계 기준선", 고장 원인 둘). 설계 반영도 끝. 1단계는 묶음 넷으로 나눴고(구현 요청서 8-1) 묶음 1(8-2)은 구현·검증했다(`DECISIONS.md` 2026-12-23 "M7 1단계 묶음 1"). 묶음 2(8-3, 입력)도 구현·검증했다("M7 1단계 묶음 2"). 묶음 3(상태·종료, 8-4)도 구현·검증하고 리뷰를 반영했다("M7 1단계 묶음 3"). 묶음 4 는 4-a(시계·출발, 8-6)·4-b(방, 8-7)로 나눴고 판 번호는 2단계로 미뤘다(8-5). 4-a 도 구현·검증하고 리뷰를 반영했다("M7 1단계 묶음 4-a"). 4-b 도 구현·검증하고 리뷰를 반영했다("M7 1단계 묶음 4-b"). **1단계는 끝났다** — 완료 조건을 모두 시험이 단언한다("M7 1단계 완료 조건 대조와 빈 시험 5개", "M7 1단계 닫음"). 2단계는 묶음 넷으로 나눴고(8-8) 2-a(필드 코어, 8-9)·2-b(입장, 8-10)·2-c(설정·준비·판 번호·출발 격자, 8-11)·2-d-1(서버 필드와 상대 메시지)·2-d-2(상대의 모습, 8-12)는 구현·검증했다("M7 2단계 묶음 2-a"·"묶음 2-b"·"묶음 2-c"·"묶음 2-d-1"·"묶음 2-d-2"). 2단계의 묶음은 모두 끝났다. 완료 조건도 대조했고 어긴 것은 없다(8-13). **2단계는 끝났다.** 3단계 스파이크로 **M5 = C(필드 전체 예측)** 로 정했다(8-14 (7), 브랜치 `spike/m7-prediction`, 병합하지 않는다). 상대 그림 튐을 줄이는 두 가지도 쟀다(8-14 (8)). **다음**: 4단계(8-15) 끝 — 4-a 예측기(`DECISIONS.md` 2026-12-25 "M7 4단계 묶음 4-a")·다른 PC 3해시 비트 일치·4-b 필드 롤백 연결·Tier 1 교차 리뷰·사용자 직접 플레이 확인 끝(`DECISIONS.md` 2026-12-25 "M7 4단계 묶음 4-b"). **6단계 로비**는 구현이 끝났고(6-c 플레이 확인은 1절) 다음은 **7단계 마일스톤 v0.8**(준비 묶음 7-a 는 구현 끝, PC 두 대 확인은 1절 — 2026-12-29 "M7 7단계 준비 묶음 7-a". 유실이 큰 회선에서 판이 끝날 때의 끊김은 고쳤다 — 2026-12-29 "M7 7단계 준비 묶음 7-b", 남는 경우는 8-25 (6). 구현 요청서 5절: 4명·100 ms 체감·유실·다른 PC 간 일치, 게이트 전체 2회, `Device`, `NetRace`)이다(6단계는 8-18 의 셋으로 나눔. 첫 묶음 6-a 는 끝났다 — `DECISIONS.md` 2026-12-28 "M7 6단계 묶음 6-a". 6-b 대기실도 끝났다 — "M7 6단계 묶음 6-b". 6-c 결과와 다시 하기는 구현하고 리뷰를 반영했다 — "M7 6단계 묶음 6-c". 6-e 멀티 마무리는 구현하고 검증했다 — "M7 6단계 묶음 6-e". 6-f 글꼴 누수도 고쳤다 — "M7 6단계 묶음 6-f". 남은 것: C# 메모리가 판마다 약 3 MB 는다. 원인은 다 모른다(끝난 판의 `RaceClient` 를 붙잡는 에디터 전용 경로 하나를 찾았고, 다른 경로가 없는지는 확인하지 못했다). 플레이어 빌드의 메모리, 화면을 처음 열 때의 끊김, 오래 켜 둔 뒤의 글자, 플레이를 시작할 때마다 글꼴 둘이 더 남는지는 보지 않았다.) 또는 추후 플레이 개선(2절 1번). 4-a 에서 남은 것: 틱당 할당 8번(8-15 "4-a 결과"). 4-b 에서 남은 것: 느린 PC 4월드 조립 시간, 추후 플레이 개선 3건(2절 1번). 2-d-2 에서 남은 것: 출발 0.2초 안의 착지 자세 조건이 상대에게는 없음, 고스트를 만들다 실패하면 앞서 만든 고스트가 남음(`race.load-failed` 로 나감), 멀티에 커스텀 트랙을 열면 5~8명 격자의 출발 높이 보정 다시 보기, `RemoteGhost.Initialize` 의 모형 검사를 `RunnerVisual.TryValidate` 로 맞추기(지금 호출 경로에서는 일어나지 않음). 2-d-1 에서 남은 것: 다른 PC 의 LAN 접속(사용자 확인, 서버 `-raceListen 0.0.0.0 -racePassword <암호>`, 클라 `-raceAddress <서버 PC 주소>`), `tools/select-tests.ps1` 의 `Race/` 규칙에 `RaceBotTests` 더하기(고치려면 합의), 상호작용을 켠 채 유실이 있는 레이스와 5~8명(미측정). 독립 검토의 제안: 필드가 고장 난 틱에 만든 상태·결승 메시지가 내보내기 전에 나감, 시험의 빈 곳(자세 시험의 `GrappleEmpowered`·러너 접촉 번호, `RecordField` 의 전제가 실패할 때 뒷정리), `select-tests.ps1` 의 `Visuals/` 규칙에 Net 시험 더하기(2-d-2 부터 고스트가 그 폴더에 기댄다). 2-b 에서 남은 것: 없음(유실 회선의 입장은 7-a 에서 시험했다). 2-c 에서 남은 것: 클라가 씬 읽기 자체에 실패하는 경우의 시험이 없음, 느린 PC 의 조립 시간(이 PC 는 1초 미만, 제한 30초), 서버나 조립기 오브젝트만 파괴되면 읽던 추가 씬이 남을 수 있음(`RaceWorldLoader.Cancel`), 2-a 에서 남은 것: 옛 위치를 가리키는 시험 주석 — `ChainRushDraftTests.cs:15-16`(`RaceField.FindDrafts`·`FindCatchups`), `BotLapBenchTests.cs:435`·`:567`(`RaceField.cs:218`). `Runtime/Net/` 은 `Protocol/`·`Server/`·`Client/` 로 나눴다("`Runtime/Net/` 폴더 분리"). 새 파일은 그 안에 둔다. 4-a·4-b 에서 남은 것: 멈춘 뒤 상대 러너가 한 번에 크게 움직임, 클라 → 서버만 막혔다 몰려올 때의 `ClientGuard` 한도, `Update` 안의 할당(4-a·4-b 의 예외로 승인됨), 통지 없이 사라진 서버를 고장으로 알림, `RaceNetwork.Destroy` 의 정리 예외, Relay 를 붙이기 전 전송 계층이 스스로 꺼지는 경우, 시험 도우미 `Until` 중복. 미확인(4-b): 강제 종료된 클라의 감지 시간, 다른 PC. 미확인: 화면 떨림, 멈춤 다음의 697 ms 프레임. P3 C1 마무리 측정(3인+·100 ms·유실·모바일/IL2CPP), 롤백 재실행 중 효과음(`docs/NEXT_REQUESTS.md` RF2 2-1), C1c 따라잡기 S+L 상한, 스냅샷 코덱 버전·`FindDrafts` 롤백 순서·멀티 드래프트/견인·`Runtime/Net/` 수신 경계 5건(`docs/PROPOSAL_SECURITY.md`). MP1 이 격리 월드라 서버 공유 월드 재작성 불필요. **5단계(표현)는 끝났다** — `DECISIONS.md` 2026-12-28 "M7 5단계 표현". 남은 확인 하나는 1절 "플레이 확인 대기". `Runtime/Net/` 이나 프로토콜을 고치면 네트워크 시험 전에 플레이어 빌드를 새로 만든다(지금 빌드는 7-b 전체 게임 빌드, 프로토콜 5). 4인 시험의 간헐 실패(8-17)는 끝났다. 8-17 에서 남은 것: 2인 시험의 `Corrections` 상한이 추측 보정으로도 깨질 수 있음(미확인), 공격 시험 2건의 입력 수 하한이 느린 PC 에서 모자람, 추측이 맞은 틱의 일회성 오류는 세지 않음(알려진 한계) — `DECISIONS.md` 2026-12-28 "M7 8-17".

## 3. 사용자에게서 아직 받지 못한 것

플레이 확인 대기는 1절 끝에 있다.

- **다시 만들 것**: STADIUM·SKYWAY·PALM 트랙 소리(FINGER 만 반영), PALM 구간별 바닥 2단계(마을 돌길·다리 콘크리트), 쇠사슬 효과음 MP3→원본 WAV 교체 여부(`DECISIONS.md` 2026-11-07), SUMMIT 리뷰 후속(`DECISIONS.md` 2026-11-06).
- **씬 값 저장 (사용자 몫, 에디터)**: `ChainRushCircuit`·`ChainRushTestBench` 의 `turnSpeedLoss` 를 0.1 로 저장하면 `RunnerMotor.turnSpeedLossScale` 제거 가능. `slingTurnRate: 90` 은 다음 저장 때 정리.
- **보류 결정**: 헤딩 범위 제한(계속 꺾으면 뒤로 돔 — `DECISIONS.md` T2a).
- **단발 에러 (미확인)**: `TrackDefinition: pole 0: the offset -20 must be within the road (6.0 m there).` (2026-11-04 1건, 재현 안 됨).
- **브랜치 삭제**: D:/PCUBE 로컬 병합 완료 브랜치는 그 PC 에서 `git fetch --prune` 뒤 `git branch --merged dev` 로 정리(`spike/mp1-isolated-worlds` 보존).

## 4. 작업 흐름 메모

- **장식 킷·재빌드**: `ExteriorKit.KitMesh` 는 슬롯 1개·원점 가운데를 검사. FBX 내보내기는 `use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True`(Blender −Y → Unity +Z). 새 FBX 는 `.meta` 없이 복사해 Unity 가 GUID 를 발급하게 한다. 재빌드의 프리팹 fileID·`TrackLook` 빈 줄 diff 는 내용이 같으면 커밋하지 않는다. 렌더 이상 시 에디터 재시작(또는 미리보기 씬 인스턴스만 메시 `Object.Instantiate` 사본으로 바꿔 찍는다). Blender `read_factory_settings` 는 애드온 연결을 끊으므로 금지. 상세 레시피는 `docs/archive/HANDOFF-2026-11-30.md` 4절.
- **레이스 모습으로 보기**: 미리보기 씬에 `TrackLook` 의 하늘·해·앰비언트·안개를 입히고 `RenderSettings` 는 try/finally 로 되돌린다(2026-12-01 "PALM 물가").
- **마일스톤·패치 태그**: `TitleScreen.Version`·`README` 갱신, 절차는 `docs/RULES/BRANCHING.md` §9-2 마일스톤 조건 ③. GIF 캡처 뒤 봇 결승 임시 기록 확인.
- **`dev` 병합**: 훅은 `dev`/`main` 의 `git commit` 만 막는다(`merge --no-ff -F` 허용). 충돌은 기능 브랜치에 `dev` 를 먼저 병합해 해결.

## 5. 환경 메모

- **리포 이름 `ProjectRun`**(코드·`productName` 은 `ProtoHarness` 유지; D:/PCUBE remote URL 확인).
- **에디터 버전**: 두 PC 모두 6000.3.25f1. `C:/Users/User/Desktop/PCUBE` 작업 트리에 자동 변경(`ProjectSettings.asset`·`ProtoHarness.slnx`·PalmTower `.mat`·줄바꿈만 다른 파일)이 남을 수 있다 — 커밋 금지, 보고에 실제 버전 명시. 시작 전 `git fetch`·`git status -sb`.
- **에디터·테스트 주의**: Refresh·테스트 전 `EditorApplication.isPlayingOrWillChangePlaymode` 확인(플레이 중 금지). 에디터 닫힘 시 `Temp/UnityLockfile` 확인 후 batch mode(§4-3 B). 결과 XML 은 `Path.GetTempPath()/ChainRush-PlayMode-results.xml` 단일 파일(실행마다 `tools/test-runs.ps1 -Record`). Unity MCP 는 도메인 리로드마다 수 초 끊김·`System.Reflection` 차단, 컴파일 확인은 `Editor.log` `Tundra build`.
- **인게임 개발자 도구**는 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 로 감싼다(현재: 서킷 제작기). 앞으로 추가하는 것도 같다. 배포 빌드는 `File > Build Profiles` 의 `Development Build` 를 끈다(2026-12-10 "서킷 제작기 2-B").
- **빌드·git 기타**: 플레이어 빌드는 `ProjectSettings`·`Assets/Settings/*.asset` 를 자동 변경(파일 지정 복구). `Assets/DefaultNetworkPrefabs.asset` 커밋됨, `.codex/agents/` 수정 표시는 `autocrlf`. 세션 기록 보존은 사용자 `~/.claude/settings.json` `cleanupPeriodDays: 365`(양 PC). GitHub Desktop `.git/index.lock` 은 실행 중인 `git.exe` 없을 때만 삭제.
