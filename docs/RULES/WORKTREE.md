# 비-Unity sparse worktree·Orca 서브 세션 — CLAUDE.md §9-4

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다. 2026-12-05 `docs/RULES/BRANCHING.md` 에서 옮겼다(`docs/DECISIONS.md` 2026-12-05 "CLAUDE.md 압축 2차 — 트리거 좁히기와 RULES 분리").
> **읽는 시점**: 워크트리를 만들거나 지우기 전, `git sparse-checkout` 이나 다른 트리가 쓰는 브랜치로의 전환을 하기 전, sparse·Orca 트리에서 일하거나 그 브랜치를 병합하기 전, Orca 서브 세션을 띄우기 전. 다른 세션의 `agy-run`·Orca 파견이 도는 중에 작업 트리를 고치거나 커밋·ref 를 바꾸기 전에는 아래 5.
> 브랜치 이름·병합 조건·`HANDOFF:`·`구현:`·`검토:` 줄은 `docs/RULES/BRANCHING.md` §9-1~§9-3 에 있다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md·`docs/RULES/BRANCHING.md` 에 사본을 두지 않는다.

### 9-4. 비-Unity sparse worktree

`docs/DECISIONS.md` 2026-11-28 "비-Unity sparse worktree". Unity 에디터를 여는 메인 작업 트리 하나는 그대로 두고, Unity 가 읽지 않는 작업만 별도 작업 트리에서 한다. 실행 제한은 CLAUDE.md §0 실행에 있다. `tools/hooks/guard.ps1` 이 아래 2·3 의 git 명령을 판정한다.

**금지 명령** (CLAUDE.md §0 Git "워크트리 우회 금지" 의 목록): `--no-checkout` 없는 `git worktree add`, `-f`·`--force` 를 붙인 `git worktree add`·`remove`, `git checkout`·`switch` 의 `--ignore-other-worktrees`, `git sparse-checkout disable`·`add`·`set --stdin`, 메인 작업 트리에서의 `git sparse-checkout`. 허용하는 절차는 아래 3(Orca 새 워크트리는 7 — sparse 프리셋으로 만들고 설정 스크립트가 확인한다) 하나다.

1. **허용 범위** — 아래 경로만 바꾸는 브랜치. 목록의 원본은 `tools/hooks/sparse-cone.ps1` 하나다(`guard.ps1`·`orca-setup.ps1`·`sub-launch.ps1` 이 읽는다). 고칠 때는 그 파일과 아래 3 의 명령, 그리고 Orca 프리셋(7)을 함께 고치고, 새로 만든 Orca 트리에서 `orca-setup.ps1` 이 exit 0 인지 본다(목록이 다르면 exit 2 로 에이전트가 시작되지 않는다).
   - `docs/`, `tools/`, `.claude/`, `.codex/`, `.agents/`, 루트 문서(`CLAUDE.md`, `AGENTS.md`, `README.md`).
   - 단 `Assets/` 를 읽는 `tools/select-tests.ps1`·`tools/reindex.ps1`·`tools/test-runs.ps1` 의 수정·실행과 `index/` 작업은 메인 전용이다. sparse 트리에는 `Assets/` 가 없어 조용히 틀린 답을 내고, `docs/RULES/BRANCHING.md` §9-2 "`tools/` 의 스크립트를 바꿨으면 그 스크립트를 실제로 실행한 결과" 를 낼 수 없다.
   - 함께 체크아웃되는 루트의 `.gitignore`·`.gitattributes` 는 CLAUDE.md §3-1 환경 기준 합의 없이 건드리지 않는다. `ProtoHarness.slnx` 는 열지 않는다(가리키는 `*.csproj` 가 `.gitignore` 대상이라 트리에 없다).
   - `Assets/`, `Packages/`, `ProjectSettings/`, `art-src/`, `.vscode/` 에 닿는 작업은 메인 작업 트리에서 직렬로 한다.
2. **만드는 때와 자리** — 사용자가 지시하거나 병렬·격리 작업에 합의했을 때만 만든다. 첫 `sparse-checkout init` 이 공유 `.git/config` 에 `extensions.worktreeConfig=true` 를 쓰고, 워크트리를 다 지워도 남는다(그대로 둔다. 되돌리려면 모든 워크트리를 지운 뒤 사용자가 `git config --unset extensions.worktreeConfig`). 자리는 메인 리포 폴더 **바깥**의 형제 경로(예: `../ProtoHarness-wt/<짧은이름>`)다.
3. **만드는 절차** — `--no-checkout` 으로 만들고 cone 목록을 정확히 맞춘 뒤 체크아웃한다. 단계마다 종료 코드를 본다.
   ```powershell
   function Invoke-CheckedGit([string[]]$a) { & git @a; if ($LASTEXITCODE -ne 0) { throw "git $($a -join ' ') 실패 (exit $LASTEXITCODE)" } }
   Invoke-CheckedGit @('worktree', 'add', '--no-checkout', '-b', '<브랜치>', '<경로>', 'dev')
   Invoke-CheckedGit @('-C', '<경로>', 'sparse-checkout', 'init', '--cone')
   Invoke-CheckedGit @('-C', '<경로>', 'sparse-checkout', 'set', 'docs', 'tools', '.claude', '.codex', '.agents')
   $sc = (@(& git -C '<경로>' sparse-checkout list) | Where-Object { $_ -ne '' } | Sort-Object) -join ','
   if ($LASTEXITCODE -ne 0 -or $sc -ne '.agents,.claude,.codex,docs,tools') { throw "sparse-checkout 목록 불일치: $sc" }
   Invoke-CheckedGit @('-C', '<경로>', 'checkout')
   foreach ($forbid in @('Assets','Packages','ProjectSettings','art-src')) {
       if (Test-Path (Join-Path '<경로>' $forbid)) { throw "금지 폴더가 체크아웃됨: $forbid" }
   }
   ```
   - `<경로>` 는 글자 그대로 적는다. `guard.ps1` 은 `-C $wt` 처럼 변수인 경로를 어느 트리인지 판정하지 못해 `sparse-checkout` 을 막는다. 위 함수처럼 스크립트 안에서 부르면 훅이 보지 못하므로, Claude·Codex·Antigravity 는 명령을 하나씩 셸 도구로 실행한다.
   - `sparse-checkout init`·`set`·`reapply` 는 **셸 호출 하나에 그 git 명령 하나만** 둔다. `; echo …`·대입·`Set-Item Env:…`·`cd`·`env`/`xargs` 같은 감싸는 명령이 같이 있으면 훅이 막는다 — 앞에서 바꾼 셸 상태를 훅이 모른다. `worktree add` 와 그 트리의 `sparse-checkout` 도 따로 부른다(훅은 실행 전에 판정하므로 아직 없는 트리를 막는다).
   - 목록(`docs`, `tools`, `.claude`, `.codex`, `.agents`)을 줄이거나 늘리지 않는다. 훅·규칙·에이전트 정의가 이 다섯에 있다. `sparse-checkout set` 의 인자가 낱말마다 이 다섯과 같지 않으면(부분집합·추가·중복·한 낱말에 묶음·`--no-cone`·`--stdin`), 또는 cone 모드가 아닌 트리면 훅이 막는다. `init` 은 `--cone` 하나만 준다.
   - `sparse-checkout init`·`set`·`reapply` 는 등록된 linked 트리의 **루트**에서 `-C <경로>` 만 주고 부른다. 메인 트리, 하위 폴더(git 이 인자에 접두사를 붙인다), `--git-dir`·`--work-tree`·`-c`·`GIT_*` 환경 지정이 있으면 훅이 막는다 — 메타데이터와 작업 경로를 따로 주면 어느 트리가 바뀌는지 판정할 수 없다.
   - `worktree add` 의 `-B`(있는 브랜치를 강제로 옮긴다)도 막는다. 새 브랜치는 `-b` 로 만든다. `--reason` 처럼 값을 받는 옵션 뒤의 낱말은 값으로 보고 `--no-checkout` 으로 세지 않는다.
   - `docs/images/` 의 LFS 파일 12개(21,564,683 B)는 메인 `.git/lfs/objects/` 캐시에서 네트워크 없이 채워진다(2026-11-28 실측). sparse 트리의 `git lfs ls-files` 는 cone 밖 파일까지 175개를 다 나열하니, 확인할 때는 `-I 'docs/images/**'` 로 좁힌다.
   - **중간에 실패하면** 그 자리에서 멈추고 `git worktree list`·`git branch --list <브랜치>` 로 이 실행이 만든 등록·브랜치인지, 트리 안에 미추적·무시 파일이 있는지 확인한다. 이 실행이 만든 것일 때만 일반 `git worktree remove <경로>` + `git branch -d <브랜치>` 로 정리한다. `--no-checkout` 뒤 `checkout` 전에 멈춘 트리는 색인이 비어 일반 `remove` 가 `contains modified or untracked files` 로 거부한다 — `init --cone` → 승인 목록 `set` → `checkout` 을 마저 한 뒤 일반 `remove` 한다. 그래도 일반 `remove` 가 실패하면 `-f` 를 쓰지 않고 그 상태로 멈춰 사용자에게 보고한다(CLAUDE.md §0 Git).
4. **병합·충돌·정리**
   - 병합 전에 `git worktree list` 로 `dev` 가 어디에 체크아웃돼 있는지 보고, `$baseDev = git rev-parse dev`, `$featHead = git rev-parse <기능브랜치>` 를 고정해 둔다. 병합은 `docs/RULES/BRANCHING.md` §9-2 대로 사용자가 시킬 때만, `--no-ff` 와 `HANDOFF:`·`구현:`·`검토:` 줄을 붙인다.
     - **경우 A** (`dev` 가 메인에 체크아웃됨): 메인 작업 트리가 깨끗하고 에디터가 한가할 때(`docs/RULES/BRANCHING.md` §9-3) 메인에서 병합한다.
     - **경우 B** (메인은 다른 기능 브랜치이고 `dev` 는 어느 트리에도 없음): 메인 브랜치를 바꾸지 않는다(재임포트). sparse 트리 안에서 `git switch dev` → `git merge --no-ff <브랜치>` 하고, 끝나면 그 트리를 지우거나 다른 브랜치로 돌려 `dev` 점유를 푼다.
     - **경우 C** (`dev` 가 제3의 linked worktree 에 있음): 멈추고 `git worktree list` 출력을 붙여 사용자에게 보고한다.
   - **허용 범위 밖 변경 확인** — 커밋 전: `git status --porcelain=v1 -uall`, `git diff --name-only --cached dev`, `git diff --name-only dev` 세 가지. 병합 전(기능 브랜치): `git diff --name-only "$baseDev...$featHead"`. 병합 직후(`dev`): `git diff --name-only "$baseDev" HEAD`. 셋 다 1 의 범위 밖 경로가 0건이어야 한다.
   - **sparse 트리에서 `merge`·`rebase` 를 했으면** 그 전후에 `Assets/`·`Packages/`·`ProjectSettings/`·`art-src/` 가 없는지 본다. 충돌을 보여 주려고 cone 밖 경로를 꺼낼 수 있다(경우 A 의 메인에는 해당하지 않는다).
   - **두 트리에서 `docs/HANDOFF.md`·`docs/DECISIONS.md` 를 고쳤으면** 기능 브랜치에 최신 `dev` 를 먼저 병합해 거기서 충돌을 푼다(`docs/HANDOFF.md` 4절 "`dev` 병합"). 푼 내용, `git diff "$baseDev...$featHead"`, 리뷰받은 SHA, 병합 뒤 `git diff "$baseDev" HEAD` 를 대조한다.
   - **지울 때** — 병합(또는 사용자의 폐기 승인) 뒤 미추적·무시 파일, 열린 세션, 병합하지 않은 커밋이 없는지 보고 일반 `git worktree remove <경로>` 로 지운 뒤 `git worktree list` 로 확인한다(일반 `remove` 도 트리 안의 무시 파일은 함께 지운다). 사라진 경로는 `prune`, 보호는 `lock`, 옮기기·복구는 `move`·`repair` 다. 옮기면 `tools/agy-run.ps1` 의 `-Resume` 저장소 대조와 `tools/harness-cost.py` 의 기록 폴더가 달라진다.
5. **트리 사이의 제약과 래퍼**
   - 다른 워크트리의 파일을 절대 경로로 고치지 않는다. `guard.ps1` 은 등록된 모든 워크트리 루트를 떼고 보호 파일을 판정한다(목록을 못 읽으면 막는다). 메인이 아닌 트리에서 연 세션이면 다른 트리의 파일과 자기 트리의 허용 범위(1) 밖 파일을 파일 편집 도구로 고치는 것을 막는다(6). 셸로 쓰는 것은 여전히 판정하지 못한다.
   - `tools/agy-run.ps1` 은 공용 git 디렉터리(`--git-common-dir`)의 `config`·`info/exclude`·`hooks` 와 트리별 `config.worktree`, linked 트리의 `.git` 파일을 대조한다. 어느 트리에서든 `agy-run` 이 도는 동안에는 그 실행의 승인된 `-Allow` 쓰기 밖에서 작업 트리 수정·커밋·ref 변경을 하지 않는다 — ref 는 모든 트리가 공유한다(`docs/RULES/WRAPPERS.md` "Claude 가 agy 를 부를 때"). `agy-run` 은 `Local\protoharness-agent-relay` 잠금도 잡으므로 트리가 달라도 `agent-relay` 와 동시에 돌지 않는다.
   - `tools/agent-relay.ps1` 은 트리마다 다른 `-RunId` 를 쓴다(산출물 폴더가 `%TEMP%` 하나다). `tools/codex-unity.ps1` 은 호출한 폴더에서 Codex 를 띄우므로 대상 트리에서 부르고 `-Unity`·`-Blender` 는 쓰지 않는다 — sparse 트리에서 써 본 적은 없다.
   - `tools/harness-cost.py` 의 기본 실행은 메인 경로의 세션 기록만 집계한다. 트리에서 연 세션은 따로 쌓이며, 합산하려면 `--all-worktrees`(등록된 모든 워크트리와 삭제된 형제 `-wt-*` 폴더) 또는 `--root` 를 여러 번 준다(`tools/harness-cost.py:6-7`·`:791-792`).
   - 훅은 linked 트리에서도 돈다(2026-11-28 실측: Claude `-p`·`codex exec`·`agy -p` 가 그 트리의 `guard.ps1` 로 `git clean -n` 을 막았다. Codex 는 `/hooks` 를 다시 신뢰하지 않아도 돌았다).
6. **Orca 서브 세션** (`docs/DECISIONS.md` 2026-12-02 "작업별 모델 배정과 Orca 서브 세션") — Orca 메인 세션이 메인 트리에서 Unity 작업을 하는 동안, sparse 트리에 세션을 하나 더 띄워 비-Unity 일을 맡긴다. 메인 세션은 Claude 든 **Antigravity** 든 같은 `tools/sub-launch.ps1` 로 띄운다(`docs/DECISIONS.md` 2026-12-03 "Orca Antigravity 메인 세팅"). 배정 기준은 `docs/RULES/SUBAGENTS.md` §7-0.
   - **Antigravity 메인에서** — `orca` CLI 가 Antigravity 샌드박스 안에서는 `runtime_access_denied`(EPERM)로 실패한다(2026-12-03 실측). `tools/sub-launch.ps1` 과 `orca terminal read`·`wait`·`close` 는 샌드박스 밖(`BypassSandbox: true`)에서 실행한다.
   - **띄우기** — 트리는 3 의 절차(또는 7)로 만들고, 세션은 `tools/sub-launch.ps1` 로만 띄운다. 래퍼가 확인하는 것: 파견문 머리 블록(첫 빈 줄 전)의 `승인:`·`브랜치:`·`대상 SHA:`·`허용 경로:`·`커밋: 허용|금지`(각 키는 파견문 전체에서 한 번), 트리(등록된 linked 트리 루트·cone 목록·Unity 폴더 없음·깨끗함·`main`/`dev` 아님·8.3/링크 경로 아님), 트리의 차단 정책(`.claude/settings.json`·`guard.ps1`·`sparse-cone.ps1`·`.codex/hooks.json`·`.agents/hooks.json` 이 래퍼 쪽과 같은지 — 옛 `dev` 에서 만든 트리는 MCP 거부가 없다), 에이전트(`claude`·`antigravity` 만, Antigravity 는 Gemini 모델만), `agy-run`·`agent-relay` 실행 중 여부. 통과하면 트리별 파견 기록(`%LOCALAPPDATA%\protoharness\sub-dispatch\`, 파견문 사본·시작 HEAD 포함)을 완성된 내용으로 한 번에 예약(`CreateNew`, 다시 쓰지 않음)하고 `orca agent launch` 를 부른다. 파견문 본문은 기록 옆 `.prompt.md` 로 두고 세션에는 그 파일을 읽으라는 한 줄만 보낸다(터미널 표면은 여러 줄 프롬프트의 첫 줄만 넘긴다, 2026-12-03 시범). `orca` 결과는 `.launch.txt` 에 둔다. 실행이 실패해도(exit 13) 세션이 일부 떴을 수 있어 기록을 지우지 않는다 — Orca 에서 그 트리에 세션이 없는 것을 확인한 뒤 `-Close -Ended` 로 닫는다. 기록이 비었거나 읽히지 않으면 `guard.ps1` 은 그 트리의 편집·커밋을 막는다. 한 트리에 열린 파견은 하나다. Codex 서브는 Orca 로 띄우지 않고 companion(읽기 전용)으로 부른다(`docs/RULES/SUBAGENTS.md` §7-5).
     ```
     powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Worktree <트리> -PromptFile <파견문> -Agent claude|antigravity -Model <모델> [-Effort <수준>] [-DryRun]
     powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Status -Worktree <트리>
     powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Close -Ended -Worktree <트리>
     ```
   - **Antigravity 권한** — Orca 는 에이전트 권한 기본값(설정의 에이전트 권한, `agentPermissionDefault`)이 `full-access` 면 `--dangerously-skip-permissions` 로 띄운다(2026-12-03 시범: 그 모드에서 Unity MCP 7개가 승인 창 없이 보였다). §7-6 은 Antigravity 를 그 모드로 돌리지 않는다. 그래서 Orca 설정에서 Antigravity 만 `full-access` 가 아닌 값으로 두고(사용자 설정), 래퍼는 띄운 직후 터미널의 실행 줄(`agy ... --model`)을 읽어 그 플래그가 있거나 실행 줄·화면을 확정하지 못하면 터미널을 닫고 exit 14 로 끝낸다(닫은 결과는 `.launch.txt` 에 남는다, 닫지 못했으면 Orca 에서 직접 닫는다). 실행 전에 막을 방법은 Orca CLI 에 없어 띄운 뒤 몇 초는 그 모드로 돈다 — 그 사이에도 PreToolUse 거부는 적용된다(시범 1). Orca 의 `own`(에이전트 자체 기본값)도 agy 는 Auto mode(편집·안전한 명령 자동 승인)라 승인 창으로 막을 수 없다 — MCP 는 아래 훅이 막는다. Claude 서브는 `bypassPermissions` 로 떠도 `guard.ps1` 의 deny 가 적용됐다(시범).
   - **열린 파견이 있는 동안** `agy-run`·`agent-relay` 를 돌리지 않는다. 래퍼는 띄울 때 두 스크립트의 잠금을 보고, 반대 방향은 `tools/agent-relay.ps1`·`tools/agy-run.ps1` 이 열린 파견 기록(`.json`)을 보면 exit 2 로 거부한다(`docs/DECISIONS.md` 2026-12-04 "Orca 묶음 B Phase 1"). 래퍼의 잠금 확인과 파견 기록 예약 사이의 경합(TOCTOU)은 남는다(같은 항목).
   - **서브 세션이 하지 않는 것** — `guard.ps1` 이 메인이 아닌 트리에서 연 세션을 판정한다: Unity·Blender MCP 호출(`mcp__unity-mcp__*`·`mcp__UnityMCP__*`·`mcp__blender__*`, 세션이 어느 트리인지 모르면 그것도) 거부, 다른 등록 트리의 파일·자기 트리의 허용 범위(1, 메인 전용 도구 제외) 밖 파일·8.3 짧은 이름이나 junction·링크를 지나는 경로를 편집 도구로 고치는 것 거부. 파견 기록이 있으면 그 `허용 경로` 안만 고친다(`없음` 이면 아무것도 고치지 않는다). 파견 기록이 없는 트리는 보통의 §9-4 작업(사용자가 연 세션)으로 보고 1 의 범위만 본다. 에디터는 메인 트리(다른 브랜치)에 붙어 있어 서브가 부르면 엉뚱한 코드를 검증한다. Antigravity 의 MCP 도구(lazy `call_mcp_tool`, eager `mcp_<서버>_<도구>`, `list_resources`·`read_resource`)는 서버와 무관하게 서브 트리에서 거부한다(`.agents/hooks.json` 매처). 서브 세션은 파견 기록·파견문(`%LOCALAPPDATA%\protoharness\sub-dispatch`)도 편집 도구로 고치지 못한다. Codex 서브는 Orca 로 띄우지 않는다(Codex 훅은 MCP 호출을 보지 못한다, `.codex/hooks.json`).
   - **코드 읽기** — 메인 트리는 다른 브랜치를 열고 있으니 그 파일을 읽지 않는다. 파견문의 `대상 SHA:` 로 `git show <SHA>:<경로>`·`git grep <패턴> <SHA>` 를 쓰고, 근거에 SHA 를 붙인다.
   - **커밋** — 파견문이 `커밋: 허용` 일 때만 서브가 커밋한다. 서브 트리의 `git commit` 은 `guard.ps1` 이 본다: 스테이지한 것(`git diff --cached --no-renames HEAD`)만 새 커밋으로 — 옵션은 허용 목록(메시지·작성자·날짜·서명·편집기·출력 관련, `guard.ps1` `Get-SubCommitReason`)만 받고 그 밖(`-a`·`-i`·`-o`·`-p`·`--interactive`·`--amend`·`--dry-run`·경로 인자·`-n`·`--no-verify` 등)과 `-c` 는 거부, 대화형 스테이징은 커밋 전에 따로 한다. 대상 경로에 변수가 있거나 `--git-dir`·`--work-tree`·`GIT_*` 재지정이 있는 `git commit` 은 어느 트리에서든 거부, 스테이지한 경로가 허용 범위(1)와 파견의 `허용 경로` 밖이면 거부, 파견 기록과 브랜치가 다르거나 `커밋: 금지` 면 거부.
   - **검토 범위** — 메인은 파견 기록의 `startHead` 부터 서브의 최종 SHA 까지를 검토하고(`docs/RULES/SUBAGENTS.md` §7-6 교차 검토), 검토한 최종 SHA 를 병합 보고에 적는다. 병합 직전에 브랜치 HEAD 가 그 SHA 와 같은지 보고, 다르면 다시 검토한다. `대상 SHA` 는 코드를 읽는 기준일 뿐 검토 범위가 아니다. 서브 세션이 끝난 것을 확인한 뒤 `-Close -Ended` 로 파견을 닫는다.
   - **남는 위험(사용자 수용 2026-12-02)** — 서브 세션의 셸·자식 프로세스가 메인 트리에 쓰는 것은 기계로 막지 못한다. 파견문에서 금지하고, 메인 세션은 자기가 만들지 않은 `git status` 변경을 보면 멈추고 보고한다.
   - **트리 목록은 `git worktree list` 를 믿는다.** Orca 화면의 브랜치 표시는 늦거나 다를 수 있다. 다 쓴 서브 트리는 4 "지울 때" 대로 바로 지운다(트리 하나가 디스크를 차지한다).
   - **시범** — 자동 파견(`docs/RULES/SUBAGENTS.md` §7-0)을 켜기 전에 한 번 돌려 기록한다: `antigravity`·`claude` 서브를 읽기 전용 과제로 하나씩 띄워 ① 요청한 모델·노력과 실제 값 대조 ② Unity MCP 호출이 거부되는지 ③ 허용 범위 밖 편집이 거부되는지 ④ 메인 트리 작업이 멈추지 않는지. 결과는 `docs/DECISIONS.md` 에 남긴다. **2026-12-03 통과**(claude 1회, antigravity 4회 — 기록은 DECISIONS). 같은 날 Antigravity 메인 → Claude 서브 파견(쓰기·커밋 과제)도 실증했다(기록은 `docs/DECISIONS.md` 2026-12-03 "Orca Antigravity 메인 세팅").
7. **Orca 로 만든 트리** — Orca "새 워크트리" 창의 **고급 → 스파스 체크아웃 → 체크아웃 사전 설정** 에서 **"ProtoHarness 비-Unity (§9-4)"**(폴더 목록은 1 의 원본과 같게, Orca 설정에 저장됨)를 고른다. Orca 는 그 프리셋으로 `worktree add --no-checkout` → `sparse-checkout init --cone` → `set -- <목록>` → `checkout` 을 한다 — 3 의 절차와 같다(2026-12-03 Orca 코드·시범 확인: cone, 목록 일치, 루트 파일 포함, 24MB). 프리셋을 고르지 않으면(전체 체크아웃, 약 556MB) 만들어지는 동안 `Assets/` 까지 받는다.
   - Orca 저장소 설정 스크립트는 `powershell -NoProfile -ExecutionPolicy Bypass -File tools/hooks/orca-setup.ps1` 이고, 같은 창의 **"에이전트를 시작하기 전에 설정이 완료될 때까지 기다리세요."** 를 켜 둔다(`setupAgentStartupPolicy: wait-for-setup`, 2026-12-03 설정). 설정 스크립트는 새 트리 루트에서 돌고, 0 이 아니면 Orca 가 `Setup failed (exit N); skipping agent startup.` 으로 에이전트를 시작하지 않는다(2026-12-03 시범).
   - `orca-setup.ps1` 은 이미 sparse 인 트리(프리셋 경로)는 **확인만** 한다: 브랜치가 `main`/`dev`/detached 아님, HEAD 가 지금의 `dev`, 공용 config 에 `extensions.worktreeConfig=true` 이고 sparse 켜기 값 없음, 이 트리의 worktree config 에 sparse·cone 이 참, 목록이 원본과 원소 단위로 같음, 루트 폴더가 목록뿐, 차단 정책 파일 5개(`sub-launch.ps1` 이 보는 것)가 정상 인덱스이고 HEAD 와 같음, status(무시 포함)가 빔 → exit 0, 아니면 exit 2. 전체 체크아웃을 바꾼 뒤 확인도 같은 판정이다. 전체 체크아웃이면(프리셋을 고르지 않은 경우) 아래 조건을 확인한 뒤 sparse 로 바꾼다 — 이것이 위 **금지 명령** "`--no-checkout` 없는 `git worktree add`"(CLAUDE.md §0 Git)의 유일한 예외다.
   - 전체 체크아웃을 바꿀 때 `orca-setup.ps1` 은 바꾸기 전에 git 대상 재지정 환경 변수 없음, 같은 저장소의 등록된 linked 트리 루트(메인 아님, 하위 폴더 입력 거부), 트리 관리 폴더(`.git/worktrees/<이름>`)가 10분 안에 만들어짐, 브랜치가 `main`/`dev`/detached 아님, HEAD 가 지금의 `dev` 와 같음, 변경·미추적·무시 파일 없음을 모두 확인한다. 하나라도 어긋나면 아무것도 바꾸지 않고 exit 2, 바꾼 뒤 확인이 어긋나면 exit 3 이다. 0 이 아니면 그 트리는 쓰지 않고 보고한다. 남는 한계: Orca 가 생성 요청 값을 설정 스크립트에 넘기는지 확인 못 해, 10분 안에 만들어진 다른 깨끗한 `HEAD=dev` linked 트리와는 구별하지 못한다(그런 트리를 sparse 로 바꿔도 잃는 파일은 없다).
   - **시범** — 2026-12-03 프리셋 경로: 트리 생성(cone·목록·24MB), 설정 스크립트가 트리 루트에서 돌고 실패(exit 2)하면 에이전트를 시작하지 않음을 확인했다. 확인만 하는 경로의 exit 0 뒤 에이전트 시작은 2026-12-05 확인했다: 프리셋 + `wait-for-setup` 으로 만든 트리(`docs-harness-rules-sync`, Claude `Opus 5.5 medium`)에서 `orca-setup.ps1` 이 exit 0("이미 승인 목록의 sparse 트리다 — 확인만 했다")으로 끝난 직후 Claude Code 가 시작됐다(cone 5개 폴더 일치, Unity 폴더 0개). 전체 체크아웃 경로는 아래와 같다. 2026-12-03: Orca 로 만든 트리(`--setup skip`)에 `orca-setup.ps1` 을 직접 돌린 성공 경로(556MB → 24MB, 목록 일치, Unity 폴더 없음)와 거부 경로(하위 폴더, 이미 sparse)는 확인했다. 전체 체크아웃 경로의 느린 설정·전환 실패(exit 3)·취소·재시도는 확인 못 했다 — 그래서 Orca 새 워크트리는 프리셋 경로로만 쓴다.
   - Orca 저장소 설정의 새 워크트리 기준 브랜치는 `dev` 다(`orca repo set-base-ref --ref dev`, 2026-12-02 설정). 브랜치 이름은 만들 때 `docs/RULES/BRANCHING.md` §9-1 규칙으로 준다(Orca 기본 접두사 `<사용자>/` 를 쓰지 않는다).
