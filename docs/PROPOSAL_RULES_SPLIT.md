# RULES 분할 판단 요청서 (§3-2)

> **2026-12-07 사용자 승인 S1=(b)·S2=(a)·S3=(b), 2단계 구현 `docs/rules-split` — S3 는 2026-12-07 되돌림(후속)** (사용자 "1~3 실행 허욧ㅇ" 후 2026-12-07 "가" 로 S3 제외, 기록 `docs/DECISIONS.md` 2026-12-07 "RULES 분할 2단계 — SUBAGENTS.md 2분할").
> 2026-12-07 작성 (Antigravity 서브 세션, 브랜치 `docs/rules-split-proposal`, 대상 SHA `63dda5c40912885c54176529b4d509028cf1a047` 기준).
> **이 문서는 2단계(실제 분할·도구 수정) 승인이 아니다** — 보호 하네스 파일(`CLAUDE.md`, `docs/RULES/`, `.claude/agents/`) 변경을 포함하므로 0절 결정 질문(S1~S3)에 답하고 5절 합의 요청서에 명시적 승인을 받은 뒤 진행한다(`docs/RULES/SUBAGENTS.md:183-185@63dda5c`: 구현하지 않은 모델 검토 **+ 사용자 승인** 필수).
> 근거 원본: `docs/HANDOFF.md:42@63dda5c`, `docs/DECISIONS.md:150-183,217-249@63dda5c`, `CLAUDE.md:10-25@63dda5c`, `tools/harness-cost.py` 실측(2026-12-07).
> 참고 형식: `docs/PROPOSAL_HARNESS_FOLLOWUP.md@63dda5c`.

---

## 0. 착수 전 결정 질문 (권고 기본값 포함)

| # | 질문 | 선택지 | 권고 |
|---|---|---|---|
| S1 | `docs/RULES/SUBAGENTS.md`(25,788자, 202줄) 분할 여부 | **(a)** 분할 안 함(현행 유지) · **(b)** 2분할: `SUBAGENTS.md`(§7-0~§7-4, 파견·배정·7종, ~8.9k자) + 새 파일 `docs/RULES/CROSS-REVIEW.md`(§7-5 Codex · §7-6 Antigravity·교차 검토, ~17.5k자) · **(c)** 3분할: (b)에 더해 §7-5 쓰기·기다리기·MCP(L135-L153, ~4.9k자)를 `WRAPPERS.md` 로 이동 | **(b) 2분할** — 12-05 이후 8/12세션(66.7%)에서 18회(통째 4회) 읽혀 RULES 중 가장 크고 빈도가 높다. (b)는 `§7-5` 내부를 찢지 않아 판단/실행 경계와 § 번호 정합성을 유지하면서 파견·배정 확인 시 −16.9k자(−65%), 리뷰·교차 검토 확인 시 −8.3k자(−32%)를 줄인다 |
| S2 | `docs/RULES/WORKTREE.md`(15,420자, 77줄) 분할 여부 | **(a)** 분할 안 함(현행 유지) · **(b)** 2분할: `WORKTREE.md`(§9-4 1~5, sparse 트리 절차, ~8.0k자) + 새 파일 `docs/RULES/ORCA-SUB.md`(§9-4 6~7, Orca 서브 세션·프리셋, ~8.0k자) | **(a) 현행 유지** — 12-05 이후 4/12세션(확인 4회, 통째 2회)으로 빈도가 낮고, 실제 Orca 파견·병합 작업에서는 1(허용 범위)·3(생성)·4(병합)·6(Orca 서브)이 연속으로 함께 읽혀 나누면 오히려 두 파일을 왕복하게 된다 |
| S3 | `tools/harness-cost.py` 복제 세션 기록 묶음 기준 (`docs/DECISIONS.md:182@63dda5c` 한계 ③) | **(a)** 현행 유지(파일 = 1세션) + 중복 쌍 경고 출력만 추가 · **(b)** 엄격 부분집합 제거(한 파일의 모든 `message.id` 가 다른 파일에 포함되면 전신 파일 제외, 진짜 분기는 별도 세션 유지 + 경고) · **(c)** `sessionId` 기준 묶기 | **(b) 엄격 부분집합 제거** — 실측에서 복제 쌍(`6c8fc3a4` ⊂ `19f9d513`)은 서로 다른 `sessionId` 를 가져 (c)는 잡지 못한다. (b)는 `6c8fc3a4`(72/72 `message.id`·90/90 `tool_use_id` 완전 포함)처럼 전신 복제만 정확히 빼 `읽은 세션` 분모·분자 부풂(12→11)을 없앤다 |

---

## 1. 실측 결과 및 지난 측정(8세션) 비교 (근거)

### 1-1. 측정 명령 원문과 출력 발췌

- 실행 시각·환경: 2026-12-07, 이 sparse 트리(`docs/rules-split-proposal`, `63dda5c40912885c54176529b4d509028cf1a047`).
- 참고: Antigravity 샌드박스 안에서는 linked worktree `.git` 포인터가 메인 트리 경로를 가리켜 `git worktree list` 가 `exit 128` 로 실패하므로, `docs/RULES/SUBAGENTS.md:36@63dda5c` 절차대로 샌드박스 밖에서 실행했다(도구 무수정, 종료 코드 **0**).
- 명령 원문:

```text
python -I -B tools/harness-cost.py --all-worktrees --since 2026-12-05
```

- 출력 발췌:

```text
집계 루트 13개 (세션 있는 루트 3개, 미생성/건너뜀 1개): main=11, ..., wt-archived:codex-fallback-rule=1, ..., wt-archived:harness-followup=1, ...
세션 13개 (요청 있는 것 12, 건너뜀 143), 서브에이전트 기록 2개, 기간 시작 2026-12-05
읽지 못한 줄: 메인 0, 서브 0

[조회 — 메인 + 서브]
  읽기 분류 (Read + 셸 읽기 22) {'docs': 79, 'other': 66, 'code:.cs': 30}
  세지 않은 셸 읽기: 실패·거절 1  결과 없음 0  복합 명령(판별 불가) 70  복제 기록 5

[세션 초반 문서 읽기 — 대화형, 처음 5요청, Read + 셸]
  docs/HANDOFF.md                    5회 / 대화형 12세션  통째로 읽은 뒤 증가 중앙값 12,834 (n=1)
  bphb811yj.txt                      4회 / 대화형 12세션  통째로 읽은 뒤 증가 중앙값 26,130 (n=2)
  docs/RULES/SUBAGENTS.md            4회 / 대화형 12세션
  docs/RULES/BRANCHING.md            2회 / 대화형 12세션
  docs/RULES/LOOKUP.md               2회 / 대화형 12세션
  docs/RULES/WRAPPERS.md             1회 / 대화형 12세션

[docs/RULES 문서별 읽기 — 메인 + 서브, 전체 요청]
  docs/RULES/SUBAGENTS.md            18회 (Read 17, 셸 1, 통째 4)  복합 명령 판별 불가 3  읽은 세션 8/12  크기 25,788자
  docs/RULES/BRANCHING.md            10회 (Read 10, 셸 0, 통째 3)  복합 명령 판별 불가 4  읽은 세션 8/12  크기 7,115자
  docs/RULES/VERIFICATION.md          4회 (Read 4, 셸 0, 통째 3)  복합 명령 판별 불가 2  읽은 세션 4/12  크기 10,222자
  docs/RULES/WORKTREE.md              4회 (Read 4, 셸 0, 통째 2)  복합 명령 판별 불가 4  읽은 세션 4/12  크기 15,420자
  docs/RULES/CONVENTIONS.md           3회 (Read 3, 셸 0, 통째 2)  복합 명령 판별 불가 1  읽은 세션 3/12  크기 3,922자
  docs/RULES/CODEX-AGY.md             2회 (Read 2, 셸 0, 통째 1)  복합 명령 판별 불가 1  읽은 세션 1/12  크기 4,550자
  docs/RULES/LOOKUP.md                2회 (Read 2, 셸 0, 통째 2)  복합 명령 판별 불가 0  읽은 세션 2/12  크기 2,248자
  docs/RULES/WRAPPERS.md              2회 (Read 2, 셸 0, 통째 1)  복합 명령 판별 불가 1  읽은 세션 1/12  크기 7,118자
```

### 1-2. 측정표 — 지난 측정(8세션) vs 이번 측정(12세션)

- 기간: `2026-12-05` ~ `2026-12-07` (`CLAUDE.md` 압축 2차·RULES 분리 이후).
- 표기: **하한** = 확인된 읽기(`Read` + 결과 확인 가능한 셸 읽기), **상한** = 하한 + 복합 명령 판별 불가. 크기는 현재 리포(`63dda5c`) 글자 수.
- 지난 측정 원본: `docs/DECISIONS.md:150-165@63dda5c` (2026-12-06, 요청 있는 8세션).

| 문서 | 크기(자) | 지난 8세션 하한 (Read/셸/통째) · 상한 · 세션 | 이번 12세션 하한 (Read/셸/통째) · 상한 · 세션 | 추가 4세션 증감 |
|---|---|---|---|---|
| `SUBAGENTS.md` | 25,788 (`+1,287`) | 12 (11/1/1) · 상한 15 · 4/8 (50.0%) | **18 (17/1/4) · 상한 21 · 8/12 (66.7%)** | 하한 +6, **통째 +3**, 세션 +4/4 |
| `WORKTREE.md` | 15,420 (`±0`) | 1 (1/0/0) · 상한 4 · 1/8 (12.5%) | **4 (4/0/2) · 상한 8 · 4/12 (33.3%)** | 하한 +3, **통째 +2**, 판별 불가 +1, 세션 +3/4 |
| `BRANCHING.md` | 7,115 | 8 (8/0/2) · 상한 12 · 6/8 (75.0%) | 10 (10/0/3) · 상한 14 · 8/12 (66.7%) | 하한 +2, 통째 +1, 세션 +2/4 |
| `VERIFICATION.md` | 10,222 | 2 (2/0/2) · 상한 4 · 2/8 (25.0%) | 4 (4/0/3) · 상한 6 · 4/12 (33.3%) | 하한 +2, 통째 +1, 세션 +2/4 |
| `WRAPPERS.md` | 7,118 | 2 (2/0/1) · 상한 3 · 1/8 (12.5%) | 2 (2/0/1) · 상한 3 · 1/12 (8.3%) | 변동 없음 |
| `CODEX-AGY.md` | 4,550 | 2 (2/0/1) · 상한 3 · 1/8 (12.5%) | 2 (2/0/1) · 상한 3 · 1/12 (8.3%) | 변동 없음 |
| `CONVENTIONS.md` | 3,922 | 1 (1/0/0) · 상한 2 · 1/8 (12.5%) | 3 (3/0/2) · 상한 4 · 3/12 (25.0%) | 하한 +2, 통째 +2, 세션 +2/4 |
| `LOOKUP.md` | 2,248 | 1 (1/0/1) · 상한 1 · 1/8 (12.5%) | 2 (2/0/2) · 상한 2 · 2/12 (16.7%) | 하한 +1, 통째 +1, 세션 +1/4 |

- **알려진 한계 (`docs/DECISIONS.md:182@63dda5c`)**: ① 단독 `&` 백그라운드(`cat f &`)를 확인된 읽기로 셈 ② 하이픈 heredoc 표식(`<<END-OF-TEXT`)이 잘려 뒤 읽기를 버림 ③ 복제 기록이 "읽은 세션"·세션 초반 읽기에 파일마다 따로 남음. 이번 12세션 중 `main/6c8fc3a4` 는 `main/19f9d513` 의 완전 전신 복제(아래 3절 S3 실측)이므로 독립 세션 기준으로는 **11세션**(`SUBAGENTS.md` 8/11 = 72.7%, `WORKTREE.md` 4/11 = 36.4%, `BRANCHING.md` 7/11 = 63.6%)이다.
- **관측 요약**: 8세션 때보다 4세션(`26e71b4d`·`c87ab55c`·`d2d5ea2e`·`1b9be67c`)이 더 쌓이자 **`SUBAGENTS.md` 는 추가 4세션 모두에서 읽혔고 통째 읽기가 1→4회로 늘었다.** `SUBAGENTS.md` 자체도 12-06 Codex 소진 대체 검토 규칙이 추가되며 24,501 → 25,788자(+1,287자)로 더 커졌다. `WORKTREE.md` 도 1/8 → 4/12세션으로 늘었으나 여전히 `SUBAGENTS.md` 의 절반 수준(횟수 4 vs 18)이다.

---

## 2. 문서별 절 크기 · 실제 읽기 패턴 · 트리거 대조 분석

### 2-1. `docs/RULES/SUBAGENTS.md` (25,788자, 202줄@63dda5c)

| 절 | 줄 범위 | 줄 수 | 글자 수 | 비중 | 주요 내용 |
|---|---|---:|---:|---:|---|
| 머리말 | `L1-L7` | 7 | 424 | 1.6% | 읽기 시점·구속력 |
| `§7-0` 작업별 배정·모델·노력 | `L8-L45` | 38 | 5,304 | 20.6% | 배정 표·High 기준·Antigravity 메인·모델/노력 전달 |
| `§7-1` 7종 | `L46-L67` | 22 | 2,147 | 8.3% | `.claude/agents/` 7종 표·읽기 전용 에이전트 Bash 없음 |
| `§7-2` 병렬 / 직렬 | `L68-L76` | 9 | 176 | 0.7% | 병렬 OK·직렬 필수 |
| `§7-3` 파견 기준 | `L77-L90` | 14 | 451 | 1.7% | 파견 vs 직접 기본값 |
| `§7-4` 파견할 때 지키는 것 | `L91-L96` | 6 | 213 | 0.8% | 프롬프트 필수 요소·근거 검증 |
| **`§7-5` Codex** | `L97-L153` | 57 | **11,937** | **46.3%** | 쓰는 곳(2.8k) · **리뷰 규모 Tier 1~4(4.0k)** · 지키는 것/기다리기(2.1k) · Unity/Blender MCP(2.8k) |
| **`§7-6` Antigravity·교차 검토** | `L154-L202` | 49 | **5,136** | **19.9%** | 쓰는 곳(1.8k) · **교차 검토 표·하네스 파일·소진 대체(2.0k)** · Orca vs agy-run·중계(1.0k) |

- **12세션 실제 읽기 내역 (확인 18회 = 메인 15 + 서브 3, 판별 불가 3회)**:
  - **통째 읽기 4회**: `d407e225`(PowerShell, `feature/perf-bench-phase-a`), `d2d5ea2e`(Read, `feature/perf-minimap-palm`), `26e71b4d`(Read, `docs/handoff-perf-defer`/`feature/track-lighting-followup`), `1b9be67c`(Read, `docs/codex-fallback-review-rule` 수정 대상).
  - **3분할 전독 1세션**: `c87ab55c`(`feature/perf-glquads-batch-probe`) — `L1-96` + `L97-153` + `L154-202` 로 사실상 통독.
  - **부분 읽기(§7-0~§7-4만)**: `6005fbfa`(Read `L8-45`, `L68-96`), 서브에이전트 `6c8fc3a4/agent-aa64b703`(Read `L1-100`).
  - **부분 읽기(§7-5·§7-6 중심)**: `d104ddac`(Read `L97-202`), `e3c570ad`(Read `L66-77`, `L97-164`), `d407e225`(Read `L8-45`, `L83-150`, `L151-190`), 서브에이전트 `6c8fc3a4/agent-a099944d`(Read `L1-60`, `L60-200`).
  - **판별 불가 3회**: `19f9d513`/`6c8fc3a4` 압축 설계 세션 2회(중복 `tool_use_id` 2건), `6005fbfa` `sed -n '153,400p' | grep` 1회.
- **트리거 대조 (`CLAUDE.md:15@63dda5c`)**:
  - 현재 1행에 **① 서브에이전트·Orca 서브 파견/배정(§7-0~§7-4, 8.7k자)** 과 **② Codex·Antigravity 호출·병합 전 리뷰 규모(Tier 1~4)·교차 검토(§7-5~§7-6, 17.1k자)** 가 함께 묶여 있다.
  - 일반 `feature/` 코드 세션은 대부분 병합 전 리뷰/교차 검토(§7-5·§7-6)나 배정(§7-0) 중 **한쪽 목적**으로 들어오는데, 문서가 25.8k자 하나라 통째 읽기(4회) 또는 3분할 전독(`c87ab55c`)으로 불필요한 절까지 컨텍스트에 들어간다. 특히 세션 초반 5요청 이내에도 4회나 읽혔다(1-1 출력 발췌).

### 2-2. `docs/RULES/WORKTREE.md` (15,420자, 77줄@63dda5c)

| 항목 | 줄 범위 | 줄 수 | 글자 수 | 비중 | 주요 내용 |
|---|---|---:|---:|---:|---|
| 머리말 + `§9-4` 금지 명령 | `L1-L13` | 13 | 1,191 | 7.7% | 읽기 시점·금지 명령 목록 |
| 1. 허용 범위 | `L14-L18` | 5 | 869 | 5.6% | cone 5폴더·메인 전용 도구 제외 |
| 2. 만드는 때와 자리 | `L19` | 1 | 297 | 1.9% | 합의 조건·형제 경로 |
| 3. 만드는 절차 | `L20-L39` | 20 | 2,633 | 17.1% | `--no-checkout`·`sparse-checkout` 절차·실패 정리 |
| 4. 병합·충돌·정리 | `L40-L48` | 9 | 1,605 | 10.4% | 경우 A/B/C·허용 범위 밖 확인·삭제 |
| 5. 트리 사이의 제약과 래퍼 | `L49-L54` | 6 | 1,207 | 7.8% | `agy-run`·`agent-relay`·`harness-cost` 제약 |
| **6. Orca 서브 세션** | `L55-L71` | 17 | **5,169** | **33.5%** | `sub-launch.ps1`·권한·서브 제약·커밋·검토 범위 |
| **7. Orca 로 만든 트리** | `L72-L77` | 6 | **2,449** | **15.9%** | 프리셋·`orca-setup.ps1`·시범 기록 |

- **12세션 실제 읽기 내역 (확인 4회, 판별 불가 4회)**:
  - **통째 읽기 2회**: `26e71b4d`(Read 통째), `d2d5ea2e`(Read 통째).
  - **부분 읽기 2회**: `c87ab55c`(Read `L8-77`, 머리말 7줄 제외 전체 14.8k자), `d104ddac`(Read `L40-71`, 4. 병합 ~ 6. Orca 서브 세션).
  - **판별 불가 4회**: `6005fbfa` 2회(`L14-18;49-71` 1·5·6번 + `L20-48` 3·4번), `d104ddac` 1회(`L57;66-72` 6번), `905be5ca` 1회(규칙 검증 루프).
- **트리거 대조 (`CLAUDE.md:19-20@63dda5c`)**:
  - `CLAUDE.md:19` 가 sparse 트리 생성·병합(1~5, 7,802자)과 Orca 서브 세션·프리셋(6~7, 7,618자)을 한 행에 묶고, `CLAUDE.md:20` 만 `§9-4 5` 를 따로 가리킨다.
  - 그러나 실제 로그(`6005fbfa`, `d104ddac`, `c87ab55c`, `26e71b4d`, `d2d5ea2e`)를 보면 Orca 서브 세션 파견·병합 시 **1(허용 범위)·3(생성)·4(병합)·6(파견/검토)** 을 함께 읽었다. 1~5와 6~7을 나누면 메인에서 Orca 서브 세션을 운영할 때 두 파일을 다 읽게 된다.

---

## 3. 결정 항목별 선택지 상세

### S1. `docs/RULES/SUBAGENTS.md` 분할 여부

| 선택지 | 구성 및 `CLAUDE.md` 트리거 변경 | 기대 절감 (문자 수 근거) | 위험 · 비용 |
|---|---|---|---|
| **(a) 분할 안 함** | 현행 유지(`SUBAGENTS.md` 25,788자) | 0자 | 8/12세션(66.7%)에서 읽히는 최대 문서. 통째 읽기 1→4회 증가 추세. 규칙 추가 시마다 통독 비용 누적 |
| **(b) 2분할 (권장)** | • `SUBAGENTS.md` (§7-0~§7-4 + `→` 2줄, **~8.9k자**): 트리거 `서브에이전트·Orca 서브 세션을 파견하거나 파견·서브 세션의 에이전트·모델·노력을 정할 때`<br>• 새 파일 `docs/RULES/CROSS-REVIEW.md` (§7-5 Codex · §7-6 Antigravity·교차 검토, **~17.5k자**): 트리거 `Codex·Antigravity 를 부르거나 그 둘로 작업하기 전, 병합 전 리뷰 규모(Tier 1~4)·교차 검토·하네스 파일 보호 규칙을 확인할 때` | • 파견·배정 확인 시: 25,788 → ~8,900자 (**−16.9k자, −65.5%**)<br>• 리뷰·교차 검토 확인 시: 25,788 → ~17,500자 (**−8.3k자, −32.2%**) | • § 번호(§7-0~§7-6) 유지, 원래 자리 `→` 줄 남김(`CLAUDE.md:22`)<br>• 6개 규칙 문서 + `CLAUDE.md` + `unity-architect.md`(`.codex/` 재생성) 참조 경로 동기화 필요(아래 4절)<br>• `CLAUDE.md` 상단 표 +1행(~130자) 증가<br>• 보호 파일 변경(Claude + Codex 검토 + 사용자 승인) |
| **(c) 3분할** | (b)에 더해 §7-5 "지키는 것"·Unity/Blender MCP(`L135-L153`, 4,860자)를 `WRAPPERS.md`(7,118→~12,000자)로 이동, `CROSS-REVIEW.md` 는 **~12.6k자** | • 리뷰·교차 검토 확인 시: 25,788 → ~12,600자 (**−13.2k자, −51.1%**) — (b)보다 4.9k자 추가 절감 | • 12-05 2차 압축 때 "판단과 실행 상세가 한 문장에 섞여 보류"한 블록(`docs/DECISIONS.md:223@63dda5c`)을 쪼개야 해 두 곳 기재 위험 증가<br>• `L140-L146` "기다리기" 는 companion 리뷰에서도 써(`DECISIONS.md:221@63dda5c`) 리뷰 시 `WRAPPERS.md` 까지 2파일 읽게 됨 |

- **권장**: **(b) 2분할**. 판단/실행 경계와 `§7-5` 완결성을 깨지 않으면서 가장 빈번한 문서(8/12세션)의 읽기 비용을 32~66% 줄인다.

### S2. `docs/RULES/WORKTREE.md` 분할 여부

| 선택지 | 구성 및 `CLAUDE.md` 트리거 변경 | 기대 절감 (문자 수 근거) | 위험 · 비용 |
|---|---|---|---|
| **(a) 분할 안 함 (권장)** | 현행 유지(`WORKTREE.md` 15,420자, `CLAUDE.md:19-20` 유지) | 0자 | Orca 서브 세션이 주류가 되어 `WORKTREE.md` 통독 빈도가 급증하면 추후 재검토 필요 |
| **(b) 2분할** | • `WORKTREE.md` (§9-4 1~5, sparse 트리, **~8.0k자**)<br>• 새 파일 `docs/RULES/ORCA-SUB.md` (§9-4 6~7, Orca 서브·프리셋, **~8.0k자**)<br>• `CLAUDE.md:19` 를 2행으로 분리, `AGENTS.md:17` 경로 갱신 | • 서브 세션 진입(`AGENTS.md:17`) 또는 일반 sparse 트리만 볼 때: 15,420 → ~8,000자 (**−7.4k자, −48%**) | • 현재 빈도 4/12세션(확인 4회)으로 절감 모수가 작음<br>• 메인에서 Orca 서브 파견·병합 시 1·3·4(트리)와 6(파견)이 연속 절차라 두 파일을 모두 읽게 되어 절감 상쇄<br>• `§9-4` 한 절이 두 파일로 쪼개져 참조 분산(6개 이상 문서·`AGENTS.md:17` 갱신) |

- **권장**: **(a) 분할 안 함**. 표본 12세션 기준 빈도(4/12)와 연속 읽기 패턴을 볼 때 지금은 분할 편익보다 분산 비용이 크다.

### S3. 복제 세션 기록 묶음 기준 (`tools/harness-cost.py`)

- **실측 근거 (2026-12-07)**:
  - 전체 156개 세션 중 `message.id` 를 공유하는 쌍은 **3쌍**: `main/0d2f21d5`↔`main/e48e6b7e`(77개), **`main/19f9d513`↔`main/6c8fc3a4`(72개, 12-05 이후 포함)**, `main/287dc4ea`↔`main/d896a44f`(11개).
  - `6c8fc3a4`(72 `message.id`, 90 `tool_use_id`, 664 `uuid`, `sessionId=6c8fc3a4`)는 `19f9d513`(82 `message.id`, 99 `tool_use_id`, 748 `uuid`, `sessionId=19f9d513`)과 **663/664 `uuid`·72/72 `message.id`·90/90 `tool_use_id` 가 겹치는 완전 부분집합**이다.
  - 현재 `harness-cost.py:730-735@63dda5c` 는 `rules` 횟수만 `tool_use_id` 로 중복 제거하고, `rules_docs`(읽은 세션)와 세션 수 분모에는 두 파일을 따로 넣어 `BRANCHING.md` `8/12` 가 실제로는 `7/11` 인데 부풀어 나온다.

| 선택지 | 동작 | 장점 | 위험 · 한계 |
|---|---|---|---|
| **(a) 현행 유지 + 경고 출력** | 파일 = 1세션 유지, `message.id` 공유 쌍만 요약 줄에 경고 | 기존 기준선 수치 연속성 100% 유지, 코드 변경 최소 | `읽은 세션` 분자·분모 부풂이 그대로 남아 사람이 매번 보정해야 함 |
| **(b) 엄격 부분집합 전신 제외 (권장)** | 파일 A의 비합성 `message.id` 집합이 비어 있지 않고 파일 B의 진부분집합(또는 동치 시 파일명/시각 기준 하나)이면 A를 복제 전신으로 건너뛰고 건수·쌍을 보고. 양쪽 모두 고유 `message.id` 가 있는 진짜 분기(`/fork`)만 별도 세션으로 두고 경고 출력 | `6c8fc3a4 ⊂ 19f9d513` 같은 전신 복제를 정확히 제거(12→11세션), 진짜 분기 작업은 합치지 않아 왜곡 없음. 토큰·요청 수·초반 읽기·RULES 세션 수 일관성 확보 | `tools/harness-cost.py` 수정 + `tools/test_harness_cost.py` 단위 테스트 추가 필요(이전 기준선 대비 세션 수 −1~−3 변동 명시) |
| **(c) `sessionId` 기준 묶기** | 같은 `sessionId` 를 1세션으로 병합 | 개념 단순 | **실측 부적합** — `6c8fc3a4` 와 `19f9d513` 은 서로 다른 `sessionId` 를 가지므로 복제를 잡지 못한다 |

- **권장**: **(b) 엄격 부분집합 전신 제외**.

---

## 4. 2단계(실제 분할) 때 바뀔 파일 목록 (`경로:줄@63dda5c`)

> 아래 목록은 권고 기본값 **S1=(b) · S2=(a) · S3=(b)** 기준이다. 1단계(이 요청서)에서는 아무 파일도 고치지 않는다.
>
> **옛 기록 (2026-12-07)** — 이 절은 승인 때의 처음 범위다. 실제 결과는 다르다: S3(4-3)는 구현했다가 되돌렸고(`83522cc`), 4-1 "의도적으로 고치지 않는 파일" 중 `tools/agy-run.ps1` 은 §7-6 경로를 `CROSS-REVIEW.md` 로 갱신했다(같은 커밋). 최종 범위는 `docs/DECISIONS.md` 2026-12-07 "RULES 분할 2단계 — SUBAGENTS.md 2분할".

### 4-1. S1=(b) `SUBAGENTS.md` 2분할 변경 대상

- **새로 만들 파일**: `docs/RULES/CROSS-REVIEW.md` — `SUBAGENTS.md:97-202@63dda5c` (§7-5 Codex · §7-6 Antigravity·교차 검토)를 내용 그대로 이동 + 머리말 추가.
- **수정할 파일**:
  1. `docs/RULES/SUBAGENTS.md:1,4,15,17,18,21-25,28,30,33-35,37,63,89,97-202@63dda5c` — 제목·읽는 시점에서 §7-5·§7-6 분리, 본문 내부 `§7-5`·`§7-6` 참조에 `docs/RULES/CROSS-REVIEW.md` 경로 표기, `L97-202` 자리에 `→ docs/RULES/CROSS-REVIEW.md` 줄 남김.
  2. `CLAUDE.md:15,176@63dda5c` — 맨 위 표에 `docs/RULES/CROSS-REVIEW.md` 행 추가·`SUBAGENTS.md` 행 트리거 축소, §7 `→` 줄에 §7-5·§7-6 새 경로 반영.
  3. `docs/RULES/CODEX-AGY.md:5,44@63dda5c` — `SUBAGENTS.md` §7-5·§7-6 원본 경로를 `CROSS-REVIEW.md` 로 갱신.
  4. `docs/RULES/WRAPPERS.md:3,5,6,10,24,28,42@63dda5c` — `SUBAGENTS.md` §7-5·§7-6 참조 7곳을 `CROSS-REVIEW.md` 로 갱신.
  5. `docs/RULES/BRANCHING.md:33,43@63dda5c` — `SUBAGENTS.md` §7-5·§7-6 참조를 `CROSS-REVIEW.md` 로 갱신.
  6. `docs/RULES/WORKTREE.md:57,63,68@63dda5c` — `SUBAGENTS.md` §7-5·§7-6 참조를 `CROSS-REVIEW.md` 로 갱신 (`:55,71` 의 §7-0 참조는 `SUBAGENTS.md` 유지).
  7. `.claude/agents/unity-architect.md:16@63dda5c` — `SUBAGENTS.md` §7-6 "하네스 파일" 참조를 `CROSS-REVIEW.md` 로 갱신 → `tools/sync-agents.ps1` 실행으로 `.codex/agents/unity-architect.toml` 자동 재생성(`tools/sync-agents.ps1 -Check` exit 0 확인).
  8. `docs/HANDOFF.md:42,44-45,80@63dda5c` — 7번 "RULES 분할 합의" 완료 반영 및 §7-5·§7-6 경로 갱신.
  9. `docs/DECISIONS.md` — 2단계 결정·줄 수 대조·검증 결과 기록 추가.

- **의도적으로 고치지 않는 파일 (12-05 압축 1·2차 선례 `docs/DECISIONS.md:223,241@63dda5c`)**:
  - `tools/hooks/guard.ps1`(40곳), `tools/sub-launch.ps1`(8곳), `tools/agy-run.ps1`(6곳), `tools/agent-relay.ps1`(3곳), `tools/codex-unity.ps1`(2곳), `tools/codex-wait.ps1`(1곳), `tools/hooks/session-start.ps1`(1곳), `tools/hooks/after-agents-edit.ps1`(1곳) 안의 `§7-5`·`§7-6`·`§9-4` 안내 문구는 `SUBAGENTS.md` 의 `→` 줄로 해석되므로 훅 회귀 위험을 피하기 위해 고치지 않는다.
  - `AGENTS.md:17@63dda5c` 는 `SUBAGENTS.md` §7-0 과 `WORKTREE.md` §9-4 6 만 가리키므로 S1=(b)·S2=(a)에서는 **수정 불필요**.

### 4-2. S2=(b) 선택 시 추가 변경 대상 (비권장, 선택 시만)

- 새 파일 `docs/RULES/ORCA-SUB.md`, `docs/RULES/WORKTREE.md:1,4,55-77`, `CLAUDE.md:19,47,208`, `AGENTS.md:17`, `docs/RULES/BRANCHING.md:52,63`, `docs/RULES/SUBAGENTS.md:25,30,34,165,172-174,191`, `docs/RULES/WRAPPERS.md:34,47`.

### 4-3. S3=(b) 선택 시 변경 대상

- `tools/harness-cost.py:555-771` 및 메인 세션 집계 루프(`scan` 호출부) — 비합성 `message.id` 집합 기준 엄격 부분집합 전신 파일 제외 및 제외 건수·분기 경고 출력 추가.
- `tools/test_harness_cost.py` — 엄격 부분집합 제외·진짜 분기 유지·빈 세션 처리 단위 테스트 추가.

---

## 5. 2단계 합의 요청서 초안 (§3-2, 권고 기본값 S1=(b)·S2=(a)·S3=(b) 기준)

```text
목표:        docs/RULES/SUBAGENTS.md(25.8k자)를 파견·배정(§7-0~§7-4)과 Codex·Antigravity·교차 검토
             (§7-5~§7-6, 새 파일 docs/RULES/CROSS-REVIEW.md)로 2분할하고, tools/harness-cost.py 에
             복제 세션 전신 제외(엄격 부분집합)를 추가한다. WORKTREE.md 는 현행 유지한다.
건드릴 것:
  - docs/RULES/SUBAGENTS.md:1,4,15,17-18,21-25,28,30,33-35,37,63,89,97-202@63dda5c
  - CLAUDE.md:15,176@63dda5c
  - docs/RULES/CODEX-AGY.md:5,44@63dda5c
  - docs/RULES/WRAPPERS.md:3,5,6,10,24,28,42@63dda5c
  - docs/RULES/BRANCHING.md:33,43@63dda5c
  - docs/RULES/WORKTREE.md:57,63,68@63dda5c
  - .claude/agents/unity-architect.md:16@63dda5c (+ tools/sync-agents.ps1 로 .codex/agents/unity-architect.toml 재생성)
  - tools/harness-cost.py (엄격 부분집합 전신 제외 + 경고), tools/test_harness_cost.py (단위 테스트 추가)
  - docs/HANDOFF.md:42,44-45,80@63dda5c, docs/DECISIONS.md
새로 만들 것:
  - 목적: Codex·Antigravity 호출·리뷰 규모(Tier 1~4)·교차 검토 규칙(§7-5~§7-6)을 파견·배정 규칙과 분리
  - 경로: docs/RULES/CROSS-REVIEW.md
  - 형태: Markdown 규칙 문서 (CLAUDE.md 의 일부, §7-5·§7-6 원문 이동)
검증 방법:
  1) git diff --name-only dev...HEAD 전체 출력 (Assets/·Packages/·ProjectSettings/ 0건)
  2) 문서 검증(CLAUDE.md §9-2): HEAD:SUBAGENTS.md 줄이 새 SUBAGENTS.md + CROSS-REVIEW.md 에 누락·중복 없이
     옮겨졌는지 스크립트 대조 + 모든 § 참조 전수 해석 + tools/sync-agents.ps1 -Check exit 0 + git diff -- .codex
  3) python -I -B tools/test_harness_cost.py 전체 통과 + python -I -B tools/harness-cost.py --all-worktrees --since 2026-12-05
     실제 실행(전신 복제 6c8fc3a4 제외 확인, 12→11세션)
  4) 보호 하네스 파일 변경: Claude 세션 구현 + Codex 독립 검토(adversarial-review --base dev) + 사용자 승인
안 하는 것:  WORKTREE.md 분할(S2=(a)), §7-5 내부 3분할(S1=(c)), 훅·래퍼 안내 문구(guard.ps1 등) 수정,
             harness-cost.py 셸 파서 재설계(별도 합의), Assets/·씬·프리팹 변경
배정:        Claude 세션(sparse worktree) / claude-opus-5-5 medium / docs/rules-split /
             쓰기 범위: 위 건드릴 것 + docs/RULES/CROSS-REVIEW.md / 커밋 허용
             병합 전 독립 검토: Codex (gpt-6.2-sol, companion adversarial-review --base dev)
```
