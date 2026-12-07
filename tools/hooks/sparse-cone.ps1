<#
  서브 트리 공용 값 — guard.ps1 · orca-setup.ps1 · tools/sub-launch.ps1 · tools/agent-relay.ps1 · tools/agy-run.ps1 이 dot-source 한다.
  목록을 고칠 때는 이 파일만 고친다 (docs/RULES/BRANCHING.md §9-4 1, 단일 원본).

    $script:sparseSet       : 비-Unity sparse 트리의 cone 목록. 순서는 보지 않고 집합이 정확히 같아야 한다.
    $script:sparseRootFiles : cone 밖이지만 서브 트리에서 고쳐도 되는 루트 문서.
    $script:unityDirs       : 서브 트리에 있으면 안 되는 폴더.
    Get-SubPathAllowed      : 트리 루트 기준 상대 경로가 서브 트리에서 고쳐도 되는 경로인가.
    Get-DispatchRecordPath  : 그 트리의 파견 기록 파일 경로 (tools/sub-launch.ps1 이 쓰고, guard.ps1 이 편집·커밋 때 읽는다.
                              agent-relay·agy-run 은 그 폴더에 열린 기록이 있는지만 본다).
    Test-DispatchAllowEntry : 파견문 허용 경로 한 항목이 허용 목록 안인가 (작성기와 기록 검증이 함께 쓴다).
    Get-DispatchRecordProblem : 파견 기록 객체의 형식 문제 목록(빈 배열이면 정상). 훅과 sub-launch 요약이 함께 쓰는 단일 원본.
    Read-DispatchRecord     : 기록을 읽고 형식을 검증한다. 없으면 $null, 읽지 못하거나 형식이 틀리면 던진다(guard 는 막는다).

  주의: UTF-8 with BOM 으로 저장한다 (Windows PowerShell 5.1 은 BOM 이 없으면 cp949 로 읽는다).
#>

$script:sparseSet       = @('.agents', '.claude', '.codex', 'docs', 'tools')
$script:sparseRootFiles = @('CLAUDE.md', 'AGENTS.md', 'README.md')
$script:unityDirs       = @('Assets', 'Packages', 'ProjectSettings', 'art-src')
# git 의 대상 저장소·작업 트리·설정을 바꾸는 환경 변수. 있으면 어느 트리를 바꾸는지 판정할 수 없다 (GIT_ASKPASS 처럼 대상과 무관한 것은 뺀다).
$script:gitRedirectVars = @('GIT_DIR', 'GIT_WORK_TREE', 'GIT_INDEX_FILE', 'GIT_COMMON_DIR', 'GIT_OBJECT_DIRECTORY', 'GIT_ALTERNATE_OBJECT_DIRECTORIES',
                            'GIT_NAMESPACE', 'GIT_CONFIG', 'GIT_CONFIG_GLOBAL', 'GIT_CONFIG_SYSTEM', 'GIT_CONFIG_COUNT', 'GIT_CONFIG_PARAMETERS')
function Get-GitRedirectVar() {
    foreach ($n in $script:gitRedirectVars) { if (-not [string]::IsNullOrEmpty([Environment]::GetEnvironmentVariable($n))) { return $n } }
    return $null
}

# cone 안이지만 서브 트리에서 고치지 않는 파일 — Assets/ 를 읽는 도구라 수정·실행이 메인 전용이다 (docs/RULES/BRANCHING.md §9-4 1).
$script:subMainOnlyFiles = @('tools/select-tests.ps1', 'tools/reindex.ps1', 'tools/test-runs.ps1')

function Get-SubPathAllowed([string]$rel) {
    $p = $rel.Replace([char]92, [char]47).TrimStart([char]47)
    if ($p -eq '' -or $p -match '(^|/)\.\.(/|$)') { return $false }
    foreach ($f in $script:subMainOnlyFiles) { if ([string]::Equals($p, $f, [System.StringComparison]::OrdinalIgnoreCase)) { return $false } }
    foreach ($f in $script:sparseRootFiles) { if ([string]::Equals($p, $f, [System.StringComparison]::OrdinalIgnoreCase)) { return $true } }
    $first = ($p -split '/')[0]
    if ($p -notmatch '/') { return $false }
    foreach ($d in $script:sparseSet) { if ([string]::Equals($first, $d, [System.StringComparison]::Ordinal)) { return $true } }
    return $false
}

# 파견 기록의 허용 경로(allow) 안인가. 끝이 / 이거나 cone 폴더 이름 그대로면 그 아래 전부, 아니면 그 파일 하나.
function Test-DispatchAllow([string]$rel, $allow) {
    $p = $rel.Replace([char]92, [char]47).TrimStart([char]47)
    $ic = [System.StringComparison]::OrdinalIgnoreCase
    foreach ($a in @($allow)) {
        $a = ([string]$a).Replace([char]92, [char]47).TrimStart([char]47)
        if ($a -eq '') { continue }
        if ($a.EndsWith('/') -or $script:sparseSet -ccontains $a) {
            $pre = $a.TrimEnd('/') + '/'
            if ($p.StartsWith($pre, $ic)) { return $true }
        }
        elseif ([string]::Equals($p, $a, $ic)) { return $true }
    }
    return $false
}

# 파견문의 허용 경로 한 항목이 서브 트리 허용 목록 안인가 (sub-launch.ps1 파견문 검사와 Get-DispatchRecordProblem 이 함께 쓴다).
# 폴더로 적은 것(끝이 / 이거나 cone 폴더 이름 그대로)은 그 아래 파일 하나로 바꿔 본다.
function Test-DispatchAllowEntry([string]$a) {
    $probe = if ($a.EndsWith('/') -or $script:sparseSet -ccontains $a) { $a.TrimEnd('/') + '/x' } else { $a }
    return [bool](Get-SubPathAllowed $probe)
}

# 서브 트리의 파일 판정을 문자열만으로 할 수 없는 경로: 존재하는 상위 폴더 중 재분석 지점(junction·심볼릭 링크)이 있는 경로.
# 8.3 짧은 이름은 따로 보지 않는다 — Windows PowerShell 5.1(.NET Framework)의 GetFullPath 가 디스크에 있는 짧은 이름을 긴 이름으로
# 펼치고(2026-12-03 실측: PROGRA~1 → Program Files, PROTOH~1 → ProtoHarness), 디스크에 없는 이름은 다른 것의 별칭일 수 없다.
# $trustedRoot 의 상위 폴더(그 경로 자신 포함)는 검사하지 않는다 — 사용자 프로필 폴더 등이 재분석 지점이어도 트리 자체는 그 아래에 있다.
# 판정할 수 없으면 사유를 돌려준다(막는다).
function Get-AliasPathReason([string]$full, [string]$trustedRoot) {
    $ic = [System.StringComparison]::OrdinalIgnoreCase
    $trusted = if ([string]::IsNullOrEmpty($trustedRoot)) { '' } else { [System.IO.Path]::GetFullPath($trustedRoot).TrimEnd([char]92, [char]47) + [char]92 }
    $cur = $full
    while (-not [string]::IsNullOrEmpty($cur)) {
        if ($trusted -ne '' -and $trusted.StartsWith($cur.TrimEnd([char]92, [char]47) + [char]92, $ic)) { break }
        if (Test-Path -LiteralPath $cur) {
            try { $item = Get-Item -LiteralPath $cur -Force -ErrorAction Stop } catch { return "경로를 읽지 못했다($cur): $($_.Exception.Message)" }
            if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { return "재분석 지점(junction·링크)을 지난다($cur)" }
        }
        $parent = [System.IO.Path]::GetDirectoryName($cur)
        if ($parent -eq $cur) { break }
        $cur = $parent
    }
    return $null
}

# 파견 기록(ConvertFrom-Json 결과)의 형식 문제를 필드 이름 배열로 돌려준다. 빈 배열이면 정상.
# 작성기(tools/sub-launch.ps1 의 $rec)가 쓰는 형식만 정상으로 본다 — 손으로 망가뜨린 기록이 정상 요약·권한 범위로 쓰이지 않게 (Codex 리뷰 2026-12-07 2·3차).
#   worktree·branch·startHead·sha·commit : 문자열(배열 거부 — [string] 캐스트는 1원소 배열을 그 원소로 바꾼다)
#   startHead·sha : 40자리 소문자 16진수 / commit : '허용'|'금지'
#   allow : 문자열 배열, 원소는 비어 있지 않고 쉼표(, ，)·줄바꿈이 없다(작성기가 쉼표로 나누므로). commit 이 허용이면 1개 이상.
function Get-DispatchRecordProblem($r) {
    if ($r -isnot [System.Management.Automation.PSCustomObject]) { return ,@('(객체 아님)') }
    $bad = @()
    $s = @{}
    foreach ($k in @('worktree', 'branch', 'startHead', 'sha', 'commit')) {
        $p = $r.PSObject.Properties[$k]
        if ($null -eq $p -or $p.Value -isnot [string]) { $bad += $k; $s[$k] = $null } else { $s[$k] = $p.Value }
    }
    foreach ($k in @('worktree', 'branch')) { if ($null -ne $s[$k] -and [string]::IsNullOrWhiteSpace($s[$k])) { $bad += $k } }
    # \A…\z — .NET 정규식의 $ 는 끝 LF 앞에도 맞아 "<sha>`n" 이 통과한다 (Codex 리뷰 2026-12-07 Phase 3).
    foreach ($k in @('startHead', 'sha')) { if ($null -ne $s[$k] -and $s[$k] -cnotmatch '\A[0-9a-f]{40}\z') { $bad += $k } }
    if ($null -ne $s['commit'] -and $s['commit'] -cne '허용' -and $s['commit'] -cne '금지') { $bad += 'commit' }
    # 직접 대입한다 — `$x = if (...) { $r.allow }` 는 파이프라인이 배열을 펼쳐 1개짜리는 문자열, 0개는 $null 이 된다.
    $al = $null
    $ap = $r.PSObject.Properties['allow']
    if ($null -ne $ap) { $al = $ap.Value }
    if ($al -isnot [array]) { $bad += 'allow' }
    else {
        # 작성기가 받을 수 있는 경로만 — Test-DispatchAllowEntry 는 sub-launch.ps1 파견문 검사와 같은 판정이다.
        $elemBad = @($al | Where-Object { $_ -isnot [string] -or [string]::IsNullOrWhiteSpace($_) -or $_ -match '[,，\r\n]' -or -not (Test-DispatchAllowEntry $_) }).Count -gt 0
        if ($elemBad -or ($s['commit'] -ceq '허용' -and $al.Count -eq 0)) { $bad += 'allow' }
    }
    return ,@($bad | Select-Object -Unique)
}

# 파견 기록을 읽고 형식을 검증한다. 없으면 $null, 읽지 못하거나 형식이 틀리면 던진다.
function Read-DispatchRecord([string]$treeRoot) {
    $rec = Get-DispatchRecordPath $treeRoot
    # 아무것도 없을 때만 미파견이다. 그 자리에 폴더 등 파일이 아닌 것이 있으면 파견 제한을 판정할 수 없으므로 던진다 (Codex 리뷰 2026-12-07 Phase 3).
    if (-not (Test-Path -LiteralPath $rec)) { return $null }
    if (-not (Test-Path -LiteralPath $rec -PathType Leaf)) { throw "파견 기록 자리에 파일이 아닌 것이 있다: $rec" }
    $text = [System.IO.File]::ReadAllText($rec, [System.Text.Encoding]::UTF8)   # 쓰는 중이면 공유 위반으로 던진다
    if ([string]::IsNullOrWhiteSpace($text)) { throw "파견 기록이 비어 있다(쓰는 중이거나 깨짐): $rec" }
    $obj = $text | ConvertFrom-Json
    $bad = Get-DispatchRecordProblem $obj
    if ($bad.Count) { throw "파견 기록의 필드가 없거나 형식이 틀렸다($($bad -join ', ')): $rec" }
    return $obj
}

function Get-DispatchRecordPath([string]$treeRoot) {
    $norm = [System.IO.Path]::GetFullPath($treeRoot).TrimEnd([char]92, [char]47).Replace([char]92, [char]47).ToLowerInvariant()
    $sha = [System.Security.Cryptography.SHA1]::Create()
    $hash = -join ($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($norm)) | ForEach-Object { $_.ToString('x2') })
    return (Join-Path $env:LOCALAPPDATA ('protoharness\sub-dispatch\' + $hash + '.json'))
}
