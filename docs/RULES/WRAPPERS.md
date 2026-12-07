# 래퍼 실행 상세 — CLAUDE.md §7-5 · §7-6

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다. 2026-12-05 `docs/RULES/SUBAGENTS.md` 에서 옮겼다(`docs/DECISIONS.md` 2026-12-05 "CLAUDE.md 압축 2차 — 트리거 좁히기와 RULES 분리").
> **읽는 시점**: `tools/codex-unity.ps1`·`tools/agy-run.ps1`·`tools/agent-relay.ps1` 을 실행하거나 그 결과·종료 코드를 다루기 전.
> 언제 부르는지·누가 검토자인지·무엇을 맡기지 않는지는 `docs/RULES/CROSS-REVIEW.md` §7-5·§7-6 이 원본이다. 여기에는 실행 절차와 판정만 둔다. companion 리뷰를 기다리는 방법은 `docs/RULES/CROSS-REVIEW.md` §7-5 "기다리기" 에 있다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md·`docs/RULES/CROSS-REVIEW.md` 에 사본을 두지 않는다.

### 7-5. codex-unity

`tools/codex-unity.ps1 -PromptFile <파일> -Write` 로 Codex 에 쓰기를 맡길 때(부르는 조건은 `docs/RULES/CROSS-REVIEW.md` §7-5 "지키는 것").

- **지시서**: git 쓰기 명령이나 `.git/`·`.codex/`·`.agents/` 경로를 적지 않는다. 적으면 스크립트가 Codex 를 띄우지 않고 종료 코드 2 로 거부한다(`tools/codex-unity.ps1:185`·`:305-308`). 파일 이동·이름 바꾸기는 Claude 가 먼저 `git mv` 로 하고(`.meta` 포함), 지시서에는 `CLAUDE-GIT-DONE: <실행한 명령>` 줄로 알린다.
- **계약**: 스크립트가 `-Write` 지시서 앞에 계약 블록을 붙인다(`tools/codex-unity.ps1:169`). git 쓰기는 실행하지 말고 `CLAUDE-GIT:` 줄로 보고한다. 질문으로 턴을 끝내지 않는다(범위 밖일 때만 `CLAUDE-QUESTION:`). 막히면 `CLAUDE-BLOCKED:` 와 에러 원문을 적는다. 마지막 줄은 `CLAUDE-STATUS: done|git|question|blocked` 하나다.
- **판정은 `-Write` 실행에만**: 계약을 붙이지 않은 읽기 실행은 답이 오면 0(`answer`), 아니면 13 이다.
- **종료 코드별 복구** (`tools/codex-unity.ps1:198` `Get-Verdict` 의 판정. 마지막 줄의 `CLAUDE-STATUS` 를 먼저 보고, 그 줄과 표지 줄이 맞지 않으면 12 다)

  | 코드 | 뜻 | Claude 가 하는 것 |
  |---|---|---|
  | 0 | 끝남 | 결과를 §7-4 대로 검토한다 |
  | 2 | 지시서 거부, Codex 안 띄움 | git 쓰기는 직접 하고, 지시서를 고쳐 다시 부른다 |
  | 10 | `CLAUDE-STATUS: git` 과 `CLAUDE-GIT:` 줄 | 승인 범위 안의 명령만 실행하고, 실행한 것을 `CLAUDE-GIT-DONE:` 줄로 적은 지시서를 `-ResumeLast` 로 보낸다. 범위 밖이면 멈추고 보고한다 |
  | 11 | `CLAUDE-STATUS: question` 과 `CLAUDE-QUESTION:` 줄 | 지시서 범위 안의 세부면 답하고 `-ResumeLast` 로 이어 간다. 한 작업에 최대 2회. 범위 밖이거나 3번째면 사용자에게 묻는다 |
  | 12 | 막힘, 또는 계약 위반(마지막 줄이 `CLAUDE-STATUS` 가 아님 — 물음표로 끝난 맨 질문 포함, 상태와 표지 줄이 맞지 않음, `.git` 쓰기 거부가 보이는데 done) | 이어 가지 않고 `.out.md` 원문을 보고한다 |
  | 13 | 오류·사용량 소진·강제 종료 | 이어 가지 않고 `.stderr.log` 와 `reason` 원문을 보고한다(`docs/RULES/CROSS-REVIEW.md` §7-5 "Codex 가 실패하면 시끄럽게"). `task --json` 은 stderr 에 진행 줄을 쓰지 않으므로 `.stderr.log` 가 비어 있을 수 있다. 오류 원문(`Codex error: …`)은 companion 작업 로그(`jobs/*.log`)에 있고, 래퍼는 그 로그를 이 실행과 묶지 못해 소진을 자동 판정하지 않는다 |

### 7-6. Claude 가 agy 를 부를 때

`tools/agy-run.ps1`. 사용자의 agy 창이 아니라 새 대화에서 돈다. 맡기는 조건은 `docs/RULES/CROSS-REVIEW.md` §7-6 "Claude 가 agy 를 부를 때".

- 실행: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/agy-run.ps1 -Role ask|fix -PromptFile <지시서> -RunId <이름> [-Allow "<고쳐도 되는 파일,…>"] [-Resume <앞 RunId>]`. 오래 걸리므로 `run_in_background` 로 띄운다.
- 지시서: `승인:`·`브랜치:` 줄(§3-4, §9-2)과 무엇을·어디까지·판정 기준(§7-4). agy 는 이 대화를 모른다.
- `ask` 는 읽기 전용, `fix` 는 `-Allow` 파일만 고친다. 둘 다 셸과 MCP 가 닫힌다. **시험·컴파일·git 은 Claude 가 한다.** 하네스·git·씬·프리팹·설정 파일은 `-Allow` 로 받지 않는다.
- 열린 Orca 파견 기록(`%LOCALAPPDATA%\protoharness\sub-dispatch\`)이 1건이라도 있으면 시작하지 않고 exit 2 로 거부한다(`tools/agy-run.ps1:364`, `docs/RULES/WORKTREE.md` §9-4 6). 서브 세션이 끝난 뒤 `tools/sub-launch.ps1 -Close -Ended -Worktree <트리>` 로 닫고 부른다.
- 실행하는 동안 그 실행의 승인된 `-Allow` 쓰기 밖에서는 아무 세션(Claude 포함)도 **어느 워크트리에서도** 작업 트리 수정·커밋·ref 변경을 하지 않는다. 앞뒤 대조가 누가 바꿨는지 구분하지 못하고, ref(`for-each-ref`)는 모든 트리가 공유한다. linked 트리에서는 공용 git 디렉터리의 `config`·`info/exclude`·`hooks` 와 그 트리의 `config.worktree`·`.git` 파일을 대조한다(`docs/RULES/WORKTREE.md` §9-4).
- 종료 코드: 0 끝남 / 2 거부 / 10 막힘·질문 / 12 계약 위반 / 13 실행 실패. **12 면 되돌리거나 이어 가지 않고** `result.json` 의 `error` 와 `violations` 를 사용자에게 보고한다. 10 은 승인 범위 안의 세부면 `-Resume` 으로 답하고, 범위 밖이면 사용자에게 묻는다. 13 은 원문을 보고한다.
- 왕복은 한 작업에 최대 2번이다. `-Resume` 은 앞 실행과 저장소·브랜치·역할·`-Allow`·`승인:` 줄·모델이 같아야 하고(앞 `result.json` 에 `model` 이 없거나 이번 `-Model` 과 다르면 exit 2, `tools/agy-run.ps1:379-380`), 한 실행은 한 번만 잇는다. 새 `-RunId` 로 같은 작업을 다시 시작해 늘리지 않는다(§3-4 쪼개기).
- 결과는 믿지 않고 확인한다(§7-4): diff 를 읽고 시험을 돌린다. 커밋과 병합은 사용자가 시킬 때만 하고(§0 Git), 커밋에는 `Assisted-by: Antigravity (<모델 이름>)` 를 붙인다.
- **Codex 소진 대체 검토로 부를 때** (`docs/RULES/CROSS-REVIEW.md` §7-6 교차 검토 표 `구현: claude` 행): `-Role ask`. `ask` 는 셸이 닫혀 `git diff` 를 못 돌리므로 지시서에 `git diff --name-status dev...HEAD` 와 `git diff dev...HEAD` 원문을 넣는다. 지시서는 20,000자가 상한이라(넘으면 exit 2, `tools/agy-run.ps1:53`) 넘으면 merge base·`HEAD` 해시를 적은 전체 패치(`git diff -M <merge-base> <HEAD>`, 삭제·이름 바꿈 포함)를 `%TEMP%\protoharness-agy-run\` 아래 파일로 만들어 그 경로를 지시서에 적고 읽게 한다. agy 가 그 파일을 끝까지 읽었다고 답하지 않거나 범위(파일 목록)를 확인하지 못했으면 대체 검토 완료로 세지 않고 사용자에게 보고한다. 체크리스트는 넘기지 않는다 — `구현: claude` 의 체크리스트는 `docs/RULES/CROSS-REVIEW.md` §7-5 "리뷰 규모" 대로 따로 맡는다. 지시서 첫머리에 `Codex 리뷰 못 함: <소진 원문>` 을 적고, 지적은 `경로:줄` 과 함께 `VERDICT: PASS|NEEDS_FIX` 줄로 판정을 적게 한다 — 래퍼가 마지막 줄을 `AGY-STATUS:` 로 요구하므로(`tools/agy-run.ps1:452-455`) `VERDICT:` 는 그 바로 앞 줄이다. 래퍼는 `VERDICT:` 를 검사하지 않아 판정이 빠져도 exit 0 이다 — 호출자가 `out.md` 의 마지막 비어 있지 않은 두 줄이 `VERDICT: PASS|NEEDS_FIX` 하나와 `AGY-STATUS: done` 인지 확인하고, 아니면 검토로 세지 않고 원문을 보고한다. `NEEDS_FIX` 면 지적을 해결할 때까지 병합하지 않는다. Gemini 모델로 돈다(기본값).
- 거부 규칙은 지금 있는 경로에만 걸린다. `-Allow` 파일의 폴더와 저장소 루트에 **새로** 생기는 파일은 막지 못하고 실행 뒤 대조(무시 대상 포함)로 잡는다. 보지 못하는 것: 그 밖의 폴더의 무시 대상 파일, 저장소 밖의 파일, 원격 저장소.

### 7-6. 자동 중계

`tools/agent-relay.ps1` (`review`/`ask` 전용). 무엇으로 세는지는 `docs/RULES/CROSS-REVIEW.md` §7-6 "자동 중계".

- 실행: `powershell -NoProfile -ExecutionPolicy Bypass -File tools/agent-relay.ps1 -Target claude -Role review|ask -Base dev -RunId <이름> [-PromptFile <파일>] [-IncludeWorktree] [-Resume <세션ID>] [-Model <모델>] [-Effort high|medium]`
- `-Effort` 를 생략하면 `-Role review` 는 `high`, `-Role ask` 는 `medium` 이다. 실제 값은 `result.json` 의 `effort` 와 콘솔 요약 `effort=` 에 남는다(`tools/agent-relay.ps1:832`·`:986`·`:1026`).
- 가드:
  - 열린 Orca 파견 기록이 1건이라도 있으면 `claude` 를 부르지 않고 exit 2 로 거부한다(`tools/agent-relay.ps1:871`, `docs/RULES/WORKTREE.md` §9-4 6).
  - 동시 실행 잠금(`Local\protoharness-agent-relay` 뮤텍스), `--dangerously-skip-permissions`·`bypassPermissions` 금지.
  - `-Target claude`: `--restricted --strict-mcp-config --tools "Read,Grep,Glob" --permission-mode dontAsk --permission-prompts none --add-dir <산출물폴더>` (2026-11-25 실측: `Glob`·`Grep`·`Read` 3개만 남고 `Bash`·`Edit`·`Write`·MCP 도구 모두 제거됨).
  - `-Target agy`: 2026-11-25 실측에서 `agy --mode plan` 이 `write_file` 을 막지 못해 거부(exit 2)한다.
  - 기본 diff 는 시작 시 한 번만 확정한 `base`·`merge-base`·`HEAD` 전체 해시와 브랜치로 만들고(`merge-base..HEAD`), 그 값을 `result.json` 에 기록한다. 미커밋·미추적 포함은 `-IncludeWorktree` 를 줄 때만. `review` 이고 `-IncludeWorktree` 가 아닐 때 `merge-base..HEAD` 변경 파일 중 하나라도 미커밋 변경(스테이지 포함)이 있으면 `claude` 를 부르지 않고 exit 2. 호출이 끝난 뒤 `HEAD` 나 브랜치가 시작과 다르면 exit 12(`verdict` `null`) — 단 이미 13 이면 13 을 유지한다(`tools/agent-relay.ps1:937`). git 출력은 UTF-8 스트림으로 직접 읽는다.
  - 산출물 폴더(`%TEMP%\protoharness-agent-relay\<RunId>\`)는 잠금을 잡은 뒤에 존재를 검사하고 새로 만든다(이미 있으면 기존 내용을 손대지 않고 exit 2).
  - 종료 코드와 판정 — 우선순위 `13 > 12 > 0`, 가드 거부는 `claude` 를 부르지 않고 바로 2 다(`tools/agent-relay.ps1:22-27`).
    - exit 0: 정상 `PASS` 와 정상 `NEEDS_FIX` 모두(판정은 `verdict` 로 구분). `-Role ask` 의 `verdict` 는 늘 `null` 이다(`:789`).
    - JSON 을 해석하지 못하면 CLI 종료 코드만 본다 — 0 이면 12, 아니면 13(`:752-760`). 해석했는데 필수 필드(`session_id`·`result`·`is_error`)가 빠졌으면 CLI 코드가 0 이 아니거나 해석된 `is_error` 가 불리언 `true` 일 때 13, 아니면 12(`:768-781`). 필드가 다 있으면 CLI 코드 ≠ 0 또는 `is_error=true` 가 13(`:795`).
    - exit 12 의 그 밖: `-Role review` 응답 마지막 줄에 `RELAY-VERDICT: PASS|NEEDS_FIX` 가 없음, 실행 중 `HEAD`/브랜치가 바뀜.
    - exit 13 의 그 밖: CLI 미설치·git 오류·타임아웃·stdin/stdout/stderr 실패·프로세스 트리 종료/확인 실패·산출물 폴더/`result.json` 쓰기 실패. 13 은 실행 중 `HEAD` 가 바뀌어도 12 로 내려가지 않는다(`:937`).
    - 진단을 보는 곳 — 원문은 산출물 폴더의 세 파일에 나뉜다: `stderr.log` 는 CLI 프로세스의 stderr(실행 자체가 실패하면 래퍼 오류 문구 + stderr, `:718-720`·`:727`), `raw.json` 은 CLI 의 stdout(JSON), `out.md` 는 해석한 응답 본문(JSON 을 해석하지 못했거나 필드가 빠졌으면 stdout 원문, `:757`·`:769`·`:791`). `is_error=true` 응답의 오류 원문은 `raw.json`·`out.md` 에 있고 `stderr.log` 는 비어 있을 수 있다. 콘솔 stderr 의 `agent-relay 오류(exit 13): …`·`agent-relay 계약 위반(exit 12): …` 와 `result.json` 의 `error` 는 요약이며, 실패 경로에 따라 로그 경로를 담기도 하고 경로 없이 여러 줄의 응답 본문을 담기도 한다(`:759`·`:772-780`·`:797-805`). 세 파일과 `files.*` 를 함께 본다. `result.json` 쓰기가 실패하면 그 파일은 없거나 믿을 수 없으므로 콘솔 출력을 근거로 쓴다(`:1005-1031`).
    - `exitCode` 가 0 이 아니면 `result.json` 과 콘솔 요약의 `verdict` 는 `null`(빈 값)이다. `result.json` 의 `files.*` 는 실제로 생긴 파일만 경로를 적고 생기지 않은 파일은 `null` 이다(`:994-1002`). 0 바이트 파일도 "생긴 파일" 이다(2026-12-06 실측: 빈 stdout 의 `out.md`·`raw.json`).
    - 남는 한계: `taskkill /PID <부모PID> /T /F` 는 부모 프로세스가 먼저 끝난 뒤 남은 손자 프로세스를 잡지 못할 수 있다.
  - `agy` 세션 안에서 부를 때는 샌드박스 밖 실행이 필요하다.
