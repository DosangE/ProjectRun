# Orca 구현 병렬 2단계 검토 · 요청서 (§3-2)

> 2026-12-08 작성 (Antigravity, 비-Unity sparse worktree `docs/proposal-parallel-impl-phase2`, `dev` `4d08aa7` 기준).
> **이 문서는 구현 승인이 아니다** — 0절 결정 질문(P1~P4)에 답하고, P1=(b) 도입을 고른 경우에만 4절 합의 요청서에 명시적 승인("ㄱㄱ" 등)을 받은 뒤 착수한다(`CLAUDE.md` §3-3). P1=(a) 현행 유지를 고르면 코드 변경 없이 `docs/DECISIONS.md` 에 보류/종결 결정만 남긴다.
> 근거 원본: `docs/HANDOFF.md:47`, `docs/DECISIONS.md:873`, `docs/PROPOSAL_ORCA_MODEL_ROUTING.md:36-44,85-94`, `docs/PROPOSAL_ORCA_BUNDLE_B.md:178-183`, `docs/RULES/WORKTREE.md` §9-4, `tools/hooks/sparse-cone.ps1:18-41`.
> 참고한 기존 요청서 형식: `docs/PROPOSAL_ORCA_MODEL_ROUTING.md`, `docs/PROPOSAL_ORCA_BUNDLE_B.md` (`CLAUDE.md` §2).

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| P1 | **구현 병렬 2단계(`Assets/` C# 서브 병렬 작성) 도입 여부** | **(a)** **현행 1단계 유지 (2단계 v1.0 보류)** — Unity `Assets/` 구현·검증은 메인 트리 직렬, Orca 서브 세션은 비-Unity(`docs/`·`tools/`·조사·설계·요청서) 전담 유지 · **(b)** **제한적 2단계 도입** — P2 에서 정한 좁은 범위의 `Assets/_Project/Scripts/` **기존 `.cs` 수정(`M`)만** 서브에 허용(새 파일·`Editor/`·`.asmdef`·에셋 금지), 컴파일·테스트·병합은 메인 트리에서 직렬 수행 · **(c)** **전체 코드 병렬** — 새 `.cs`·`Editor/` 포함 | **(a) 현행 1단계 유지**. Unity 에디터는 1개라 컴파일·PlayMode 테스트·`test-runs.ps1` 기록이 결국 메인 트리 직렬 병목이고, 서브 트리에서는 `.meta` GUID 발급이 금지(`CLAUDE.md` §0)되어 새 `.cs` 를 만들 수 없다. 2단계를 열면 보호 하네스 파일(`sparse-cone.ps1`·`guard.ps1`·`sub-launch.ps1`·`orca-setup.ps1`·`docs/RULES/`) 대폭 수정과 미컴파일 브랜치 통합 비용이 생기는 반면, v1.0 규모에서는 비-Unity 병렬(조사·요청서·도구)만으로 토큰 분산과 병렬화가 충분히 작동한다 |
| P2 | *(P1=(b) 선택 시)* 서브 세션의 `Assets/` 쓰기 경계 | **(a)** `Assets/_Project/Scripts/Runtime/ChainRush/`·`Tests/EditMode/` 아래 **기존 `.cs` 수정(`M`)만** 허용 — 새 파일(`A`)·삭제(`D`)·이동(`R`), `Editor/`(자동 실행 코드), `.asmdef`, `.meta`, 씬/프리팹/에셋 전면 차단 · **(b)** `Runtime/ChainRush/`·`Tests/EditMode/` 아래 새 `.cs` 생성(`A`)까지 허용 *(별도 요청서 필요 — 아래 4절 범위 밖)* | **(a)**. (b) 는 메인 트리 통합 전까지 `.meta` 없는 고아 `.cs` 가 커밋돼 `CLAUDE.md` §0(`.meta` 짝 규칙)와 충돌하고, 통합 시 매번 메인에서 재임포트·추가 커밋이 필요하다. (b) 를 고르면 4절을 그대로 승인하지 않고 새 합의 요청서를 다시 쓴다(`CLAUDE.md:115-118`) |
| P3 | *(P1=(b) 선택 시)* 서브 코드 브랜치의 컴파일·검증·병합 흐름 | **(a)** 서브는 작성·커밋 후 **"검증 안 됨 (서브 트리, Unity 미실행)"** 으로 보고 종료 → 메인 트리에서 브랜치 체크아웃/병합 후 컴파일·EditMode/PlayMode·`tools/test-runs.ps1 -Record`·Tier 1~4 리뷰·교차 검토를 직렬 수행 · **(b)** 별도 Unity batch mode 로 서브 트리 직접 컴파일 | **(a)**. `CLAUDE.md` §0 실행 규칙이 "메인이 아닌 워크트리 경로를 Unity Hub·Editor·batch mode·IDE 솔루션으로 열지 않는다"와 "에디터 열림 시 batch mode 금지"를 명시하므로 (b) 는 금지선 위반이다 |
| P4 | `tools/sub-launch.ps1` 의 TOCTOU 경합(`PROPOSAL_ORCA_BUNDLE_B.md:182`) 동시 처리 여부 | **(a)** P1=(a) 면 현행 문서화 유지(별도 작업 안 함); P1=(b) 로 `sub-launch.ps1` 을 여는 김에 `Local\protoharness-agent-relay` 뮤텍스를 예약 파일 `CreateNew` 완료까지 유지하도록 함께 보강 · **(b)** P1 과 무관하게 TOCTOU 만 별도 브랜치로 먼저 처리 | **(a)**. 단일 개발자 머신에서 `sub-launch` 와 `agent-relay`/`agy-run` 을 수십 ms 간격으로 동시 실행할 확률이 낮아, `sub-launch.ps1` 보호 파일을 여는 작업이 있을 때 함께 묶는 것이 비용 대비 합리적이다 |

---

## 1. 지금 구조와 2단계의 근본 제약 (근거)

1. **현재 1단계 구조 (`docs/RULES/WORKTREE.md` §9-4, `tools/hooks/sparse-cone.ps1:18-41`)**
   - 비-Unity sparse 트리의 cone 목록은 `.agents`, `.claude`, `.codex`, `docs`, `tools` 5개이며, `Assets`, `Packages`, `ProjectSettings`, `art-src` 는 디스크에 체크아웃되지 않는다(`sparse-cone.ps1:18,20`).
   - `guard.ps1` 이 서브 트리의 Unity·Blender MCP 호출과 허용 경로 밖 편집·커밋을 차단한다(`WORKTREE.md` §9-4 6).
   - 실제 운용(2026-12-03~12-08)에서 메인(Unity 구현·검증)과 동시에 서브(요청서 작성·드리프트 정리·`tools/` 수정·외부 조사)가 충돌 없이 병렬 동작함을 실증했다.

2. **2단계(`Assets/` 병렬 구현)의 4가지 하드 제약**
   - **제약 1 — `.meta` GUID 발급 불가 (`CLAUDE.md` §0 파일·에셋)**: `.meta` 는 Unity 만 발급하므로, Unity 를 열 수 없는 서브 트리에서는 새 `.cs`·폴더·에셋을 만들거나 옮길 수 없다.
   - **제약 2 — 단일 Unity 에디터 및 `test-runs.ps1` 단일 XML (`CLAUDE.md` §0 실행, `docs/HANDOFF.md:91`)**: Unity 에디터와 `ChainRush-PlayMode-results.xml` 은 PC 당 하나이며, `tools/test-runs.ps1 -Record` 는 기록 시점 메인 트리의 작업 트리 해시를 테스트 증거로 묶는다. 서브 트리에서 작성한 코드는 **반드시 메인 트리에서 컴파일·테스트해야** 한다.
   - **제약 3 — Codex 반박 F4~F6 (`docs/PROPOSAL_ORCA_MODEL_ROUTING.md:92`)**:
     - **F4 (에디터 자동 실행 코드)**: `Editor/` 를 막아도 런타임 스크립트의 `OnValidate` (예: `Runtime/ChainRush/RunnerProfile.cs:60`)·`[ExecuteAlways]`·`[ExecuteInEditMode]`·`[InitializeOnLoadMethod]` 변경이 열려 있는 메인 에디터에 체크아웃·임포트되는 순간 리뷰 전에 즉시 실행된다. 따라서 2단계 도입 시 **열린 메인 에디터에 체크아웃하기 전에 에디터 시점 콜백 변경 여부를 먼저 diff 검토**하거나 해당 콜백 포함 파일을 허용 대상에서 제외해야 한다.
     - **F5 (코드 브랜치 통합 검증)**: 두 브랜치가 같은 시뮬·API 를 동시에 고치면 통합 시 컴파일 에러·회귀가 뒤늦게 터져 직렬보다 왕복 비용이 커질 수 있다.
     - **F6 (테스트 증거 연결)**: 서브 커밋 시점에는 컴파일조차 안 된 상태라, 검증 없이 `dev` 로 병합되지 않도록 훅·체크리스트 경계가 필요하다.
   - **제약 4 — `sparse-checkout` cone 정책 확장 부담 (`tools/hooks/sparse-cone.ps1:18-41`, `WORKTREE.md` §9-4 3·7)**:
     - 현재 `sparse-cone.ps1` 과 Orca 프리셋(`ProtoHarness 비-Unity (§9-4)`)은 5개 비-Unity 폴더를 단일 원본으로 고정하고 있다. `Assets/_Project/Scripts/` 만 여는 **2종 프리셋/모드**를 도입하면 `sparse-cone.ps1`, `guard.ps1`, `orca-setup.ps1`, `sub-launch.ps1`, `WORKTREE.md` 가 모두 두 모드를 분기해야 해 하네스 복잡도가 크게 증가한다.

---

## 2. 선택지별 비교

| 항목 | P1=(a) 현행 1단계 유지 (권고) | P1=(b) 제한적 2단계 (기존 `.cs` 수정 전용) |
|---|---|---|
| 서브 트리 허용 범위 | `docs/`, `tools/`(비-Assets), `.claude/` 등 | 위 + `Assets/_Project/Scripts/Runtime/ChainRush/`·`Tests/EditMode/` 기존 `.cs` `M` 만 |
| 새 `.cs` / 에셋 / `Editor/` | 메인 트리 전용 | 메인 트리 전용 (동일) |
| 컴파일·테스트 | 메인 트리 1회 | 서브 작성(미컴파일) → 메인 체크아웃·컴파일·수정 → 테스트 (2단계 왕복) |
| 보호 하네스 파일 변경 | **0건** | `sparse-cone.ps1`·`guard.ps1`·`sub-launch.ps1`·`orca-setup.ps1`·`WORKTREE.md`·`SUBAGENTS.md` |
| Orca 프리셋 변경 | 없음 | 신규 코드 전용 프리셋 추가 필요(사용자 수동 설정) |
| 실익 | 비-Unity 병렬(조사·요청서·도구) 이미 안정 | 메인에서 장식/아트/시뮬을 돌리는 동안 독립된 기존 `.cs` 리팩터링·테스트 보강만 병렬화 가능 |

---

## 3. 위험 및 검증 기준 (P1=(b) 도입 시에만 해당)

- **보호 하네스 파일 변경 (`docs/RULES/CROSS-REVIEW.md` §7-6)**: `tools/hooks/sparse-cone.ps1`, `tools/hooks/guard.ps1`, `tools/hooks/orca-setup.ps1`, `tools/sub-launch.ps1`, `docs/RULES/WORKTREE.md`, `docs/RULES/SUBAGENTS.md`, `docs/RULES/BRANCHING.md` (`:51` 의 `Assets/` 메인 전용 조항에 좁은 예외 추가) 는 모두 **보호 하네스 파일**이다.
  - Antigravity 편집은 `guard.ps1` 이 `deny` 하므로 구현은 **Claude 세션**에서 수행하고, **구현하지 않은 모델(Codex) 독립 검토 + 사용자 명시 승인**이 모두 필요하다.
- **남는 위험**:
  - 서브 트리에서 컴파일 확인 없이 짠 C# 코드가 메인 체크아웃 후 시그니처·네임스페이스 오류를 낼 수 있다(서브는 `git show <SHA>:<경로>` 로만 대조).
  - 서브 세션의 셸·자식 프로세스가 메인 트리에 쓰는 경로는 1단계와 마찬가지로 기계로 막지 못한다(`WORKTREE.md` §9-4 6 "남는 위험").

---

## 4. 조건부 합의 요청서 (§3-2)

- **P1=(a) 선택 시 (권고)**: 아래 구현을 진행하지 않고, `docs/DECISIONS.md` 에 "구현 병렬 2단계 v1.0 보류(비-Unity 1단계 유지)" 결정을 기록하고 `docs/HANDOFF.md` 남은 것에서 닫는다.
- **P1=(b) 선택 시**: 아래 범위로 별도 Claude 구현 브랜치 합의를 진행한다.

```text
목표:        Orca 서브 세션에 Runtime/ChainRush·Tests/EditMode 기존 .cs 수정(M) 전용 모드를 추가해
             제한적 구현 병렬 2단계를 열고, sub-launch.ps1 TOCTOU 경합을 함께 닫는다(P1~P4=(b)/(a)).
건드릴 것 (모두 보호 하네스 파일 — Claude 세션 구현 + Codex 검토 + 사용자 승인):
  - tools/hooks/sparse-cone.ps1 (비-Unity 모드 외에 기존 .cs 전용 코드 모드 허용 경로·A/D/R 차단 규칙 추가)
  - tools/hooks/guard.ps1 (코드 모드 서브 트리에서 새 파일 생성·Editor/·.asmdef·.meta·에셋 편집 및 커밋 차단)
  - tools/sub-launch.ps1 (코드 모드 파견 검증 추가 + 뮤텍스 보유 구간을 예약 파일 CreateNew 완료까지 확장)
  - tools/hooks/orca-setup.ps1 (코드 모드 sparse 프리셋 확인 경로 추가)
  - docs/RULES/WORKTREE.md, docs/RULES/SUBAGENTS.md, docs/RULES/BRANCHING.md
      (2단계 코드 모드 규칙·열린 에디터 체크아웃 전 OnValidate 등 콜백 diff 사전 검토·BRANCHING.md:51 좁은 예외 및 메인 통합 검증 의무 반영)
새로 만들 것: 없음
검증 방법 (BRANCHING.md §9-2 문서·훅 실측):
  1) git diff --name-only dev...HEAD (Assets/·Packages/·ProjectSettings/ 0건)
  2) guard.ps1 PreToolUse 입력 판정표 실측: 기존 .cs 수정 허용 vs 새 .cs 생성·Editor/·.asmdef·.meta·MCP 거부
  3) 코드 모드 sparse 트리에서 기존 .cs 수정 커밋 허용 vs A/D/R 스테이징 커밋 거부 실측
  4) 실제 Orca 코드 모드 서브 파견 1회 시범 → 에디터 콜백 diff 사전 검토 → 메인 트리 기능/시범 브랜치에 통합 →
     컴파일 + 영향 EditMode 및 PlayMode 테스트 실행·tools/test-runs.ps1 -Record (BRANCHING.md:22-23) → 그 뒤에만 dev 병합 실증
  5) 독립 검토: 구현(claude) → 검토(codex) + 보호 파일 사용자 명시 승인
안 하는 것:  새 .cs 파일 서브 생성(P2-a), 서브 트리 Unity batch mode 컴파일(P3-a), Editor/·에셋 병렬 쓰기
```
