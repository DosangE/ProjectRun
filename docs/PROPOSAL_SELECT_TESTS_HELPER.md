# 테스트 선택기 구현 요청서 (§3-2) — `tools/select-tests.ps1` 헬퍼 단일 전이 추적 · 경로→테스트 매핑 드리프트 보강

> 2026-12-21 작성 (Claude 서브, 비-Unity sparse worktree `docs/proposal-select-tests-helper`). 기준: `dev` `040454a` (보안 2단계 요청서 병합 직후).
> **Codex 반박 검토 반영 (2026-12-21, 대상 `c7309b6`)**: ① private 헬퍼가 비-private 헬퍼를 거쳐 밖으로 나가는 경로(`LoadSetup` ← `LoadRace`)도 H3 파일 간 확장에 넣음(2-1 1·2, 2-2 규칙 6, 2-3 ⑮, 3-3 Phase A ⑤) ② 멤버 통째 삭제 생략이 남은 오버로드 재바인딩을 놓치지 않게 이름 잔존 검사 추가 — 지금 있는 거짓 음성이라 Phase A 로, `docs/RULES/VERIFICATION.md:104` 문구도 Phase A 에서 함께 고침(2-1 4, 2-2 규칙 9, 2-3 ⑭, 3-2, 3-3) ③ D4 를 바뀐 경로별 규칙 결과·참조 테스트 메서드와 대조하게 고침(다른 경로의 부분 선택으로 경고가 가려지지 않음, 2-4, 3-3 회귀 사례) ④ D2 규칙(`:107`)이 함께 매칭하는 `RaceSetup.cs`·`SpeedScale.cs` 에도 `TrackMakerPlayTests.Maker_` 가 맞는 근거 명시(1-6 D2) ⑤ 3-3 Phase B 가짜 입력 기대값을 2-3 표와 반례별로 일치시킴.
> **이 문서는 구현 승인이 아니다.** 0절 결정 질문에 답을 받고, 4절 합의 요청서에 명시적 구현 승인("ㄱㄱ" 등)을 받은 뒤 구현을 시작한다.
> 출발점: `docs/HANDOFF.md:48` (테스트 범위 3차 "남은 것": 헬퍼 추적 `2e987f8`·`149317e`·`304259a` Contact·Draft, `ShortcutSign.fbx` 미참조 드리프트), `docs/DECISIONS.md:238-252` (2026-12-09 "테스트 범위 2차 — 테스트 메서드 인식 보강만": `:242` 원인 조사, `:250` 버린 대안·반례 목록, `:251` 남은 것 "단일 전이 추적 설계"), `docs/DECISIONS.md:25` (2026-12-21 "테스트 범위 3차" 남은 것), `docs/DECISIONS.md:271` (2026-12-09 "테스트 범위 다시 좁히기" 남은 것 ⓐ·ⓑ), `docs/PROPOSAL_SECURITY_2.md:213,221` (`CustomTrackFiles.cs` 규칙에 `TrackMakerPlayTests` 빠짐, 선택기는 별도 브랜치로 보강).
> 참고한 기존 요청서 형식: `docs/PROPOSAL_SECURITY_2.md`, `docs/PROPOSAL_TEST_TIERS.md` (`CLAUDE.md` §2).
> 기존 자산 검색 근거 (§2): `git grep -n "Get-Members\|Get-HelperCallers\|helper" 040454a -- tools/select-tests.ps1` 에 멤버 단위 추적 함수는 없다. 재사용 대상은 이미 있는 `Find-MethodSignatureEnd`(`tools/select-tests.ps1:238-281`)·`Find-ExpressionBodyEnd`(`:286-333`)·`Get-TestMethods`(`:339-378`)·`Test-HasMultiLineString`(`:188-190`)·`Test-WholeMemberDeletion`(`:384-405`)이다 — 새 파서를 만들지 않는다.
> 접두사: `T/` = `Assets/_Project/Scripts/Tests/PlayMode/`, `R/` = `Assets/_Project/Scripts/Runtime/ChainRush/`. **`tools/select-tests.ps1:<줄>` 과 `T/`·`R/` 의 줄 번호는 모두 `040454a` 기준**(`git show 040454a:<경로>` 로 대조). 과거 커밋의 줄은 그 커밋 이름을 붙인다(예: `304259a:T/ChainRushDraftTests.cs:272`).
> **이 트리에서 `tools/select-tests.ps1` 을 실행하지 않았다** (`docs/RULES/WORKTREE.md:16` — sparse 트리에는 `Assets/` 가 없다). 아래 "지금 출력" 은 DECISIONS 기록과 코드 읽기에서 옮긴 것이고, "이득" 숫자는 `git show <커밋>:<파일>` grep 으로 센 **추정**이다. 실측은 4절 검증 방법대로 메인 트리에서 한다.

---

## 0. 착수 전 결정 질문

지금 도구는 테스트 파일(`T/<Class>.cs`)이 바뀌면 바뀐 줄이 **모두 인식된 테스트 메서드 안**일 때만 그 메서드를 고르고, 하나라도 밖(헬퍼·필드·`SetUp` 등)이면 그 클래스 전체를 고른다(`tools/select-tests.ps1:474,500`). 클래스 밖으로는 넓히지 않는다(`:593` `$classes = @($own)`). 아래 다섯 가지를 정해야 착수할 수 있다. 각 질문의 **(권고)** 가 2·4절 설계의 기본값이다.

### H1. 헬퍼 추적을 들일까, 범위는 어디까지인가

| 선택지 | 내용 | 이득 (1절 3·4 추정) | 위험 |
|---|---|---|---|
| **(a) 권고 — 단일 전이(1단)** | 바뀌었거나 새로 더한 **private 메서드·`const`** 를 그 이름을 **인식된 테스트 메서드 안에서만** 쓰면, 그 테스트들만 고른다. 이름이 테스트 밖(다른 헬퍼·`SetUp`/`TearDown`·필드 초기화식·속성·중첩 타입·클래스 특성)에 한 번이라도 나오면 클래스 전체 (Antigravity 권고, `docs/DECISIONS.md:251`) | `2e987f8` `ChainRushFlowTests` 69 → 4(파일 단위), `149317e` `ChainRushContactTests` 19 → 4(파일 단위). `304259a` Contact·Draft 는 0(`Place` 를 다른 헬퍼가 부른다 → 클래스 전체) | 반례는 2-3절 표대로 모두 클래스 전체로 후퇴. 남는 위험은 정적 상태 누수(2-5) |
| (b) private 헬퍼를 거치는 전이 폐포 | (a) 에 더해 헬퍼 → 헬퍼 호출을 따라가 최종 테스트까지 모은다 | (a) + `304259a` Contact 17 → 12, Draft 7 → 6 | 순환·재귀·메서드 그룹(`Func<> f = H`)·지연 호출을 다 따져야 한다. 이득 대비 반례 면이 넓다 |
| (c) 들이지 않음 | 헬퍼 추적은 버리고 H3·H4(드리프트·파일 간 참조)만 한다 | 0 | 없음 (지금과 같음) |

**병합 단위 이득은 작다**는 점을 먼저 밝힌다. `149317e`·`304259a` 병합은 같은 병합의 `R/Bots/RaceBot.cs` 변경이 `tools/select-tests.ps1:101` 규칙으로 `ChainRushContactTests`·`ChainRushDraftTests`·`RaceBotTests` 를 **클래스 전체로 이미 고르므로** 병합 출력은 바뀌지 않는다(1절 3). 실익은 ① 작업 중 "마지막 통과 이후 테스트 파일만 바뀐" 반복(`docs/RULES/VERIFICATION.md:96`)과 `2e987f8` 같은 UI·로비 병합(`ChainRushFlowTests` 69건 중 규칙이 고른 `Title_`·`Lobby_`·1건 = 25건만 남는다, 추정)에 있다.

### H2. 이름을 어떻게 찾나 (호출자 판정)

| 선택지 | 내용 |
|---|---|
| **(a) 권고 — 원문 토큰 `\b<이름>\b`, 문자열·주석 포함** | 리플렉션 문자열(`GetMethod("…")`·`nameof`)·주석까지 잡아 **더 많이** 고른다. 주석에 이름이 나온 비-테스트 멤버가 있으면 클래스 전체로 가는 과잉이 생기지만 거짓 음성은 늘지 않는다 |
| (b) 문자열·주석을 지우고 찾기 | 과잉은 줄지만 `nameof(H)`·`"H"` 리플렉션 호출과 `[TestCaseSource("H")]` 를 놓친다. 지우는 규칙 자체가 `@"`·`$"`·`"""` 에서 틀릴 수 있다(`docs/DECISIONS.md:248` 의 특성 판정 사례) |

이름은 **옛 판·새 판 양쪽**의 바뀐 멤버 이름을 모두 쓴다(이름 바꿈 뒤 오버로드 재바인딩 반례, 2-3 ⑥).

### H3. `internal`·`public` 테스트 헬퍼의 파일 간 참조 (지금 있는 거짓 음성)

`RaceBotTests` 의 `internal static` 헬퍼 5개(`T/RaceBotTests.cs:626,636,639,642,645`)를 `ChainRushContactTests`·`ChainRushDraftTests`·`ChainRushReplayTests` 가, `ChainRushFlowTests` 의 `internal static` 3개(`T/ChainRushFlowTests.cs:3270,3306,3341`)를 `ChainRushRaceFieldTests`·`ChainRushProbeTests` 가 부른다(1절 5). 지금 도구는 `RaceBotTests.cs` 만 바뀌면 `RaceBotTests` 만 고른다(`tools/select-tests.ps1:593`).

| 선택지 | 내용 |
|---|---|
| **(a) 권고 — 자기 클래스 전체 + 참조 클래스 전체** | 바뀐 줄이 `private` 아닌 멤버(접근 한정자 `internal`·`public`·`protected`, 또는 그 멤버의 해석 실패)에 닿거나, **테스트 밖이 바뀌었고 그 파일에 `private` 아닌 멤버가 하나라도 있으면**(private 헬퍼가 비-private 헬퍼를 거쳐 밖으로 나간다 — `T/RaceBotTests.cs:662` `private LoadSetup` 을 `:655` 의 `internal LoadRace`(`:645`)가 부른다) 자기 클래스 전체에 더해, `T/` 의 다른 파일 중 `\b<Class>\s*\.\s*<이름>\b` 가 나오는 클래스를 **클래스 전체로** 더한다. `$explicitOnly`·`$allOnly`(`:45-46`)에 든 클래스는 고르지 않고 `참고:` 줄로 "이름으로 따로" 를 낸다. `using static` 이 `T/` 에 하나라도 생기면 경고 + 전체(지금 0건, 1절 5) |
| (b) 참조 파일에서도 1단 추적 | 참조 파일 안에서 `<Class>.<이름>` 을 쓰는 테스트만. 이득은 있으나 (a) 에 파일 간 범위 계산이 하나 더 붙는다 — 후속으로 미룬다 |
| (c) 그대로 | 사람이 영향 평가(`docs/RULES/VERIFICATION.md:102`)로 더한다. 지금까지 다른 규칙이 가려 실제 누락이 드러난 적은 없다(1절 5) |

### H4. 경로 → 테스트 매핑 보강 범위

| 항목 | 지금 | 고칠 내용 | 권고 |
|---|---|---|---|
| D1 `R/Flow/CustomTrackFiles.cs` (`tools/select-tests.ps1:116`) | `Title_`·`Lobby_` 4클래스만 | `TrackMakerPlayTests.Maker_` 추가 | **포함** |
| D2 `R/Flow/RaceAssembler.cs`·`RaceSetup.cs`·`SpeedScale.cs` (`:107` 한 규칙) | `ChainRushFlowTests`·`ChainRushProfileTests`·`ChainRushRaceFieldTests`·`ChainRushBotRaceTests` | `TrackMakerPlayTests.Maker_` 추가 (세 파일 모두 제작기 경로가 읽는다, 1-6 D2 — 규칙은 나누지 않는다) | **포함** (이번 조사에서 새로 찾음) |
| D3 `Art/Models/ShortcutSign.fbx` (`:60`) | `Classes = @()`, Why "아직 참조하는 코드·씬·프리팹 없음" | `ChainRushRaceFieldTests.Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies` 를 고르고 Why 를 고친다 | **포함** — HANDOFF 는 "아트 Phase 2 에서 함께 정리"(`docs/HANDOFF.md:48`)지만, 테스트 의존은 Phase 2 와 무관하게 지금 있다. Phase 2 가 트랙에 배치하면 그때 규칙을 다시 본다 |
| D4 참조 교차 경고 (새 검사) | 없음 | 바뀐 경로의 파일 이름(확장자 뺀 것)을 `T/*.cs` 에서 토큰으로 찾아, **그 경로의 규칙 결과**가 그 이름을 쓰는 테스트 메서드(테스트 밖이면 그 클래스의 무엇이든)를 고르지 않았으면 `경고:` 줄. 다른 경로의 부분 선택으로 가려지지 않는다 (전체로 떨어뜨리지 않는다, 2-4) | **포함** — D1·D3 를 둘 다 잡았을 검사다(1절 6) |

- (b) D1·D2 만 하고 D3 는 아트 Phase 2 로, D4 는 뺀다.
- (c) D1 만 (보안 2단계 요청서 `docs/PROPOSAL_SECURITY_2.md:221` 이 가리킨 것만).

### H5. 브랜치를 어떻게 나누나

| 선택지 | 내용 |
|---|---|
| **(a) 권고 — 두 Phase, 둘 다 `tools/select-tests.ps1` 단독 브랜치** | **Phase A** = H3 + H4 + 멤버 통째 삭제 생략의 재바인딩 보강(2-1 4) (고르는 것을 **늘리기만** 하는 변경 — 거짓 음성이 늘 수 없다). **Phase B** = H1 + H2 (좁히는 변경 — 회귀 비교를 따로 본다). 각각 `fix/select-tests-*` |
| (b) 한 브랜치 | 회귀 비교에서 넓어짐(A)과 좁아짐(B)이 섞여 "lost" 판정이 어려워진다 |

두 Phase 모두 `Assets/` 를 건드리지 않는다(3-2 Tier 판정). 두 Phase 모두 `docs/RULES/VERIFICATION.md:104` 문구를 바꿔야 하므로 하네스 파일 변경이 따른다 — Phase A 는 삭제 생략 조건(2-1 4), Phase B 는 단일 전이 예외(3-2).

---

## 1. 지금 코드와 과거 커밋 근거

### 1-1. 지금 도구가 테스트 파일을 다루는 방식

- 표의 `Own` 규칙(`tools/select-tests.ps1:85`) → `Get-OwnTestSelection`(`:407-515`). `-U0` diff 의 hunk 마다 옛 줄(`:465-476`)·새 줄(`:483-503`)이 인식된 테스트 메서드 범위 안인지 본다. 하나라도 밖이면 `$fallback`(클래스 전체, `:474`·`:500`).
- 테스트 메서드 인식은 `Get-TestMethods`(`:339-378`): 8칸 특성 줄(`Test-TestAttribute`, `:229-234`) → 시그니처(`$head`, `:340`; 여러 줄은 `Find-MethodSignatureEnd`, `:238-281`) → 8칸 `{` 다음 첫 8칸 `}` 줄(`:359-366`) 또는 `=>` 식 본문(`Find-ExpressionBodyEnd`, `:286-333`). 특성 위의 `//` 줄은 그 메서드에 붙인다(`:374`).
- 예외(좁히기): 지운 테스트 메서드(`:457-459`), 멤버 통째 삭제(`Test-WholeMemberDeletion`, `:384-405`·`:460`), 메서드 밖의 지운 빈 줄·`//` 줄(`:473`). 여러 줄 문자열(`@"`·`"""`)이 있는 파일은 이 예외를 쓰지 않는다(`Test-HasMultiLineString`, `:188-190`·`:449`).
  - **멤버 통째 삭제 생략의 거짓 음성 (지금 있음, Codex 반박 검토 2026-12-21)**: `:460-463` 은 `Test-WholeMemberDeletion` 이 참이면 그 hunk 의 이름을 보지 않고 건너뛴다. `private static void H(int)` 를 통째로 지우고 `H(float)` 를 남기면 바뀌지 않은 `H(3)` 호출이 컴파일되며 `H(float)` 로 넘어가는데(`:396` 은 생성자·종료자만 거른다), 다른 변경이 없으면 `:505-507` 이 "PlayMode 없음" 을 낸다. "남은 코드가 그것을 쓰면 컴파일이 실패한다"(`docs/RULES/VERIFICATION.md:104`)는 전제가 오버로드에서 깨진다. 2-1 4 가 고친다.
- 바뀐 파일이 그 클래스만 고른다: `$classes = @($own)`(`:593`). 다른 테스트 클래스로 넓히는 경로는 없다.
- 전체 판정과 PlayMode 클래스 목록 확인: `:530-537`. `040454a` 의 `T/` 클래스 33개는 모두 표·`$allOnly`·`$explicitOnly` 에 있다(`git ls-tree` + `class \w+Tests` grep, 1-6) — 클래스 단위 드리프트는 없다.

### 1-2. 보류된 이유 (반례 목록)

`docs/DECISIONS.md:250` 이 헬퍼 추적을 버린 근거로 든 Antigravity 반례 7종: ① 인식 못 한 새 테스트를 "새 멤버" 로 삼켜 0건 선택 ② `SetUp`/`TearDown` 경유 ③ `(` 없는 초기화식 부작용 ④ `partial`·`override` ⑤ 한 줄 다중 필드 ⑥ 이름 바꿈 뒤 오버로드 재바인딩 ⑦ 문자열 안 `{`. 같은 항목의 원인 조사(`:242`)는 "클래스 전체가 맞는 것 6건"(`fe0d0b3` TearDown, `a26884a`·`85f79f7`·`99fa195` `BenchCleanUp` 경로, `304259a` RaceBot `internal`, `7e11985` `internal InputFor`)과 "헬퍼 추적으로만 좁힐 수 있는 것 4건"을 나눴다. 2-3절이 반례마다 대응을 적는다.

### 1-3. 과거 커밋 실제 diff 분석 (`git diff -U0 <m>^1 <m> -- <파일>`)

**`2e987f8`** (`feature/ui-title-runner` 병합, 2026-12-08) — `T/ChainRushFlowTests.cs` 한 hunk `@@ -171,0 +172,131 @@`(추가만):
- 새 테스트 4개 `Title_StepRunner_…`·`Title_StepRunnerPastEitherEnd_…`·`Title_EnterThenBack_…`·`Title_Disabled_…` + 새 `private const int TitlePreviewTextureSize = 1040;`(`2e987f8:T/ChainRushFlowTests.cs:272`) + 새 `private static` 헬퍼 3개 `PreviewStages`(`:274`)·`PreviewTextures`(`:282`)·`PreviewCamera`(`:290`).
- 이름이 나오는 곳: `PreviewStages()`·`PreviewTextures(TitlePreviewTextureSize)` 는 `:236-252`(새 테스트 안), `PreviewCamera()` 는 `:262`(새 테스트 안)뿐 — **모두 1단**. H1 (a) 면 새 테스트 4개만 고른다. 지금은 `const`·헬퍼 줄이 메서드 밖이라 클래스 전체(69건).
- 병합 단위: 같은 병합의 `R/Flow/TitleScreen.cs`·`Lobby/LobbyView.cs`·`RunnerPreview.cs` 가 지금 표(`:110`·`:113`)로 `ChainRushFlowTests.Title_`(6)·`Lobby_`(18)·`Race_FromTheLobby_RacesTheChosenDefinitionAndCountsIn`(1)을 고른다(`2e987f8` 의 테스트 이름 grep). 새 테스트 4개는 모두 `Title_` 라 그 안에 든다 → `ChainRushFlowTests` 69 → 25 (추정).

**`149317e`** (`feature/bot-followup-phase-c2` 병합, 2026-12-08) — `T/ChainRushContactTests.cs`:
- `@@ -180,4 +180,5 @@` 테스트 위 `//` 주석(→ `:374` 로 그 테스트 범위), `@@ -190 +191 @@` 테스트 본문 한 줄, `@@ -191,0 +193,96 @@` 새 테스트 2개(`Contact_BrokenBotSwing_RespawnEndsTheRehookWait`·`Catchup_AppliedShare_…`) + **테스트 본문에서 뽑아낸 새 private 헬퍼** `BreakBotSwing`(`149317e:T/ChainRushContactTests.cs:286`), `@@ -206,5 +303 @@` 옛 테스트 본문 5줄 → 새 헬퍼 안 `return input;`, `@@ -586,0 +680 @@`·`@@ -587,0 +682 @@` `Field_AnOpponentsInputThrows_…` 단언 2줄.
- `BreakBotSwing` 이 나오는 곳: `:193`·`:224`(두 테스트 안)뿐 → **1단**. H1 (a) 면 4개(Waits·RespawnEnds·Catchup·Field_AnOpponents)만. 지금은 19건 클래스 전체.
- 병합 단위: 같은 병합의 `R/Bots/BotTuning.cs`·`RaceBot.cs` 가 `:101` 규칙으로 `ChainRushContactTests` 클래스 전체를 고른다 → **병합 출력은 바뀌지 않는다.** 이득은 작업 중 반복에만 있다.
- 같은 병합의 `T/BotLapBenchTests.cs` 는 `:82` 규칙(`Classes = @()`)이라 무관.

**`304259a`** (`feature/bot-followup-phase-a` 병합, 2026-12-07) — Contact·Draft:
- `T/ChainRushContactTests.cs` `@@ -647,15 +647,7 @@`, `T/ChainRushDraftTests.cs` `@@ -269,15 +269,7 @@`: 블록 본문 `Place`(8줄)를 `private static void Place(…) => RaceBotTests.Place(world, position, velocity);` 한 줄 식 본문 위임으로 바꿨다. `T/RaceBotTests.cs` `@@ -360,2 +504,2 @@` 는 그 `Place` 를 `private` → `internal` 로.
- `Place` 가 나오는 곳: Contact 는 테스트 안 + 비-테스트 헬퍼 `ParkUnused`(`304259a:…ContactTests.cs:647`)·`Overlap`(`:339-342`)·`Fall`(`:476-480`). Draft 는 테스트 안 + `LineUp`(`:257-261`)·`Hold`(`:265-268`). **1단이 아니다** → H1 (a) 는 클래스 전체(지금과 같음).
- 전이 폐포(H1 (b))로 따라가면(`304259a` 의 테스트 본문에서 `Place|ParkUnused|Overlap|Fall|Hold|LineUp|HoldStill(` grep): Contact 17건 중 12건, Draft 7건 중 6건 — 이득 5건·1건.
- 병합 단위: `R/Bots/RaceBot.cs`(`:101`)·`R/Race/RaceField.cs`(`:104`) 가 Contact·Draft·RaceBotTests 를 클래스 전체로 고른다 → **병합 출력 불변.**
- 이 위임은 **파일 간 의존**을 만든다: Contact·Draft 의 `Place` 동작이 이제 `RaceBotTests.Place` 에 달렸다. 이 경로가 H3 의 근거다(1-5).

### 1-4. 정리 — `docs/DECISIONS.md:242` 의 "4건" 다시 보기

| 사례 | 파일 단위 H1 (a) | 파일 단위 H1 (b) | 병합 단위 (지금 표 기준) |
|---|---|---|---|
| `2e987f8` FlowTests | 69 → 4 | 같음 | 69 → 25 (추정) |
| `149317e` Contact | 19 → 4 | 같음 | 변화 없음 (`:101` 이 클래스 전체) |
| `304259a` Contact | 변화 없음 | 17 → 12 | 변화 없음 (`:101`·`:104`) |
| `304259a` Draft | 변화 없음 | 7 → 6 | 변화 없음 |

### 1-5. 파일 간 테스트 헬퍼 참조 (`040454a`, `git grep -n -E "RaceBotTests\.|ChainRushFlowTests\.(LobbyLapSetup|LoadLapRace|LeaveLapRace)"`)

| 헬퍼 (정의) | 다른 파일에서 쓰는 곳 |
|---|---|
| `RaceBotTests.Place` (`T/RaceBotTests.cs:626`) | `T/ChainRushContactTests.cs:918`, `T/ChainRushDraftTests.cs:272` (둘 다 식 본문 위임) |
| `RaceBotTests.StepField` (`:636`) | `T/ChainRushContactTests.cs:378`, `T/ChainRushDraftTests.cs:274`, `T/ChainRushReplayTests.cs:253` |
| `RaceBotTests.InputFor` (`:639`) | `T/ChainRushDraftTests.cs:180,228` |
| `RaceBotTests.LoadRace` (`:645`) | `T/ChainRushContactTests.cs:375`, `T/ChainRushDraftTests.cs:249`, `T/ChainRushReplayTests.cs:217` |
| `ChainRushFlowTests.LobbyLapSetup`·`LoadLapRace` (`T/ChainRushFlowTests.cs:3270,3306`) | `T/ChainRushRaceFieldTests.cs:864,883` (벤치 헬퍼 `BenchLobbySetup`·`BenchLoad`, `:858,871`), `T/ChainRushProbeTests.cs:701,703` (`[Explicit]` 클래스) |
| `ChainRushFlowTests.LeaveLapRace` (`:3341`) | `T/ChainRushProbeTests.cs:194,252,467` |
| (그 밖) | `T/BotLapBenchTests.cs` 25건 (`[Explicit]` 클래스), `Tests/EditMode/BotTuningTests.cs:42` 는 주석뿐 (EditMode asmdef 는 `ProtoHarness.Runtime` 만 참조, `Tests/EditMode/ProtoHarness.Tests.EditMode.asmdef:4`) |

- `using static`·`partial class`·테스트 클래스 상속(`class \w*Tests\s*:`)은 `Tests/` 에 0건이다.
- 지금 도구로 `RaceBotTests.cs` 의 `LoadRace`(`:645`) 본문만 고치면 `RaceBotTests` 클래스 전체만 고르고, 같은 헬퍼를 쓰는 `ChainRushReplayTests` 의 봇전 재생·`ChainRushContactTests`·`ChainRushDraftTests` 는 고르지 않는다 — **거짓 음성**. 지난 사례(`304259a`·`7e11985`)는 같은 병합의 `R/Bots/` 변경이 `:101` 로 Contact·Draft 를 골라 가려졌다(`git show --stat 7e11985`: `R/Bots/BotTuning.cs`·`RaceBot.cs` 포함). 테스트 파일만 고친 브랜치에서 드러난다.
- `private` 헬퍼를 거쳐도 같다: `LoadRace` 는 `:655` 에서 `private static LoadSetup`(`:662-695`)을 부르므로 `LoadSetup` 본문만 고쳐도 Contact·Draft·Replay 의 `LoadRace` 사용처(`T/ChainRushContactTests.cs:375`, `T/ChainRushDraftTests.cs:249`, `T/ChainRushReplayTests.cs:217`)가 영향을 받는다. "바뀐 멤버가 비-private 인가" 만 보면 이 경로를 놓친다(2-1 1 이 막는다).

### 1-6. 경로 → 테스트 매핑 드리프트

**D1 — `CustomTrackFiles.cs` 규칙에 `TrackMakerPlayTests` 없음** (`tools/select-tests.ps1:116`)
- `T/TrackMakerPlayTests.cs:24,38` 가 `CustomTrackFiles` 를 만들어 SetUp 에서 `LobbyMenu.DefaultCustomTracks` 로 넣고(`:39`), `Maker_FromLobby_EntersMakerMode_SavesLoadsAndReturnsToLobby`(`:72`)가 `SaveCurrent`·`LoadById`·덮어쓰기 확인·`DeleteFile`(`:102-124`)을 검사한다. 제작기는 `CustomTrackFiles` 를 저장소로 쓴다(`R/Flow/Maker/InGameTrackMaker.cs:31,84`).
- 경위: `:116` 은 `24ec032`(2-A, 2026-12-10)에 들어왔고, `TrackMakerPlayTests` 는 `e48ce08`(2-B, 같은 날)에 생기며 `:112`·`:113` 에만 들어갔다(`git log -S` on `tools/select-tests.ps1`).
- `docs/PROPOSAL_SECURITY_2.md:213,221` 이 같은 누락을 짚고 "별도 합의 시 `select-tests.ps1` 단독 브랜치로 보강" 으로 넘겼다.

**D2 — `RaceAssembler.cs` 규칙에 `TrackMakerPlayTests` 없음** (`tools/select-tests.ps1:107`, 이번 조사에서 찾음)
- `R/Flow/RaceAssembler.cs:123-125`(`TrackEditorSession.TryTakeEditorEntry` → `EnterTrackMaker`), `:575-580`·`:612-614`(시주행 완주 표시·제작기 복귀), `:625-643`(`InGameTrackMaker` 장착)이 제작기 경로다.
- `TrackEditorSession`·`InGameTrackMaker` 를 쓰는 PlayMode 테스트는 `T/TrackMakerPlayTests.cs` 하나뿐이다(`git grep -c` — 13건; EditMode `TrackEditorOpsTests.cs` 12건은 EditMode 전체로 늘 돈다). `TrackMakerPlayTests` 는 `RaceAssembler`·`RaceLaunch`·`BestRecords`·`GhostFiles` 도 직접 쓴다(같은 파일 SetUp).
- `:107` 은 한 규칙으로 `RaceAssembler.cs`·`RaceSetup.cs`·`SpeedScale.cs` 를 함께 매칭한다(`'^' + $runtime + 'Flow/(RaceAssembler|RaceSetup|SpeedScale)\.cs$'`). 나머지 두 파일도 제작기 경로가 읽는다 — `R/Flow/TrackEditorSession.cs:89` 시주행이 `new RaceSetup(…)` 을 만들어 `RaceLaunch.Request` 로 넘기고, `R/Flow/RaceAssembler.cs:173` 이 조립하는 모든 레이스(시주행 포함)에 `SpeedScale.Of(setup.Speed)` 를 준다. 그 경로를 지나는 테스트는 `Maker_TestDriveFinish_VerifiesDraftAndReturnsToMaker`(`T/TrackMakerPlayTests.cs:138`)다. `TrackMakerPlayTests` 의 테스트는 `:72`·`:138` 두 개뿐이고 둘 다 `Maker_` 라, 접두사 `Maker_` 는 사실상 클래스 전체다. `RaceSetup`·`SpeedScale` 변경에서 `:72` 하나가 더 도는 과잉은 받아들이고 **규칙을 나누지 않는다**(나누면 같은 네 클래스 목록을 두 줄에 중복해 적어야 한다). `T/TrackMakerPlayTests.cs` 는 `RaceSetup`·`SpeedScale` 을 직접 쓰지 않는다(`git grep -lE "\b(RaceSetup|SpeedScale)\b"` 결과에 없음) — 근거는 위 런타임 경로다.
- `:117` `Flow/` 기본 규칙(`ChainRushFlowTests`·`ChainRushProfileTests`)도 `TrackMakerPlayTests` 를 고르지 않는다. 다만 `RaceLaunch.cs`·`BestRecords.cs`·`GhostFiles.cs` 를 제작기 테스트가 어디까지 덮는지는 이번에 확인하지 않았다(3-1) — D2 는 `:107` 규칙(세 파일)만 제안한다.

**D3 — `ShortcutSign.fbx` "참조 없음" 이 틀림** (`tools/select-tests.ps1:60`)
- `T/ChainRushRaceFieldTests.cs:32` `WrongLookPath = "Assets/_Project/Art/Models/ShortcutSign.fbx"`, `:286-291` `Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies`(`:278`)가 그 모델을 "러너 모델 계층이 없는 잘못된 룩" 으로 넣는다. 파일이 없거나 바뀌면 `:287` 단언이 실패한다.
- 경위: `:60` 규칙은 `eeac78d`(2026-11-09 Blender 시험 제작), 테스트 참조는 `68ded91`(2026-11-12 MP1)에 생겼다 — 3일 뒤부터 어긋났다.
- `T/` 안 `"Assets/…"` 문자열 리터럴 21종(`git grep -oE "\"Assets/[^\"]+\""`)을 표와 대조했다: `Data/`·`Scenes/`(`:71` 전체), `TrackLook_`(`:53`), `Prefabs/ArmoredRunner.prefab`(`:57`)은 맞고, 어긋난 것은 `ShortcutSign.fbx` 하나다.

**D4 — 이런 드리프트를 잡는 검사가 없다**
- 표의 "참조 없음"·"시뮬 참조 없음" Why 는 작성 날짜의 grep 이고(예: `:94` "grep 2026-12-10"), 뒤에 테스트가 생기면 알 길이 없다. D1·D3 는 둘 다 "바뀐 파일의 이름이 `T/` 의 어떤 클래스에 나오는데 **그 경로의 규칙**이 그 클래스를 하나도 안 고름" 으로 잡힌다: `CustomTrackFiles` → `TrackMakerPlayTests`(다른 4클래스는 `Lobby_` 등으로 골라짐), `ShortcutSign` → `ChainRushRaceFieldTests`. 판정을 최종 선택(`$selected`·`$partial` 전체)에 대고 하면 가려진다: `Prefabs/ArmoredRunner.prefab` 규칙(`:57`)이 `ChainRushRaceFieldTests.Race_WithThreeOpponents_…` 를 고르므로, 그 프리팹과 `ShortcutSign.fbx` 를 함께 바꾼 범위에서는 `Race_AnOpponentWhoseWorldFailsToAssemble_…` 가 빠져도 클래스가 "골라짐" 으로 보인다(Codex 반박 검토 2026-12-21). 2-4 는 경로별 규칙 결과와 참조 메서드로 판정한다.

---

## 2. 상세 설계 (0절 권고 기준)

### 2-1. Phase A — H3 파일 간 참조 (`Get-OwnTestSelection` 뒤, `:590-604` 의 `Own` 분기) · 삭제 생략 보강 (`:460`)

1. 테스트 파일의 바뀐 줄(옛·새 양쪽)이 닿은 **멤버**를 2-2 의 `Get-Members` 로 찾는다. 아래 중 하나면 "외부 노출 가능" 으로 본다.
   - (가) 닿은 멤버 중 하나라도 `private` 이 아니다(`internal`·`public`·`protected`·`protected internal`), 또는 멤버 범위를 확정하지 못했다(클래스 수준 줄 포함).
   - (나) **바뀐 줄이 하나라도 테스트 메서드 밖이고**(= 지금 `Get-OwnTestSelection` 이 클래스 전체로 후퇴한 경우), 그 파일의 옛·새 어느 판에든 `private` 아닌 멤버(`Opaque` 포함, 중첩 타입 포함)나 `Get-Members` 가 해석하지 못한 8칸 줄이 있다. private 헬퍼가 비-테스트 멤버를 거쳐 비-private 헬퍼로 나갈 수 있어서다 — `T/RaceBotTests.cs:662` `private LoadSetup` 은 `:655` 에서 `internal LoadRace` 가 부른다(1-5). Phase A 에는 단일 전이 정보가 없으므로 "경유하는가" 를 따지지 않고 파일 단위로 본다(과잉: `RaceBotTests`·`ChainRushFlowTests` 의 테스트 밖 변경은 늘 참조 클래스까지 넓어진다). Phase B 는 2-2 규칙 6 으로 이 과잉을 줄인다.
   - 접근 한정자가 없는 멤버는 C# 기본이 `private` 이다. 중첩 타입 안의 `public` 멤버(`T/ChainRushReplayTests.cs:321,330,354` `FieldTrace`)는 중첩 타입 자체의 접근성을 따라야 하므로, 중첩 타입에 닿으면 "외부 노출 가능" 으로 본다(보수).
2. 외부 노출 가능이면: 자기 클래스 전체(지금과 같음) + `T/*.cs` 중 자기 파일 밖에서 `\b<Class>\s*\.` 가 나오는 클래스 **전체**. 멤버 이름까지 맞추지 않는 이유: 확정 못 한 범위가 섞이면 이름을 모른다. 과잉은 `RaceBotTests` 를 바꿀 때 Contact·Draft·Replay 가 따라오는 정도(1-5 표).
   - `$explicitOnly`·`$allOnly` 클래스는 더하지 않고 `참고: <Class> 가 <바뀐 클래스> 를 참조한다 — [Explicit]/전체 전용이라 이름으로 따로` 를 낸다.
   - `T/` 에 `using static` 이 있으면 `경고:` + 전체(`$all = $true`). 지금 0건이라 동작은 바뀌지 않는다.
3. 자기 파일의 `Get-OwnTestSelection` 이 메서드만 골랐으면(모든 바뀐 줄이 테스트 안) 2 를 하지 않는다 — 테스트 메서드는 다른 파일이 부르지 않는다(테스트 메서드를 `RaceBotTests.X` 로 부르는 곳 0건, 1-5 grep). 이 가정은 2-3 ⑪ 로 확인한다.
4. **멤버 통째 삭제 생략에 이름 잔존 검사를 더한다** (1-1 의 지금 있는 거짓 음성, 2-3 ⑭). `:460` 의 생략 조건에 아래를 AND 로 붙인다. 하나라도 어기면 생략하지 않고 지금 루프(`:465-476`)로 보낸다 → 메서드 밖 옛 줄이라 클래스 전체(Phase B 에서는 2-2 규칙 2·5).
   - 삭제 범위(`OldStart`~`hunkOldEnd`)와 겹치는 옛 판 멤버(`Get-Members $oldLines`)의 이름을 모두 정할 수 있다. `Helper`·`Const`·`Test` 는 `Name` 을 쓰고, `Opaque` 는 선언자 하나(8칸 수준에 쉼표 없음)일 때 `(\w+)\s*(=|;|\{|=>)` 또는 `(class|struct|enum|interface|record)\s+(\w+)` 로 뽑는다. 못 뽑으면 생략하지 않는다.
   - 그 이름이 모두 `private`(접근 한정자 없음 포함)이다. 비-private 이면 다른 파일의 `<Class>.<이름>` 호출이 같은 클래스의 남은 오버로드로 넘어갈 수 있으므로 생략하지 않는다(→ 클래스 전체 + 1 (나)·2 의 파일 간 확장).
   - 각 이름 `H` 가 **새 판 파일 어디에도** `\bH\b` 로 나오지 않는다(H2 (a) 와 같이 문자열·주석 포함). 남은 오버로드 `H(float)` 의 선언 자체도 걸리므로, 오버로드가 남으면 언제나 생략하지 않는다(보수 — 호출이 없어도 클래스 전체).
   - 지운 **테스트 메서드**(`:457-459`)에는 이 검사를 붙이지 않는다. 러너가 이름으로 부르고 코드가 부르지 않는다(1-5 grep).
   - 이 조건 변경은 `docs/RULES/VERIFICATION.md:104` 의 "멤버를 통째로 지우기만 한 hunk(…)" 괄호에 "지운 멤버가 `private` 이고 그 이름이 남은 파일에 다시 나오지 않을 때(남은 오버로드로 넘어가는 호출 방지)" 를 더하는 문구 수정과 **같은 Phase A 커밋 범위**에서 한다(하네스 파일, 3-2).

### 2-2. Phase B — H1 (a) 단일 전이 추적

**멤버 범위 `Get-Members([string[]]$lines)`** — `Get-TestMethods` 와 같은 8칸 규약을 일반 멤버로 넓힌다. 새 파서를 만들지 않고 `Find-MethodSignatureEnd`·`Find-ExpressionBodyEnd` 를 그대로 쓴다.
- 멤버 시작: 8칸 특성 줄/`//` 줄 묶음 + 8칸 선언 줄. 메서드는 `$head` 와 같은 꼴에서 `Test-TestAttribute` 조건만 뺀 것(`^        (?:(?:public|private|protected|internal|static|async|unsafe)\s+)*[\w.<>,\[\]?]+\s+(\w+)\s*\(`). 블록 본문은 8칸 `{` → 첫 8칸 `}` 줄, 식 본문은 `Find-ExpressionBodyEnd`.
- `const` 필드: `^        (?:private\s+)?(?:static\s+)?const\s+[\w.<>\[\]?]+\s+(\w+)\s*=[^,;]*;\s*(?://.*)?$` — 한 줄·선언자 하나·쉼표 없음만.
- 그 밖(일반 필드·`static readonly`·속성·인덱서·이벤트·연산자·생성자·종료자·중첩 타입·제네릭 메서드 `H<T>(`·`partial`/`virtual`/`override`/`abstract`/`extern`/`new` 한정자·`#if` 가 8칸 이하에 있는 줄)는 **불투명 멤버**다. 이름을 매기지 않는다.
- 결과: 각 멤버 `{ Name, Kind = Test|Helper|Const|Opaque, Access, Start, End }`. `Start` 는 위쪽 특성·`//` 줄을 포함한다(`:374` 와 같음). 어느 멤버에도 들지 않는 줄(using·namespace·클래스 선언·클래스 특성·클래스 닫는 괄호·멤버 사이 빈 줄)은 **클래스 수준**이다.

**선택 규칙** — 기존 `Get-OwnTestSelection` 의 "메서드 밖 → `$fallback`"(`:474`·`:500`) 두 곳을 아래로 바꾼다. 나머지(지운 테스트·빈 줄/`//` 생략·새 테스트 앞뒤 빈 줄)는 그대로 두고, 멤버 통째 삭제 생략은 Phase A 에서 고친 조건(2-1 4)을 그대로 쓴다(규칙 9).
1. 바뀐 줄이 테스트 안 → 지금처럼 그 테스트.
2. 바뀐 줄이 `Helper`·`Const` 안 → 그 이름을 **바뀐 이름 집합** `$N` 에 넣는다(옛 판 줄이면 옛 판 멤버 이름, 새 판 줄이면 새 판 멤버 이름 — 이름 바꿈이면 둘 다 들어간다).
3. 바뀐 줄이 `Opaque` 또는 클래스 수준 → `$fallback` (지금과 같음). 단 멤버 사이 빈 줄은 지금의 새 메서드 앞뒤 빈 줄 규칙(`:486-498`)을 `Helper`·`Const` 로 넓혀 같은 조건으로 인정한다.
4. 바뀐 멤버에 특성 줄이 있으면(테스트로 인식되지 않은 특성) → `$fallback`. (반례 ①)
5. `$N` 의 각 이름 `H` 에 대해, **새 판과 옛 판 각각**에서 `\bH\b` 를 찾는다(H2 (a): 문자열·주석 포함). `H` 자신의 멤버 범위 안은 뺀다(같은 이름 오버로드 여럿이면 그 범위들을 모두 뺀다).
   - 나온 곳이 모두 `Test` 멤버 범위 안이면 → 그 테스트들(이름이 새 판에 있는 것만)을 고른다.
   - 한 곳이라도 `Test` 밖(다른 `Helper`·`Const`·`Opaque`·클래스 수준)이면 → `$fallback`. (단일 전이, 반례 ②③④⑤)
   - 한 곳도 없으면 → `$fallback`. **0건 선택은 만들지 않는다.** (반례 ①)
6. 파일 간 확장(2-1 2)을 붙이는 조건:
   - `$N` 에 `private` 아닌 멤버가 있으면 → `$fallback` + 2-1 의 파일 간 참조.
   - `$N` 의 private 이름 `H` 가 규칙 5 에서 **테스트 밖 멤버 때문에** `$fallback` 으로 후퇴했고, 그 파일에 `private` 아닌 멤버(2-1 1 (나) 와 같은 판정)가 있으면 → `$fallback` + 2-1 의 파일 간 참조. 비-테스트 멤버가 비-private 헬퍼일 수 있고, 단일 전이는 그 너머를 따라가지 않는다. 예: `LoadSetup`(`T/RaceBotTests.cs:662`) 본문만 고치면 `:655` 의 `LoadRace`(비-테스트, `internal`) 참조로 후퇴 → `RaceBotTests` + `ChainRushContactTests` + `ChainRushDraftTests` + `ChainRushReplayTests` 클래스 전체, `참고:` 에 `BotLapBenchTests`(2-3 ⑮).
   - 그 밖의 후퇴(규칙 3·4·7, 규칙 5 의 "0건")는 2-1 1 (나) 를 그대로 적용한다(바뀐 줄이 테스트 밖이므로).
   - `H` 를 테스트만 부르면(규칙 5 첫 갈래) 확장하지 않는다 — 테스트 메서드는 다른 파일이 부르지 않는다(2-1 3). 이것이 Phase A 의 파일 단위 과잉(2-1 1 (나))을 줄이는 곳이다.
7. 파일에 여러 줄 문자열이 있으면(`Test-HasMultiLineString`, 옛·새 어느 판이든) 2~6 을 쓰지 않고 지금처럼 `$fallback`. 8칸 `}` 규약이 여러 줄 문자열 안에서 깨질 수 있어서다. (반례 ⑦) — 이 때문에 `ChainRushRaceFieldTests.cs` 처럼 한 줄 `@"…"`(`T/ChainRushRaceFieldTests.cs:294` `LogAssert.Expect`)만 있어도 헬퍼 추적을 하지 않는다. 지금 짧은 길 판정과 같은 보수다.
8. 출력 Why: `테스트 메서드와 헬퍼 <H 목록> 의 호출 테스트만 (단일 전이)`. 후퇴했으면 `헬퍼 <H> 를 테스트 밖 <줄> 에서 써서 클래스 전체` 처럼 첫 이유를 적는다.
9. 멤버 통째 삭제: 2-1 4 의 조건을 모두 만족하면 지금처럼 생략(`$removedCount++`, 남은 고를 것이 없으면 "PlayMode 없음"). 하나라도 어기면 생략하지 않으므로 그 hunk 의 옛 줄이 규칙 2 를 거쳐 **지운 이름**이 `$N` 에 들어가고, 규칙 5 가 새 판에서 옛 이름 호출(`H(3)`)을 찾아 그 테스트를 고른다(남은 오버로드 `H(float)` 선언 범위는 규칙 5 의 "자기 범위 제외" 로 빠진다 — 같은 이름 멤버 범위를 모두 뺀다). 호출이 테스트 밖이면 `$fallback`. 삭제 전용 hunk 와, 같은 hunk 에서 테스트도 고친 섞인 hunk(`Count > 0`, 지금도 생략 대상 아님) 가 같은 경로로 간다. `$picked` 가 비고 `$removedCount > 0` 일 때만 "PlayMode 없음"(`:505-507`)이 나오므로, 재바인딩 가능성이 있는 삭제는 그 출력에 이르지 않는다.

### 2-3. 반례별 대응 (`docs/DECISIONS.md:250` + 이번 조사)

| # | 반례 | 무엇이 막나 | 결과 |
|---|---|---|---|
| ① | 인식 못 한 새 테스트를 새 헬퍼로 삼켜 0건 | 규칙 4(특성 달린 비-테스트 멤버) + 규칙 5 "0건 금지" | 클래스 전체 |
| ② | `SetUp`/`TearDown`(`[UnitySetUp]` 등) 경유 | `SetUp` 은 테스트 아님 → 그 안에 `H` 가 나오면 규칙 5 | 클래스 전체 (`fe0d0b3`·`a26884a`·`85f79f7`·`99fa195` 경로 그대로) |
| ③ | `(` 없는 초기화식 부작용 (`static readonly X = H();`·`Func<> f = H;`) | 필드는 `Opaque` → 바뀌면 규칙 3, `H` 가 나오면 규칙 5 | 클래스 전체 |
| ④ | `partial`·`override`·`virtual` (밖에서 불림) | 그 한정자는 `Opaque`. `partial class`·테스트 클래스 상속은 지금 0건 — 생기면 클래스 선언 줄이 클래스 수준이라 확인이 어렵다 → 구현 때 `class` 선언에 `partial` 또는 `:` 가 있으면 파일 전체 `$fallback` 을 넣는다 | 클래스 전체 |
| ⑤ | 한 줄 다중 필드 (`private int a, b;`) | `const` 만 이름을 매기고 쉼표가 있으면 `Opaque` | 클래스 전체 |
| ⑥ | 이름 바꿈 뒤 오버로드 재바인딩 (`H(int)` → `G(int)`, 남은 `H(float)` 로 바뀐 줄 없는 `H(3)` 이 넘어감) | 규칙 2 가 옛 이름 `H` 도 `$N` 에 넣고, 규칙 5 가 새 판에서 `\bH\b` 를 찾는다 | `H(3)` 를 쓰는 테스트가 골라진다 (새 이름 `G` 를 쓰는 테스트도 — 규칙 2 가 새 이름도 넣는다). 테스트 밖에서 쓰면 클래스 전체 |
| ⑦ | 문자열 안 `{`·`}` | 블록 본문은 8칸 `}` 줄 규약(괄호 세지 않음), 식 본문은 `Find-ExpressionBodyEnd` 가 문자열을 추적하고 `$"`·`@"`·`"""` 에서 후퇴(`:310-312`), 여러 줄 문자열 파일은 규칙 7 | 한 줄 문자열의 블록 본문 → 정확한 범위(호출 테스트만). `$"`·`@"`·`"""` 식 본문, 여러 줄 문자열 파일 → 클래스 전체 (3-3 ⑦-a~c) |
| ⑧ | 식 본문(`=>`) 헬퍼 (`304259a` `Place => RaceBotTests.Place(…)`, `T/ChainRushDraftTests.cs:274` `Step() => …`) | `Find-ExpressionBodyEnd` 재사용 (3차에서 검증한 함수, `docs/DECISIONS.md:16-24`) | 정확한 범위 |
| ⑨ | 오버로드 여러 개 중 하나만 바뀜 | 이름 단위로 모든 오버로드의 호출자를 고른다 (과잉, 안전) | 그 이름을 쓰는 테스트 전부 |
| ⑩ | 리플렉션·`nameof`·`[TestCaseSource(nameof(H))]`·`[ValueSource("H")]` | H2 (a) 문자열 포함 토큰. 테스트 위 특성 줄은 그 테스트 범위라 그 테스트가 골라진다. 클래스 특성(`[TestFixtureSource]`)은 클래스 수준 → 규칙 5 | 테스트 위 특성 → 그 테스트가 골라짐. 클래스 특성 → 클래스 전체 (3-3 ⑩-a·b) |
| ⑪ | 다른 파일이 이 클래스의 멤버를 부름 | 규칙 6 + 2-1 (Phase A) | 자기 클래스 전체 + 참조 클래스 전체 |
| ⑫ | 헬퍼가 정적 상태를 바꿔 **부르지 않는** 테스트에 새어 나감 | 막지 않는다 — 2-5 | (남는 위험) |
| ⑬ | 문자 조합으로 만든 리플렉션 문자열 (`"Pl" + "ace"`) | 막지 않는다. `T/` 의 `GetMethod(` 는 런타임 타입의 비공개 메서드용뿐(`T/ChainRushContactTests.cs:28-29` `RaceField.FixedUpdate`·`ResolveContact`) | (남는 위험, 0건) |
| ⑭ | 멤버 통째 삭제 뒤 남은 오버로드로 재바인딩 (`private H(int)` 삭제, `H(float)` 남음, 바뀌지 않은 `H(3)`) — **지금 있는 거짓 음성**(1-1) | 2-1 4 이름 잔존 검사로 생략하지 않음 → Phase A 는 지금 루프, Phase B 는 규칙 9(옛 이름 `H` 를 `$N` 에) | Phase A: 클래스 전체. Phase B: `H(3)` 를 쓰는 테스트 (테스트 밖에서 쓰면 클래스 전체) |
| ⑮ | private 헬퍼를 비-private 헬퍼가 경유 (`LoadSetup` ← `internal LoadRace`, `T/RaceBotTests.cs:655,662`) | Phase A: 2-1 1 (나). Phase B: 규칙 6 둘째 갈래 | 자기 클래스 전체 + 참조 클래스 전체 (`[Explicit]` 은 `참고:`) |

### 2-4. Phase A — 매핑 보강 (H4)

- D1 `:116` `Tests` 에 `'TrackMakerPlayTests.Maker_'` 추가. Why 에 "제작기 저장·불러오기(`TrackMakerPlayTests`)" 를 덧붙이고 주석의 "grep 2026-12-10" 을 고친 날짜로.
- D2 `:107` `Tests = @('TrackMakerPlayTests.Maker_')` 추가(`Classes` 는 그대로, 패턴은 세 파일 공용 그대로 — 1-6 D2). Why 에 "제작기 진입·시주행 복귀(`RaceAssembler.cs:123-125,575-643`), 시주행의 `RaceSetup`(`TrackEditorSession.cs:89`)·`SpeedScale.Of`(`RaceAssembler.cs:173`)".
- D3 `:60` → `Tests = @('ChainRushRaceFieldTests.Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies(\(|$)'); Fingerprint = $false; Why = '지름길 표지판 FBX (러너 계층이 없는 잘못된 룩으로 RaceField 테스트 1건이 읽는다, 트랙 배치 없음)'`. 위 주석(`:59`)의 "Revisit when…" 은 유지.
- D4 `Test-ReferenceDrift` (새 함수, 출력 단계 `:617` 앞):
  - 바뀐 `Assets/` 경로마다 `.meta` 를 뗀 파일 이름의 확장자 앞부분(예 `CustomTrackFiles`, `ShortcutSign`)을 `\b…\b` 로 `T/*.cs`(헬퍼 파일 4개·`$explicitOnly` 제외)에서 찾는다.
  - **최종 선택(`$selected`·`$partial` 전체)이 아니라 그 경로의 규칙 결과**와 대조한다. 규칙 루프(`:549-615`, 경로별 결과는 `:605-606` 에서 `$selected`·`$partial` 에 더해지기 직전)에서 경로마다 `$classes`·`$tests`(그 경로가 고른 것)를 `$byPath[<경로>]` 로 남겨 둔다. 다른 경로의 부분 선택(예 `:57` `ArmoredRunner.prefab` → `ChainRushRaceFieldTests.Race_WithThreeOpponents_…`)이 경고를 가리지 않게 하기 위해서다(1-6 D4).
  - 이름이 나온 줄마다 **요구되는 선택**을 정한다(클래스 `K`, `Get-TestMethods`·`Get-Members` 재사용):
    - 인식된 테스트 메서드 `M` 안 → `K.M` 이 그 경로의 선택에 들어야 한다: `K ∈ $byPath.Classes` 이거나, `$byPath.Tests` 의 패턴 하나가 `"K.M"` 에 `^<패턴>` 로 맞는다(실행 필터 `:649` 와 같은 맞춤).
    - 그 밖(필드·`const`·헬퍼·`SetUp`/`TearDown`·클래스 수준) → 그 경로의 선택이 `K` 의 무엇이든 하나 고르면 된다(`K ∈ $byPath.Classes` 이거나 `K.` 로 시작하는 패턴이 있음). `SetUp` 의 주입(`T/ChainRushBotRaceTests.cs:49` 등 `LobbyMenu.DefaultCustomTracks = new CustomTrackFiles(…)`)은 표가 의도적으로 `Lobby_` 만 고른 경우라, 여기서 클래스 전체를 요구하면 거짓 경고가 쏟아진다.
    - Phase B 병합 뒤에는 둘째 갈래 중 `Const`·`Helper` 안의 이름을 2-2 규칙 5 의 함수로 한 단계 따라가, 그 이름을 테스트만 쓰면 그 테스트들을 첫째 갈래처럼 요구한다(예 `T/ChainRushRaceFieldTests.cs:32` `const WrongLookPath` → `:286-287`, 테스트 `:278` 안). 따라가지 못하면 둘째 갈래 그대로. Phase A 에는 이 단계가 없다(Phase B 범위, 4절).
  - 요구가 채워지지 않았고 `$all` 이 아니면 `경고: <경로> 의 이름이 <K>(.<M>) 에 나오는데 그 경로의 규칙이 고르지 않았다 (표 확인; 최종 선택에 <K> 클래스 전체 있음|없음)` 를 낸다. 최종 선택이 덮어도 표 드리프트는 드리프트라 경고는 낸다. **전체로 떨어뜨리지 않는다** — 이름 충돌(예 `Track`)로 거짓 경고가 날 수 있어서다.
  - 4글자 이하 이름·`Tests` 로 끝나는 이름(테스트 파일 자신)은 건너뛴다.
  - 경고 출력 형식은 기존 `경고:` 줄(`:617`)과 같게.
  - 지금 사례 대입(`040454a`): `CustomTrackFiles` 는 `ChainRushFlowTests:57,66`(필드·SetUp, 둘째 갈래)·`:683`(테스트 `Lobby_CustomTrack_ThatCannotRace_IsLockedWithItsReason`, `:677`, 첫째 갈래 — `ChainRushFlowTests.Lobby_` 로 채워짐), `ChainRushBotRaceTests:49`·`ChainRushTutorialTests:44`·`RaceBotTests:41`(SetUp, 각 `Lobby_` 로 채워짐), `TrackMakerPlayTests:24,38`(D1 전에는 아무것도 안 골라 경고, 후에는 `Maker_` 로 채워짐). `ShortcutSign` 은 `ChainRushRaceFieldTests:32`(`const`, Phase A 는 둘째 갈래) — D3 전에는 그 경로 규칙이 `Classes = @()` 라 `ArmoredRunner.prefab` 이 함께 바뀌어도 경고, D3 후에는 채워짐.

### 2-5. 정적 분석 한계와 거짓 음성 방지 원칙

- 이 도구는 C# 파서가 아니다. 판정은 줄 단위 규약(8칸 멤버, 12칸 본문)과 토큰 검색이다. **확정 못 하면 언제나 지금 동작(클래스 전체)으로 돌아간다** — 새 코드는 `$fallback` 을 덜 쓰는 경로만 더하고, 예외는 `Get-OwnTestSelection` 의 `catch`(`:511-514`, 경고 + 클래스 전체)가 받는다.
- 좁히는 근거는 지금 규칙과 같은 "남은 코드가 그것을 쓰면 컴파일 또는 그 테스트가 잡는다" 다. 헬퍼의 동작 변화는 그 헬퍼를 부르는 테스트만 볼 수 있다는 것이 단일 전이의 전제다.
- 남는 위험 ⑫(정적 상태 누수)는 **지금 테스트 메서드만 고를 때도 같은 위험**이다(바뀐 테스트가 정적 상태를 남겨도 다른 테스트는 고르지 않는다). 각 클래스의 `[UnityTearDown]` 이 정적 기본값을 되돌린다는 지금 관례(예 `T/TrackMakerPlayTests.cs:49`)와 ③ 마일스톤 게이트 전체(`docs/RULES/BRANCHING.md` §9-2 ③)가 잡는다.
- 도구 출력은 **하한**이다(`docs/RULES/VERIFICATION.md:102`). 헬퍼 추적으로 좁아진 선택도 사람이 영향 평가로 더할 수 있다.

---

## 3. 위험 · Tier 판정 · 검증 계획

### 3-1. 위험 · 확인 못 한 것

- **이득 숫자는 추정이다.** 1-3·1-4 는 `git show <커밋>:<파일>` grep 으로 센 값이고 도구를 돌린 값이 아니다(이 트리에는 `Assets/` 가 없다).
- `[Explicit]` 메서드를 `groupNames` 로 넘길 때 실행되는지 확인 못 했다(`docs/DECISIONS.md:250`). 2-1 이 `$explicitOnly` 클래스를 고르지 않는 이유다.
- D2 밖의 `Flow/` 파일(`RaceLaunch.cs`·`BestRecords.cs`·`GhostFiles.cs`)을 `TrackMakerPlayTests` 가 어디까지 덮는지, `:117` 에 더해야 하는지는 확인하지 않았다.
- D4 의 거짓 경고 비율(이름 충돌)은 병합 40개 비교로 처음 잰다.
- `Find-ExpressionBodyEnd` 의 8칸 이하 계속 줄 후퇴(`:290`)가 헬퍼에서 얼마나 자주 걸리는지 모른다(테스트 3건 기준으로만 검증됨).
- 2-3 ④ `partial`·상속은 지금 0건이라 실제 입력으로 시험할 수 없다 — 가짜 입력으로만 본다.
- 2-1 1 (나) 의 파일 단위 과잉(비-private 멤버가 있는 파일의 테스트 밖 변경은 늘 참조 클래스까지)이 40개 병합에서 얼마나 `gained` 를 만드는지 모른다. `040454a` 기준 해당 파일은 `RaceBotTests`·`ChainRushFlowTests`(1-5)와 중첩 타입이 있는 `ChainRushReplayTests` 인데, `ChainRushReplayTests` 를 `<Class>.` 로 부르는 다른 파일이 있는지는 확인하지 않았다.
- 2-1 4 의 `Opaque` 이름 추출 정규식이 실제 `T/` 의 필드·속성 삭제를 얼마나 "이름 못 뽑음 → 생략 안 함" 으로 보내는지(지금 "PlayMode 없음" 이던 삭제가 클래스 전체로 바뀌는 수)는 40개 비교로 처음 잰다.

### 3-2. Tier 판정 (`docs/RULES/CROSS-REVIEW.md` §7-5 표 `:36-39`)

| 경우 | 판정 | 근거 |
|---|---|---|
| **권고 — `tools/select-tests.ps1` 단독 브랜치** (Phase A, Phase B 각각) | Tier 표 **대상 아님**. CLAUDE.md §9-2 문서 검증(도구는 실제 실행 결과) + §7-6 독립 검토만 | `docs/RULES/CROSS-REVIEW.md:32` ("`tools/select-tests.ps1` 만 바꾼 것 포함"), `docs/RULES/BRANCHING.md:33-36` |
| `Assets/` 변경과 같은 브랜치에서 고침 (예: 보안 2단계와 묶음) | **Tier 1 ⑤** — `unity-reviewer` 파견 1회(지시 없이) + 독립 검토 | `docs/RULES/CROSS-REVIEW.md:36` ⑤ "`tools/select-tests.ps1`(`Assets/` 변경과 함께 바꾼 경우만)", `docs/PROPOSAL_SECURITY_2.md:221` 이 이 이유로 분리를 택했다 |
| `docs/RULES/VERIFICATION.md:104` 문구 변경 — Phase A(삭제 생략 조건, 2-1 4)·Phase B(단일 전이 예외) 각각 | **하네스 파일** — 구현하지 않은 모델 검토 + 사용자 승인, CLAUDE.md §3-1 "규칙 자체를 바꿀 때" 합의 | `docs/RULES/CROSS-REVIEW.md:94,96`, `CLAUDE.md:86` |

- 독립 검토: `구현: claude` 면 `검토: codex`(`docs/RULES/CROSS-REVIEW.md:91`) — `adversarial-review --base dev` 1회(1·2차와 같은 형태, `docs/DECISIONS.md:247`·`:265`; 3차는 `:26`). `구현: antigravity` 면 `--base dev` Codex 리뷰 1회(`:92`).
- 실행 위치: 도구를 실제로 돌려야 하므로 **메인 작업 트리에서 직렬**로 한다(`docs/RULES/WORKTREE.md:16`, `docs/RULES/BRANCHING.md:51`). Unity 는 필요 없다(도구 출력만 바뀐다, 지난 세 차례와 같음).

### 3-3. 검증 계획 (회귀)

**공통**
- UTF-8 BOM(`EF BB BF`) 유지 확인(`tools/select-tests.ps1:20-21`).
- 인자 없이 실행·`-Range dev...HEAD` 실행 exit 0, 출력 원문 첨부(`docs/RULES/BRANCHING.md:36`).
- 회귀 비교: `dev` 최근 병합 40개(`git log --first-parent --merges -40`)마다 `-Range <m>^1...<m>` 로 고치기 전(`040454a` 판)·후 전체 출력을 비교해 병합마다 `lost`(전에 골랐는데 빠진 클래스·테스트)·`gained`·`shifted` 를 센다(1·2차와 같은 방법, `docs/DECISIONS.md:245,262`; 3차는 PlayMode 전 파일 대조 `:21`).

**Phase A (넓히기만)**
- 기대: `lost=0`. `gained` 는 D1·D2·D3·H3(2-1 1 (가)·(나))·삭제 생략 보강(2-1 4)으로 설명되는 것만. 설명 안 되는 `gained` 가 있으면 멈추고 보고.
- 임시 git 저장소 E2E(3차와 같은 방식, `docs/DECISIONS.md:23`): ① `RaceBotTests.cs` 의 `LoadRace` 본문 한 줄 → `RaceBotTests` + `ChainRushContactTests` + `ChainRushDraftTests` + `ChainRushReplayTests` 클래스 전체, `참고:` 에 `BotLapBenchTests`(Explicit) ② `RaceBotTests.cs` 테스트 메서드 안만 → 그 테스트만(파일 간 확장 없음) ③ `ChainRushFlowTests.LoadLapRace` 본문 → `ChainRushFlowTests` + `ChainRushRaceFieldTests`, `참고:` 에 `ChainRushProbeTests` ④ `using static ProtoHarness.Tests.PlayMode.RaceBotTests;` 추가 파일 → 경고 + 전체 ⑤ **`RaceBotTests.cs` 의 `private LoadSetup`(`:662-695`) 본문 한 줄만** → ① 과 같음: `RaceBotTests` + `ChainRushContactTests`(`:375`) + `ChainRushDraftTests`(`:249`) + `ChainRushReplayTests`(`:217`) 클래스 전체, `참고:` 에 `BotLapBenchTests`(Explicit) (2-3 ⑮).
- 삭제 생략 보강 E2E (2-1 4, 2-3 ⑭) — 가짜 테스트 클래스 하나(`private static int H(int)`·`private static int H(float)`, 테스트 `T1` 이 `H(3)`, 테스트 `T2` 는 `H` 를 안 씀, 여러 줄 문자열 없음):
  - ⑥ 삭제 전용 hunk: `H(int)` 를 통째로 지움 → **클래스 전체**(지금 `040454a` 판은 "PlayMode 없음" — 고치기 전 판에서 이 출력을 먼저 재현해 거짓 음성을 확인한다).
  - ⑦ 오버로드 없는 삭제: `H(float)` 도 없는 판에서 `H(int)` 를 통째로 지우고 `H` 를 다른 데서 안 씀 → "PlayMode 없음"(지금과 같음, 생략 유지).
  - ⑧ 섞인 hunk: 같은 hunk 에서 `H(int)` 삭제 + 인접한 `T2` 본문 수정(`Count > 0`) → 클래스 전체(지금과 같음).
  - ⑨ 섞인 범위: 삭제 전용 hunk(`H(int)`) + 다른 hunk 의 `T2` 본문 수정 → 클래스 전체(지금은 `T2` 만).
  - ⑩ `internal static H(int)` 를 통째로 지움(오버로드 없음, 새 판에 `H` 없음) → 생략하지 않고 클래스 전체 + 파일 간 확장(2-1 4 둘째 조건).
  - `docs/RULES/VERIFICATION.md:104` 의 고친 문구가 ⑥~⑩ 의 출력과 맞는지 대조해 보고.
- `-Range` 가짜 범위: `CustomTrackFiles.cs` 만 → `TrackMakerPlayTests.Maker_*` 포함, `RaceAssembler.cs` 만 → 포함, `RaceSetup.cs` 만·`SpeedScale.cs` 만 → 각각 포함(같은 `:107` 규칙), `ShortcutSign.fbx` 만 → `Race_AnOpponentWhoseWorldFailsToAssemble_…` 1건·지문 없음.
- D4: D1·D3 를 고치기 **전** 판에 D4 만 넣어 `CustomTrackFiles.cs`·`ShortcutSign.fbx` 범위에서 경고가 나오는지(잡았을 검사인지) 확인한 뒤, 고친 판에서 경고가 사라지는지 본다. 40개 비교의 경고 수를 보고.
- D4 회귀 사례 (다른 경로의 부분 선택이 경고를 가리지 않는지): 가짜 범위에서 `Assets/_Project/Prefabs/ArmoredRunner.prefab` 과 `Assets/_Project/Art/Models/ShortcutSign.fbx` 를 **함께** 바꾼다.
  - D3 수정 **전** 판 + D4: `ChainRushRaceFieldTests.Race_WithThreeOpponents_…`(`:57`)만 골라지고, `경고: …ShortcutSign.fbx 의 이름이 ChainRushRaceFieldTests 에 나오는데 그 경로의 규칙이 고르지 않았다 (…최종 선택에 ChainRushRaceFieldTests 클래스 전체 없음)` 가 나와야 한다. 고치기 전 설계(최종 선택 대조)였다면 경고가 없었을 사례다.
  - D3 수정 **후** 판 + D4: `Race_WithThreeOpponents_…` 와 `Race_AnOpponentWhoseWorldFailsToAssemble_…` 둘 다 골라지고 경고 없음.
  - 같은 방식으로 `CustomTrackFiles.cs` + `R/Flow/Lobby/` 아래 파일 하나를 함께 바꿔, D1 전에는 `TrackMakerPlayTests` 경고가 나오고(로비 규칙 `:113` 의 `TrackMakerPlayTests.Maker_` 가 최종 선택을 덮어도) D1 후에는 사라지는지 본다.

**Phase B (좁히기)**
- 기대: 40개 중 `lost` 는 1-3 의 의도한 축소(`2e987f8` `ChainRushFlowTests` 클래스 전체 → 규칙 선택분), 그리고 Phase A 기준선 대비 2-2 규칙 6 넷째 갈래(테스트만 부르는 private 헬퍼 변경의 파일 간 확장 해제)·규칙 9(재바인딩 삭제의 클래스 전체 → 옛 이름 호출 테스트)로 설명되는 것만. 나머지는 동일. 설명 안 되는 `lost` 가 하나라도 있으면 Phase B 를 병합하지 않는다.
- 실제 커밋: `-Range 2e987f8^1...2e987f8` → `ChainRushFlowTests.cs` 줄이 새 테스트 4개, `-Range 149317e^1...149317e` → `ChainRushContactTests.cs` 줄이 4개(최종 PlayMode 는 `:101` 때문에 클래스 전체 그대로), `-Range 304259a^1...304259a` → Contact·Draft·RaceBotTests 줄이 클래스 전체(이유: `Place` 를 테스트 밖 헬퍼가 씀 / `internal`).
- 가짜 입력(`Get-Members`·선택 규칙만 떼어 실행): 2-3 의 ①~⑪·⑭·⑮ 각각 1개 이상 + 정상 형태(블록·식 본문 헬퍼, `const`, 오버로드 둘, 헬퍼 앞 `//`, 새 헬퍼 앞뒤 빈 줄). 기대값은 **2-3 표 "결과" 칸 그대로**다:

  | # | 가짜 입력 | 기대 |
  |---|---|---|
  | ① | 특성(인식 못 하는 형태)이 달린 새 메서드 + 그것만 부르는 곳 없음 | 클래스 전체 |
  | ② | 바뀐 private 헬퍼 `H` 를 `[UnitySetUp]`/`[UnityTearDown]` 안에서 부름 | 클래스 전체 |
  | ③ | `static readonly X = H();`·`Func<int> f = H;` 가 있는 상태에서 `H` 변경, 그리고 필드 자체 변경 | 클래스 전체 |
  | ④ | `override`·`virtual`·`partial` 메서드 변경, `partial class`·`class … : Base` 선언 파일 | 클래스 전체 |
  | ⑤ | `private int a, b;` 변경 | 클래스 전체 |
  | ⑥ | `H(int)` → `G(int)` 이름 바꿈, `H(float)` 남음, 바뀌지 않은 테스트 `T1` 의 `H(3)` | `T1`(`H(3)` 를 쓰는 테스트) + `G` 를 쓰는 테스트 — 클래스 전체 아님 |
  | ⑦-a | 한 줄 문자열 안 `{`·`}` 가 있는 블록 본문 헬퍼(파일에 여러 줄 문자열 없음) | 정확한 범위 → 그 헬퍼를 부르는 테스트만 |
  | ⑦-b | `$"…{x}…"`·`@"…"` 가 든 식 본문 헬퍼(`Find-ExpressionBodyEnd` 후퇴 `:310-312`) | 클래스 전체 |
  | ⑦-c | 여러 줄 문자열(`@"` 여러 줄·`"""`)이 있는 파일의 헬퍼 변경 | 클래스 전체 (규칙 7) |
  | ⑧ | 식 본문 헬퍼 `Step() => …`·`Place(…) => RaceBotTests.Place(…)` 를 테스트만 부름 | 정확한 범위 → 그 헬퍼를 부르는 테스트만 |
  | ⑨ | 오버로드 `H(int)`·`H(float)` 중 `H(int)` 만 바뀜 | `H` 를 쓰는 테스트 전부(바뀌지 않은 `H(float)` 호출 테스트 포함) |
  | ⑩-a | `[TestCaseSource(nameof(H))]`·`[ValueSource("H")]` 가 테스트 위 특성 줄에 있음 | 그 테스트가 골라짐 |
  | ⑩-b | `[TestFixtureSource("H")]` 처럼 클래스 특성에 이름이 나옴 | 클래스 전체 |
  | ⑪ | `internal` 헬퍼 변경, 다른 파일이 `<Class>.<이름>` 으로 부름 | 자기 클래스 전체 + 참조 클래스 전체 |
  | ⑭ | `private H(int)` 통째 삭제, `H(float)` 남음, 바뀌지 않은 `T1` 의 `H(3)` — 삭제 전용 hunk 와, 같은 hunk 에서 `T2` 도 고친 섞인 hunk 두 가지 | 삭제 전용: `T1` 만. 섞인 hunk: `T1` + `T2`. `H(3)` 를 테스트 밖에서도 쓰면 둘 다 클래스 전체 |
  | ⑮ | `private LoadSetup` 본문만 (`LoadRace` 경유, 실제 `T/RaceBotTests.cs:655,662`) | `RaceBotTests` + `ChainRushContactTests` + `ChainRushDraftTests` + `ChainRushReplayTests` 클래스 전체, `참고:` 에 `BotLapBenchTests` |
  | 정상 | 블록·식 본문 private 헬퍼·`const` 를 테스트만 부름, 헬퍼 앞 `//`, 새 헬퍼 앞뒤 빈 줄 | 그 헬퍼·`const` 를 부르는 테스트만 (파일 간 확장 없음) |

  ⑫·⑬ 은 "막지 않는다"(2-3)라 기대값을 두지 않는다. 표와 다른 결과가 하나라도 나오면 Phase B 를 병합하지 않는다.
- 현재 `T/` 전 파일에 대해 `Get-Members` 가 멤버가 아닌 줄로 분류한 8칸 줄 수를 세어 보고한다(해석 못 하는 형태의 규모).

**병합 후**
- `docs/DECISIONS.md` 항목(결정·검증·리뷰·버린 대안·남은 것), `docs/HANDOFF.md:48` 의 "남은 것" 갱신(§9-2 `HANDOFF:` 줄 ⓐ~ⓓ). `docs/PROPOSAL_SECURITY_2.md:213,221` 의 `TrackMakerPlayTests` 수동 추가가 Phase A 병합 뒤에는 도구로 나온다는 것을 보안 2단계 착수 때 반영한다(그 요청서 자체는 이번에 고치지 않는다).

---

## 4. 구현 합의 요청서 (§3-2 초안 — H1 (a) · H2 (a) · H3 (a) · H4 (a) · H5 (a) 기준)

### Phase A — 파일 간 참조와 매핑 드리프트 (넓히기만)

```
목표:        테스트 파일의 internal·public 헬퍼를 (직접 또는 private 헬퍼를 거쳐) 바꾸면 그것을 쓰는 다른 PlayMode 클래스도 고르고,
             멤버 통째 삭제 생략이 남은 오버로드 재바인딩을 놓치지 않게 하며,
             CustomTrackFiles·RaceAssembler(·RaceSetup·SpeedScale)·ShortcutSign.fbx 규칙의 누락을 고치고, 같은 드리프트를 경고로 잡는다.

건드릴 것:
  tools/select-tests.ps1:60      — ShortcutSign.fbx: RaceField 테스트 1건, 지문 없음, Why 수정 (D3)
  tools/select-tests.ps1:107     — RaceAssembler·RaceSetup·SpeedScale 공용 규칙: Tests 에 TrackMakerPlayTests.Maker_ (D2, 규칙은 나누지 않음)
  tools/select-tests.ps1:114-116 — CustomTrackFiles.cs: Tests 에 TrackMakerPlayTests.Maker_, 주석 날짜 (D1)
  tools/select-tests.ps1:380-405 — Test-WholeMemberDeletion 주석, 생략 조건에 지운 멤버 이름 잔존·private 검사 (2-1 4)
  tools/select-tests.ps1:407-515 — Get-Members(멤버 범위·접근성) 추가, Get-OwnTestSelection 이 닿은 멤버의 접근성과
                                   "테스트 밖 변경 + 파일에 비-private 멤버" 여부를 돌려줌 (2-1 1 (가)·(나))
  tools/select-tests.ps1:549-617 — 규칙 루프에서 경로별 선택($byPath) 기록, Own 분기에서 외부 노출 가능이면 T/ 의 <Class>. 참조
                                   클래스 전체 추가(Explicit·전체 전용은 참고 줄), using static 경고, Test-ReferenceDrift 경고 (H3, D4)
  docs/RULES/VERIFICATION.md:104 — 멤버 통째 삭제 생략 괄호에 "지운 멤버가 private 이고 그 이름이 남은 파일에 다시 나오지 않을 때" 추가
                                   (하네스 파일 — 구현하지 않은 모델 검토 + 사용자 승인, 3-2)

새로 만들 것: 없음 (함수는 같은 파일 안. 검증용 임시 저장소·가짜 입력 스크립트는 %TEMP% 에 두고 커밋하지 않는다)

검증 방법:
  BOM 유지, 인자 없이·-Range dev...HEAD 실행 exit 0 (출력 원문)
  병합 40개 전·후 비교: lost=0, gained 는 D1·D2·D3·H3·삭제 생략 보강으로 모두 설명
  임시 저장소 E2E (3-3 Phase A ①~⑤ 파일 간 참조, ⑥~⑩ 삭제 생략), 가짜 -Range 5건, D4 전·후 확인과
    D4 회귀 사례(ArmoredRunner.prefab + ShortcutSign.fbx, CustomTrackFiles.cs + Lobby/ 파일 동시 변경, D1·D3 전·후)
  실행 위치: 메인 작업 트리 (Unity 불필요)
  리뷰: Tier 표 대상 아님 (CROSS-REVIEW.md:32) → 독립 검토 codex adversarial-review --base dev 1회
        + 하네스 파일 행(CROSS-REVIEW.md:94) 사용자 승인

안 하는 것:
  - 헬퍼 단일 전이 추적 (Phase B), D4 의 const·헬퍼 한 단계 따라가기 (Phase B)
  - Flow/ 의 RaceLaunch·BestRecords·GhostFiles 규칙 (확인 못 함, 3-1)
  - 참조 클래스 안에서의 1단 추적 (H3 (b))
  - Assets/ 변경, VERIFICATION.md:104 밖의 docs/RULES/ 변경, 테스트 단언 변경, PROPOSAL_SECURITY_2.md 수정

배정:        메인 직접 (파견 없음 — 지시가 있으면 SUBAGENTS.md §7-0 로 다시 적는다)
```

### Phase B — 헬퍼 단일 전이 추적 (좁히기)

```
목표:        테스트 파일에서 바뀐 private 헬퍼·const 를 인식된 테스트만 부르면 그 테스트만 고르고,
             그 밖의 모든 경우(2-3 반례)는 지금처럼 클래스 전체로 둔다.

건드릴 것:
  tools/select-tests.ps1:407-515 — Get-OwnTestSelection 의 "메서드 밖 → 클래스 전체" 두 곳(:474, :500)을
                                   2-2 선택 규칙 1~9 로 바꿈 (Phase A 의 Get-Members·삭제 생략 조건 재사용,
                                   규칙 6 의 파일 간 확장 조건, 규칙 9 의 지운 이름 → $N)
  tools/select-tests.ps1 의 Test-ReferenceDrift (Phase A 가 더한 것) — const·헬퍼 안 이름을 규칙 5 함수로 한 단계 따라가기 (2-4 D4)
  tools/select-tests.ps1:335-338 — 주석 (헬퍼 추적 설명, 날짜·DECISIONS 항목)
  docs/RULES/VERIFICATION.md:104 — "그 밖이거나 확정할 수 없으면 클래스 전체" 에 단일 전이 예외 한 구절
                                   (하네스 파일 — 구현하지 않은 모델 검토 + 사용자 승인)

새로 만들 것: 없음

검증 방법:
  BOM 유지, 인자 없이·-Range dev...HEAD 실행 exit 0 (출력 원문)
  병합 40개 전(Phase A 병합 뒤 dev)·후 비교: lost 는 2e987f8 의 의도한 축소·규칙 6 넷째 갈래·규칙 9 로 설명되는 것만, 나머지 동일
  실제 커밋 3건 -Range 출력 (3-3 Phase B), 가짜 입력: 2-3 반례 ①~⑪·⑭·⑮ + 정상 형태 (기대값은 3-3 Phase B 표 = 2-3 "결과" 칸)
  현재 T/ 의 해석 못 한 8칸 줄 수 보고
  실행 위치: 메인 작업 트리 (Unity 불필요)
  리뷰: 독립 검토 codex adversarial-review --base dev 1회 + 하네스 파일 행(CROSS-REVIEW.md:94) 사용자 승인

안 하는 것:
  - 전이 폐포 (H1 (b)), 문자열·주석 제거 후 검색 (H2 (b))
  - 여러 줄 문자열이 있는 파일의 헬퍼 추적 (규칙 7)
  - 정적 상태 누수 검출 (2-5)
  - EditMode 테스트 파일 (늘 전체)
  - Assets/ 변경, 테스트 단언 변경

배정:        메인 직접 (파견 없음 — 지시가 있으면 SUBAGENTS.md §7-0 로 다시 적는다)
```
