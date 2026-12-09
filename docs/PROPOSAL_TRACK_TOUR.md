# 트랙 장식 둘러보기 & S좌표 오버레이 구현 요청서 (§3-2)

> 2026-12-09 작성 (Antigravity, `dev` `a43b673` 기준, 브랜치 `feature/editor-track-tour`).
> **확정 (2026-12-09)**: 사용자 승인 — Q1~Q3 전부 **(a)** 권장안, 요청서 작성·`HANDOFF.md` 후보 반영·1단계 코드 구현까지 일괄 진행.
> 기존 자산 검색 근거 (§2): `Assets/_Project/Scripts/Editor/ChainRush/` 14개 파일 중 `EditorWindow`·`SceneView` 오버레이 구현은 **0건**(첫 사례). 메뉴 경로 접두사는 `ProtoHarness/Chain Rush/` (`ChainRushCircuitSceneBuilder.cs`·`ChainRushSceneBuilder.cs`), 에디터 네임스페이스는 `ProtoHarness.Editor.ChainRush`, 트랙 런타임 네임스페이스는 `ProtoHarness.ChainRush.Track` 을 따른다.

---

## 0. 확정된 세부 결정 (2026-12-09)

| # | 결정 항목 | 확정 |
|---|---|---|
| Q1 | 도로·장식 표시 방식 | **(a)** 열려 있는 `ChainRushTrack*.unity` 장식 씬 위에 `Handles` 로 도로 좌우 경계·중심선·봉·앵커·틈·지름길 오버레이 표시(씬 비파괴) |
| Q2 | `TrackLook` 임시 적용 토글 | **(a)** 2단계로 분리(기존 4순위 Look 렌더 캡처 도구와 공용). 1단계는 투어·S좌표 오버레이에 집중 |
| Q3 | 선택 오브젝트 좌표 측정 | **(a)** 포함 — Hierarchy/SceneView 에서 선택한 `GameObject` 의 `(S, D, H, seg#)` 표시, 한 클릭 복사, `Jump to Selected` |

---

## 1. 기존 코드 근거

- `Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackDefinition.cs:328-344,383,406,471`: `Segments`, `Anchors`, `Poles`, `Shortcuts`, `IsOpenCourse`, `LapLength`, `BuildCenterline`, `ShortcutLine`, `HalfWidthAt`.
- `Assets/_Project/Scripts/Runtime/ChainRush/Track/Centerline.cs:290,412,426`: `Project`, `FrameAt`, `GetPoles`.
- `Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackFrame.cs:9-47`, `TrackCoord.cs:5-17`: `Position`, `Forward`, `Right`, `Grade`, `TransformPoint`, `(S, D, H)`.
- `Assets/_Project/Scripts/Runtime/ChainRush/FollowCamera.cs:13-17`: 드라이버 시점 기준 오프셋 `offset = (0, 5.5, -10)`, `LookAhead = (0, 1.5, 9)`.
- `tools/select-tests.ps1:69,84`: `Editor/` 기본 `All`, `Track/` 기본 규칙 위에 시뮬 미참조 전용 규칙 추가 필요.

---

## 2. §3-2 합의 요청서 (구현 범위)

```text
목표:        트랙 장식 씬을 S축 카메라 투어와 S좌표 SceneView 오버레이로 둘러보는 읽기 전용 에디터 툴(Track Tour) 추가
건드릴 것:   tools/select-tests.ps1 (Editor/·Track/ 기본 규칙 위에 전용 규칙 2줄 추가), docs/HANDOFF.md (에디터 툴 후보 갱신)
새로 만들 것:
  1. 목적: 투어 카메라 포즈·S 래핑·조각 점프·좌표 포맷 순수 계산
     경로: Assets/_Project/Scripts/Runtime/ChainRush/Track/TrackTourMath.cs
     형태: static class (namespace ProtoHarness.ChainRush.Track, 시뮬 미참조)
  2. 목적: 트랙 장식 둘러보기 EditorWindow 및 SceneView 오버레이
     경로: Assets/_Project/Scripts/Editor/ChainRush/TrackTourWindow.cs
     형태: EditorWindow (namespace ProtoHarness.Editor.ChainRush, 완전 읽기 전용)
  3. 목적: TrackTourMath 단위 테스트
     경로: Assets/_Project/Scripts/Tests/EditMode/TrackTourMathTests.cs
     형태: NUnit EditMode TestFixture
  4. 목적: Track Tour 설계·합의 기록
     경로: docs/PROPOSAL_TRACK_TOUR.md
     형태: 문서
검증 방법:   Unity 에디터 컴파일(Unity_RunCommand + Unity_GetConsoleLogs) → EditMode 전체(TrackTourMathTests 포함) 실행 및 test-runs.ps1 -Record →
             select-tests.ps1 실행 확인 → TrackTourWindow 열기/오버레이 동작 확인
안 하는 것:  씬·프리팹·TrackDefinition·TrackLook 수정, 임시 도로 메시 생성(Q1(b)), TrackLook 임시 적용(Q2(b)), 런타임 주행 코드 변경
```
