# 아트 · 트랙 조명 · 소품/저장 후속 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **2026-12-08 코드 대조·현황 반영 (Antigravity, `docs/proposals-sync-dec08`)**: Phase 1 트랙 조명 1차 완료(`feature/track-lighting-followup`, 2026-12-07) 표기, Phase 2(`CornerBoards` `LandAt` 부재·`Islets` `ShoreBand`·`Fork` `-Z`/`+X` 대조)·Phase 3(`MeshSave`/`SaveBuiltMeshes` `private` 접근자 대응) 확인 결과 및 `CROSS-REVIEW.md`/`WORKTREE.md` 경로를 반영했다.
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 5건 + 2차 4건(A1(b) `TrackLook_*.asset` 조명 필드만 저장하는 에디터 경로 지정 또는 `BuildLook()` 실제 저장 대상 전체 명시, A1(a) 소규모 Claude 변경의 Tier 4 가능성 및 기존 단언 수정 시 Tier 1 조건 명시, `ChainRushFlowTests` 를 조명 관련 이름으로 좁히고 `!^Lap$` 명시, 머티리얼 3개 근거 `docs/DECISIONS.md:1623` 정정)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:26-28,34,43-45`, `docs/DECISIONS.md:57,60,83,92-93,98,177-195,623-625,688-692,721-723,789,799-801,849-864,896,1617-1632`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`, `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| A1 | STADIUM 그늘 관중석 뭉개짐(sun/equator 비 ~5.0) 완화 방식 | **(a)** `TrackLook` 에 선택적 해 방향 추가 + `ambientEquator` 상향 · **(b)** `TrackLook` 스키마는 유지하고 `Ed/StadiumEnvironmentBuilder.cs:68-69` 의 `ambientEquator`/`ambientGround` 만 상향(`TrackLook_*.asset` 의 조명 필드만 저장하는 경로 사용 또는 `BuildLook()` 실제 저장 대상 전체 승인) | **(b) 선행 → 부족하면 (a)** `TrackLook.cs:51` 스키마 변경 없이 먼저 그늘 뭉개짐을 완화한다. 기존 `BuildLook()` (`StadiumEnvironmentBuilder.cs:59`, `FingerLanesEnvironmentBuilder.cs:63`, `ExteriorAssets.cs:430`)은 도로·벽·표시 재질과 하늘까지 다시 쓰므로 조명 필드만 저장하는 경로를 쓰거나 실제 저장 대상 전체를 합의한다. **주의**: STADIUM 조명은 튜토리얼(`R/Flow/LobbyMenu.cs:288`)에도 함께 들어가므로 튜토리얼 목표·봉 가독성도 같이 확인한다 |
| A2 | FINGER vs PALM 동일 조명값(`sun (1,0.95,0.86)×1.5`, 동일 Trilight) 차별화 여부 | **(a)** **FINGER** (`Ed/FingerLanesEnvironmentBuilder.cs:72-73`)를 따뜻한 유럽 마을 톤으로 분리하고, 기존 PALM 과 동일 조건에서 비교 · **(b)** 현행 동일값 유지 | **(a)** PALM 은 해안 낮 톤으로 유지하고 FINGER 만 분리하면 PALM 최근 검수 기준을 흔들지 않는다 |
| A3 | `ShortcutSign.fbx` 배치 계약 (앞면 `+Z` vs 빌더 `-Z`, `k=1.6`, **머티리얼 3개**) | **(a)** 사용자 화살표 방향 확인(`docs/HANDOFF.md:13`) 후 `Ed/SummitDropEnvironmentBuilder.cs:886,899` 에서 180° 회전 + 기존 `k=1.6` 시인성·도로 여유·러너 기준 오른쪽 화살표 확인 후 배치(다중 머티리얼 독립 모델 계약 적용) · **(b)** Blender 에서 `-Z` 정면·단일 슬롯으로 재내보내기 | **(a)** 이미 임포트된 GUID(`f38d83b018bf0ac48b92e6cbfb318b34`)를 보존한다. 단 Phase 2 FBX 도구의 "슬롯 1개" 검사는 **단일 슬롯 킷 조각**에만 적용하고, `ShortcutSign.fbx` 같은 **다중 머티리얼 독립 모델**(`docs/DECISIONS.md:1623`, 머티리얼 3개; 크기·피벗은 `:1622`)은 별도 모드로 계약을 분리한다 |
| A4 | `FacadeKit`(K5) · `BuildingKit` 5종 처분 (`docs/DECISIONS.md:98,896`) | **(a)** 기존 보류 결정 유지(`BuildingKit` 원본 `art-src/` 보존·보류, `FacadeKit` K5 는 K8 부품 원재료/별도 아트 브랜치로 유지) · **(b)** 이번 기회에 `BuildingKit` 폐기 확정 및 `FacadeKit` 3트랙 일괄 연결 | **(a)** `BuildingKit` 미사용 확정은 기존 보류 결정(`docs/DECISIONS.md:98`)을 바꾸는 것이고, K5 도 K8 부품 원재료로 쓰기로 한 기록(`docs/DECISIONS.md:896`)이 있다. 원본 보존·보류 상태를 유지하고 별도 결정 시 다룬다 |
| A5 | `ExteriorAssets.SavePrefab` 자동 테스트를 위한 Editor 참조 방식 (Phase 3) | **(a)** `Tests/Editor/` 신규 Editor 테스트 어셈블리 생성(`ProtoHarness.Editor` 참조) · **(b)** 기존 `ProtoHarness.Tests.EditMode.asmdef` 에 `ProtoHarness.Editor` 참조 추가 | **(a)** 두 선택지 모두 `.asmdef` 변경으로 **Tier 1 ①** (`docs/RULES/SUBAGENTS.md:71`)이다. 기존 런타임 순수 로직용 EditMode 어셈블리를 오염시키지 않도록 전용 Editor 테스트 어셈블리로 분리한다 |

---

## 1. 지금 코드와 상태 (근거)

1. **트랙 조명 (5트랙 완료 후 잔여, `docs/HANDOFF.md:28`, `docs/DECISIONS.md:177-195,849-864`)**
   - `R/Race/TrackLook.cs:51-63,79-84`: `ownLight`, `sunColor`, `sunIntensity`, `ambientSky/Equator/Ground` 보유(해 방향 미보유).
   - **상대 월드 `Light` 1프레임 겹침 가설 (`R/Flow/RaceAssembler.cs:112-117` vs `:225,404`)**: `Awake()` 에서 상대 `AudioListener`·`Camera` 만 끄고 `Light` 는 `Start()` 의 `HideAllButTheRunner()` (`:404`)에서 끈다. 기존 상대 월드 테스트(`T/ChainRushRaceFieldTests.cs:112,172`)는 로드 완료 뒤만 확인하므로 1프레임 겹침 여부는 별도 초기 상태 계측이 필요하다.
   - **TestBench vs 서킷 씬 앰비언트**: `Ed/ChainRushSceneBuilder.cs:18,185,192` 는 `ChainRushTestBench.unity` 를 저장하는 코드(`Flat (0.4, 0.55, 0.62)`)이며, `ChainRushCircuit.unity` (`:23-27`, `Flat (0.34, 0.38, 0.54)`)는 `Ed/ChainRushCircuitSceneBuilder.cs:10` / 에디터에서 별도 관리된다. 두 씬의 색을 통일할 요구가 확인될 때까지 빌더 수정은 보류한다.
   - **STADIUM 그늘 뭉개짐**: `Ed/StadiumEnvironmentBuilder.cs:68-69` Sun/Equator 비 ~5.0. STADIUM 조명은 튜토리얼(`R/Flow/LobbyMenu.cs:288`)에도 적용된다.
   - **FINGER = PALM 동일 조명값**: `Ed/FingerLanesEnvironmentBuilder.cs:72-73` ≡ `Ed/PalmCoastEnvironmentBuilder.cs:68-69`.
   - **실에셋 `UseLight` 조명값 단언 공백**: `T/ChainRushFlowTests.cs:1900-1965` 는 합성 `CreateInstance<TrackLook>()`, `:1760-1778` 은 FINGER, `:1233` 은 SKYWAY, `:2769` 는 로비 실에셋을 로드한다. **STADIUM·SUMMIT 실에셋의 `UseLight` 조명값 단언**이 빠져 있다(`docs/DECISIONS.md:187`).

2. **소품 · 킷 · `fix/` 남은 2건 및 보류 목록 (`docs/HANDOFF.md:27-28,34,43-45`)**
   - **SUMMIT 지름길 표지판**: `Ed/SummitDropEnvironmentBuilder.cs:886,894-905` (`k=1.6`, `Box`+`Beam("Arrow")` 3개). `Assets/_Project/Art/Models/ShortcutSign.fbx` (GUID `f38d83b018bf0ac48b92e6cbfb318b34`, `2.800×3.600×0.535 m`, 바닥 피벗, 앞면 `+Z`, **머티리얼 3개**, `docs/DECISIONS.md:1617-1632`)는 미참조.
   - **FBX 복사→임포트→확인→렌더 도구**: 반복 수작업 자동화 부재(`docs/HANDOFF.md:34`, `docs/DECISIONS.md:1628`).
   - **K10·K11 리뷰 잔여**: `SkywayEnvironmentBuilder` 리뷰 제안 3건·미실행 Codex 리뷰(`docs/DECISIONS.md:799`), `SummitDropEnvironmentBuilder` 오두막 해시 분포(1/6)·디딤단(`PorchFooting`)·리뷰 제안 ②③⑤⑥(`docs/DECISIONS.md:789`).
   - **앞 트랙 장식 잔여**:
     - PALM: 다리 2 위 `CornerBoards` (`Ed/PalmCoastEnvironmentBuilder.cs:1343-1372`, 땅/물 판정 부재), `Islets` 2개뿐(`:1314-1340`), 항구 배 타워 가림(`:1144-1147`), 타워 벽 질감(`docs/DECISIONS.md:863`), 마을 뒤 빈 바닥(3단계 후보), 플레이어 빌드·봇전 프레임(`PROPOSAL_PERF_PROFILE.md` 이관).
     - SKYWAY: `M_SkywayTire` 정점 217,248(그룹 16의 59%), 빈 포장·잔디 블록·고가 아파트 옆면 칸, 미사용 `Apartment` `shops` 인자.
     - FINGER: s300 민벽 옆면·나무 고른 간격·2단계 안쪽 땅/잔디. SUMMIT: 덤불 각·풀 색·소품 크기/밀도·이정표 방향.
   - **보류·선택 목록 (`docs/HANDOFF.md:27`)**: K8~K10 사후 Codex 리뷰(선택), K2(`LampKit`)·K7(`StreetFurnitureKit`)·K6(`VehicleKit` 차) 보류, `FacadeKit`(K5)·`BuildingKit` 5종(A4).
   - **`ExteriorAssets.SavePrefab` (`Ed/ExteriorAssets.cs:608-684,740-780`) · `Ed/ExteriorKit.cs:105-132`**: 0-재질 고아 병합 메시 잔존(`docs/DECISIONS.md:57`), 새 메시 고아 로그(`:623-626`) 및 단일 메시 복원 실패(`:637-645`) 미실증, Editor 자동 테스트 없음.

---

## 2. 단계별 실행 계획 (독립 브랜치 분리)

### Phase 1. 트랙 조명 · `UseLight` 단언 · 상대 월드 `Light` — **1차 완료 (2026-12-07 `feature/track-lighting-followup`, `DECISIONS.md:279-285`)**
- 완료: 상대 월드 `Light` `Awake` 비활성화, 5트랙 실에셋 `UseLight` 조명값 단언, STADIUM 그늘 비교 렌더 뒤 유지, FINGER 는 PALM 과 동일 조명값 유지(튜토리얼 렌더 생략), `select-tests.ps1` `TrackLook` 규칙 반영(`fix/select-tests-tracklook-light`).
- 남은 것: 해 방향 스키마(보류), `ChainRushSceneBuilder.cs:185` TestBench 앰비언트(보류). *(아래 4절의 옛 Phase 1 합의 요청서는 과거 기록이며 재사용하지 않는다.)*

### Phase 2. `PALM` 소규모 수정 + `ShortcutSign.fbx` 배치 + FBX 파이프라인 도구 (별도 브랜치)
1. `Ed/PalmCoastEnvironmentBuilder.cs:1343-1372`: `CornerBoards` 는 현재 `corridor.Clear(position, 1.6f)` (`:1357`)만 보고 `LandAt`/`SceneryAt` 검사가 없다 → 검사 추가로 다리 2 바다 위 화살표판 제거. `Islets` (`:1328`)는 `scale 5..12` 반경에 `ShoreBand` 까지 더해 후보가 탈락하므로 여유 조정.
2. 사용자 화살표 방향 확인 후 `Ed/SummitDropEnvironmentBuilder.cs:882-905` 에 `ShortcutSign.fbx` 배치(A3=(a)). 현행 `Fork()` 는 `Flat(f.Forward)` (`:891`) 기준 앞면 `-Z`·화살표 끝 `+X`(러너 오른쪽, `:899-905`)이므로 앞면 `+Z` 인 `ShortcutSign.fbx` 를 180° 회전할 때 화살표 방향이 뒤집히지 않는지 실렌더로 확인 + K11·K10 잔여 정리.
3. 신규 에디터 도구 `.cs` (FBX 복사·임포트 검증·미리보기 렌더): **단일 슬롯 킷 조각**과 **다중 머티리얼 독립 모델**(`ShortcutSign.fbx` 등)의 검증 계약을 분리 지원.

### Phase 3. `ExteriorAssets.SavePrefab` 테스트 · 정리 (별도 브랜치)
1. A5=(a) 전용 Editor 테스트 어셈블리 생성(**Tier 1 ①**).
   - **코드 대조 메모**: `ExteriorAssets.cs:608` (`private sealed class MeshSave`)과 `:659` (`private static void SaveBuiltMeshes`)가 `private` 이고 `MeshSave.Restore()` (`:628-645`)가 `EditorUtility.CopySerialized` 를 직접 부른다. 가시성 변경(`InternalsVisibleTo` + `internal`)만으로는 정상 에셋에서 "첫 메시 복원 실패 후 나머지 복원" 분기(③)를 재현할 수 없으므로, Phase 3 합의 범위에 **단일 복원 실패를 결정적으로 주입하는 테스트 seam**(예: `internal` 복원 대리자)을 반드시 포함한다.
2. 격리된 테스트 에셋(생성·정리 범위를 합의에 포함, `CLAUDE.md:33`)에서 ① 원래 예외 전파, ② 새 고아 메시 경로 로그(`:625-626`), ③ 한 메시 복원 실패 뒤 나머지 메시 복원(`:637-645`)을 각각 검증. 0-재질 고아 병합 메시 경고 로그 추가(자동 삭제 금지, §0).

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/CROSS-REVIEW.md` §7-5)**: 최종 `dev...HEAD` diff 에 **Tier 1 부터 위에서 아래로** 적용한다.
  - Phase 1: 완료(`feature/track-lighting-followup`).
  - Phase 2: 신규 에디터 `.cs` (줄 수 무관) → **Tier 1 ④** (`unity-reviewer` 1회 + 독립 검토).
  - Phase 3: `.asmdef` 신규/수정 → **Tier 1 ①** (`unity-reviewer` 1회 + 독립 검토).
- **금지선 (§0)**: `.unity`/`.asset` YAML 텍스트 직접 수정 금지, 고아 메시 자동 삭제 금지, `TrackLook` 빈 줄 diff 커밋 금지(`docs/HANDOFF.md:82`).
- **작업 공간**: Unity 에디터 재빌드·PlayMode 테스트 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/WORKTREE.md` §9-4).

---

## 4. (과거 기록 — 1차 완료로 대체됨) Phase 1 합의 요청서 (§3-2)

> **주의**: 2026-12-07 `feature/track-lighting-followup` (`DECISIONS.md:279-285`)으로 1차 반영이 끝났으며 STADIUM 그늘·FINGER 조명값은 유지됐다. 이 절은 과거 기록 보관용이며 재승인 근거로 쓰지 않는다. Phase 2·3 착수 시 새 §3-2 합의 요청서를 작성한다.

```text
목표:        트랙 조명 후속(STADIUM 그늘 완화·FINGER 조명 PALM 과 차별화·상대 월드 Light Awake 비활성화)을
             반영하고, STADIUM·SUMMIT 실에셋 UseLight 조명값 단언 및 상대 월드 초기 Light 검증을 추가한다.
건드릴 것:
  - Assets/_Project/Scripts/Runtime/ChainRush/Flow/RaceAssembler.cs:112-117 (상대 월드 Light Awake 비활성화)
  - Assets/_Project/Scripts/Editor/ChainRush/StadiumEnvironmentBuilder.cs:68-69 (A1=(b) 조명 조정)
  - Assets/_Project/Scripts/Editor/ChainRush/FingerLanesEnvironmentBuilder.cs:72-73 (A2=(a) FINGER 조명 차별화)
  - Assets/_Project/Data/TrackLook_Stadium.asset, TrackLook_FingerLanes.asset
    (조명 필드만 저장하는 에디터 경로로 갱신; 기존 BuildLook() 전체 실행 시 도로·벽·표시 재질 및 하늘 텍스처 저장 대상 포함 — 내용 무변경 파일은 커밋 제외)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushFlowTests.cs (STADIUM·SUMMIT 실에셋 UseLight 단언 추가)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushRaceFieldTests.cs (상대 월드 초기 Light 상태 신규 테스트 추가; 기존 단언 수정 시 Tier 1)
새로 만들 것: 없음
검증 방법:
  1) 컴파일 에러 0 + EditMode (영향 기반 이름으로 실행): TrackLookTests
  2) PlayMode (영향 기반 이름으로 실행, !^Lap$ 명시 — VERIFICATION §4-4):
     ChainRushFlowTests 중 조명 관련 테스트(신규 STADIUM·SUMMIT 조명 단언, 기존 Race_WithATrackLook*,
     Race_FingerLanesLook_PlaysTheTracksMusicAndAmbience), ChainRushRaceFieldTests 중 상대 월드 초기 상태 테스트
     (모든 실행 tools/test-runs.ps1 -Record + XML 값 보고; 전체 게이트는 마일스톤)
  3) 레이스 시점(STADIUM·FINGER vs PALM 동일 조건) + 튜토리얼(목표·봉 가독성) 전후 렌더 비교
  4) 최종 diff 기준 Tier 판정 + §7-6 독립 검토(Claude 구현 → Codex 검토)
안 하는 것:  ChainRushSceneBuilder.cs:185 TestBench 앰비언트 변경(요구 확인 전 보류),
             TrackLook 스키마 변경(A1=(b)), Phase 2(ShortcutSign·PALM·FBX 도구),
             Phase 3(ExteriorAssets 테스트), FacadeKit·BuildingKit·K2/K6/K7/K8~K10 사후 리뷰
```
