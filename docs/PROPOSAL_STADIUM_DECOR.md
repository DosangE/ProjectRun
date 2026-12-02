# STADIUM 장식 보충 · 경량화 구현 요청서 (§3-2)

> 2026-12-01 작성 (Antigravity, 브랜치 `docs/handoff-proposals`, `dev` `e74b327` 기준).
> **Codex 반박 검토 반영 (2026-12-01, 1·2차)**: 1차 6건 + 2차 3건(장식 `.mat` 재질 저장 범위 명시, EditMode `Stadium_Exterior_LedScreensStandProudOfTheirFrames`·PlayMode STADIUM 장식 로드+카운트다운 테스트 구체화, `ExteriorAssets.cs:570,430,680` 인용 및 병합 메시 출력 경로 정정)을 모두 반영했다.
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문에 답하고 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 메인 작업 트리에서 구현을 시작한다.
> 근거 원본: `docs/HANDOFF.md:46`, `docs/DECISIONS.md:194`, `docs/archive/HANDOFF-2026-11-30.md:87`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_BOT_BALANCE_FOLLOWUP.md`, `docs/PROPOSAL_SECURITY.md` (`CLAUDE.md` §2).
> 접두사: `Ed/` = `Assets/_Project/Scripts/Editor/ChainRush/`, `E/` = `Assets/_Project/Scripts/Tests/EditMode/`, `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| S1 | 정점 · 드로우콜 경량화와 장식 보충의 순서 | **(a)** Phase A(경량화: `08 Upper bowl` 좌석 단순화 + `05` 제외 비병합 그룹 재질별 병합) → Phase B(장식 보충: 코너 화살표판·직선 안쪽·인필드 네 귀퉁이·코너 바깥 틈/출입구·갭 2곳 주변)로 분리 · **(b)** 경량화 없이 장식 보충만 바로 진행 | **(a)** 출발선 화면 기준 `verts 5,423,388`·`drawCalls 1,051` 로 5트랙 중 최대이며(`docs/HANDOFF.md:46`) `08 Upper bowl` 이 정점 70.2%, 비병합 소품 1,030개가 렌더러 98.0%를 차지한다. 먼저 Phase A 에서 생성 메시·화면 정점/드로우콜 예산을 확보한 뒤 Phase B 를 동일 카메라 조건 상한 안에서 진행해야 순증을 통제할 수 있다 |
| S2 | `08 Upper bowl` 좌석 정점 절감 방식 (`Ed/StadiumEnvironmentBuilder.cs:376-378,412,436-448`) | **(a)** 14,880개 개별 의자(`SeatBox`, 36 verts/의자 ≈ 535,680 생성 정점)를 블록 단위 연속 벤치/계단식 좌석 띠로 대체(기존 구조 정점 ~154,540 유지 시 `08` 전체 70% 절감을 위해 **좌석 메시 ≤ 52,500 정점** 목표) · **(b)** `SeatRows`(32→16)·`SeatPitch` 조정으로 개수만 축소 | **(a)** 트랙 주행 시점에서는 상단 관중석 개별 의자 등받이(5면)+좌판(4면)이 픽셀 단위로 뭉개진다. 블록 단위 좌석 띠로 바꾸면 좌석 통로(`AisleSeats`)·단차·색감은 유지하면서 생성 메시 정점을 대폭 줄일 수 있다 |
| S3 | `05 Trackside boards` 병합 여부 (`E/TrackDefinitionTests.cs:251`) | **(a)** 기본 병합 대상에서 `05` 를 제외해 `LED module`·`LED screen`·`Dark board frame` 계층(화면 4 cm 돌출 계약) 유지 · **(b)** `05` 도 병합하고 `TrackDefinitionTests.cs:251` 을 병합 전/후 메시 계약 검증으로 수정(기존 단언 수정 → Tier 1 ⑤ 별도 승인) | **(a)** `ExteriorKit.MergeByMaterial` (`Ed/ExteriorKit.cs:117`)로 `05` 를 병합하면 테스트가 찾는 계층이 사라진다. 나머지 비병합 그룹(`02`·`03`·`06`·`07`·`11`)만으로도 렌더러 대다수가 줄어드므로 `05` 는 계층을 유지한다 |
| S4 | 새 장식 소품 제작 방식 및 `BuildLook()` 분리 | **(a)** 기존 K1 `RoadsideKit` + 코드 지오메트리 재사용(Blender 작업 없음), 재빌드 시 `BuildLook()` (`TrackLook_Stadium.asset`·도로/벽 재질·하늘 텍스처 저장)을 건드리지 않는 장식 전용 에디터 경로 사용(또는 실제 저장 대상 전체를 합의안에 명시) · **(b)** 신규 스타디움 전용 Blender FBX 킷 제작 포함 | **(a)** 현재 `Rebuild Stadium Exterior` 메뉴(`Ed/StadiumEnvironmentBuilder.cs:43,59`)는 `BuildLook()` (`Ed/ExteriorAssets.cs:430,570`)까지 실행해 조명 작업(`PROPOSAL_ART_LIGHTING_FOLLOWUP.md`)과 범위가 충돌한다. 장식 전용 빌드 경로를 분리하거나 저장 대상 전체를 명시한다 |

---

## 1. 지금 코드와 조사 상태 (근거)

1. **코드·화면 조사 수치 (`docs/HANDOFF.md:46`, `docs/DECISIONS.md:194`, `docs/archive/HANDOFF-2026-11-30.md:87`)**
   - 2026-12-01 화면 조사(14장) 실측: 출발선 **화면 측정값** `verts 5,423,388`, `drawCalls 1,051`. (`08` 생성 메시 정점 ~690,220 과는 측정 기준이 다르므로 전후 비교 시 생성 정점과 화면 정점을 분리 표기한다.)
   - `08 Upper bowl` 이 전체 정점의 **70.2%**, 비병합 소품 **1,030개**가 렌더러의 **98.0%** 를 차지한다.
   - 빈 구역 확인: 직선 4곳 안쪽, 인필드 네 귀퉁이·엔드라인 뒤, 코너 화살표판 부재, 코너 바깥 어두운 틈·출입구 노출, 갭 2곳(워터점프·장대높이뛰기) 주변 빈약.

2. **`Ed/StadiumEnvironmentBuilder.cs` 현재 구조**
   - **비병합 그룹 (`Box`/`Shape` 개별 렌더러)**:
     - `02 Football field` (`:220, 1006-1053`): 잔디 띠 20개, 엔드존, 야드선·해시마크 ~196쌍, 골포스트 2개, 센터 원반.
     - `03 Water jump and pole vault` (`:221, 1059-1113`): 물웅덩이·장대높이뛰기 지주/바·장애물.
     - `05 Trackside boards` (`:222, 677-716`): 모듈당 렌더러 4개, **`side = -1`(바깥쪽)에만 배치**(`:697, 699-700, 712`), `NearGap`(±6 m, `:120, 694`) 제외. **`E/TrackDefinitionTests.cs:251` 이 `LED module`·`LED screen`·`Dark board frame` 계층으로 4 cm 돌출 계약을 검증한다.**
     - `06 Finish gantry` (`:223, 718-758`): 기둥·보·체커·7세그먼트 시계·포토피니시.
     - `07 Corners and infield` (`:224, 760-838`): 외곽 허들(`HurdlePitch=3f`, `HurdleOffset=2f`, 4박스/개, R22·90°·반폭 6 m 기준 **코너당 16개**, `:126,772-785`, `Assets/_Project/Data/Circuit_Stadium.asset:57,122`), 내곽 패드(`PadPitch=1.2f`, `:786-798`), 팀 벤치 2개(`:814-827`), 엔드존 깃발 12개(`:828-836`). **`CornerBoards` 메서드 없음.**
     - `11 Big screens` (`:233, 602-633`): 대형 스크린 2개 + 행거 4개.
   - **직접 누적 `Surface` 그룹**:
     - `08 Upper bowl` (`:230, 317-448`): `SeatRows=32`, `SeatPitch=1.65f`, `SeatsPerBlock=12`, `AisleSeats=2`, `UpperVertexLimit=700000` (`:84-98, 382-383`), `PortalPitch=25f` (`:97, 352-360` — `bowlEntry` 는 벽 앞 발광 판이므로 실제 어두운 틈 위치는 화면에서 따로 확인 필요). 의자 ~14,880개 × 36 verts ≈ **535,680 생성 정점** + 계단/벽/리브/출입구 ≈ **154,540 생성 정점** = **~690,220 생성 정점**(`:376-378`).
     - `09 Roof` (`:231, 458-484`), `10 Arch` (`:232, 546-600`).
   - **통로 침범 검사 (`:203-213`, `Ed/RoadCorridor.cs:176`)**: `byVertex` 는 꼭짓점만 검사하므로 꼭짓점 사이로 도로를 가로지르는 긴 면을 놓칠 수 있다. 긴 펜스·갭 주변 소품은 **병합 전에도 바운드/점 검사**를 거친 뒤 병합하고, 병합 그룹은 `byVertex` 에 추가한다(`Ed/ExteriorKit.cs:103-104`).
   - **메뉴 부수 저장 (`:43,59,147`)**: 현재 `Rebuild Stadium Exterior` 는 `BuildLook()` (`Ed/ExteriorAssets.cs:430` 하늘 텍스처, `:570` Look 저장)도 호출하며, `BuildLook()` 을 분리하더라도 `StadiumEnvironmentBuilder.cs:147` 의 `Palette` 호출이 장식 `.mat` 재질을 갱신하고 `Ed/ExteriorAssets.cs:770` 에서 저장한다.

---

## 2. 단계별 실행 계획

### Phase A. 경량화 (생성 메시 · 화면 정점/드로우콜 예산 확보)
1. **장식 전용 빌드 경로 분리 (S4=(a))**: `StadiumEnvironmentBuilder` 에서 `BuildLook()` 을 건드리지 않는 장식 전용 재빌드 경로를 분리한다(또는 저장 대상 전체를 합의).
2. **비병합 그룹 재질별 병합 (S3=(a))**: `05 Trackside boards` 는 제외하고 `02`, `03`, `06`, `07`, `11` 을 `ExteriorKit.MergeByMaterial` 로 병합(병합 전 바운드 검사 유지 + 병합 후 `byVertex` 추가). 생성되는 병합 메시 에셋은 `Ed/ExteriorAssets.cs:680` 에 따라 `Assets/_Project/Art/Models/StadiumExterior_<group>_<material>.asset` 에 저장된다.
3. **`08 Upper bowl` 좌석 단순화 (S2=(a))**: 개별 `SeatBox` 를 블록 단위 연속 좌석 띠로 대체해 **좌석 생성 정점 ≤ 52,500** (`08` 전체 ≤ ~207,000, 약 70% 절감)을 달성하고, 좌석 통로·단차 실루엣을 레이스 시점 렌더로 확인한다.
4. **전후 측정**: 생성 메시 정점·프리팹 렌더러 수 및 동일 카메라 출발선 화면 `verts`·`drawCalls` 를 기록한다.

### Phase B. 장식 보충 (빈 구역 해소, 동일 카메라 상한 유지)
1. **코너 화살표판 (`CornerBoards`)**: K1 `RoadsideKit` (`ChevronPanel`/`ChevronArrow`)을 4개 코너 바깥쪽에 배치. `Ed/PalmCoastEnvironmentBuilder.cs:1363` 처럼 **바깥쪽 우회전 표지의 화살표를 180° 회전**하고, 주행 방향 렌더에서 화살표 방향을 육안 확인한다.
2. **직선 4곳 안쪽**: `NearGap` 및 통로 여유를 준수해 안쪽 가드/거리 표지·소품을 배치(긴 펜스는 병합 전 침범 검사 필수).
3. **인필드 네 귀퉁이 · 엔드라인 뒤**: 장비 랙·미디어 테이블·허들 적재·코너 마커 등 보충.
4. **코너 바깥 어두운 틈 · 출입구 노출 정리**: 화면에서 실제 어두운 틈 좌표를 먼저 확인한 뒤 마감 벽면/난간 프레임을 배치한다(`bowlEntry` 발광 판과 구분).
5. **갭 2곳 주변 보강**: 워터점프·장대높이뛰기 양옆 진입 유도 표지·안전 패드 보충(병합 전 침범 검사 + 병합 후 `byVertex`).
6. **Phase B 완료 기준**: 동일 카메라 출발선 화면 `verts`·`drawCalls` 가 Phase A 이후 합의된 상한 이내이며 기존(`5,423,388` / `1,051`)보다 명확히 감소, 2회 연속 재빌드 메시 해시 결정성 일치.

---

## 3. 위험 및 검증 기준

- **Tier 판정 (`docs/RULES/SUBAGENTS.md` §7-5)**: 최종 `dev...HEAD` diff 에 위에서부터 적용한다. `Ed/StadiumEnvironmentBuilder.cs` 합산 **> 100줄** 또는 S3=(b) 기존 테스트 단언 변경 시 **Tier 1 ④/⑤** (`unity-reviewer` 1회 + §7-6 독립 검토). **Antigravity 에는 프리팹·에셋 구현을 배정하지 않는다**(`SUBAGENTS.md:123` → Claude 메인 트리 구현, Codex 독립 검토 + 선택적 Antigravity 시각 검수).
- **주의사항**: `CopySerialized` 덮어쓰기 직후 같은 세션에서 낡은 메시가 보일 수 있으므로 렌더 검증 시 미리보기 씬 인스턴스에 `Object.Instantiate` 사본 메시를 쓰거나 에디터 재시작 후 확인(`docs/HANDOFF.md:64`).
- **작업 공간**: Unity 에디터 재빌드·프리팹 저장 필요 → 메인 작업 트리 직렬 진행(`docs/RULES/BRANCHING.md` §9-4).

---

## 4. Phase A+B 합의 요청서 (§3-2)

```text
목표:        STADIUM 외곽 장식의 정점(08 Upper bowl 좌석 ≤ 52,500)·드로우콜(05 제외 비병합 그룹 병합)을
             경량화하고, 확인된 빈 구역(직선 안쪽·인필드 네 귀퉁이·코너 화살표판·어두운 틈·갭 2곳)을 보충한다.
건드릴 것:
  - Assets/_Project/Scripts/Editor/ChainRush/StadiumEnvironmentBuilder.cs
    (장식 전용 빌드 경로 분리, 08 좌석 단순화, 02/03/06/07/11 병합, 보충 배치, 병합 전·후 침범 검사)
  - Assets/_Project/Prefabs/StadiumExterior.prefab, 기존 STADIUM 생성 메시 에셋,
    및 StadiumEnvironmentBuilder.cs:147 Palette 가 갱신하는 STADIUM 장식 .mat 재질 (에디터 재빌드; 내용 무변경 시 커밋 제외)
  - Assets/_Project/Scripts/Tests/PlayMode/ChainRushFlowTests.cs (STADIUM 장식 씬 로드+카운트다운 확인 테스트 추가)
새로 만들 것:
  - 목적: 02/03/06/07/11 및 보충 소품의 재질별 병합 메시를 프리팹에서 참조하기 위해
    경로: Assets/_Project/Art/Models/StadiumExterior_<group>_<material>.asset (ExteriorAssets.cs:680)
    형태: Unity Mesh 에셋 (에디터 재빌드 생성물, .meta 포함)
검증 방법:
  1) 컴파일 에러 0 (Tundra build) + 장식 전용 재빌드 2회 연속 실행(메시 해시 결정성, road corridor clear, physics=0)
  2) EditMode (영향 기반 이름으로 실행): TrackDefinitionTests.Stadium_Exterior_LedScreensStandProudOfTheirFrames (전체 게이트는 마일스톤)
  3) PlayMode (영향 기반 이름으로 실행): ChainRushFlowTests 에 추가한 STADIUM 장식 씬 로드+카운트다운 테스트
     (시뮬 무변경이므로 Lap·지문 생략, VERIFICATION §4-4; 모든 실행 tools/test-runs.ps1 -Record + XML 값 보고)
  4) 생성 정점·동일 카메라 출발선 verts/drawCalls 전후 비교 + 주행 시점 렌더(우회전 코너 화살표·어두운 틈 확인)
  5) 최종 diff 기준 Tier 판정(Tier 1 예상: unity-reviewer 1회) + §7-6 독립 검토(Claude 구현 → Codex 검토)
안 하는 것:  05 Trackside boards 병합(S3=(a)), TrackLook_Stadium·도로/벽 재질·하늘 텍스처 저장(BuildLook 분리),
             시뮬/도로 좌표 변경, 신규 Blender FBX 킷 제작, ProjectSettings 수정
```
