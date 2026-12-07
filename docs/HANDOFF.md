# 다음 작업 지시서 (인계)

> **다음 세션이 이어받을 일만 적는다.** 규칙은 `CLAUDE.md` 와 `docs/RULES/`, 결정 이력은 `docs/DECISIONS.md`·`docs/archive/DECISIONS-*.md`, 설계는 `docs/DESIGN.md`, 구조는 `docs/ARCHITECTURE.md` 가 원본이다.
> 이 문서는 구현 승인이 아니다. 다음 작업도 §3-2 합의 요청서부터 시작한다. 갱신 절차(ⓐ~ⓓ)와 `HANDOFF:` 줄은 `docs/RULES/BRANCHING.md` §9-2.
> 옛 판 보관: 1차(2026-10-05~11-12) `docs/archive/HANDOFF-2026-11-12.md`, 2차(2026-11-12~11-30) `docs/archive/HANDOFF-2026-11-30.md`.

## 1. 지금 상태 (2026-12-01)

- **마일스톤**: **v0.7 (M5)**·**v0.7.1**(`main` 태그 끝, `git log --merges -1 main`). **v1.0 = PC 싱글 + 봇전(M5 까지), 하네스 실험 공동 주목적** — UI 는 IMGUI 유지, `Runtime/Net/` 은 컴파일만, 멀티(M7)·모바일·아이템전은 v1.0 밖(`DECISIONS.md` 2026-11-12 "방향 재설정"). 다음 태그 **v0.8 = M7 멀티 재개**(열 때 v1.0 범위 재확인, `docs/DESIGN.md` §5-1).
- **완료 상태 요약** (상세·수치·검증은 `DECISIONS.md` 와 `HANDOFF-2026-11-30.md`): 봇전(MP1~MP2·난이도 3단계·드래프트·추월 1차·견인·가속 조향 상한), 러너 캐릭터 1~4단계, 건물 킷 v2(K8~K11)·5트랙 자기 조명·장식 보충(SUMMIT·FINGER·SKYWAY·PALM 1~2단계), 로비 B 팔레트·후속 ①~⑤·타이틀 러너 색·부스터/봉 표시, 하네스(Codex 계약·agy 편입·`agent-relay`·sparse worktree·`unity-reviewer` 4단·`select-tests` 보강·보안/서킷 제작기 1단계 요청서).
- **보존 브랜치·스태시**: origin 현황은 `git fetch --prune` 뒤 git 으로 구한다(§9-2 ⓓ). 미병합 보존: origin `docs/mp2-contact-brief`, 로컬 `spike/mp1-isolated-worlds`(8인·프레임 재측정용). D:/PCUBE `stash@{0}` "MP2a 중복 구현"(불필요 시 삭제). 큰 작업 전 다른 PC 에 미푸시 작업이 있는지 사용자에게 묻는다.
- **플레이 확인 대기** (`gameplay-designer` 가 이 절을 읽는다):
  - 2026-11-17 일괄 확인 뒤 미답: SUMMIT 지름길 표지판 화살표 방향 — 해당 작업 때 묻는다. (튜토리얼 그림 2건은 2026-12-02 U2a·U2b 로 답해 반영, `DECISIONS.md` 2026-12-02 "UI 시각 결함 1단계")
  - 2026-12-02 UI 1단계·2026-12-04 튜토리얼 표시 개선 미확인: PALM 드래프트 바람 선(흰색 줄이고 테두리), 레이스 HUD 작은 글씨 그림자, 튜토리얼 회전 그림·이동 단계 봉 표시/3D 준비 링 숨김·보라 목표 색·`GOAL` 표기·설명 그림 8종·3D 준비 링 크기/굵기, 로비 초상 MipMap.
  - 최근 기능 미확인: 드래프트 추월 1차(`feature/bot-draft-pass`), 견인(부스터 없는 스윙·Easy 봇 따라붙기·같은 실력 추월), FINGER 1단계 주행 여부, PALM 트랙 조명 실제 레이스·마을 바닥 붉기.
  - 2026-10 미답(조작 변경 뒤 재질문은 사용자 몫): SKYWAY 2랩·고가 슬라럼, 코너 중간 Shift·후진 중 봉 걸림, ↓ 후진·스윙 중 ↑, 그래플 구간(`GrappleController.minHangHeight` 1.05), 다른 러너 매우빠름·STADIUM 고스트.

## 2. 다음 작업 (각각 §3-2 요청서부터, 사용자가 고른다)

0. **마일스톤 선택**: v0.8(M7 멀티, 9번) vs 싱글 다듬기(1~8번). M6 에서 뺀 헤어핀·그래플 트랙·종합 맵은 마일스톤 미정(`docs/DESIGN.md` §5-1). MP3 는 재생만 끝났고 여러 레이서 롤백은 M7(`DECISIONS.md` 2026-11-18 "MP3 범위").
1. **봇전·드래프트·견인·조향 후속 (시뮬/봇)** — **요청서 초안 작성·Codex PASS** (`docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, 2026-12-01, Phase A 무동작 정비·테스트 공백 → Phase B 기준선·진단 → Phase C 개선, B1~B3 확인 후 착수):
   - **난이도 디벨롭·기준선 재측정**: 드래프트·견인·회전 상한 반영 뒤 `docs/BOT_TUNING_LOG.tsv` 기준선 재측정과 난이도 폭·트랙별 차이·봇 성향 디벨롭(요청서 필요). 측정·루프 절차는 `DECISIONS.md` 2026-11-15 "MP2 ④ 봇 난이도"·`HANDOFF-2026-11-30.md` 2절 1번.
   - **미해결 이상치·진단**: SUMMIT Normal 시드 4(`90.38 s`, 지름길 이탈 여부), 드래프트 끊김 98·회전 상한 뒤 스윙 끊김 `86→118` 원인 분리, SUMMIT Hard 선두–꼴찌 격차(233 m) 원인, Hard 봇 STADIUM 코너 진입, Normal PALM 감속 뒤 빨라짐, 부스터 끝 단계 점프(`36.7→59.6`), 부스터 22~24 m/s 64~66 °/s 출처(`SUMMIT s452·s708`, `PALM s1775`).
   - **표시·규칙·테스트 공백**: 견인 화면 표시 없음, 드래프트 수치(12 m·쿨타임 표시·이탈 0)·PALM 틈 점프/SKYWAY 겹침 실주행·밝은 트랙 바람 선 구분(2026-12-02 흰색 줄이고 테두리, 화면 미확인)·agy 시각 검수·소리 청취·OnGUI 프레임, 스윙 쿨타임 후속(모든 시도 쿨타임 재검토·`BotTuning.ContactRehookTicks` 중복·사후 리뷰), `RaceField.Initialize` 견인 배율 거부 PlayMode 테스트, 추월 훅 연기·지름길 반폭 단위 테스트, 테스트 헬퍼 `Place` 3곳 통합, 리뷰 두고 온 제안(`RaceBot.cs`·`RaceField`·`GuardContact.TurnOut` 60 °/s·`FindDrafts` 투영 3→1 — `DECISIONS.md` 각 항목).
2. **러너 캐릭터 Unity 반영 — 미확인·후속** — **요청서 작성·Codex 반박 반영** (`docs/PROPOSAL_RUNNER_FOLLOWUP.md`, 2026-12-01, N1~N4 확인 후 착수; `DECISIONS.md` 2026-11-16·17):
   - 미확인: URP 바이저 광택(`Complex Lit` 전환 필요), 키 보간 접지·발 미끄럼·OMEGA 어깨 관통(`Idle 0초` 포함), Animator→줄 갱신 순서, 왼쪽 봉 포즈·`PoleSwingEdge`, 열린 얼굴(`RaceAssembler.openFace`) 로비 UI. 중앙 프리뷰는 12-01 검수 양호, 하단 초상 계단은 2026-12-02 MipMap 으로 해소(UI 1단계). `feature/runner-unity-bump` 사후 리뷰(선택).
3. **아트·조명 후속** — **요청서 작성·Codex 반박 반영** (`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md`, 2026-12-01, A1~A5 확인 후 착수; `docs/ART_REQUEST_PROPS.md`, `DECISIONS.md` 2026-11-16·19·20·30):
   - 소품·킷: SUMMIT 지름길 표지판 `Beam("Arrow")` 킷 교체(화살표 방향 확인과 함께), `FacadeKit` 차양·발코니 미연결, `BuildingKit` 5종 처분, K8~K10 사후 Codex 리뷰(선택), K2·K7·K6 보류. K10(`SkywayEnvironmentBuilder` 리뷰 제안 3건)·K11(오두막 옆 창/장작 분포·디딤단) 두고 온 항목은 `DECISIONS.md` 2026-11-20.
   - 트랙 조명(5트랙 완료): agy 검수 지적 — STADIUM 그늘 관중석 뭉개짐·해 방향(`TrackLook` 해 방향 또는 수평 앰비언트), 상대 월드 `Light` `Awake` 에서 끄기(`RaceAssembler.cs:112-117`, 가설), FINGER=PALM 동일값. STADIUM·SUMMIT `UseLight` 조명값 단언 부재, `ChainRushSceneBuilder.cs:185`(TestBench) 앰비언트, PALM 타워 벽 질감.
4. **프레임 측정 후속** — **Phase A·A-2 끝** (`feature/perf-bench-phase-a`, `feature/perf-bench-phase-a2`, `docs/PROPOSAL_PERF_PROFILE.md` P1~P3=(a), `DECISIONS.md` 2026-12-05 "프레임 측정 Phase A"·"Phase A-2"): `ChainRushRaceFieldTests` 의 `[Explicit]` 벤치 4종(`Bench_Frame_StartLine`·`Bench_Frame_Driving`·`Bench_Frame_BotRaceOfFour`·`Bench_Frame_Minimap`)으로 출발선·주행 20 s·봇전 4명(로딩 11프레임, 셋째 복사본 `#9` 471~587 ms 포함)·GPU/present/VSync 마커·미니맵 ON/OFF ABBA(952×567, 6000.3.25f1)를 실측했다. 벤치는 에디터를 앞에 두고 `testNames` 로 돌린다.
   - 남은 것:
     - 측정 보강: 해상도 ABBA(768×432 vs 1600×900).
     - 원인 조사·최적화(별도 합의):
       - **미니맵 IMGUI 비용 — `GL.QUADS` 단일 배치 + 삼각형 사전 베이크 적용** (`feature/perf-minimap-texture`, `DECISIONS.md` 2026-12-06): `setPass` 를 FINGER `+375→+8.2~9.0`·PALM `+184→+6.2~10.3`·STADIUM `+180→+1.4` 로 줄였다. 합격 기준은 2026-12-07 에 **"미니맵 마커 프레임 단위 합계 p99 ≤ 0.5 ms 그리고 `dt` p50 ≤ 0.5 ms"** 로 다시 바꿨다(사용자 "권장대로"; 그 전 `GUI.Repaint` p99 기준은 같은 코드 PALM 에서 `+0.66~−0.35 ms` 로 흔들렸다). **PALM 잔여 비용 원인 분리 끝·합격** (`feature/perf-minimap-palm`, `DECISIONS.md` 2026-12-07): 부분별 `ProfilerMarker` 로 미니맵 합계 p99 `0.20~0.22 ms`, 최적화 Phase 2 안 함. 남은 것: **`batches` 분할 기준**(`batches − setPass` 가 점 수와 같이 커짐, `GL.QUADS` 즉시 모드 분할 가설 — Frame Debugger 수동 확인), 마커로 재지 않은 미니맵 비용 유무(새 기준의 한계, PALM `GUI.Repaint` p99 ON−OFF `+0.6 ms` 대 원인), 벤치 보고 `frames swinging` 앞 구간 누락(이전부터), `Sprites/Default` 플레이어 빌드 포함·GC 0 B(Phase B), 사용자 화면 시각 확인.
       - 봇전 로딩: 레이스·장식 씬 로드 프레임 1.5~3.3 s, 복사본 3개 각 0.44~0.59 s, 로딩 중 `GUI.Repaint` 0.5~0.6 s·GC 65~73 MB.
       - SKYWAY 가 가장 무겁다(`16 Ground streets` 만으로 CPU main +1.6 ms·GPU +1.9 ms, dt 약 3~4 ms).
       - SUMMIT 봇전 p99 30 ms.
       - 공통 GC 21 KB/프레임·`GUI.Repaint` 1.5~3.2 ms(에디터 몫 미분리).
     - Phase B: 플레이어 빌드·D:/PCUBE PC(에디터 몫 제외한 미니맵 GC 0 B·공통 GC·GUI 확인).
5. **서킷에서 쓰지 않는 코드 정리** — **Phase A·B 구현·검증·교차 검토 완료** (`feature/cleanup-unused-phase-a`·`feature/cleanup-unused-phase-b`, `docs/PROPOSAL_UNUSED_CLEANUP.md`, `DECISIONS.md` 2026-12-04 두 항목, C1~C4=(a): 표면 공격·체력·`CourseTarget`·테스트 6건 + 코어 `RacerState`/`SimSnapshot`/`SimSnapshotCodec`/`TickInput`/`InputLatch`/`TickInputCodec` bit 2 예약/`InputLogFile` v3→v4·`RunRules`/`RunRules_Default.asset`/`RunRulesTests`/`M_Hazard.mat` 삭제·`select-tests.ps1`·새 서킷 지문 **`0x1E5504DE6FBF58B6`** 주행 불변 증명·Device 4/4 통과). 보호 파일 `Enemy` 문구 정비 끝(`docs/verification-env-enemy-sync`, `DECISIONS.md` 2026-12-05 "규칙 문서를 도구·코드에 맞춤"). 남은 것: 에디터 6000.3.25f1 확인, `NetRemoteTests.cs:244` 구형 주석 정리(선택, Unity 검증 브랜치).
6. **작은 후속 (`fix/` 묶음)** — `docs/PROPOSAL_FIX_BATCH.md` 6건(튜토리얼 링 누수·Release 막힘·줄 감기 안내·3단 테스트명, Audio 가드/중복/`UnloadAudioData`, `DrawReady` 옛 문구, SUMMIT 틈 건너편 복귀 테스트, `TestCallbacks` XML 타임스탬프 사본) **완료**(`fix/small-followup-batch`, `DECISIONS.md` 2026-12-01). 남은 것(`docs/PROPOSAL_ART_LIGHTING_FOLLOWUP.md` Phase 2 에 통합):
   - FBX 복사→임포트→확인→렌더 도구, `ShortcutSign.fbx` 트랙 배치.
7. **하네스·규칙 후보 (`.claude/`·`tools/` 별도 합의)** — 요청서 `docs/PROPOSAL_HARNESS_FOLLOWUP.md`(2026-12-01). **Phase A·B 끝**(Phase A: H1=(b)·H2=(a), `docs/harness-followup-a`, `DECISIONS.md` 2026-12-06; Phase B: `fix/select-tests-phase-b`, `select-tests.ps1` `LapCounter`·`TrackLook` 매핑 2건 보강, `DECISIONS.md` 2026-12-06): relay 종료 코드 문구·`OnValidate` 영향 평가 줄·`unity-architect` `docs/RULES/` 금지·`harness-cost.py` 셸 읽기 집계와 RULES 문서별 읽기 절·`agent-relay` 실제 CLI 실패 1회 실측. 남은 것: **RULES 분할 합의** — 문서별 읽기 실측(분리 뒤 8세션: `SUBAGENTS.md` 24.5k자·확인된 읽기 12회(4세션)+판별 불가 3, `WORKTREE.md` 15.4k자·확인된 부분 읽기 1회+판별 불가 3; 셸 읽기는 복합 명령 안이면 판별 불가로 따로 센다; 확인된 읽기는 하한, 확인+판별 불가는 상한; 알려진 한계 3건(백그라운드 `&`·하이픈 heredoc 표식·복제 기록의 "읽은 세션" 부풂)이 있어 세션 묶음 기준도 그때 정하고, 셸 해석을 더 고치려면 해석 방식부터 다시 합의)을 근거로 `SUBAGENTS.md`·`WORKTREE.md` 분할 여부(표본 8세션, 며칠 더 쌓아 `harness-cost.py --all-worktrees --since 2026-12-05` 로 다시 본다), H1=(a) 5종 삭제(별도 일괄 승인).
   - **비용·에이전트** (`DECISIONS.md` 2026-11-13 항목의 11-27 정식 재측정·11-30 고정 비용 분해; 2026-12-01 `tools/harness-cost.py` 마일스톤·`read_deltas`·`--breakdown`·sparse `default_root`·CLI 계약 보강 및 `tools/test_harness_cost.py` 11건 추가): 대화형 첫 요청 `68.1k` 중 75%+ 가 Claude Code 고정분이고 초반 `HANDOFF.md` Read(`+22~33k`)가 최대 절감원 → 이번 2차 다이어트 반영. 남은 후속: 76세션 파견 0회 `.claude/agents/` 5종(`unity-explorer`·`unity-architect`·`unity-verifier`·`unity-implementer`·`gameplay-designer`, `first_ctx` 몫 ~0.6k·주 비용은 규칙 동기화 유지보수) 정리 여부(보호 파일 합의), `MEMORY.md` 정리(사용자 PC 설정). `CLAUDE.md`·`AGENTS.md` 축소는 2026-12-05 끝(`DECISIONS.md` 2026-12-05 "CLAUDE.md 압축"). 2차(요청마다 RULES 통독을 부르던 트리거 좁히기, `BRANCHING.md` §9-4 → `WORKTREE.md`, 래퍼 실행 상세 → `WRAPPERS.md`)도 같은 날 끝(`DECISIONS.md` 2026-12-05 "CLAUDE.md 압축 2차 — 트리거 좁히기와 RULES 분리"). 같은 날 이 프로젝트의 미사용 MCP 5개(`claude-artifacts`·`claude-in-chrome`·claude.ai Notion·Google Drive·Claude Docs)를 사용자가 `/mcp` 로 껐다 — `~/.claude.json` 의 이 프로젝트 칸 `disabledMcpServers`(프로젝트 단위, Claude Code 2.1.337 바이너리 안내문·`Cf()` 로 확인). `/context` 실측 끝(CLAUDE.md 14.1k → 6.9k 토큰, `DECISIONS.md` 2026-12-05 "CLAUDE.md 압축" 남은 것). **남은 것**: Codex·agy 세션 초기 로드 실측(확인 못 함), claude.ai Gmail·Calendar·Figma(미인증, 각 ~0.4k)·Chrome 전역 기본값(`claudeInChromeDefaultEnabled`)·동기화 스킬은 그대로.
   - **모델 배정·Orca 서브 세션** (`SUBAGENTS.md` §7-0, `WORKTREE.md` §9-4 6·7, `DECISIONS.md` 2026-12-02 "작업별 모델 배정과 Orca 서브 세션"): 1단계 규칙·훅 반영, §9-4 6 시범 통과(2026-12-03, 서브 자동 파견 가능). Orca 권한 기본값은 사용자가 `own` 으로 바꿨다. Antigravity 메인 세팅(§7-0·§7-5·§7-6·§9-4 6, `DECISIONS.md` 2026-12-03 "Orca Antigravity 메인 세팅") + Blender MCP `5.2.3 LTS` 연결·모델링·FBX 내보내기 실증 완료(`DECISIONS.md` 2026-12-03 "STADIUM 장식 보충·경량화"; 주의: `read_factory_settings` 는 애드온 연결을 끊으므로 금지). 남은 것 — Orca 새 워크트리는 sparse 프리셋 + 설정 스크립트 확인(§9-4 7, `DECISIONS.md` 2026-12-03 "Orca 새 워크트리는 sparse 프리셋으로") — 프리셋 exit 0 뒤 에이전트 시작은 2026-12-05 실증, 묶음 B(`docs/PROPOSAL_ORCA_BUNDLE_B.md` B1~B6=(a)) Phase 1·Phase 2(보호 문서, `docs/harness-rules-sync`) 끝, 교차 검토 대칭화 R1=(a)(`구현: antigravity` → 공통 `codex`, Tier 1·하네스만 `claude` 추가) 반영(`DECISIONS.md` 2026-12-05 "하네스 보호 문서 정합화"). 남은 것: `--base` 없는 체크리스트 초점 Codex 리뷰 형태 첫 실행 확인, TOCTOU 한계(`DECISIONS.md` 2026-12-04 "Orca 묶음 B Phase 1"), 구현 병렬 2단계 요청서, 비-sparse Orca 트리 `nautilus`·`ridgehead` 정리(승인 뒤).
   - **Antigravity·중계** (`SUBAGENTS.md` §7-6): 시범 ②(다음 아트 킷 렌더 검수 1건), `.agents/` 정의(시범 뒤), `agent-relay.ps1` 실제 CLI 실패는 `--resume` 없는 세션 1건(exit 13)만 봤다 — 타임아웃·`is_error=true` 실제 경로는 미관측(`DECISIONS.md` 2026-12-06), `docs/RULES/CODEX-AGY.md` 미확인(`allow`·`ask`·훅 실패, 2026-12-05 `AGENTS.md` 에서 옮김).
   - **sparse worktree·`unity-reviewer` 4단** (`WORKTREE.md` §9-4, `DECISIONS.md` 2026-11-28): 미확인 — `codex-unity.ps1` sparse 사용, Codex `/hooks` 신뢰 화면, 훅 실패 동작, linked 트리 `agy-run` 위반 탐지(`config`·`info/exclude`·`hooks`·`config.worktree`·`.git`·ref)와 `-Role fix`·`-Resume`, `guard.ps1` `Invoke-GitQuery` 타임아웃. `guard.ps1` `onFailure: block` 지원 여부·재리뷰 6건/3차 대응 재리뷰. Tier 표 5~10건 적용 뒤 100줄 문턱·경로 재검토.
   - **검증·테스트 도구**: `tools/test-runs.ps1` 환경 검사는 `dev` 반영·`VERIFICATION.md` §4-4 "실행 기록" 문구 갱신 끝(`DECISIONS.md` 2026-12-05 "규칙 문서를 도구·코드에 맞춤"). 이 PC 도 2026-12-05 부터 Unity `6000.3.25f1` 로 연다(`Application.unityVersion`; 프레임 측정 Phase A). `select-tests.ps1` Phase B 보강 끝(`fix/select-tests-phase-b`, `DECISIONS.md` 2026-12-06). 남은 것: `Device` 테스트 미실행 원인(다음 마일스톤 XML 갱신 확인), 실제 AI 패키지 경고 발생 시 `TestLogs.AssertNoUnexpected()` 통과 확인.
   - **Codex·기타 미확인**: `codex-unity.ps1` 10 뒤 `-ResumeLast`·사용량 소진 출력, `codex-wait.ps1` 10분 무활동(3)·자정 넘김, `codex -c mcp_servers.blender.enabled=true` 실호출, D:/PCUBE Unity relay 2개 해소 경위, `unity-reviewer` 작업 트리=HEAD 실제 파견 기록, SessionStart `resume` 트리거·서브에이전트 훅.
8. **사용자가 적은 기능·콘텐츠 후보** (범위·순서는 각각 §3-2 요청서에서):
   - **맵별 장식 보충**: SUMMIT(1~3단계)·FINGER(1단계)·SKYWAY(1단계)·**PALM 바닥 1단계**(`feature/palm-coast-ground`, `DECISIONS.md` 2026-11-30)·**PALM 물가·파라솔·2단계 소품**(`feature/palm-shore-parasol`·`feature/palm-coast-props`, 새 킷 K13 `CoastKit`, `DECISIONS.md` 2026-12-01 두 항목) 끝.
     - 앞 세 트랙 남은 것(상세·사후 리뷰는 `DECISIONS.md` 2026-11-21·22): SUMMIT(덤불 각·풀 색·소품 크기/밀도·이정표 방향), FINGER(s300 민벽 옆면·나무 고른 간격·2단계 안쪽 땅/잔디), SKYWAY(도로 옆 빈 포장·잔디 블록·고가 아파트 옆면 칸·바퀴 정점).
     - PALM 남은 것(`DECISIONS.md` 2026-12-01 두 항목): 3단계 후보 마을 뒤 빈 바닥, 바위섬 2개뿐(열린 물 판정 여유가 커서 후보가 빠진다), 다리 2 위 코너 화살표판이 바다 위(`CornerBoards` 가 땅을 보지 않음, 이전부터), 항구 배는 타워에 가려 길에서 거의 안 보임. 미확인 — 플레이어 빌드·봇전 상대 월드·프레임(정점 855,540)·p99 25.83 ms. 두 브랜치 리뷰 대응 코드 재리뷰 안 함(선택).
     - 장식 저장 묶음(`ExteriorAssets.SavePrefab`, 전 트랙 공용) 남은 것: 새 메시 고아 경로·메시 하나만 복원 실패 경로 미실증, 자동 테스트 없음(EditMode asmdef 가 Editor 어셈블리를 참조하지 않아 첫 사례), 재질이 0개가 되면 병합 메시가 참조 없이 남음(이전부터).
     - **STADIUM 장식 보충·경량화 완료** (`feature/stadium-decor`, `DECISIONS.md` 2026-12-03 "STADIUM 장식 보충·경량화 및 Blender `StadiumKit`"): Phase A(렌더러 `1,051→237`, `08 Upper bowl` `690,220→202,692`) + Phase B(K1 코너 화살표·코너 외곽·직선 안쪽·갭 진입·인필드 `StadiumKit` 4종) 완료. 미확인: 리뷰 수정 커밋(`2d7971c`) 재리뷰(선택), 게임 실행 화면 실시간 `drawCalls`/`verts`, 에디터 6000.3.25f1 확인.
   - **UI·이펙트 후속** (`docs/PROPOSAL_UI_VISUAL_FIXES.md`): **Phase A 끝**(`feature/ui-visual-fixes`, `DECISIONS.md` 2026-12-02 "UI 시각 결함 1단계" — 화면 밖 봉 화살표 잘림·바람 선·작은 글씨·튜토리얼 회전 그림/봉 표시·초상 MipMap). 남은 것:
     - Phase B: 타이틀 오른쪽 러너 그림·색 전환(전환 시점·그림 소스 합의부터, U4).
     - **3D 봉 준비 링 가림 수정 · 튜토리얼 표시 개선 완료** (`feature/tutorial-visuals`, `DECISIONS.md` 2026-12-04 — T1(a)·T2(a)·T3(c)·T4(a) + Codex P2 쿨타임 가드 반영, 전후 렌더·IMGUI 비교 캡처 확인). 미확인: 실제 플레이 화면 대비·`Goal` 그림 빛기둥과 `GOAL` 글자 겹침/가장자리 `GOAL` 클리핑(P3, 선택)·에디터 6000.3.25f1 확인.
     - OnGUI 문자열 `GUI.Label` 할당(`ShadowLabel` 은 두 번 부름)·HUD `GUIContent` 캐시(Codex 2026-12-02, 엔진 소스라 확인 못 함), `DrawDraftWind` 블록 182→364 의 프레임 영향 — 4번 프레임 측정과 함께.
     - 플레이어 빌드·프레임·몸 발광(선택). OMEGA 어깨 관통은 2번 러너 요청서.
   - **화면 미니맵 — 구현·리뷰 반영·사용자 플레이 확인 끝** (`feature/ui-minimap`, `docs/PROPOSAL_UI_MINIMAP.md`, `DECISIONS.md` 2026-12-04 "화면 미니맵"; 작업대 문구 `TEST BENCH` 도 반영). 남은 것:
     - 프레임 최적화(`feature/perf-minimap-texture`, `DECISIONS.md` 2026-12-06): `GL.QUADS` 단일 배치 + 플레이어 삼각형 사전 베이크 반영. 새 합격 기준(`GUI.Repaint` p99 ≤ 0.5 ms · `dt` p50 ≤ 0.5 ms)으로 FINGER 합격, PALM 은 2026-12-07 마커 합계 기준으로 합격(4번). GC 0 B·`Sprites/Default` 플레이어 빌드 포함은 Phase B 에서 최종 확인.
     - 트랙 선 10 px 화면 재확인, 실제 `Tab` 키 경로·앱 재실행 뒤 자리 유지, 범위 밖 상대·고스트 제외 테스트, 지름길·고가 deck·갭 점선 실제 캡처, 반영 커밋(`a804462`·`48f915b`) 재리뷰(선택), M7 멀티 상대 연결(자리만 둠).
   - **보안(값 변조·치트 방지) 1단계 — 요청서·방향 확정 끝** (`docs/PROPOSAL_SECURITY.md`, 2026-11-30, 검토 `claude` PASS): 싱글 "어렵게 만들기"(HMAC-SHA256 + `BestRecords`/`GhostTrace` v2·타당성 검사·구형 초기화·격리), 멀티 M7 분리. 착수 시 3절 합의 요청서 승인 후 Claude 메인 트리(Tier 1).
   - **서킷 제작기 1단계 — 요청서·방향 확정 끝** (`docs/PROPOSAL_CIRCUIT_MAKER.md`, 2026-11-30, 검토 `claude` PASS): 공용 JSON+해시·자동 닫힘 솔버·에디터 시각 도구(`EditorWindow`·`SceneView Handles`), 2단계(인게임)는 1단계 뒤. 착수 시 3절 합의 요청서 승인 후 Claude 메인 트리(Tier 1).
9. **M7 (v1.0 밖, 다시 열 때 볼 것)**: R2 예측기 고장 기록, P3 C1 마무리 측정(3인+·100 ms·유실·모바일/IL2CPP), 롤백 재실행 중 효과음(`docs/NEXT_REQUESTS.md` RF2 2-1), `NetEndReplay` 탐색 재작성(`docs/RULES/BRANCHING.md` §9-2), C1c 따라잡기 S+L 상한, 스냅샷 코덱 버전·`FindDrafts` 롤백 순서·멀티 드래프트/견인·`Runtime/Net/` 수신 경계 5건(`docs/PROPOSAL_SECURITY.md`). MP1 이 격리 월드라 서버 공유 월드 재작성 불필요.

## 3. 사용자에게서 아직 받지 못한 것

플레이 확인 대기는 1절 끝에 있다.

- **다시 만들 것**: STADIUM·SKYWAY·PALM 트랙 소리(FINGER 만 반영), PALM 구간별 바닥 2단계(마을 돌길·다리 콘크리트), 쇠사슬 효과음 MP3→원본 WAV 교체 여부(`DECISIONS.md` 2026-11-07), SUMMIT 리뷰 후속(`DECISIONS.md` 2026-11-06).
- **씬 값 저장 (사용자 몫, 에디터)**: `ChainRushCircuit`·`ChainRushTestBench` 의 `turnSpeedLoss` 를 0.1 로 저장하면 `RunnerMotor.turnSpeedLossScale` 제거 가능. `slingTurnRate: 90` 은 다음 저장 때 정리.
- **보류 결정**: 헤딩 범위 제한(계속 꺾으면 뒤로 돔 — `DECISIONS.md` T2a).
- **단발 에러 (미확인)**: `TrackDefinition: pole 0: the offset -20 must be within the road (6.0 m there).` (2026-11-04 1건, 재현 안 됨).
- **브랜치 삭제**: D:/PCUBE 로컬 병합 완료 브랜치는 그 PC 에서 `git fetch --prune` 뒤 `git branch --merged dev` 로 정리(`spike/mp1-isolated-worlds`·`docs/mp2-contact-brief` 보존).

## 4. 작업 흐름 메모

- **장식 킷·재빌드**: `ExteriorKit.KitMesh` 는 슬롯 1개·원점 가운데를 검사. FBX 내보내기는 `use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True`(Blender −Y → Unity +Z)이며, 새 FBX 는 `.meta` 없이 복사해 Unity 가 GUID 를 발급하게 한다. 재빌드 시 프리팹 fileID·`TrackLook` 빈 줄 diff 가 생길 수 있어 내용 같으면 커밋하지 않고, 렌더 이상 시 에디터 재시작(재시작 없이 보려면 미리보기 씬 인스턴스만 메시 `Object.Instantiate` 사본으로 바꿔 찍는다). 레이스 모습으로 보려면 미리보기 씬에 `TrackLook` 의 하늘·해·앰비언트·안개를 입히고 `RenderSettings` 는 try/finally 로 되돌린다(`DECISIONS.md` 2026-12-01 "PALM 물가"). 상세 레시피(킷 제작·새 트랙 장식)는 `docs/archive/HANDOFF-2026-11-30.md` 4절.
- **Codex·Antigravity·워크트리**: 절차 원본은 `docs/RULES/SUBAGENTS.md` §7-5·§7-6(래퍼 실행 상세는 `docs/RULES/WRAPPERS.md`), `docs/RULES/WORKTREE.md` §9-4.
- **마일스톤·패치 태그**: `TitleScreen.Version`·`README` 갱신, 절차는 마일스톤 조건 ③. GIF 캡처 뒤 봇 결승 임시 기록 확인.
- **`dev` 병합**: 훅은 `dev`/`main` 의 `git commit` 만 막는다(`merge --no-ff -F` 허용). 충돌은 기능 브랜치에 `dev` 를 먼저 병합해 해결.

## 5. 환경 메모

- **리포 이름 `ProjectRun`**(코드·`productName` 은 `ProtoHarness` 유지; D:/PCUBE remote URL 확인).
- **두 PC 에디터 버전**: `D:/PCUBE` 6000.3.25f1(결정, Unity 6.3 LTS). `C:/Users/User/Desktop/PCUBE` 는 6000.3.19f1 을 쓰다가 2026-12-05 부터 6000.3.25f1 로 연다. 그래도 작업 트리에 자동 변경(`ProjectSettings.asset` 3줄·`ProtoHarness.slnx`·줄바꿈만 다른 `ProjectVersion.txt`·`packages-lock.json`, 2026-12-05 기준)이 남아 있다 — 커밋 금지, 보고에 실제 버전 명시. `tools/test-runs.ps1` 이 에디터 버전·`Packages/`·`ProjectSettings/` 변경 시 재사용을 거부하고 저장소 `HEAD` 기준 버전 불일치를 경고한다(`DECISIONS.md` 2026-12-05). 시작 전 `git fetch`·`git status -sb`.
- **에디터·테스트 주의**: Refresh·테스트 전 `EditorApplication.isPlayingOrWillChangePlaymode` 확인(플레이 중 금지). 에디터 닫힘 시 `Temp/UnityLockfile` 확인 후 batch mode(§4-3 B). 결과 XML 은 `Path.GetTempPath()/ChainRush-PlayMode-results.xml` 단일 파일(PC 별 상이, 실행마다 `tools/test-runs.ps1 -Record`). Unity MCP 는 도메인 리로드마다 수 초 끊김·`System.Reflection` 차단, 컴파일 확인은 `Editor.log` `Tundra build`.
- **빌드·git 기타**: 플레이어 빌드는 `ProjectSettings`·`Assets/Settings/*.asset` 를 자동 변경(파일 지정 복구). `Assets/DefaultNetworkPrefabs.asset` 커밋됨, `.codex/agents/` 수정 표시는 `autocrlf`. 세션 기록 보존은 사용자 `~/.claude/settings.json` `cleanupPeriodDays: 365`(양 PC 적용). GitHub Desktop `.git/index.lock` 은 실행 중인 `git.exe` 없을 때만 삭제.
