<#
.SYNOPSIS
  Orca 서브 세션 파견 래퍼 (docs/RULES/BRANCHING.md §9-4 6, docs/RULES/SUBAGENTS.md §7-0).
  파견문과 서브 트리를 검사한 뒤에만 `orca agent launch` 로 세션을 띄우고, 파견 기록을 남긴다.
  guard.ps1 은 서브 트리의 파일 편집과 git commit 때 이 기록(허용 경로·브랜치·커밋 허용)을 본다.

.USAGE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Worktree <서브 트리> -PromptFile <파견문> -Agent claude|antigravity -Model <모델> [-Effort <수준>] [-DryRun]
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Status -Worktree <서브 트리>
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/sub-launch.ps1 -Close -Ended -Worktree <서브 트리>

  파견문 맨 앞 머리 블록(빈 줄 전까지)에 아래 다섯 줄이 각각 정확히 한 번, 값과 함께 있어야 한다:
    승인: <언제, 무엇이>            (CLAUDE.md §3-4)
    브랜치: <서브 트리의 브랜치>     (§9-2)
    대상 SHA: <40자리 커밋>          (코드를 읽는 기준. 검토 범위의 시작은 기록의 startHead)
    허용 경로: <경로, 경로 …>        (sparse-cone.ps1 의 허용 목록 안. 읽기 전용이면 "없음")
    커밋: 허용|금지
  파견문 전체에서도 다섯 키의 줄은 각각 한 번만 나온다. 본문은 기록 옆 .prompt.md 로 두고 세션에는 그 파일을 읽으라는 한 줄만 보낸다
  (터미널 표면은 여러 줄 프롬프트의 첫 줄만 넘긴다).

  -Close 는 메인이 서브 세션이 끝난 것을 확인한 뒤 -Ended 와 함께 부른다(기록 요약을 출력하고 지운다).
  -Status·-Close 는 파견문 전문을 내지 않는다 — 길이·해시·사본 경로만 낸다(전문은 기록 파일과 .prompt.md 에 있다).
  종료 코드: 0 띄움(또는 -DryRun 통과·-Close·-Status) / 2 거부 / 13 orca 실행 실패 / 14 Antigravity 권한 모드 확인 실패·전체 권한(터미널을 닫음)
  Codex 는 받지 않는다 — 기존 companion(읽기 전용 샌드박스)으로 부른다 (SUBAGENTS.md §7-5).

  주의: UTF-8 with BOM 으로 저장한다.
#>
param(
    [string]$Worktree = '',
    [string]$PromptFile = '',
    [string]$Agent = '',
    [string]$Model = '',
    [ValidateSet('', 'low', 'medium', 'high', 'xhigh', 'max')]
    [string]$Effort = '',
    [switch]$DryRun,
    [switch]$Close,
    [switch]$Ended,
    [switch]$Status
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8
. (Join-Path $PSScriptRoot 'hooks\sparse-cone.ps1')

function Exit-Refuse([string]$msg) { [Console]::Error.WriteLine("sub-launch: 거부 — $msg"); exit 2 }
# 네이티브 명령. Windows PowerShell 5.1 은 Stop 에서 stderr 줄을 예외로 던지므로 이 함수 안에서만 Continue 로 둔다.
function Invoke-Native([string]$exe, [string[]]$a) {
    $ErrorActionPreference = 'Continue'
    $out = & $exe @a 2>&1
    return @{ Code = $LASTEXITCODE; Out = (@($out | ForEach-Object { "$_" }) -join "`n") }
}
function Invoke-Git([string[]]$a) { return (Invoke-Native 'git' $a) }

if ([string]::IsNullOrWhiteSpace($Worktree)) { Exit-Refuse '-Worktree 가 없다.' }
try { $wt = [System.IO.Path]::GetFullPath($Worktree).TrimEnd([char]92, [char]47) } catch { Exit-Refuse "경로를 읽지 못했다: $Worktree" }
$g = $wt.Replace('\', '/')
$record = Get-DispatchRecordPath $wt

# 기록 요약을 낸다. 파견문 전문(prompt)은 내지 않는다 — -Status·-Close 마다 메인 컨텍스트에 ~4k자가 들어왔다(2026-12-07).
# 전문은 기록 파일과 옆 .prompt.md 에 그대로 있고, 기록 파일 형식은 바꾸지 않는다(guard.ps1·agent-relay·agy-run 이 파일을 직접 읽는다).
function Write-RecordSummary([string]$raw) {
    $r = $null; $why = '빈 기록'
    try { $r = $raw | ConvertFrom-Json } catch { $r = $null; $why = $_.Exception.Message }
    if ($r -is [System.Management.Automation.PSCustomObject]) {
        # 요약만 보고 판단하는 값(검토 시작점 startHead, guard.ps1 이 보는 branch·commit·allow)이 온전한지 본다.
        # 빠졌거나 틀리면 요약이 정상처럼 보이므로 요약 대신 원문을 낸다 (Codex 리뷰 2026-12-07).
        $bad = @()
        foreach ($k in @('worktree', 'branch')) { if ([string]::IsNullOrWhiteSpace([string]$r.$k)) { $bad += $k } }
        foreach ($k in @('startHead', 'sha')) { if ([string]$r.$k -notmatch '^[0-9a-f]{40}$') { $bad += $k } }
        if ([string]$r.commit -ne '허용' -and [string]$r.commit -ne '금지') { $bad += 'commit' }
        # allow 는 작성기(아래 $rec)가 늘 배열로 쓴다. 문자열·null·객체·빈 문자열 원소는 정상 기록이 아니다. 커밋 허용이면 경로가 하나 이상이다(4. 파견문 검사의 '없음인데 커밋을 허용' 거부와 같은 조건).
        # 직접 대입한다 — `$x = if (...) { $r.allow }` 는 파이프라인이 배열을 펼쳐 1개짜리는 문자열, 0개는 $null 이 된다.
        $al = $null
        if ($null -ne $r.PSObject.Properties['allow']) { $al = $r.allow }
        if ($al -isnot [array] -or @($al | Where-Object { $_ -isnot [string] -or [string]::IsNullOrWhiteSpace($_) }).Count -gt 0 -or ([string]$r.commit -eq '허용' -and $al.Count -eq 0)) { $bad += 'allow' }
        if ($bad.Count) { $why = "필드가 없거나 형식이 틀렸다($($bad -join ', '))"; $r = $null }
    }
    if ($r -isnot [System.Management.Automation.PSCustomObject]) {
        # 망가진 기록도 -Close 로 닫을 수 있어야 하므로 거부하지 않고, 알린 뒤 원문을 낸다.
        [Console]::Error.WriteLine("sub-launch: 기록을 요약하지 못했다: $why — 원문을 그대로 낸다: $record")
        Write-Output $raw
        return
    }
    $allowText = if (@($r.allow).Count) { @($r.allow) -join ', ' } else { '없음' }
    $effortText = if ($r.effort) { $r.effort } else { '(기본)' }
    $snap = $record + '.prompt.md'
    $promptText = if ($null -eq $r.prompt) { '기록에 없음' } else { "$(([string]$r.prompt).Length)자" }
    $hashText = if ($r.promptSha256) { ([string]$r.promptSha256).Substring(0, [Math]::Min(12, ([string]$r.promptSha256).Length)) } else { '없음' }
    Write-Output "파견 기록: $record"
    Write-Output "  트리 $($r.worktree) / 브랜치 $($r.branch) / 시작 HEAD $($r.startHead) / 대상 SHA $($r.sha)"
    Write-Output "  $($r.agent) $($r.model) / 노력 $effortText / 커밋 $($r.commit) / 허용 $allowText"
    Write-Output "  승인: $($r.approval)"
    Write-Output "  시작: $($r.startedAt)"
    Write-Output "  파견문: $promptText, sha256 $hashText…, 사본 $snap ($(if (Test-Path -LiteralPath $snap) { '있음' } else { '없음' }))"
}

if ($Status) {
    if (Test-Path -LiteralPath $record) { Write-RecordSummary ([System.IO.File]::ReadAllText($record, $utf8)) } else { Write-Output "파견 기록 없음: $wt" }
    exit 0
}
if ($Close) {
    if (-not $Ended) { Exit-Refuse '-Close 는 서브 세션이 끝난 것을 확인한 뒤 -Ended 와 함께 부른다. 열린 세션의 기록을 지우면 guard.ps1 이 그 세션의 허용 경로·커밋 금지를 더 보지 못한다.' }
    if (-not (Test-Path -LiteralPath $record)) { Write-Output "파견 기록 없음: $wt"; exit 0 }
    Write-RecordSummary ([System.IO.File]::ReadAllText($record, $utf8))
    # 부속 파일을 먼저 지우고 예약(기록)을 마지막에 푼다 — 예약이 남아 있는 동안 새 파견이 같은 이름의 파견문을 쓰지 못하고,
    # 부속 파일 삭제가 실패하면 기록이 남아 같은 -Close 를 다시 할 수 있다 (Codex 리뷰 2026-12-03).
    foreach ($side in @('.launch.txt', '.prompt.md')) { if (Test-Path -LiteralPath ($record + $side)) { Remove-Item -LiteralPath ($record + $side) -ErrorAction Stop } }
    Remove-Item -LiteralPath $record -ErrorAction Stop
    Write-Output "파견 기록을 닫았다: $wt"
    exit 0
}

# --- 1. 실행 환경 ---
if (-not [string]::IsNullOrEmpty($env:PROTOHARNESS_AGENT_RUN)) { Exit-Refuse '다른 에이전트 실행 안에서 부르지 않는다 (연쇄 호출 금지).' }
$gv = Get-GitRedirectVar
if ($gv) { Exit-Refuse "git 대상을 바꾸는 환경 변수 $gv 가 있다. 대상 트리를 판정할 수 없다." }
$m = $null
if ([System.Threading.Mutex]::TryOpenExisting('Local\protoharness-agent-relay', [ref]$m)) {
    $m.Dispose()
    Exit-Refuse 'agy-run 또는 agent-relay 가 실행 중이다. 그 실행은 모든 트리의 변경을 막는다 (SUBAGENTS.md §7-6).'
}

# --- 2. 에이전트·모델 ---
switch ($Agent) {
    'antigravity' { if ($Model -notmatch '^gemini-') { Exit-Refuse "antigravity 에는 Gemini 모델만 준다(교차 검토 계열, SUBAGENTS.md §7-6). 입력: '$Model'" } }
    'claude'      { if ($Model -notmatch '^claude-') { Exit-Refuse "claude 에는 claude-* 전체 ID 를 준다. 입력: '$Model'" } }
    'codex'       { Exit-Refuse 'Codex 서브는 Orca 로 띄우지 않는다. companion(읽기 전용)으로 부른다 (SUBAGENTS.md §7-5).' }
    default       { Exit-Refuse "-Agent 는 claude 또는 antigravity. 입력: '$Agent'" }
}

# --- 3. 서브 트리 ---
$list = Invoke-Git @('-C', $g, 'worktree', 'list', '--porcelain')
if ($list.Code -ne 0) { Exit-Refuse "git worktree list 실패: $($list.Out)" }
$roots = @($list.Out -split "`n" | Where-Object { $_ -like 'worktree *' } | ForEach-Object { [System.IO.Path]::GetFullPath($_.Substring(9)).TrimEnd([char]92, [char]47) })
$ic = [System.StringComparison]::OrdinalIgnoreCase
if ($roots.Count -eq 0) { Exit-Refuse '워크트리 목록이 비었다.' }
if ([string]::Equals($wt, $roots[0], $ic)) { Exit-Refuse "메인 트리에는 서브 세션을 띄우지 않는다: $wt" }
if (-not (@($roots | Select-Object -Skip 1) | Where-Object { [string]::Equals($_, $wt, $ic) })) { Exit-Refuse "등록된 linked 워크트리의 루트가 아니다: $wt" }
$alias = Get-AliasPathReason $wt $roots[0]
if ($alias) { Exit-Refuse "서브 트리 경로를 판정할 수 없다: $alias" }
$cone = Invoke-Git @('-C', $g, 'config', '--get', 'core.sparseCheckoutCone')
if ($cone.Out.Trim() -ne 'true') { Exit-Refuse "cone 모드 sparse 트리가 아니다(core.sparseCheckoutCone='$($cone.Out.Trim())'). §9-4 3 또는 orca-setup.ps1 로 만든 트리만 받는다." }
$sl = Invoke-Git @('-C', $g, 'sparse-checkout', 'list')
$got = [string[]]@($sl.Out -split "`n" | Where-Object { $_ -ne '' }); [Array]::Sort($got, [System.StringComparer]::Ordinal)
$want = [string[]]@($script:sparseSet); [Array]::Sort($want, [System.StringComparer]::Ordinal)
if ($sl.Code -ne 0 -or ($got -join ',') -cne ($want -join ',')) { Exit-Refuse "sparse 목록이 승인 목록과 다르다: $($got -join ',')" }
foreach ($d in $script:unityDirs) { if (Test-Path -LiteralPath (Join-Path $wt $d)) { Exit-Refuse "서브 트리에 $d 가 있다." } }
$st = Invoke-Git @('-C', $g, 'status', '--porcelain=v1', '-uall')
if ($st.Code -ne 0 -or $st.Out.Trim() -ne '') { Exit-Refuse "서브 트리가 깨끗하지 않다(파견 전에 커밋하거나 보고한다): $($st.Out.Trim())" }
$br = (Invoke-Git @('-C', $g, 'branch', '--show-current')).Out.Trim()
if ($br -eq '' -or $br -eq 'main' -or $br -eq 'dev') { Exit-Refuse "서브 트리의 브랜치가 '$br' 다. main·dev·detached 에서는 띄우지 않는다 (§9-2)." }
$startHead = (Invoke-Git @('-C', $g, 'rev-parse', 'HEAD')).Out.Trim()

# 서브 트리가 이 래퍼와 같은 차단 정책(훅·매처)을 갖고 있어야 한다. 옛 dev 에서 만든 트리에는 MCP 거부가 없다.
$myRoot = Split-Path -Parent $PSScriptRoot
foreach ($f in @('.claude/settings.json', 'tools/hooks/guard.ps1', 'tools/hooks/sparse-cone.ps1', '.codex/hooks.json', '.agents/hooks.json')) {
    $a = Join-Path $myRoot $f; $b = Join-Path $wt $f
    if (-not (Test-Path -LiteralPath $b -PathType Leaf)) { Exit-Refuse "서브 트리에 $f 가 없다." }
    # 디스크의 파일을 CRLF→LF 만 맞춰 직접 비교한다 — core.autocrlf 로 트리마다 줄 끝이 다르고(2026-12-03 시범),
    # git 의 clean 필터·속성이 비교에 끼면 실제로 읽히는 차이를 가릴 수 있다 (Codex 리뷰 2026-12-03).
    $ta = [System.IO.File]::ReadAllText($a, $utf8).Replace("`r`n", "`n")
    $tb = [System.IO.File]::ReadAllText($b, $utf8).Replace("`r`n", "`n")
    if (-not [string]::Equals($ta, $tb, [System.StringComparison]::Ordinal)) {
        Exit-Refuse "서브 트리의 $f 가 이 래퍼($myRoot)의 것과 다르다. 서브 트리에 최신 dev 를 병합하거나 같은 정책의 트리에서 래퍼를 부른다."
    }
}

# --- 4. 파견문 ---
if ([string]::IsNullOrWhiteSpace($PromptFile) -or -not (Test-Path -LiteralPath $PromptFile -PathType Leaf)) { Exit-Refuse "-PromptFile 이 없다: '$PromptFile'" }
$prompt = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $PromptFile).Path, $utf8).TrimStart([char]0xFEFF)
$head = ($prompt -split "\r?\n\s*\r?\n", 2)[0]
$keys = @('승인', '브랜치', '대상 SHA', '허용 경로', '커밋')
$vals = @{}
foreach ($k in $keys) {
    $all = [regex]::Matches($prompt, '(?m)^[ \t]*' + [regex]::Escape($k) + '[ \t]*:')
    if ($all.Count -ne 1) { Exit-Refuse "파견문에 '$($k):' 줄이 정확히 한 번 있어야 한다(찾은 수 $($all.Count))." }
    $mm = [regex]::Match($head, '(?m)^' + [regex]::Escape($k) + ':[ \t]*(?<v>\S[^\r\n]*?)[ \t]*\r?$')
    if (-not $mm.Success) { Exit-Refuse "'$($k): <값>' 줄이 파견문 맨 앞 머리 블록(첫 빈 줄 전)에 값과 함께 있어야 한다." }
    $vals[$k] = $mm.Groups['v'].Value
}
$approval = $vals['승인']; $pBranch = $vals['브랜치']; $sha = $vals['대상 SHA']; $allow = $vals['허용 경로']; $commit = $vals['커밋']
if ($pBranch -cne $br) { Exit-Refuse "파견문의 브랜치($pBranch)와 서브 트리의 브랜치($br)가 다르다." }
if ($sha -notmatch '^[0-9a-f]{40}$') { Exit-Refuse "대상 SHA 는 40자리 소문자 16진수로 적는다: $sha" }
if ((Invoke-Git @('-C', $g, 'cat-file', '-e', "$sha^{commit}")).Code -ne 0) { Exit-Refuse "대상 SHA 가 이 저장소의 커밋이 아니다: $sha" }
if ($commit -ne '허용' -and $commit -ne '금지') { Exit-Refuse "커밋 줄은 '허용' 또는 '금지': $commit" }
$allowList = @()
if ($allow -ne '없음') {
    $allowList = @($allow -split '[,，]' | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' })
    foreach ($a in $allowList) {
        # 폴더로 적은 것(끝이 / 이거나 cone 폴더 이름 그대로)은 그 아래 파일 하나로 바꿔 본다.
        $probe = if ($a.EndsWith('/') -or $script:sparseSet -ccontains $a) { $a.TrimEnd('/') + '/x' } else { $a }
        if (-not (Get-SubPathAllowed $probe)) { Exit-Refuse "허용 경로가 서브 트리 허용 목록 밖이다: $a" }
    }
}
if ($commit -eq '허용' -and $allowList.Count -eq 0) { Exit-Refuse '허용 경로가 없음인데 커밋을 허용했다.' }

# --- 5. 띄우기 ---
# 터미널로 띄운다: 메인이 `orca terminal read`·`wait` 로 결과를 읽고 끝났는지 확인한다(chat 탭은 읽을 수 없다).
$orcaArgs = @('agent', 'launch', '--agent', $Agent, '--worktree', "path:$g", '--surface', 'terminal', '--model', $Model)
if ($Effort -ne '') { $orcaArgs += @('--effort', $Effort) }
# 파견문 본문은 파일(기록 옆 .prompt.md)로 두고 한 줄 지시만 보낸다. 터미널 표면은 여러 줄 프롬프트의 첫 줄만 넘긴다(2026-12-03 시범).
$promptSnap = $record + '.prompt.md'
$pointer = "파견문은 $promptSnap 파일이다. 그 파일을 처음부터 끝까지 읽고 그대로 따른다. 이 메시지에는 다른 지시가 없다."
$orcaArgs += @('--prompt', $pointer, '--json')
if ($DryRun) {
    Write-Output "sub-launch: 검사 통과 (DryRun — 띄우지 않고 기록하지 않음)"
    Write-Output "  트리 $wt / 브랜치 $br / 시작 HEAD $startHead / 에이전트 $Agent / 모델 $Model / 노력 $(if ($Effort) { $Effort } else { '(기본)' }) / 커밋 $commit / 허용 $(if ($allowList.Count) { $allowList -join ',' } else { '없음' })"
    exit 0
}

# 트리별 파견을 원자적으로 예약한다(CreateNew). 이미 있으면 다른 파견이 열려 있다.
$recDir = Split-Path -Parent $record
if (-not (Test-Path -LiteralPath $recDir)) { New-Item -ItemType Directory -Path $recDir -Force | Out-Null }
$sha256 = [System.Security.Cryptography.SHA256]::Create()
$promptHash = -join ($sha256.ComputeHash($utf8.GetBytes($prompt)) | ForEach-Object { $_.ToString('x2') })
$rec = [ordered]@{
    worktree = $g; branch = $br; sha = $sha; startHead = $startHead; commit = $commit; allow = $allowList
    agent = $Agent; model = $Model; effort = $Effort; approval = $approval
    promptSha256 = $promptHash; prompt = $prompt; startedAt = (Get-Date).ToString('o')
}
# 기록은 한 번만 완성된 내용으로 쓰고 다시 쓰지 않는다(guard.ps1 이 쓰는 중이나 빈 기록을 보면 막는다). orca 결과는 옆 파일에 둔다.
$launchFile = $record + '.launch.txt'
try {
    $fs = [System.IO.File]::Open($record, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
}
catch [System.IO.IOException] { Exit-Refuse "이 트리에 열린 파견이 있다(한 트리에 세션 하나). 끝났으면 -Close -Ended 로 닫는다: $record" }
$wrote = $false
try { $bytes = $utf8.GetBytes(($rec | ConvertTo-Json -Depth 5)); $fs.Write($bytes, 0, $bytes.Length); $fs.Flush(); $wrote = $true }
catch { [Console]::Error.WriteLine("sub-launch: 파견 기록을 쓰지 못했다: $($_.Exception.Message)") }
finally { $fs.Dispose() }
if (-not $wrote) { Remove-Item -LiteralPath $record; Exit-Refuse "파견 기록을 쓰지 못해 이 실행이 만든 예약을 지웠다: $record" }
[System.IO.File]::WriteAllText($promptSnap, $prompt, $utf8)

$res = $null
try { $res = Invoke-Native 'orca' $orcaArgs }
catch { $res = @{ Code = -1; Out = "orca 를 실행하지 못했다: $($_.Exception.Message)" } }
[System.IO.File]::WriteAllText($launchFile, ("exit $($res.Code)`n" + $res.Out), $utf8)
if ($res.Code -eq 0 -and $Agent -eq 'antigravity') {
    # Antigravity 를 권한 확인 없이(--dangerously-skip-permissions) 돌리지 않는다(SUBAGENTS.md §7-6). 그 모드면 MCP 호출도 승인 창 없이 돈다.
    # Orca 설정(에이전트 권한 기본값·예외)에 따라 붙는다. 띄운 직후 터미널의 실행 줄을 읽어 확인하고, 붙어 있으면 바로 닫는다.
    $handle = $null
    try { $handle = ($res.Out | ConvertFrom-Json).result.outcome.handle } catch { $handle = $null }
    # 실행 전에 권한 모드를 강제할 방법은 Orca CLI 에 없다(orca agent launch 에 권한 인자 없음). 그 모드에서도 guard.ps1 의 PreToolUse 거부는
    # 적용됐다(2026-12-03 시범 1: write_file 거부) — 이 검사는 그 위에 겹친 것이다. 확정하지 못하면 닫고, 닫은 결과를 기록 옆에 남긴다.
    function Stop-Launched([string]$why) {
        $c = if ($handle) { Invoke-Native 'orca' @('terminal', 'close', '--terminal', $handle) } else { @{ Code = -1; Out = '핸들 없음' } }
        $state = if ($c.Code -eq 0) { '터미널을 닫았다' } else { "터미널을 닫지 못했다(exit $($c.Code)): $($c.Out) — Orca 에서 직접 닫는다" }
        [System.IO.File]::AppendAllText($launchFile, "`nsub-launch 권한 검사 실패: $why / $state`n", $utf8)
        [Console]::Error.WriteLine("sub-launch: $why. $state. 세션이 없는 것을 확인한 뒤 -Close -Ended 로 파견을 닫는다 (docs/RULES/BRANCHING.md §9-4 6).")
        exit 14
    }
    if ([string]::IsNullOrEmpty($handle)) { Stop-Launched "터미널 핸들을 읽지 못해 Antigravity 의 권한 모드를 확인할 수 없다: $($res.Out)" }
    # 실행 줄(agy ... --model ...)이 화면에 나올 때까지 읽는다. 읽기가 실패하면 확정하지 못한 것으로 본다.
    $flat = ''
    for ($t = 0; $t -lt 20; $t++) {
        Start-Sleep -Seconds 1
        $r = Invoke-Native 'orca' @('terminal', 'read', '--terminal', $handle, '--screen')
        if ($r.Code -ne 0) { Stop-Launched "터미널 화면을 읽지 못했다(exit $($r.Code)): $($r.Out)" }
        $flat = ($r.Out -replace '\s', '')
        if ($flat -match '(?i)agy.{0,400}--model') { break }
    }
    if ($flat -notmatch '(?i)agy.{0,400}--model') { Stop-Launched '20초 안에 Antigravity 실행 줄(agy ... --model)을 읽지 못해 권한 모드를 확인할 수 없다' }
    if ($flat -match '(?i)dangerously-?skip-?permissions') { Stop-Launched 'Orca 가 Antigravity 를 --dangerously-skip-permissions 로 띄웠다. Orca 설정(Settings > Agents)의 Antigravity 권한을 full-access 가 아닌 값으로 바꾼다' }
}
if ($res.Code -ne 0) {
    # 세션이 일부 떴을 수 있으므로 기록(허용 경로·커밋 금지·한 트리 한 세션)을 그대로 둔다.
    [Console]::Error.WriteLine("sub-launch: orca agent launch 실패 (exit $($res.Code)). 파견 기록은 남겨 두었다 — Orca 에서 이 트리에 세션이 없는 것을 확인한 뒤 -Close -Ended 로 닫는다.`n$($res.Out)")
    exit 13
}
Write-Output "sub-launch: 띄움 — 트리 $wt / 브랜치 $br / 시작 HEAD $startHead / $Agent $Model / 기록 $record"
Write-Output $res.Out
exit 0
