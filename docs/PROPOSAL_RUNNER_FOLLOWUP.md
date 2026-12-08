# 러너 캐릭터 Unity 반영 후속 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **2026-12-08 사전 기술 조사 보강 (Antigravity, `docs/proposals-sync-dec08`)**: N1 Unity 6 실행 순서·`Runner.controller` 0.08 s 블렌드 기준, N2 `ForwardPlus`/SRP Batcher/`ShaderScriptableStripper` 미스트리핑·환경 반사 조건, OMEGA `Idle 0초` 우선 확인, `CROSS-REVIEW.md` 규칙 경로를 반영했다.
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 5건 + 2차 4건(State 8 재현 방법·왼쪽 봉 클립 런타임 분기 연결 및 `RunnerVisualBuilder.Build` 프리팹 6개+두 씬+조건부 FBX 재임포트 범위 명시, 플레이어 빌드 Complex Lit 검증 후속 완료 조건 명시, Tier 2(`Visuals/**` > 100줄)·Tier 3(새 파일/공개 시그니처 포함) 보완, `ChainRushProfileTests.Profiles_TheFiveRunners_EachHaveALookThatFitsTheRunnerModel` 추가 및 일시정지 인용 `ChainRushPresentationTests.cs:68` 정정)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:24-25,47`, `docs/DECISIONS.md:1015-1051`, `docs/PROPOSAL_RUNNER_UNITY.md:1-120`, `docs/ART_REQUEST_RUNNER.md:190-228`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| N1 | `Animator` → 줄(`ChainOrigin`) 1프레임 지연 진단 및 해소 (`R/Visuals/RunnerAnimation.cs:115`, `R/GrappleController.cs:88`) | **(a)** 먼저 런타임 Animator `updateMode` 와 전이 프레임의 파라미터·실제 Animator 상태/블렌드 진행·`ChainOrigin` 본 로컬 좌표·줄 원점을 함께 기록해 **기존 코드에서 실패하는 지연 검증을 확보**한 뒤 `Update()` 이동(또는 즉시 평가) 결정 + 발소리·착지음·Bump·일시정지(`T/ChainRushPresentationTests.cs:124`) 확인 · **(b)** 실측 없이 바로 `Update()` 로 이동 | **(a)** `GrappleController.cs:88` 이 `ropeOrigin.position` 을 그대로 `SetPosition(0, ...)` 에 쓰므로 두 값 비교만으로는 지연을 검출하지 못한다. 먼저 본 로컬 좌표·Animator 상태 기준으로 실제 1프레임 지연이 발생하는지 실증한 뒤 수정한다 |
| N2 | URP 바이저 Clear Coat 반영 (`M_RunnerVisor.mat:11`, `M_RunnerVisor_Omega.mat:24`) | **(a)** 두 바이저 머티리얼의 셰이더를 URP `Lit` → **`Complex Lit`** (`ComplexLit.shader:131`)으로 전환하고 Clear Coat(`0.8` / `0.88`) 활성화 + 기존 색·슬롯과 레이스·로비·플레이어 빌드 렌더 확인 · **(b)** 현행 URP `Lit` (`Smoothness 0.88 · Metallic 0.35`, Coat 없음) 유지 | **(a)** 설치된 URP `Lit.shader:43` (`Lit.shader.meta:2`)은 Coat 속성이 배칭 호환용이며 실제 렌더에 사용되지 않는다고 명시한다. Blender 스펙(`Coat 0.8`)을 반영하려면 `Complex Lit` 전환을 합의에 포함해야 한다 |
| N3 | 열린 얼굴(`RaceAssembler.openFace`, `:31-32`) 로비 UI 노출 여부 (Phase B) | **(a)** 로비 러너 선택 페이지에 헬멧 바이저(닫힘)/고글(열림) 토글 추가 — 저장 범위(세션 vs 설정), 봇·튜토리얼·직접 연 씬의 기본값, `LobbyMenu.BuildSetup` (`:274`)→`RaceSetup.WithOpponents`/`ForOpponent` (`:56`) 전파, 얼굴 전환 시 `RunnerPreview.cs:65` 프레이밍 재계산, `GhostRunner.cs:49` 복사를 함께 정해 로비→레이스→고스트 검증 · **(b)** 에디터 전용 토글 유지(v1.0 미노출) | **(a) Phase B 분리** 단순 UI 토글이 아니라 `RaceSetup` 복사·`RunnerPreview` 경계·고스트 경로가 얽히므로 Phase A 진단/수정과 분리해 별도 합의한다 |
| N4 | `PoleSwingEdge` (State 8) 비교 및 왼쪽 봉 포즈 처리 (`Runner.controller:377`, `RunnerFlatFoot.fbx.meta:298`) | **(a)** Phase A 진단 때 `PoleSwing` vs `PoleSwingEdge` 를 좌우 봉·줄 부착·발 접지 항목으로 비교 촬영해 기본 포즈를 확정한 뒤, 왼쪽 봉 미러 클립이 필요하면 Phase B(Blender)로 진행 · **(b)** `PoleSwingEdge` 미사용 유지, 왼쪽 봉 포즈 보류 | **(a)** State 8 클립과 컨트롤러 상태가 이미 들어 있으므로 먼저 비교 실행 결과를 보고 Blender 작업 여부를 결정한다 |

---

## 1. 지금 코드와 미확인 항목 (근거)

1. **Animator → 줄(`ChainOrigin`) 갱신 순서 (`R/Visuals/RunnerTilt.cs:9,58`, `R/Visuals/RunnerAnimation.cs:12,115,163-171`, `R/GrappleController.cs:8,75,88-90`)**
   - 실행 순서: `ChainRushGame.FixedUpdate` → `ChainRushGame.Update` (order 0) → **Unity `Internal animation update`** (`RunnerVisualBuilder.cs:73-80` 기본 `Normal` 모드) → `RunnerTilt.LateUpdate` (100) → `RunnerAnimation.LateUpdate` (120, `SetInteger`/`SetFloat`) → `GrappleController.LateUpdate` (150, `ropeOrigin.position` → `SetPosition(0, ...)`·`MetalChain.Present`).
   - `LateUpdate` 는 `Internal animation update` 뒤에 돌므로 파라미터 변경이 다음 프레임으로 밀린다. `RunnerAnimation` 은 `RunnerTilt` 를 읽지 않으므로 지연 실증 시 `[DefaultExecutionOrder(120)]` 을 유지한 채 `Update()` 로 옮기면 `ChainRushGame.Update`(0) 뒤·`Internal animation update` 앞에 실행된다. 전이 `m_TransitionDuration: 0.08` (`Runner.controller:46`) 때문에 진단 시 `IsInTransition(0)`/`GetNextAnimatorStateInfo(0)` 와 본 로컬 좌표를 함께 기록한다.

2. **URP 바이저 광택 — `Lit.shader` Coat 미지원 (`M_RunnerVisor.mat:11`, `M_RunnerVisor_Omega.mat:24`, `Lit.shader:43`, `ComplexLit.shader:131`)**
   - 두 바이저 머티리얼은 현재 URP `Lit` (`Lit.shader.meta:2`)을 쓰며, `Lit.shader:43` 은 `_ClearCoatMask`/`_ClearCoatSmoothness` 가 배칭 호환용일 뿐 렌더에 쓰이지 않는다. 실제 Clear Coat 은 `ComplexLit.shader:131` (`#pragma shader_feature_local_fragment _ _CLEARCOAT _CLEARCOATMAP`, ForwardLit `#pragma target 2.0` `:111`)이 지원한다.
   - 프로젝트 렌더러는 PC `ForwardPlus`(`PC_Renderer.asset:56`), Mobile `Forward`(`Mobile_Renderer.asset:48`)이며 `m_UseSRPBatcher: 1` 이다. `ShaderScriptableStripper.cs` 에 `CLEARCOAT`/`ComplexLit` 전용 제거 규칙은 없으므로 에디터에서 `.mat` 의 `m_ValidKeywords` 에 `_CLEARCOAT` 를 직렬화해 저장하는 것이 배리언트 유지의 예상 경로이나, `shader_feature` 특성상 실제 플레이어 빌드 유지 여부는 **미확인**이며 Phase A 에 명시한 플레이어 빌드 검증으로 최종 확인한다. `Lighting.hlsl:62-76`·`BRDF.hlsl:171-174` 상 직접광+환경 반사(`EnvironmentBRDFClearCoat`)에 의존하므로 레이스·로비 양쪽 비교 캡처가 필수다.

3. **키 보간 접지 · 발 미끄럼 · OMEGA 우측 어깨 관통 (`Ed/RunnerVisualBuilder.cs:25,71`, `R/Visuals/RunnerAnimation.cs:19-20,25,159-160`, `R/Flow/RunnerPreview.cs:182`, `docs/HANDOFF.md:25,47`)**
   - 보간 프레임 접지 및 `RadiansPerMetre = 1.65f` (보폭 ~3.81 m) 대비 실제 발 미끄럼은 미측정(확인 못 함).
   - **OMEGA 우측 어깨 관통**: `p3` 키프레임 검사 0건이었으나 2026-12-01 agy 검수(`docs/HANDOFF.md:47`)에서 포착됨. 보간 프레임뿐 아니라 **로비가 고정 샘플링하는 `Idle 0초` 포즈(`R/Flow/RunnerPreview.cs:182`)** 도 함께 재현·확인해야 한다.
   - *(참고: `docs/HANDOFF.md:25` 의 로비 중앙 프리뷰는 2026-12-01 검수(`:47`)에서 960² MSAA 4x 양호로 갱신됐고, 하단 5인 초상 축소 계단은 `docs/PROPOSAL_UI_VISUAL_FIXES.md` 로 이관됐다.)*

4. **왼쪽 봉 포즈 · `PoleSwingEdge` (`R/Visuals/RunnerAnimation.cs:16,151`, `Runner.controller:377`, `RunnerFlatFoot.fbx.meta:298`)**
   - `Pose.PoleSwingEdge = 8` 이 컨트롤러와 FBX 에 존재하나 `RunnerAnimation.cs:151` 에서 미사용. 왼쪽 봉 미러 클립 없음(`docs/ART_REQUEST_RUNNER.md:227`).

5. **열린 얼굴(`openFace`) 로비 미노출 (`R/Flow/RaceAssembler.cs:31-32,206`, `R/Flow/LobbyMenu.cs:274`, `R/Flow/RaceSetup.cs:56`, `R/Flow/RunnerPreview.cs:65`, `R/Visuals/GhostRunner.cs:49-53`)**
   - `RaceAssembler.openFace` 만 존재하며 `LobbyMenu.BuildSetup`·`RaceSetup`·`RunnerPreview` 에 미연결.

6. **사후 리뷰 선택 항목 (`docs/DECISIONS.md:1031`, `docs/HANDOFF.md:25`)**: `feature/runner-unity-bump` (3–4단계) 사후 리뷰는 선택.

---

## 2. 단계별 실행 계획

### Phase A. 실측 진단 · `Animator` 순서 · `Complex Lit` 바이저 (Blender 변경 없음)
1. **실측 진단 4건 (Unity PlayMode / 에디터)**:
   - ① **Animator → 줄 순서 (N1)**: 런타임 `Animator.updateMode` 확인 + 전이 프레임에서 파라미터 변경·실제 Animator 상태/블렌드 진행·`ChainOrigin` 본 로컬 좌표·줄 원점을 함께 기록(기존 코드에서 실패하는 지연 검증 확보).
   - ② **보간 접지 · 발 미끄럼**: 0.25/0.5/0.75 보간 프레임 발바닥 최저 Y 및 발 이동량 vs 주행 거리 측정.
   - ③ **OMEGA 우측 어깨 관통**: `RunnerPreview.Stand` (`RunnerPreview.cs:172-186`)가 `clip.SampleAnimation(..., 0f)` 직후 `animator.enabled = false` 로 고정하므로 로비 고정 **`Idle 0초` 키프레임 자체**를 최우선 확인하고, 이어서 Run/PoleSwing 보간 프레임 캡처로 정확한 클립·프레임을 특정한다.
   - ④ **`PoleSwing` vs `PoleSwingEdge` (State 8) 비교 (N4)**: 현재 런타임은 `RunnerAnimation.cs:151` 에서 항상 `Pose.PoleSwing` 만 선택하므로, 진단 시 에디터/테스트에서 Animator `State = 8` 을 직접 지정(또는 임시 비교 스위치)해 좌우 봉·줄 부착·발 접지를 비교 캡처한다.
2. **Animator → 줄 순서 수정 (N1, 지연 실증 시)**: `R/Visuals/RunnerAnimation.cs` 수정 + `T/ChainRushPresentationTests.cs` 에 전이 프레임 본/상태 동기화 테스트 추가 + 발소리·착지음·Bump·일시정지(`T/ChainRushPresentationTests.cs:68`) 회귀 확인.
3. **URP 바이저 `Complex Lit` 전환 (N2=(a))**: Unity 에디터에서 `M_RunnerVisor.mat`, `M_RunnerVisor_Omega.mat` 셰이더를 `Complex Lit` 으로 전환하고 Clear Coat(`0.8` / `0.88`) 활성화 + 기존 색·슬롯 및 레이스·로비 렌더 대조. **플레이어 빌드 Complex Lit 렌더 확인**은 다음 플레이어 빌드 측정(`docs/PROPOSAL_PERF_PROFILE.md` Phase B 또는 마일스톤 빌드)의 완료 조건에 포함해 셰이더 배리언트 스트리핑 유무를 확인한다.

### Phase B. 열린 얼굴 로비 UI (N3) · Blender 후속 (N4, 별도 합의)
1. **열린 얼굴 로비 토글 (N3=(a))**: 저장 범위·봇/튜토리얼/직접 연 씬 기본값 확정 → `LobbyMenu.BuildSetup`·`RaceSetup` (`WithOpponents`/`ForOpponent`)·`RunnerPreview` (얼굴 변경 시 프레이밍 재계산)·`RunnerPage`·`RaceAssembler` 연결 → 로비→레이스→고스트(`GhostRunner.cs:49`) 검증.
2. **Blender 후속 (별도 합의)**: Phase A 에서 특정된 OMEGA 어깨 관통·발 미끄럼·왼쪽 봉 미러 클립(N4 확정 시)을 수정 후 `RunnerFlatFoot.fbx` 재임포트.
   - **왼쪽 봉 클립 런타임 연결**: FBX 재임포트만으로는 왼쪽 클립이 재생되지 않으므로(`RunnerAnimation.cs:151` 이 항상 `PoleSwing` 선택), `Runner.controller` 에 좌측 상태 추가 + `RunnerAnimation.cs` 에서 `SwingLook.InsideSign` 기반 좌/우 분기 연결을 함께 승인 범위에 포함한다.
   - **`RunnerVisualBuilder.Build` 범위**: `Ed/RunnerVisualBuilder.cs:27,44,137,256` 은 프리팹 6개 재저장, `ChainRushCircuit.unity`·`ChainRushTestBench.unity` 줄 참조 저장, 조건부 FBX 재임포트를 수행하므로 재임포트만으로 충분한지 먼저 확인하고 필요 시 이 범위를 Phase B 합의에 명시한다.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/CROSS-REVIEW.md` §7-5)**: 최종 `dev...HEAD` diff 에 위에서부터 적용한다.
  - Phase A: `Visuals/**` 합계 **> 100줄** 이면 **Tier 2** (`CROSS-REVIEW.md` §7-5); 100줄 이하라도 타 계열 구현에서 새 파일·공개 시그니처 변경 또는 합 > 30줄이면 **Tier 3**; 그 외 Claude 구현은 **Tier 4** 체크리스트 대조. **Antigravity 서브 세션에는 머티리얼(`.mat`) 에셋 구현 미배정**(`CROSS-REVIEW.md` §7-6 → 메인 트리 직렬 구현, 교차 검토).
  - Phase B (`Flow/**`·`Visuals/**`): 100줄 초과 시 **Tier 2**, 100줄 이하라도 타 계열 구현에서 새 파일·공개 시그니처 변경 또는 합 > 30줄이면 **Tier 3**; 씬/프리팹 저장 포함 시 별도 주의.
- **금지선 (§0)**: `.mat`·`.prefab`·`.controller`·`.unity` YAML 텍스트 직접 수정 금지, Blender 와 Unity 직렬 작업(`CLAUDE.md` §7).
- **작업 공간**: Unity 에디터·PlayMode 테스트 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/WORKTREE.md` §9-4).

---

## 4. Phase A 합의 요청서 (§3-2)

```text
목표:        러너 캐릭터 미확인 4건(Animator→줄 지연·보간 접지/발 미끄럼·OMEGA Idle 0초/보간 관통·
             PoleSwingEdge 비교)을 실측 진단하고, 지연 실증 시 순서 수정과 바이저 Complex Lit Clear Coat 전환을 반영한다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/RunnerAnimation.cs (N1 지연 실증 시 순서 수정)
  - Assets/_Project/Art/Materials/M_RunnerVisor.mat, M_RunnerVisor_Omega.mat
    (Unity 에디터에서 URP Complex Lit 전환 + Clear Coat 활성화)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushPresentationTests.cs (지연·동기화·접지 진단 테스트 추가)
새로 만들 것: 없음
검증 방법:
  1) 컴파일 에러 0 + EditMode (영향 기반 이름으로 실행): RunnerPreviewTests
  2) PlayMode (영향 기반 이름으로 실행, tools/select-tests.ps1:57 바이저/러너 에셋 매핑 반영):
     ChainRushPresentationTests (발소리·착지음·Bump·일시정지 포함),
     ChainRushProfileTests.Profiles_TheFiveRunners_EachHaveALookThatFitsTheRunnerModel,
     ChainRushFlowTests (로비·고스트), ChainRushRaceFieldTests (격리 상대 월드), ChainRushContactTests (접촉 Bump)
     (모든 실행 tools/test-runs.ps1 -Record + XML 값 보고; 전체 게이트는 마일스톤)
  3) 바이저 Complex Lit 전후(레이스·로비)·OMEGA Idle 0초/보간·PoleSwingEdge 비교 스크린샷 기록
     (플레이어 빌드 Complex Lit 렌더 확인은 PROPOSAL_PERF_PROFILE.md Phase B 또는 마일스톤 빌드 완료 조건으로 이관)
  4) 최종 diff 기준 Tier 판정 + §7-6 독립 검토(Claude 구현 → Codex 검토)
안 하는 것:  Blender 모델/클립 수정 및 RunnerVisualBuilder.Build 재실행(Phase B 별도 합의),
             열린 얼굴 로비 UI(Phase B), 하단 5인 초상 MipMap(PROPOSAL_UI_VISUAL_FIXES.md), 시뮬 변경
```
