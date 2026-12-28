# Starts a race server, and bots if wanted, from the whole game's build, and shows what the players type into the lobby
# (docs/PROPOSAL_M7_MULTIPLAYER.md 8-24). A copy of it goes beside RaceBuild.exe, to be started there by hand: right-click,
# "PowerShell에서 실행". Everything it says to the player is Korean.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File race-server.ps1
#       [-Exe <RaceBuild.exe>] [-Track Stadium|Skyway|FingerLanes|PalmCoast|SummitDrop] [-Speed Normal|Fast|VeryFast]
#       [-People 2] [-Bots 0] [-Port 7790] [-NoQuestions] [-StopAfterSeconds 0]
#
# It asks for whatever is not given; with -NoQuestions it takes the defaults and no password. -StopAfterSeconds ends it
# without a key, for a test of the script.
# It stops only the processes it started. The server listens on every address of this PC (0.0.0.0): the firewall is
# Windows' and the user's to decide about, and is not touched here.
# The password is asked for without showing it and is written nowhere, but it is on the command lines of the server and the bots (RaceBootstrap).
# Each run writes its logs into a folder of its own, so that two servers on different ports do not read each other's.
#
#   0 stopped as asked   1 did not start, ended by itself, lost a bot before it was done, or left a process behind
param(
    [string]$Exe = '',
    [ValidateSet('', 'Stadium', 'Skyway', 'FingerLanes', 'PalmCoast', 'SummitDrop')][string]$Track = '',
    [ValidateSet('', 'Normal', 'Fast', 'VeryFast')][string]$Speed = '',
    [ValidateRange(0, 8)][int]$People = 0,
    [ValidateRange(-1, 7)][int]$Bots = -1,
    [ValidateRange(1, 65535)][int]$Port = 7790,
    [switch]$NoQuestions,
    [int]$StopAfterSeconds = 0
)
$ErrorActionPreference = 'Stop'
# A field of more racers does not fit into one message (RaceServer logs why and starts no race).
$most = 4
$started = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
$logs = Join-Path $env:TEMP ('ProtoHarness-race-server\{0:yyyyMMdd-HHmmss}-{1}-{2}' -f (Get-Date), $Port, $PID)
$exitCode = 1

function Select-One([string]$question, [string[]]$names, [string[]]$values, [int]$default) {
    Write-Host ''
    Write-Host $question
    for ($i = 0; $i -lt $names.Count; $i++) { Write-Host ('  {0}. {1}' -f ($i + 1), $names[$i]) }
    while ($true) {
        $answer = Read-Host ('번호 (그냥 Enter = {0})' -f $names[$default])
        if ($answer -eq '') { return $values[$default] }
        $number = 0
        if ([int]::TryParse($answer, [ref]$number) -and $number -ge 1 -and $number -le $names.Count) { return $values[$number - 1] }
        Write-Host ('1 에서 {0} 사이의 번호를 넣어 주세요.' -f $names.Count)
    }
}

function Read-Count([string]$question, [int]$least, [int]$greatest, [int]$default) {
    while ($true) {
        $answer = Read-Host ('{0} ({1}~{2}, 그냥 Enter = {3})' -f $question, $least, $greatest, $default)
        if ($answer -eq '') { return $default }
        $number = 0
        if ([int]::TryParse($answer, [ref]$number) -and $number -ge $least -and $number -le $greatest) { return $number }
        Write-Host ('{0} 에서 {1} 사이의 수를 넣어 주세요.' -f $least, $greatest)
    }
}

function Read-Password {
    while ($true) {
        $secure = Read-Host '암호 (쓰지 않으려면 그냥 Enter, 친 글자는 보이지 않습니다)' -AsSecureString
        $text = (New-Object System.Net.NetworkCredential('', $secure)).Password
        if ($text -eq '') { return '' }
        # The game's own rules (RaceBootstrap.Password), and what cannot go through a command line as it is.
        if ([Text.Encoding]::UTF8.GetByteCount($text) -gt 32) { Write-Host '암호가 너무 깁니다. 영문 32자(한글 10자)까지입니다.'; continue }
        if ($text.StartsWith('-race') -or $text.Contains('"') -or $text.EndsWith('\')) { Write-Host '-race 로 시작하거나 큰따옴표가 들었거나 \ 로 끝나는 암호는 쓸 수 없습니다.'; continue }
        return $text
    }
}

function Start-Player([string]$arguments, [string]$log) {
    $process = Start-Process -FilePath $Exe -ArgumentList ('-batchmode -nographics -logFile "{0}" {1}' -f $log, $arguments) -WindowStyle Hidden -PassThru
    # Without this the exit code of a process that has ended reads as empty.
    $null = $process.Handle
    $started.Add($process)
    return $process
}

function Get-LogText([string]$log) {
    if (-not (Test-Path -LiteralPath $log)) { return '' }
    $stream = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite, Delete')
    try { return (New-Object IO.StreamReader($stream, [Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
}

function Show-Failure([string]$log) {
    $lines = @((Get-LogText $log) -split "`r?`n" | Where-Object { $_ -match 'Exception|Error|RACE-SERVER-|failed' -and $_ -notmatch '^\s*(at |UnityEngine\.|\(Filename)' } | Select-Object -Last 8)
    if ($lines.Count -gt 0) { Write-Host '게임이 남긴 기록:'; $lines | ForEach-Object { Write-Host "  $_" } }
    Write-Host "전체 기록: $log"
}

# Ends every process in the list that still runs, whatever happens with one of them. Returns how many are left.
function Stop-Players($processes) {
    $left = 0
    foreach ($process in $processes) {
        try {
            if ($process.HasExited) { continue }
            $process.Kill()
            if ($process.WaitForExit(5000)) { continue }
            Write-Host "끄지 못한 프로그램이 있습니다: RaceBuild (번호 $($process.Id))"
        }
        catch {
            # It may have ended by itself in between.
            if ($process.HasExited) { continue }
            Write-Host "끄지 못한 프로그램이 있습니다: RaceBuild (번호 $($process.Id)): $_"
        }
        $left++
    }
    return $left
}

# The addresses of this PC on networks that lead somewhere: those are where the other PC is. Without one, every address.
function Get-LanAddresses {
    $real = @(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | ForEach-Object { $_.IPv4Address.IPAddress })
    if ($real.Count -gt 0) { return $real }
    return @(Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notmatch '^(127|169\.254)\.' } | ForEach-Object { $_.IPAddress })
}

try {
    if ($Exe -eq '') { $Exe = Join-Path $PSScriptRoot 'RaceBuild.exe' }
    if (-not (Test-Path -LiteralPath $Exe)) {
        Write-Host "게임을 찾지 못했습니다: $Exe"
        Write-Host '이 파일을 RaceBuild.exe 가 있는 폴더에 두고 다시 실행해 주세요.'
        exit 1
    }
    $busy = Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($busy) {
        $owner = Get-Process -Id $busy.OwningProcess -ErrorAction SilentlyContinue
        Write-Host ('포트 {0} 을(를) 이미 다른 프로그램이 쓰고 있습니다: {1} (번호 {2})' -f $Port, $owner.ProcessName, $busy.OwningProcess)
        Write-Host '전에 켠 서버라면 작업 관리자에서 그 RaceBuild 를 끄고 다시 실행해 주세요.'
        exit 1
    }

    Write-Host '=== 레이스 서버 켜기 ==='
    $password = ''
    if (-not $NoQuestions) {
        if ($Track -eq '') { $Track = Select-One '트랙을 골라 주세요.' @('STADIUM', 'SKYWAY LOOP', 'FINGER LANES', 'PALM COAST', 'SUMMIT DROP') @('Stadium', 'Skyway', 'FingerLanes', 'PalmCoast', 'SummitDrop') 0 }
        if ($Speed -eq '') { $Speed = Select-One '속도를 골라 주세요.' @('보통', '빠름', '매우빠름') @('Normal', 'Fast', 'VeryFast') 1 }
        Write-Host ''
        if ($People -eq 0) { $People = Read-Count '사람은 몇 명인가요?' 1 $most 2 }
        if ($Bots -lt 0) { if ($People -lt $most) { $Bots = Read-Count '봇은 몇 명 넣을까요?' 0 ($most - $People) 0 } else { $Bots = 0 } }
        $password = Read-Password
    }
    if ($Track -eq '') { $Track = 'Stadium' }
    if ($Speed -eq '') { $Speed = 'Fast' }
    if ($People -eq 0) { $People = 2 }
    if ($Bots -lt 0) { $Bots = 0 }
    if ($People + $Bots -gt $most) { Write-Host "사람과 봇을 합쳐 $most 명까지입니다."; exit 1 }

    $null = New-Item -ItemType Directory -Force -Path $logs
    $net = "-racePort $Port"
    if ($password -ne '') { $net += ' -racePassword "' + $password + '"' }
    $serverLog = Join-Path $logs 'server.log'
    Write-Host ''
    Write-Host '서버를 켜는 중입니다. Windows 방화벽이 물으면 허용할지 직접 정해 주세요.'
    Write-Host '(허용하지 않으면 다른 PC 에서는 들어올 수 없습니다.)'
    Write-Host '서버는 이 PC 가 연결된 모든 네트워크에서 접속을 받습니다. 공용 와이파이 같은 곳에서는 켜지 마세요.'
    if ($password -eq '') { Write-Host '암호가 없어서, 주소를 아는 사람은 누구나 들어올 수 있습니다.' }
    # Nobody is hurried before the race: no time limit until somebody comes (connect) and until all have come (fill).
    $server = Start-Player "-raceServer -raceListen 0.0.0.0 -raceRacers $($People + $Bots) -raceBuffer 6 -raceTrack Circuit_$Track -raceSpeed $Speed -raceConnectTimeout 0 -raceFillTimeout 0 $net" $serverLog
    $deadline = (Get-Date).AddSeconds(90)
    while (-not $server.HasExited -and (Get-LogText $serverLog) -notmatch 'RACE-SERVER listening' -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    if ($server.HasExited -or (Get-LogText $serverLog) -notmatch 'RACE-SERVER listening') {
        Write-Host '서버가 시작하지 못했습니다.'
        Show-Failure $serverLog
        exit 1
    }
    $runners = 'Beta', 'Delta', 'Omega'
    $botPlayers = @(for ($i = 0; $i -lt $Bots; $i++) {
        $log = Join-Path $logs "bot$($i + 1).log"
        $process = Start-Player "-raceClient -raceBot Normal -raceRunner RunnerProfile_$($runners[$i]) $net" $log
        [pscustomobject]@{ Number = $i + 1; Process = $process; Log = $log; Told = $false }
    })
    # The race does not begin without them: they are in before anybody is told that the server is up.
    $deadline = (Get-Date).AddSeconds(60)
    foreach ($bot in $botPlayers) {
        while (-not $bot.Process.HasExited -and (Get-LogText $bot.Log) -notmatch 'RACE-CLIENT connected' -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
        if ($bot.Process.HasExited -or (Get-LogText $bot.Log) -notmatch 'RACE-CLIENT connected') {
            Write-Host "봇 $($bot.Number) 이(가) 들어오지 못했습니다."
            Show-Failure $bot.Log
            exit 1
        }
    }

    Write-Host ''
    Write-Host ('서버가 켜졌습니다: {0}, 사람 {1}명, 봇 {2}명' -f $Track, $People, $Bots)
    Write-Host ''
    Write-Host '들어오는 법: 게임(RaceBuild.exe)을 켜고 로비 > 멀티 레이스 에서 주소를 칩니다.'
    Write-Host "  이 PC 에서      127.0.0.1:$Port"
    foreach ($address in Get-LanAddresses) { Write-Host "  다른 PC 에서    ${address}:$Port" }
    if ($password -ne '') { Write-Host '  암호도 넣어야 합니다.' }
    Write-Host '모두 들어와 준비를 누르면 출발합니다. 두 PC 의 게임은 같은 빌드여야 합니다.'
    if ($Bots -gt 0) { Write-Host '봇은 한 판만 달리고 나갑니다. 한 판 더 하려면 서버를 껐다 켜 주세요.' }
    Write-Host ''
    Write-Host '서버를 끄려면 이 창에서 아무 키나 누르세요. (창을 X 로 닫으면 서버가 남습니다.)'

    # A key pressed while the server was starting is not meant to stop it.
    if ($StopAfterSeconds -le 0) { while ([Console]::KeyAvailable) { $null = [Console]::ReadKey($true) } }
    $exitCode = 0
    $until = if ($StopAfterSeconds -gt 0) { (Get-Date).AddSeconds($StopAfterSeconds) } else { [DateTime]::MaxValue }
    while ((Get-Date) -lt $until) {
        if ($server.HasExited) {
            Write-Host "서버가 스스로 끝났습니다 (코드 $($server.ExitCode))."
            Show-Failure $serverLog
            exit 1
        }
        # A bot that is done says so before it leaves, and its exit code is 0 either way. The server goes on: others may be racing.
        foreach ($bot in $botPlayers) {
            if ($bot.Told -or -not $bot.Process.HasExited) { continue }
            $bot.Told = $true
            if ((Get-LogText $bot.Log) -match 'RACE-CLIENT-DONE') { continue }
            $exitCode = 1
            Write-Host ''
            Write-Host "봇 $($bot.Number) 이(가) 완주하지 못하고 나갔습니다. 아직 출발하지 않았다면 자리가 비어 출발할 수 없으니, 서버를 껐다 켜 주세요."
            Show-Failure $bot.Log
        }
        if ($StopAfterSeconds -le 0 -and [Console]::KeyAvailable) { $null = [Console]::ReadKey($true); break }
        Start-Sleep -Milliseconds 200
    }
}
catch {
    $exitCode = 1
    Write-Host "오류로 멈췄습니다: $_"
}
finally {
    $left = Stop-Players $started
    if ($left -gt 0) { $exitCode = 1 }
    if ($started.Count -gt 0 -and $left -eq 0) { Write-Host '이 창에서 켠 서버와 봇을 모두 껐습니다.' }
    if (-not $NoQuestions) { $null = Read-Host 'Enter 를 누르면 창을 닫습니다' }
}
exit $exitCode
