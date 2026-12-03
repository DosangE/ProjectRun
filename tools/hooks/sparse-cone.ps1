<#
  서브 트리 공용 값 — guard.ps1 · orca-setup.ps1 · tools/sub-launch.ps1 이 dot-source 한다.
  목록을 고칠 때는 이 파일만 고친다 (docs/RULES/BRANCHING.md §9-4 1, 단일 원본).

    $script:sparseSet       : 비-Unity sparse 트리의 cone 목록. 순서는 보지 않고 집합이 정확히 같아야 한다.
    $script:sparseRootFiles : cone 밖이지만 서브 트리에서 고쳐도 되는 루트 문서.
    $script:unityDirs       : 서브 트리에 있으면 안 되는 폴더.
    Get-SubPathAllowed      : 트리 루트 기준 상대 경로가 서브 트리에서 고쳐도 되는 경로인가.
    Get-DispatchRecordPath  : 그 트리의 파견 기록 파일 경로 (tools/sub-launch.ps1 이 쓰고, guard.ps1 이 커밋 때 읽는다).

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

# 파견 기록을 읽는다. 없으면 $null, 읽지 못하면 던진다.
function Read-DispatchRecord([string]$treeRoot) {
    $rec = Get-DispatchRecordPath $treeRoot
    if (-not (Test-Path -LiteralPath $rec -PathType Leaf)) { return $null }
    $text = [System.IO.File]::ReadAllText($rec, [System.Text.Encoding]::UTF8)   # 쓰는 중이면 공유 위반으로 던진다
    if ([string]::IsNullOrWhiteSpace($text)) { throw "파견 기록이 비어 있다(쓰는 중이거나 깨짐): $rec" }
    $obj = $text | ConvertFrom-Json
    if ($null -eq $obj -or [string]::IsNullOrEmpty([string]$obj.branch) -or [string]::IsNullOrEmpty([string]$obj.commit)) { throw "파견 기록에 branch·commit 이 없다: $rec" }
    return $obj
}

function Get-DispatchRecordPath([string]$treeRoot) {
    $norm = [System.IO.Path]::GetFullPath($treeRoot).TrimEnd([char]92, [char]47).Replace([char]92, [char]47).ToLowerInvariant()
    $sha = [System.Security.Cryptography.SHA1]::Create()
    $hash = -join ($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($norm)) | ForEach-Object { $_.ToString('x2') })
    return (Join-Path $env:LOCALAPPDATA ('protoharness\sub-dispatch\' + $hash + '.json'))
}
