<#
  Orca 설정 스크립트 — Orca 가 이 저장소에 새 워크트리를 만든 직후, 그 트리를 비-Unity sparse 트리로 바꾼다.
  (docs/RULES/BRANCHING.md §9-4 7, CLAUDE.md §0 Git 의 예외는 이 스크립트 하나다.)

  Orca 앱 설정(사용자): 이 저장소의 설정 스크립트 =
      powershell -NoProfile -ExecutionPolicy Bypass -File tools/hooks/orca-setup.ps1
  에이전트는 설정이 끝난 뒤 시작한다. 이 스크립트가 0 이 아닌 코드로 끝나면 그 트리는 쓰지 않는다.
  설정 스크립트가 어느 폴더·셸에서 도는지는 확인 못 했다 — -Worktree 를 주지 않으면 현재 폴더를 본다.

  이미 sparse 면 확인만 한다 (Orca 프리셋 경로): 브랜치·HEAD=dev, worktree 범위 sparse·cone 설정, 목록 원소 단위 일치,
  루트 폴더가 목록뿐, 차단 정책 파일 5개가 정상 인덱스·HEAD 와 같음, status(무시 포함) 빔 → exit 0, 아니면 exit 2.
  전체 체크아웃이면 바꾸기 전에 모두 확인한다 (하나라도 어긋나면 아무것도 바꾸지 않고 exit 2):
    - git 대상을 바꾸는 환경 변수(sparse-cone.ps1 의 gitRedirectVars) 없음
    - 대상이 이 저장소에 등록된 linked 워크트리의 루트 (메인 아님)
    - 브랜치가 main·dev·detached 가 아님
    - 트리 관리 폴더(.git/worktrees/<이름>)가 10분 안에 만들어짐 — 방금 만든 트리. 다른 최근의 깨끗한 HEAD=dev 트리와는 구별하지 못한다(Orca 가 생성 요청 값을 설정 스크립트에 넘기는지 확인 못 함)
    - -Worktree 가 트리 루트 그 자체 (하위 폴더를 받으면 거부)
    - HEAD 가 지금의 dev 와 같음
    - 미추적·무시 파일·변경 없음 (git status --porcelain --ignored -uall 이 빔)
  바꾼 뒤 확인한다 (어긋나면 exit 3 — 트리를 그 상태로 두고 보고한다. 지우는 것은 §9-4 4 "지울 때"):
    - sparse 목록이 sparse-cone.ps1 의 목록과 같음, Unity 폴더 없음, git status 가 빔

  주의: UTF-8 with BOM 으로 저장한다. 안의 git sparse-checkout 은 guard.ps1 이 보지 못한다 — 그래서 위 확인을 스크립트가 직접 한다.
#>
param([string]$Worktree = '')
$MaxAgeMinutes = 10   # 고정값. 인자로 늘리지 않는다

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
. (Join-Path $PSScriptRoot 'sparse-cone.ps1')

function Exit-Refuse([string]$msg) { [Console]::Error.WriteLine("orca-setup: 거부(아무것도 바꾸지 않음) — $msg"); exit 2 }
function Exit-Broken([string]$msg) { [Console]::Error.WriteLine("orca-setup: 실패(트리가 바뀐 채 멈춤, 이 트리는 쓰지 않는다) — $msg"); exit 3 }
# Windows PowerShell 5.1 은 Stop 에서 네이티브 stderr 줄을 예외로 던지므로 이 함수 안에서만 Continue 로 둔다.
function Invoke-Git([string[]]$a) {
    $ErrorActionPreference = 'Continue'
    $out = & git @a 2>&1
    return @{ Code = $LASTEXITCODE; Out = (@($out | ForEach-Object { "$_" }) -join "`n") }
}

$gv = Get-GitRedirectVar
if ($gv) { Exit-Refuse "git 대상을 바꾸는 환경 변수 $gv 가 있다." }
$dir = if ([string]::IsNullOrWhiteSpace($Worktree)) { (Get-Location).Path } else { $Worktree }
$top = Invoke-Git @('-C', $dir.Replace('\', '/'), 'rev-parse', '--show-toplevel')
if ($top.Code -ne 0) { Exit-Refuse "git 작업 트리가 아니다: $dir ($($top.Out))" }
$wt = [System.IO.Path]::GetFullPath($top.Out.Trim()).TrimEnd([char]92, [char]47)
$g = $wt.Replace('\', '/')
$ic = [System.StringComparison]::OrdinalIgnoreCase
if (-not [string]::Equals([System.IO.Path]::GetFullPath($dir).TrimEnd([char]92, [char]47), $wt, $ic)) { Exit-Refuse "트리 루트가 아닌 폴더를 받았다: $dir (루트 $wt)" }

# 이 스크립트가 들어 있는 저장소와 같은 저장소인가 (스크립트는 대상 트리의 tools/hooks 에서 돈다).
$myCommon = Invoke-Git @('-C', $PSScriptRoot.Replace('\', '/'), 'rev-parse', '--path-format=absolute', '--git-common-dir')
$tgCommon = Invoke-Git @('-C', $g, 'rev-parse', '--path-format=absolute', '--git-common-dir')
if ($myCommon.Code -ne 0 -or $tgCommon.Code -ne 0 -or -not [string]::Equals([System.IO.Path]::GetFullPath($myCommon.Out.Trim()), [System.IO.Path]::GetFullPath($tgCommon.Out.Trim()), $ic)) {
    Exit-Refuse "이 저장소의 워크트리가 아니다: $wt"
}
$list = Invoke-Git @('-C', $g, 'worktree', 'list', '--porcelain')
$roots = @($list.Out -split "`n" | Where-Object { $_ -like 'worktree *' } | ForEach-Object { [System.IO.Path]::GetFullPath($_.Substring(9)).TrimEnd([char]92, [char]47) })
if ($list.Code -ne 0 -or $roots.Count -eq 0) { Exit-Refuse "워크트리 목록을 읽지 못했다: $($list.Out)" }
if ([string]::Equals($wt, $roots[0], $ic)) { Exit-Refuse "메인 트리는 바꾸지 않는다: $wt" }
if (-not (@($roots | Select-Object -Skip 1) | Where-Object { [string]::Equals($_, $wt, $ic) })) { Exit-Refuse "등록된 linked 워크트리의 루트가 아니다: $wt" }

# --- sparse 상태 판정 (확인 경로와 바꾼 뒤 확인이 같이 쓴다, Codex 리뷰 2026-12-03) ---
# 통과하려면: 공용 config 에 extensions.worktreeConfig=true 이고 sparse 켜기 값이 없음, 이 트리의 worktree config 에
# core.sparseCheckout·core.sparseCheckoutCone 이 참, sparse 목록이 승인 목록과 원소 단위로 같음, 루트의 폴더가 승인 목록뿐,
# 차단 정책 파일이 인덱스에 정상(skip-worktree 아님)으로 있고 디스크 내용이 HEAD 와 같음(CRLF→LF), status(무시 포함)가 빔.
$policyFiles = @('.claude/settings.json', 'tools/hooks/guard.ps1', 'tools/hooks/sparse-cone.ps1', '.codex/hooks.json', '.agents/hooks.json')
function Get-BoolConfig([string[]]$scope, [string]$key) {
    $r = Invoke-Git (@('-C', $g, 'config') + $scope + @('--type=bool', '--get', $key))
    if ($r.Code -eq 1 -and $r.Out.Trim() -eq '') { return $null }   # 값 없음
    if ($r.Code -ne 0) { throw "git config $($scope -join ' ') --get $key 실패(exit $($r.Code)): $($r.Out)" }
    return ($r.Out.Trim() -eq 'true')
}
function Get-SparseStateReason {
    $common = (Invoke-Git @('-C', $g, 'rev-parse', '--path-format=absolute', '--git-common-dir')).Out.Trim()
    $commonCfg = @('--file', (Join-Path $common 'config'))
    if ((Get-BoolConfig $commonCfg 'extensions.worktreeConfig') -ne $true) { return '공용 config 에 extensions.worktreeConfig=true 가 없다(sparse 설정이 이 트리에 묶이지 않는다)' }
    if ((Get-BoolConfig $commonCfg 'core.sparseCheckout') -eq $true) { return '공용 config 에 core.sparseCheckout 이 켜져 있다(메인 트리에도 걸린다)' }
    if ((Get-BoolConfig @('--worktree') 'core.sparseCheckout') -ne $true) { return '이 트리의 worktree config 에 core.sparseCheckout=true 가 없다' }
    if ((Get-BoolConfig @('--worktree') 'core.sparseCheckoutCone') -ne $true) { return 'cone 모드가 아니다' }
    $sl = Invoke-Git @('-C', $g, 'sparse-checkout', 'list')
    if ($sl.Code -ne 0) { return "sparse 목록을 읽지 못했다: $($sl.Out)" }
    $got = [string[]]@($sl.Out -split "`n" | ForEach-Object { $_.TrimEnd("`r") } | Where-Object { $_ -ne '' }); [Array]::Sort($got, [System.StringComparer]::Ordinal)
    $want = [string[]]@($script:sparseSet); [Array]::Sort($want, [System.StringComparer]::Ordinal)
    $same = ($got.Count -eq $want.Count)
    for ($i = 0; $same -and $i -lt $want.Count; $i++) { if (-not [string]::Equals($got[$i], $want[$i], [System.StringComparison]::Ordinal)) { $same = $false } }
    if (-not $same) { return "sparse 목록이 승인 목록과 다르다: [$($got -join '] [')] (승인 [$($want -join '] [')])" }
    foreach ($d in (Get-ChildItem -LiteralPath $wt -Directory -Force | ForEach-Object { $_.Name })) {
        if ($d -ne '.git' -and -not ($want -ccontains $d)) { return "루트에 승인 목록 밖 폴더가 있다: $d" }
    }
    foreach ($f in $policyFiles) {
        $lv = Invoke-Git @('-C', $g, 'ls-files', '-v', '--', $f)
        if ($lv.Code -ne 0 -or -not $lv.Out.StartsWith('H ')) { return "차단 정책 파일이 인덱스에 정상 상태가 아니다(skip-worktree·충돌·없음): $f ($($lv.Out.Trim()))" }
        $disk = Join-Path $wt $f
        if (-not (Test-Path -LiteralPath $disk -PathType Leaf)) { return "차단 정책 파일이 없다: $f" }
        $head = Invoke-Git @('-C', $g, 'show', "HEAD:$f")
        if ($head.Code -ne 0) { return "HEAD 의 $f 를 읽지 못했다: $($head.Out)" }
        $a = [System.IO.File]::ReadAllText($disk, (New-Object System.Text.UTF8Encoding($false))).Replace("`r`n", "`n").TrimStart([char]0xFEFF).TrimEnd("`n")
        $b = $head.Out.Replace("`r`n", "`n").TrimStart([char]0xFEFF).TrimEnd("`n")
        if (-not [string]::Equals($a, $b, [System.StringComparison]::Ordinal)) { return "차단 정책 파일이 HEAD 와 다르다: $f" }
    }
    $st = Invoke-Git @('-C', $g, 'status', '--porcelain=v1', '--ignored', '-uall')
    if ($st.Code -ne 0 -or $st.Out.Trim() -ne '') { return "변경·미추적·무시 파일이 있다: $($st.Out.Trim())" }
    return $null
}

# --- 확인만 하는 경로: Orca 프리셋 "ProtoHarness 비-Unity (§9-4)" 로 처음부터 sparse 로 만든 트리 ---
# Orca 는 프리셋으로 worktree add --no-checkout → sparse-checkout init --cone → set → checkout 을 한다(2026-12-03 확인).
# 바꾸지 않으므로 나이는 보지 않는다. 브랜치·HEAD=dev 와 위 판정을 모두 통과해야 exit 0 — Orca 가 에이전트를 시작한다.
# 하나라도 어긋나면 exit 2 — Orca 는 에이전트를 시작하지 않는다(wait-for-setup).
$sparseOn = $null
try { $sparseOn = Get-BoolConfig @() 'core.sparseCheckout' } catch { Exit-Refuse $_.Exception.Message }
if ($sparseOn -eq $true) {
    $br0 = (Invoke-Git @('-C', $g, 'branch', '--show-current')).Out.Trim()
    if ($br0 -eq '' -or $br0 -eq 'main' -or $br0 -eq 'dev') { Exit-Refuse "브랜치가 '$br0' 다. 기능 브랜치의 트리만 쓴다." }
    $h0 = (Invoke-Git @('-C', $g, 'rev-parse', 'HEAD')).Out.Trim()
    $d0 = Invoke-Git @('-C', $g, 'rev-parse', 'dev')
    if ($d0.Code -ne 0 -or $h0 -ne $d0.Out.Trim()) { Exit-Refuse "HEAD($h0)가 지금의 dev($($d0.Out.Trim()))와 다르다. 방금 dev 에서 만든 트리만 확인한다." }
    $why = $null
    try { $why = Get-SparseStateReason } catch { Exit-Refuse "sparse 상태를 판정하지 못했다: $($_.Exception.Message)" }
    if ($why) { Exit-Refuse "sparse 트리 확인 실패 — $why : $wt" }
    Write-Output "orca-setup: 이미 승인 목록의 sparse 트리다 — 확인만 했다(바꾸지 않음): $wt (브랜치 $br0, 목록 $($script:sparseSet -join ','))"
    exit 0
}
# 방금 만든 트리인가: 그 트리의 관리 폴더(.git/worktrees/<이름>)가 만들어진 지 MaxAgeMinutes 분 안이어야 한다.
# HEAD==dev 와 깨끗함만으로는 오래된 깨끗한 트리를 구별하지 못한다 (Codex 구현 리뷰 2026-12-02).
$gd = Invoke-Git @('-C', $g, 'rev-parse', '--path-format=absolute', '--git-dir')
if ($gd.Code -ne 0) { Exit-Refuse "트리의 git 폴더를 읽지 못했다: $($gd.Out)" }
$age = ((Get-Date) - (Get-Item -LiteralPath $gd.Out.Trim() -Force).CreationTime).TotalMinutes
if ($age -gt $MaxAgeMinutes) { Exit-Refuse ("방금 만든 트리가 아니다(관리 폴더가 {0:N0}분 전에 만들어졌다, 한도 {1}분): {2}" -f $age, $MaxAgeMinutes, $wt) }
$br = (Invoke-Git @('-C', $g, 'branch', '--show-current')).Out.Trim()
if ($br -eq '' -or $br -eq 'main' -or $br -eq 'dev') { Exit-Refuse "브랜치가 '$br' 다. 기능 브랜치에서만 바꾼다." }
$head = (Invoke-Git @('-C', $g, 'rev-parse', 'HEAD')).Out.Trim()
$dev  = Invoke-Git @('-C', $g, 'rev-parse', 'dev')
if ($dev.Code -ne 0 -or $head -ne $dev.Out.Trim()) { Exit-Refuse "HEAD($head)가 지금의 dev($($dev.Out.Trim()))와 다르다. 방금 dev 에서 만든 트리만 바꾼다." }
$st = Invoke-Git @('-C', $g, 'status', '--porcelain=v1', '--ignored', '-uall')
if ($st.Code -ne 0 -or $st.Out.Trim() -ne '') { Exit-Refuse "변경·미추적·무시 파일이 있다: $($st.Out.Trim())" }

# --- 바꾸기 (여기부터 실패하면 exit 3, 어느 단계까지 했는지 적는다) ---
$step = 'init --cone'
try {
    $r = Invoke-Git @('-C', $g, 'sparse-checkout', 'init', '--cone')
    if ($r.Code -ne 0) { Exit-Broken "sparse-checkout init --cone 실패: $($r.Out)" }
    $step = 'set'
    $r = Invoke-Git (@('-C', $g, 'sparse-checkout', 'set') + $script:sparseSet)
    if ($r.Code -ne 0) { Exit-Broken "sparse-checkout set 실패(init 은 끝남): $($r.Out)" }
    $step = '바꾼 뒤 확인'
    $why = Get-SparseStateReason
    if ($why) { Exit-Broken "바꾼 뒤 확인 실패 — $why" }
}
catch { Exit-Broken "sparse-checkout $step 단계에서 예외: $($_.Exception.Message)" }

Write-Output "orca-setup: sparse 트리로 바꿨다 — $wt (브랜치 $br, 목록 $($script:sparseSet -join ','))"
exit 0
