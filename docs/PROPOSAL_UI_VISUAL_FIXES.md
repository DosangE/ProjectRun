# UI · 이펙트 시각 결함 수정 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 5건 + 2차 3건(U2 회전 호 시작점과 이동 스테이지 봉 표시를 별도 미답 결정으로 분리, Tier 1~3 Antigravity 구현 시 Claude+Codex 동시 검토 및 Claude Tier 4 대조 명시, `ChainRushInputSourceTests`·`ChainRushProfileTests.Profiles_TheFiveRunners_EachHaveALookThatFitsTheRunnerModel` 검증표 추가)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(특히 미답 항목 U2)에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:13,47`, `docs/DECISIONS.md:209`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| U1 | 화면 밖 봉 마름모 화살표 잘림 해소 방식 (`R/ChainRushHud.cs:531,600-620,701-719`, `R/Visuals/FeedbackLook.cs:11-21`) | **(a)** `PinToEdge` 에 필요 여백(`inset`)을 넘기거나 상수(`EdgeInset`/`EdgeTargetScale`)를 조정해 **봉(대기·체결·진입 플래시)과 튜토리얼 목표 사각형(`Mark.Goal`)** 모두 표식 + 회전된 화살표 전체가 화면 네 변·모서리·카메라 뒤에서 `[0, width]×[0, height]` 안에 들도록 보장 · **(b)** 화살표 길이만 축소 | **(a)** 현재 `EdgeInset = 60 px` 인데 수평 기준 펄스 최소 64.44 px, 최대 75.67 px, 진입 플래시 94.39 px 로 최대 34.4 px 잘린다. `PinToEdge` 반환점만이 아니라 회전된 화살표 사각형들의 최종 경계까지 계산·검증해야 재발을 막는다 |
| U2a | *(HANDOFF 미답 확인 필요)* 튜토리얼 2번 회전 호 시작점 (`docs/HANDOFF.md:13`, `R/Tutorial/TutorialFigures.cs:44-54`) | **(a)** 러너 `(500,202)` 에서 출발해 전방 좌/우로 휘는 호 + 접선 화살표로 변경 · **(b)** 현행 상단 `(500,60)` 시작 구조 유지(캡션 중앙 정렬만 수정) | **사용자 답 확인 후 확정** (`docs/HANDOFF.md:13` 미답 항목; 권고는 **(a)** 이나 승인 전 기본값으로 단정하지 않는다) |
| U2b | *(HANDOFF 미답 확인 필요)* 튜토리얼 이동 스테이지(0~2) 봉 표시 (`docs/HANDOFF.md:13`, `R/ChainRushHud.cs:485`) | **(a)** 이동 스테이지 0~2에서는 봉 마름모/화살표만 숨기고(목표 화살표 `:531` 유지) 스테이지 3부터 표시 · **(b)** 현행 전 스테이지 봉 표시 유지 | **사용자 답 확인 후 확정** (`docs/HANDOFF.md:13` 미답 항목; 권고는 **(a)** 이나 승인 전 기본값으로 단정하지 않는다) |
| U3 | 로비 하단 5인 초상 축소 계단 완화 (`T_RunnerNightAtlas.png.meta:9,37,43`, `R/Visuals/NightUi.cs:196-200`) | **(a)** Unity 에디터 `TextureImporter` 에서 `T_RunnerNightAtlas.png` 의 `mipmapEnabled = true` 를 먼저 시험(5칸 고정 UV `runner/5f` 에서 축소 시 옆 칸 색 번짐·투명 윤곽·여러 GUI 배율 비교) · **(b)** 2의 거듭제곱 캔버스 + 셀 패딩 적용(이 경우 `NightUi.Portrait` UV 변경 포함) | **(a) 시험 검증 후 색 번짐이 보이면 (b)** 아틀라스는 5칸을 패딩 없이 고정 UV 로 읽으므로 MipMap 만 켰을 때 옆 칸 색 번짐 여부를 실제 임포트 크기·여러 GUI 배율에서 반드시 확인한다(`.meta` 직접 텍스트 수정 금지, §0) |
| U4 | 타이틀 오른쪽 러너 그림 · 색 전환 포함 여부 (`R/Flow/TitleScreen.cs:12-14,83`) | **(a)** Phase B 로 분리(이번 Phase A 는 2026-12-01 시각 검수 결함 5건 수정에 집중) · **(b)** 이번 브랜치에 포함 | **(a)** Phase B 는 전환 시작 사건(타이틀 진입 연출 vs 러너 선택 시 전환)과 오른쪽 그림 소스 경로(`T_RunnerNightAtlas` vs 프리뷰)를 먼저 합의해야 하므로 분리한다 |

---

## 1. 지금 코드와 시각 검수 근거

1. **화면 밖 봉 마름모 우측 화살표 잘림 (`R/ChainRushHud.cs:503-531,600-620,701-719`, `R/Visuals/FeedbackLook.cs:11-21,203-213`)**
   - `DrawPinnedTarget` (`:600-620`)은 봉(`Mark.Pole`/`Mark.PoleHooked`, `:518`)과 튜토리얼 목표 사각형(`Mark.Goal`, `:531`)이 공유한다.
   - `PinToEdge` (`EdgeInset = 60f`)는 표식 중심만 고정하고, `DrawArrow` (`:701-719`)는 `direction` 으로 회전한 여러 사각형을 `reach + ArrowGap(8f)` 뒤로 최대 `19 px` 더 그린다.
   - 수평 방향(`dx + dy = 1`) 기준 화살표 끝 거리: 펄스 최소 **64.44 px**, 최대 **75.67 px**, 진입 플래시 **94.39 px** > `60 px`.
   - 화면 밖 표식·화살표 바운드 자동 테스트 **0건**.

2. **PALM 등 밝은 배경 위 드래프트 바람 선 저대비 (`R/ChainRushHud.cs:820-850`, `R/Visuals/FeedbackLook.cs:130-136`)**
   - `DrawDraftWind` (`:833-834,846`)가 `DraftBlue` 를 `Color.white` 쪽 45~95% 로 섞고 외곽선 없이 `NightUi.Block` 을 그려 밝은 하늘/도로 위에서 씻겨 나간다.

3. **작은 HUD 텍스트 저대비 (`R/ChainRushHud.cs:83,314,406-423,471-473`, `R/Visuals/NightUi.cs:79`)**
   - 큰 숫자와 제목은 `NightUi.ShadowLabel` 을 쓰지만, `"SINGLE RACE / CIRCUIT"`, `"BOT RACE / CIRCUIT"`, `"TIME"`, `"STAGE ..."`, `"ROUTE / ... M"`, `"KM / H"` 7곳은 그림자 없는 평면 `GUI.Label(..., small)` 이다.

4. **튜토리얼 2번 회전 호 · 캡션 및 이동 스테이지 봉 표시 (`R/Tutorial/TutorialFigures.cs:44-54`, `R/Tutorial/TutorialCourse.cs:128-155`, `R/ChainRushHud.cs:485,531`, `R/Visuals/NightUi.cs:95`)**
   - `Kind.Turn` (`:47-50`): `270°` 가 상단 `(500,60)` 이고 화살표가 `Vector2.down` 이라 러너 `(500,202)` 에서 출발하는 전방 좌/우 호가 아니다.
   - 캡션 (`:53`): `new Rect(365, 230, 420, 28)` + 좌측 정렬 `small` (`NightUi.cs:95`)이라 중심이 `575` (캔버스 중앙 `500`)로 치우친다.
   - `ChainRushHud.cs:485`: 튜토리얼 스테이지 필터가 없어 스테이지 0~2에서도 봉 마름모가 표시된다.

5. **로비 하단 5인 초상 축소 계단 (`R/Flow/Lobby/RunnerPage.cs:96`, `R/Visuals/NightUi.cs:196-200`, `Assets/_Project/Art/Textures/T_RunnerNightAtlas.png.meta:9,37,43`)**
   - `320×400` 셀을 `84×105` 로 축소 표시하나 `enableMipMap: 0`, `filterMode: 1`, `nPOTScale: 1` 이다.

6. **보류 · 이관 항목 (`docs/HANDOFF.md:47`, `docs/DECISIONS.md:209`)**
   - OMEGA 우측 어깨 관통 → `docs/PROPOSAL_RUNNER_FOLLOWUP.md` 로 이관.
   - 플레이어 빌드·프레임 측정 → `docs/PROPOSAL_PERF_PROFILE.md` 로 이관.
   - 몸 발광(선택) 및 로비 팔레트·후속 ①~⑤ 사후 리뷰(선택) → 보류.

---

## 2. 단계별 실행 계획

### Phase A. 2026-12-01 시각 검수 결함 5건 수정 (최우선)
1. **화면 밖 봉 마름모·화살표 잘림 수정 (U1=(a))**: `R/Visuals/FeedbackLook.cs` + `R/ChainRushHud.cs:600-620` 에서 표식 + 회전 화살표 전체 바운드가 화면 안에 머물도록 수정. EditMode 단위 테스트에서 **봉(대기·체결·진입 플래시)과 `Mark.Goal`** 을 대상으로 **네 변·네 모서리·카메라 뒤** 케이스에서 표식+화살표 전체 바운드가 `[0, width]×[0, height]` 안에 있음을 검증한다(기존 코드에서 실패하는 테스트 먼저 확보, `VERIFICATION.md:106`).
2. **드래프트 바람 선 대비 개선**: `R/ChainRushHud.cs:820-850` 채도 유지(`white` 혼합비 하향) + 얇은 어두운 외곽/이중 선 적용.
3. **작은 HUD 텍스트 가독성 개선**: `R/ChainRushHud.cs:406-473` 의 평면 `GUI.Label(..., small)` 7곳을 `NightUi.ShadowLabel` 로 교체.
4. **튜토리얼 2번 그림·캡션 및 이동 스테이지 봉 표시 (U2a·U2b 사용자 답 반영)**: `R/Tutorial/TutorialFigures.cs:44-54` 의 캡션은 캔버스 중앙 기준 라벨 사각형 + `TextAnchor.MiddleCenter` 정렬로 지정하고, U2a=(a) 확정 시 양쪽 호가 러너 `(500,202)` 에서 출발해 화살표가 호 끝 접선과 일치하도록 수정. U2b=(a) 확정 시 `ChainRushHud.cs:485` 에서 스테이지 0~2 봉 마름모만 숨기고 스테이지 2→3 전환 시 재등장·목표 화살표(`:531`) 유지를 확인.
5. **로비 초상 MipMap 시험 (U3=(a))**: Unity 에디터에서 `T_RunnerNightAtlas.png` 의 `TextureImporter` (`mipmapEnabled = true`, `npotScale` 확인) 적용 후 여러 GUI 배율에서 옆 칸 색 번짐·투명 윤곽을 확인. 번짐이 보이면 U3=(b) 패딩+UV 변경으로 별도 합의.

### Phase B. 타이틀 오른쪽 러너 그림 · 색 전환 (별도 합의)
- 전환 시작 사건(타이틀 진입 연출 vs 러너 선택 시 전환)과 오른쪽 그림 소스 경로를 확정한 뒤 `R/Flow/TitleScreen.cs:83,150-191` 에 반영하고, 기존 마지막 러너·첫 러너 동작 회귀 테스트(`T/ChainRushFlowTests.cs:132,151`)를 통과시킨다.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: 최종 `dev...HEAD` diff 에 위에서부터 적용한다.
  - `R/ChainRushHud.cs`·`FeedbackLook.cs`·`TutorialFigures.cs` 합산 **> 100줄** 이면 **Tier 2** (`unity-reviewer` 1회).
  - 100줄 이하라도 새 `FeedbackLookTests.cs` 추가나 `PinToEdge` 공개 시그니처 변경이 들어가고 타 계열(Codex·Antigravity)이 구현하면 **Tier 3** (`unity-reviewer`/relay 1회, `SUBAGENTS.md:73`).
  - **구현 계열별 검토 (`SUBAGENTS.md:74,123,136`)**: **Antigravity 에는 `T_RunnerNightAtlas.png` 에셋 임포터 변경을 배정하지 않는다**(`:123` → 에셋 포함 시 Claude 구현 + Codex 검토 + 선택적 Antigravity 시각 검수; Claude 구현이 Tier 1~3 에 걸리지 않으면 Tier 4 메인 체크리스트 대조). C# UI 수정만 Antigravity 가 구현할 경우 실제 Claude 검토가 필수이며, `Assets/` 변경이 Tier 1~3 이면 **실제 Claude 검토와 Codex 검토가 모두 필요**하다(`:136`).
- **시뮬 무변경**: 서킷 지문(`0xEF92FB76BFD1D767`) 영향 없음.
- **금지선 (§0)**: `.meta` 텍스트 직접 수정 금지(Unity 에디터 `TextureImporter` 로만).
- **작업 공간**: Unity PlayMode 테스트·에디터 시각 검수 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/BRANCHING.md` §9-4).

---

## 4. Phase A 합의 요청서 (§3-2)

```text
목표:        2026-12-01 시각 검수 결함 5건(화면 밖 봉 화살표 잘림, PALM 바람 선·작은 텍스트 저대비,
             튜토리얼 2번 회전 호[U2a]·캡션·이동 스테이지 봉 표시[U2b], 로비 초상 MipMap)을 수정한다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Visuals/FeedbackLook.cs (PinToEdge 여백/바운드 계산 보강)
  - Assets/_Project/Scripts/Runtime/ChainRush/ChainRushHud.cs:406-485,600-620,820-850
    (ShadowLabel 7곳, U2b=(a) 시 스테이지 0~2 봉 필터, 화살표 바운드 수정, 드래프트 바람 선 대비)
  - Assets/_Project/Scripts/Runtime/ChainRush/Tutorial/TutorialFigures.cs:44-54 (U2a=(a) 시 호 방향·접선, 캡션 사각형/중앙 정렬)
  - Assets/_Project/Art/Textures/T_RunnerNightAtlas.png (Unity 에디터 TextureImporter mipmapEnabled=true)
새로 만들 것:
  - 목적: 봉(대기·체결·진입 플래시)과 Mark.Goal 의 화면 네 변·모서리·카메라 뒤 표식+화살표 전체 바운드를 검증하기 위해
    경로: Assets/_Project/Scripts/Tests/EditMode/FeedbackLookTests.cs
    형태: EditMode 테스트
검증 방법:
  1) 컴파일 에러 0 + EditMode (영향 기반 이름으로 실행): FeedbackLookTests, TutorialCourseTests, RunnerPreviewTests
  2) PlayMode (영향 기반 이름으로 실행, select-tests.ps1:57,100-101 반영):
     ChainRushPresentationTests, ChainRushTutorialTests (단계 2→3 봉·목표 화살표 확인),
     ChainRushInputSourceTests, ChainRushProfileTests.Profiles_TheFiveRunners_EachHaveALookThatFitsTheRunnerModel,
     ChainRushFlowTests (로비·타이틀·튜토리얼), ChainRushBotRaceTests/ChainRushTests 중 HUD 연결 테스트
     (모든 실행 tools/test-runs.ps1 -Record + XML 값 보고; 전체 게이트는 마일스톤)
  3) PALM·STADIUM·튜토리얼 2번·로비(여러 GUI 배율, 색 번짐 확인) 전후 스크린샷 시각 검수
  4) 최종 diff 기준 Tier 판정(Tier 2/3 예상: unity-reviewer 1회; Claude Tier 4 시 체크리스트 대조) +
     §7-6 독립 검토(Claude+에셋→Codex, Antigravity C# Tier 1~3→실제 Claude + Codex)
안 하는 것:  타이틀 오른쪽 러너 그림·색 전환(Phase B), OMEGA 어깨 관통(PROPOSAL_RUNNER_FOLLOWUP.md),
             플레이어 빌드·프레임(PROPOSAL_PERF_PROFILE.md), 몸 발광·로비 사후 리뷰(보류), 시뮬 변경
```
