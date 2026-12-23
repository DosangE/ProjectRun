<#
  병합 전 리뷰 규모 판정기 — ProtoHarness

  실행:  powershell -NoProfile -ExecutionPolicy Bypass -File tools/review-tier.ps1 -Impl claude
         powershell -NoProfile -ExecutionPolicy Bypass -File tools/review-tier.ps1 -Impl claude,antigravity -Range 75b998d^1...75b998d^2

  -Range(기본 dev...HEAD)의 커밋한 변경만 보고 Tier, 필요한 검토자, 실행 명령을 출력한다. 읽기만 한다.
  규칙의 원본은 docs/RULES/CROSS-REVIEW.md §7-5 "리뷰 규모"·§7-6 교차 검토 표다. 표를 고치면 이 파일도 고친다.

  기계가 가리지 못하는 것(공개 시그니처, 기존 테스트의 기대값)은 후보 줄을 보이고 "확인 필요" 로 끝낸다.
  확인하지 않으면 높은 Tier 로 다룬다. 후보가 없다는 것도 텍스트 비교의 결과일 뿐이다.

  종료 코드:  0 판정함 / 3 확인 필요(후보를 사람이나 메인이 읽고 정한다) / 1 오류
  보지 않는 것: §0 금지 파일·.meta 짝, 커밋하지 않은 변경, 시각 작업 여부, Codex 사용량 소진 대체.

  주의: 이 파일은 UTF-8 with BOM 으로 저장한다 (Windows PowerShell 5.1).
#>

param(
    [Parameter(Mandatory = $true)][string[]]$Impl,
    [string]$Range = 'dev...HEAD',
    # Another checkout to read, for testing the script itself.
    [string]$Repo = ''
)

$ErrorActionPreference = 'Stop'
trap { [Console]::Error.WriteLine("review-tier.ps1 오류: $($_.Exception.Message)"); exit 1 }

$root = if ($Repo -ne '') { $Repo } else { Split-Path -Parent $PSScriptRoot }

# powershell -File passes "claude,codex" as one string.
$implNames = @($Impl | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ -ne '' } | Select-Object -Unique)
$families = @('claude', 'codex', 'antigravity')
foreach ($n in $implNames) { if (($families + '사용자') -notcontains $n) { throw "-Impl 에 모르는 이름: '$n' (claude·codex·antigravity·사용자)" } }
if ($implNames.Count -eq 0) { throw '-Impl 이 비었다.' }
if ($Range -notmatch '^(?<a>[^.\s]+(?:\.[^.\s]+)*)\.\.\.(?<b>[^.\s]+(?:\.[^.\s]+)*)$') { throw "-Range 는 <base>...<head> 형식이다: '$Range'" }
$left = $Matches['a']; $right = $Matches['b']

# Same reader as select-tests.ps1 (git writes UTF-8; the console code page would swallow newlines after Korean text).
function Invoke-GitText([string[]]$gitArgs) {
    $info = New-Object System.Diagnostics.ProcessStartInfo 'git'
    $full = @('-C', $root, '-c', 'core.safecrlf=false') + $gitArgs
    $info.Arguments = @($full | ForEach-Object {
        if ($_.Contains('"') -or $_.EndsWith('\')) { throw "git 인수에 쓸 수 없는 문자: $_" }
        '"' + $_ + '"'
    }) -join ' '
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.StandardOutputEncoding = New-Object System.Text.UTF8Encoding $false
    $process = [System.Diagnostics.Process]::Start($info)
    try {
        $text = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "git $($gitArgs -join ' ') 실패 (exit $($process.ExitCode))" }
    } finally { $process.Dispose() }
    return $text
}

$head = (Invoke-GitText @('rev-parse', '--verify', "$right^{commit}")).Trim()
$base = (Invoke-GitText @('merge-base', $left, $right)).Trim()

# Changed files: status, old path, new path, added + deleted lines (renames followed, like git diff --numstat).
$files = New-Object System.Collections.Generic.List[object]
$parts = (Invoke-GitText @('diff', '--name-status', '-M', '-z', $base, $head)) -split "`0"
for ($i = 0; $i -lt $parts.Count -and $parts[$i] -ne ''; ) {
    $status = $parts[$i].Substring(0, 1)
    if ('RC'.Contains($status)) { $old = $parts[$i + 1]; $new = $parts[$i + 2]; $i += 3 }
    else { $old = $parts[$i + 1]; $new = $old; $i += 2 }
    $files.Add([pscustomobject]@{ Status = $status; Old = $old; New = $new; Lines = 0 })
}
$byNew = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::Ordinal)
foreach ($f in $files) { $byNew[$f.New] = $f }
$parts = (Invoke-GitText @('diff', '--numstat', '-M', '-z', $base, $head)) -split "`0"
for ($i = 0; $i -lt $parts.Count -and $parts[$i] -ne ''; ) {
    $cols = $parts[$i] -split "`t"
    if ($cols[2] -eq '') { $path = $parts[$i + 2]; $i += 3 } else { $path = $cols[2]; $i++ }
    if ($cols[0] -ne '-') { $byNew[$path].Lines = [int]$cols[0] + [int]$cols[1] }
}
if ($files.Count -eq 0) { throw "$Range 에 바뀐 파일이 없다." }

# The comma keeps a single match an array: PowerShell 5.1 would unroll it, and .Count of one object is empty.
function Select-Files([string]$pattern, [string]$except = '') {
    return ,@($files | Where-Object {
        $hit = $false
        foreach ($p in @($_.Old, $_.New)) { if ($p -cmatch $pattern -and ($except -eq '' -or $p -cnotmatch $except)) { $hit = $true } }
        $hit
    })
}
function Get-LineSum($list) { $n = 0; foreach ($f in $list) { $n += $f.Lines }; return $n }
function Get-Blob([string]$commit, [string]$path) { return Invoke-GitText @('show', "$commit`:$path") }
function Get-OldText($f) { if ($f.Status -eq 'A') { return '' }; return Get-Blob $base $f.Old }
function Get-NewText($f) { if ($f.Status -eq 'D') { return '' }; return Get-Blob $head $f.New }

# Comments and string contents blanked, so words inside them do not look like code.
function Remove-Noise([string]$text) {
    $pattern = '(?s)/\*.*?\*/|//[^\r\n]*|\$?@\$?"(?:[^"]|"")*"|\$?"(?:\\.|[^"\\\r\n])*"|''(?:\\.|[^''\\\r\n])+'''
    return [regex]::Replace($text, $pattern, { param($m) if ($m.Value.StartsWith('/')) { ' ' } else { '""' } })
}

# Everything another script could call, as text: declarations up to their body or value, and whole interface and enum bodies.
function Get-Api([string]$text) {
    $code = Remove-Noise $text
    $found = New-Object System.Collections.Generic.List[string]
    $member = '(?m)^[ \t]*(?:\[[^\r\n]*\][ \t]*)?(?<d>(?:(?:static|sealed|abstract|partial|readonly|ref|unsafe|new|virtual|override|async|extern|const)\s+)*(?:(?:public|internal|protected)\b|(?:class|struct|interface|enum)\s+\w)(?:\boperator\s*[-+*/%&|^~!=<>]+|[^(){;=]|\((?:[^()]|\([^()]*\))*\))*)'
    foreach ($m in [regex]::Matches($code, $member)) {
        $text1 = [regex]::Replace($m.Groups['d'].Value, '\s+', ' ').Trim()
        # Accessors belong to a property's signature: { get; private set; }
        $after = $code.Substring($m.Index + $m.Length)
        if ($after -match '^\{\s*(?:\[[^\]]*\]\s*)*(?:(?:private|protected|internal|readonly)\s+)*(?:get|set|init)\s*(?:;|\{|=>)') {
            $block = [regex]::Match($after, '^\{(?>[^{}]+|(?<o>\{)|(?<-o>\}))*(?(o)(?!))\}').Value
            if ($block -eq '') { $text1 += ' { ? }' + $after.Length }   # unbalanced: any edit then shows as a change
            else {
                $inner = $block.Substring(1, $block.Length - 2)
                while ($inner -match '\{[^{}]*\}') { $inner = [regex]::Replace($inner, '\{[^{}]*\}', ';') }
                foreach ($n in [regex]::Matches($inner, '(?<![\w.])(?<a>(?:(?:private|protected|internal|readonly)\s+)*(?:get|set|init))\s*(?=;|=>)')) {
                    $text1 += ' {' + [regex]::Replace($n.Groups['a'].Value, '\s+', ' ') + '}'
                }
            }
        }
        $found.Add($text1)
    }
    foreach ($m in [regex]::Matches($code, '(?s)\b(?:interface|enum)\s+\w+[^{;]*\{(?<b>(?:[^{}]|\{[^{}]*\})*)\}')) {
        $found.Add([regex]::Replace($m.Value, '\s+', ' ').Trim())
    }
    return ,@($found | Sort-Object)
}

# Declarations present on one side only.
function Get-ApiChange($list) {
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($f in $list) {
        if ($f.Status -ne 'M' -or $f.New -notmatch '\.cs$') { continue }
        $diff = Compare-Object -CaseSensitive @(@('') + (Get-Api (Get-OldText $f))) @(@('') + (Get-Api (Get-NewText $f)))
        foreach ($d in $diff) {
            $sign = if ($d.SideIndicator -eq '<=') { '-' } else { '+' }
            $line = $d.InputObject; if ($line.Length -gt 150) { $line = $line.Substring(0, 150) + '…' }
            $out.Add("$($f.New): $sign $line")
        }
    }
    return ,$out.ToArray()
}

$R = '^Assets/_Project/Scripts/'
$C = $R + 'Runtime/ChainRush/'
$certain = New-Object System.Collections.Generic.List[object]    # @{ Tier; Why }
$possible = New-Object System.Collections.Generic.List[object]   # @{ Tier; Why; Lines }
function Add-Certain([int]$tier, [string]$why) { $certain.Add([pscustomobject]@{ Tier = $tier; Why = $why }) }
function Add-Possible([int]$tier, [string]$why, $lines) { $possible.Add([pscustomobject]@{ Tier = $tier; Why = $why; Lines = @($lines) }) }

$unity = Select-Files '^(Assets|Packages|ProjectSettings)/'
$assets = Select-Files '^Assets/'
$selectTests = Select-Files '^tools/select-tests\.ps1$'
$codeFiles = Select-Files '^Assets/.*\.(cs|asmdef|asmref|shader|hlsl|compute)$|^tools/select-tests\.ps1$'
$harness = Select-Files '^(CLAUDE\.md|AGENTS\.md|\.claude/settings[^/]*\.json|\.claude/agents/.*|\.codex/.*|\.agents/.*|tools/hooks/.*|tools/sub-launch\.ps1|docs/RULES/.*)$'
# Both ends of a rename must be plain documents.
$plainDocs = @($files | Where-Object { $ok = $true; foreach ($p in @($_.Old, $_.New)) { if ($p -cnotmatch '^docs/' -or $p -match '^docs/RULES/') { $ok = $false } }; $ok })
$docsOnly = $plainDocs.Count -eq $files.Count

$tier = 0
if ($unity.Count -gt 0) {
    # --- Tier 1
    $x = Select-Files '^Assets/.*\.(asmdef|asmref)$'
    if ($x.Count) { Add-Certain 1 "① asmdef·asmref 변경: $($x[0].New)" }
    $x = Select-Files '^Assets/.*\.cs$' $R
    if ($x.Count) { Add-Certain 1 "① Assets/_Project/Scripts/ 밖의 .cs: $($x[0].New)" }

    $x = Select-Files ($C + '(Ticks|SimSnapshot|RacerState|RunnerProfile)\.cs$|' + $R + 'Runtime/Net/.*\.cs$|' + $C + 'Control/.*\.cs$')
    if ($x.Count) { Add-Certain 1 "② 틱·직렬화·프로토콜·입력 핵심: $($x[0].New)" }

    $sim = Select-Files ($C + '((Motion|Bots|Track|Race)/.*|RunnerMotor|GrappleController|ChainRushGame)\.cs$') ($C + 'Race/(TrackLook|CircuitScenery)\.cs$')
    if ($sim.Count) {
        $n = Get-LineSum $sim
        if ($n -gt 30) { Add-Certain 1 "③ 코어 시뮬·레이스·봇·트랙 합산 $n 줄 (> 30)" }
        $x = @($sim | Where-Object { $_.Status -ne 'M' })
        if ($x.Count) { Add-Certain 1 "③ 코어 새 파일·삭제·이동: $($x[0].Status) $($x[0].New)" }
        $api = Get-ApiChange $sim
        if ($api.Count) { Add-Possible 1 '③ 코어의 공개 시그니처 변경 후보' $api }
    }

    $editor = Select-Files ($R + 'Editor/ChainRush/.*\.cs$')
    if ($editor.Count) {
        $n = Get-LineSum $editor
        if ($n -gt 100) { Add-Certain 1 "④ 에디터 빌더 합산 $n 줄 (> 100)" }
        $x = @($editor | Where-Object { $_.Status -eq 'A' -or ('RC'.Contains($_.Status) -and $_.New -cmatch ($R + 'Editor/ChainRush/') -and $_.Old -cnotmatch ($R + 'Editor/ChainRush/.*\.cs$')) })
        if ($x.Count) { Add-Certain 1 "④ 에디터 빌더 새 .cs: $($x[0].New)" }
    }

    if ((Select-Files ($R + 'Tests/PlayMode/TestLogs\.cs$')).Count) { Add-Certain 1 '⑤ TestLogs.cs 변경' }
    if ($selectTests.Count -and $assets.Count) { Add-Certain 1 '⑤ select-tests.ps1 을 Assets/ 변경과 함께 바꿈' }
    $expect = '\bAssert\b|\bLogAssert\b|\bThat\s*\(|\[\s*(TestCase|Values|ValueSource|TestCaseSource|Range|Ignore|Explicit|Category)\b|\bWithin\b|\bIs\.|\bHas\.|\bDoes\.'
    $removed = New-Object System.Collections.Generic.List[string]
    foreach ($f in (Select-Files ($R + 'Tests/.*\.cs$'))) {
        if ($f.Status -eq 'A') { continue }
        # Lines gone from the file, counting a line that only moved as still there.
        # Ordinal keys: @{} ignores case, so "OK" -> "ok" would look unchanged.
        $left1 = New-Object 'System.Collections.Generic.Dictionary[string,int]' ([StringComparer]::Ordinal)
        foreach ($l in ((Get-NewText $f) -split "\r?\n")) { $k = $l.Trim(); if ($left1.ContainsKey($k)) { $left1[$k]++ } else { $left1[$k] = 1 } }
        foreach ($l in ((Get-OldText $f) -split "\r?\n")) {
            $k = $l.Trim()
            if ($left1.ContainsKey($k) -and $left1[$k] -gt 0) { $left1[$k]--; continue }
            if ($k -match '^(//.*|using\s+[\w.= ]+;|[{}();\s]*)$') { continue }
            $mark = if ($k -match $expect) { '[단언] ' } else { '' }
            if ($k.Length -gt 130) { $k = $k.Substring(0, 130) + '…' }
            $removed.Add("$mark$(Split-Path -Leaf $f.Old): - $k")
        }
    }
    if ($removed.Count) { Add-Possible 1 '⑤ 기존 테스트에서 지우거나 고친 줄 - 단언·기대값이면 Tier 1' @($removed | Sort-Object { -not $_.StartsWith('[단언]') }) }

    # --- Tier 2
    $view = Select-Files ($C + '((Flow|Audio|Tutorial|Visuals)/.*|ChainRushHud|FollowCamera|Race/TrackLook|Race/CircuitScenery)\.cs$|^Assets/.*\.(shader|hlsl|compute)$')
    if ($view.Count) {
        $n = Get-LineSum $view
        if ($n -gt 100) { Add-Certain 2 "표현·흐름·셰이더 합산 $n 줄 (> 100)" }
        foreach ($f in $view) {
            if ($f.New -notmatch '\.cs$' -or $f.Status -eq 'D') { continue }
            $class = '\bclass\s+(?<n>\w+)(?:<[^>{]*>)?\s*:\s*(?<b>[\w.]+)'
            $before = @([regex]::Matches((Remove-Noise (Get-OldText $f)), $class) | ForEach-Object { $_.Groups['n'].Value + ':' + $_.Groups['b'].Value })
            $names = @($before | ForEach-Object { $_.Split(':')[0] })
            foreach ($m in [regex]::Matches((Remove-Noise (Get-NewText $f)), $class)) {
                $parent = $m.Groups['b'].Value
                if ($before -ccontains ($m.Groups['n'].Value + ':' + $parent)) { continue }
                if ($parent -cmatch '(^|\.)MonoBehaviour$' -and $names -cnotcontains $m.Groups['n'].Value) { Add-Certain 2 "새 MonoBehaviour: $($m.Groups['n'].Value)" }
                elseif ($parent -cnotmatch '(^|\.)(I[A-Z]\w*|ScriptableObject|Exception)$') { Add-Possible 2 '새 클래스나 부모가 바뀐 클래스가 새 MonoBehaviour 인지' @("$($f.New): class $($m.Groups['n'].Value) : $parent") }
            }
        }
    }

    # --- Tier 3: other families' code beyond a small change
    if (($implNames -contains 'codex' -or $implNames -contains 'antigravity') -and $codeFiles.Count) {
        $n = Get-LineSum $codeFiles
        $x = @($codeFiles | Where-Object { $_.Status -ne 'M' })
        if ($x.Count) { Add-Certain 3 "타 계열 구현, 새 파일·삭제·이동: $($x[0].New)" }
        elseif ($n -gt 30) { Add-Certain 3 "타 계열 구현, CODE 합산 $n 줄 (> 30)" }
        else {
            $api = Get-ApiChange $codeFiles
            if ($api.Count) { Add-Possible 3 '타 계열 구현의 공개 시그니처 변경 후보' $api }
        }
    }
    $tier = 4
    foreach ($c1 in $certain) { if ($c1.Tier -lt $tier) { $tier = $c1.Tier } }
}
$open = @($possible | Where-Object { $_.Tier -lt $tier })
$high = $tier
foreach ($p in $open) { if ($p.Tier -lt $high) { $high = $p.Tier } }

function Get-Checklist([int]$t) {
    $onlyAgy = $implNames.Count -eq 1 -and $implNames[0] -eq 'antigravity'
    if ($t -eq 0) { return '체크리스트: 없음 (Unity 경로 밖)' }
    if ($t -ne 1 -and $onlyAgy) { return '체크리스트: Codex 리뷰 1회에 unity-reviewer 체크리스트 초점을 넣어 함께 맡긴다' }
    if ($t -eq 4) { return '체크리스트: Claude 메인이 바뀐 줄에 대조하고 보고에 항목별 결과를 적는다 (Codex·Antigravity 메인이면 relay)' }
    return '체크리스트: unity-reviewer 파견 1회 - 지시 없이 (Codex·Antigravity 메인이면 relay)'
}

# --- Independent reviewers (§7-6)
$need = New-Object System.Collections.Generic.List[string]
$free = @($families | Where-Object { $implNames -notcontains $_ })
if ($free -contains 'codex') { $need.Add('codex') }
elseif ($free -contains 'claude') { $need.Add('claude') }
elseif ($free -contains 'antigravity') { $need.Add('antigravity') }
if ($implNames.Count -eq 1 -and $implNames[0] -eq 'antigravity' -and ($high -eq 1 -or $harness.Count)) { $need.Add('claude') }

Write-Output "범위: $Range  (base $($base.Substring(0, 7)), head $($head.Substring(0, 7)), 파일 $($files.Count)개)  구현: $($implNames -join ', ')"
if ($docsOnly) {
    Write-Output '판정: 문서 면제 - docs/ 만 바꿨고 docs/RULES/ 는 없다. 병합 전 리뷰를 부르지 않는다.'
    Write-Output '병합 메시지: 검토: 없음 - 문서 면제'
    Write-Output '남는 것: 문서 검증 (docs/RULES/BRANCHING.md §9-2). DECISIONS 의 확정 항목을 고쳤으면 §3-1 합의가 먼저다.'
    exit 0
}
if ($tier -eq 0) { Write-Output '판정: Tier 표 대상 아님 (Assets/·Packages/·ProjectSettings/ 를 건드리지 않음)' }
elseif ($open.Count) { Write-Output "판정: 확인 필요 - 아래 후보가 맞으면 Tier $high, 아니면 Tier $tier. 확인하지 않으면 Tier $high 로 다룬다." }
else { Write-Output "판정: Tier $tier" }
foreach ($c1 in ($certain | Sort-Object Tier)) { Write-Output "  근거 Tier $($c1.Tier): $($c1.Why)" }
if ($tier -eq 4 -and $certain.Count -eq 0) { Write-Output "  근거 Tier 4: 위 행에 확실히 맞는 것이 없다 (CODE $($codeFiles.Count)개 $(Get-LineSum $codeFiles) 줄)" }
foreach ($p in $open) {
    Write-Output "  후보 Tier $($p.Tier): $($p.Why) ($($p.Lines.Count)건)"
    foreach ($l in ($p.Lines | Select-Object -First 12)) { Write-Output "    $l" }
    if ($p.Lines.Count -gt 12) { Write-Output "    … 외 $($p.Lines.Count - 12)건 - git diff 로 본다" }
}

if ($tier -gt 0) {
    Write-Output (Get-Checklist $high)
    if ($open.Count) { Write-Output "  후보가 아니면 → $(Get-Checklist $tier)" }
}
if ($need.Count) { Write-Output "검토(독립, 필수): $($need -join ', ')" }
else { Write-Output '검토(독립): 남은 모델 계열이 없다 - 사용자에게 묻는다 (검토: 없음 - <사용자 말>)' }
if ($harness.Count) { Write-Output "하네스 파일 $($harness.Count)개 ($($harness[0].New)$(if ($harness.Count -gt 1) { ' …' })) - 사용자 승인도 필요하다" }

Write-Output '명령:'
$focus = if ($implNames.Count -eq 1 -and $implNames[0] -eq 'antigravity' -and $high -ge 2) { ' "<.claude/agents/unity-reviewer.md 체크리스트를 바뀐 줄에 대조하라 …>"' } else { ' "<초점>"' }
if ($need -contains 'codex') { Write-Output "  node <cc> adversarial-review --wait --base $left$focus" }
$relay = "powershell -NoProfile -ExecutionPolicy Bypass -File tools/agent-relay.ps1 -Target claude -Role review -Base $left -RunId <고유ID> -PromptFile <지시서> -Effort high"
if ($need -contains 'claude' -or ($high -ge 1 -and $high -le 3 -and -not ($focus -match 'unity-reviewer'))) {
    Write-Output '  Claude 세션: unity-reviewer 파견 (docs/RULES/SUBAGENTS.md §7-1) 또는 비-Unity 면 메인 대조'
    Write-Output "  Codex·Antigravity 메인: $relay"
}
if ($need -contains 'antigravity') { Write-Output '  tools/agy-run.ps1 -Role ask … (docs/RULES/WRAPPERS.md §7-6, 사용자 지시가 있을 때)' }
if ($open.Count) { exit 3 }
exit 0
