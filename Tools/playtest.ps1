<#
.SYNOPSIS
Plays a scenario in a real build with bots at the controls. Exits with 0 if it passes, 1 if not.
.DESCRIPTION
Builds the game first if anything changed since the last build. Each run leaves a folder in Logs/Playtests with one
folder for each player: result.json, the player log and the screenshots.

With two or more players, the first one hosts and the others join over 127.0.0.1. Then what every client believed is
compared with what the host believed. See "Two-instance sync test" in TO-DO.md.
.EXAMPLE
Tools/playtest.ps1 -Scenario controls
.EXAMPLE
Tools/playtest.ps1 -Scenario join -Players 3 -Latency 100 -Loss 2
#>
param(
    [Parameter(Mandatory)] [string] $Scenario,
    [ValidateRange(1, 6)] [int] $Players = 1,
    # Milliseconds added to the round trip between the host and each client.
    [int] $Latency = 0,
    # Percentage of packets lost in each direction.
    [int] $Loss = 0,
    # Damages the clients on purpose. The run must fail, or the sync test proves nothing.
    [ValidateSet('', 'moves', 'facts', 'events')] [string] $BreakSync = '',
    [ValidateSet('gamepad', 'keyboard')] [string] $Device = 'gamepad',
    [ValidateSet('Low', 'Medium', 'High', 'Ultra')] [string] $Quality = $(if ($Players -gt 1) { 'Low' } else { 'Ultra' }),
    [int] $Width = $(if ($Players -gt 1) { 960 } else { 1280 }),
    [int] $Height = $(if ($Players -gt 1) { 540 } else { 720 }),
    # The hour of the match, from 6 to 27, which is 3 a.m. Scenarios that don't use the clock stay there.
    [double] $Hour = -1,
    # From 1, the clear day, to 5, the night storm. It works even if it is locked.
    [ValidateRange(1, 5)] [int] $Level = 1,
    # The scenario's own time limit ends a stuck bot. This one ends a game that stopped responding.
    [int] $TimeoutSeconds = 660,
    # The players meet over the internet, with a code, instead of over 127.0.0.1. Needs the project linked to Unity Cloud.
    [switch] $Online,
    # The folder of an earlier run in Logs/Playtests: each player goes on with the albums and the photo wall of that run.
    [string] $ProgressFrom = '',
    # Who goes in a wheelchair, from 0, the host: -InWheelchair 0,1. Players choose it with their character.
    # Text, because "powershell -File" gives 0,1 as one value and as a number that would be 1.
    [string[]] $InWheelchair = @(),
    # Use the last build even if the project changed.
    [switch] $NoBuild,
    # Plays the last build of Tools/build.ps1 -Kind Profiled. result.json then says what each slow frame spent its time on.
    [switch] $Profiled
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force
$root = Get-ProjectRoot
$game = Join-Path $root "Builds\$(if ($Profiled) { 'Profiled' } else { 'Playtest' })\DontMess.exe"
if ($Profiled) { $NoBuild = $true }
if ($Profiled -and -not (Test-Path $game)) { throw 'First run Tools/build.ps1 -Kind Profiled' }

function Test-BuildIsOld {
    # Unity doesn't rewrite the .exe when only the content changed, so the build leaves its own time stamp.
    $stamp = Join-Path $root 'Builds\Playtest\build-time.txt'
    if (-not (Test-Path $game) -or -not (Test-Path $stamp)) { return $true }
    $built = (Get-Item $stamp).LastWriteTimeUtc
    $newer = Get-ChildItem (Join-Path $root 'Assets'), (Join-Path $root 'Packages'), (Join-Path $root 'ProjectSettings') -Recurse -File |
        Where-Object { $_.LastWriteTimeUtc -gt $built } | Select-Object -First 1
    $null -ne $newer
}

function Start-Game([string[]] $Arguments) {
    $process = Start-Process $game -ArgumentList ($Arguments -join ' ') -PassThru
    $null = $process.Handle # Without this, ExitCode is empty after the process ends.
    $process
}

# Unity saves the small window of a playtest as the one the player likes, both when the game opens and when it closes. Without
# this, the next normal launch would open in that window and not in fullscreen.
function Clear-SavedWindow {
    $key = "HKCU:\Software\Concerned Tomato Games\Don't Mess With Big Foot"
    if (-not (Test-Path $key)) { return }
    (Get-Item $key).GetValueNames() | Where-Object { $_ -like 'Screenmanager *' } |
        ForEach-Object { Remove-ItemProperty -Path $key -Name $_ -ErrorAction SilentlyContinue }
}

# Puts the same moment, seen by each player, in one image.
function Join-Shots([string[]] $Files, [string] $Target) {
    Add-Type -AssemblyName System.Drawing
    $images = @($Files | ForEach-Object { [Drawing.Image]::FromFile($_) })
    try {
        $cell = [Math]::Min(640, [int] (1280 / $images.Count))
        $tall = [int] ($cell * $images[0].Height / $images[0].Width)
        $sheet = New-Object Drawing.Bitmap ($cell * $images.Count), $tall
        $canvas = [Drawing.Graphics]::FromImage($sheet)
        $canvas.InterpolationMode = 'HighQualityBicubic'
        for ($i = 0; $i -lt $images.Count; $i++) { $canvas.DrawImage($images[$i], $i * $cell, 0, $cell, $tall) }
        $canvas.Dispose()
        $sheet.Save($Target, [Drawing.Imaging.ImageFormat]::Png)
        $sheet.Dispose()
    }
    finally { $images | ForEach-Object { $_.Dispose() } }
}

if (-not $NoBuild -and (Test-BuildIsOld)) {
    Write-Host 'Building...'
    $log = Join-Path $root 'Logs\Playtests\build.log'
    $exitCode = Invoke-Unity -Arguments @('-quit', '-executeMethod', 'DontMess.Editor.GameBuild.Playtest') -LogFile $log
    if ($exitCode -ne 0) {
        Write-Host "Build failed. Log: $log" -ForegroundColor Red
        exit 1
    }
}
if (-not (Test-Path $game)) { throw 'There is no build. Run again without -NoBuild.' }

# A random port and name let two runs happen at the same time.
$port = Get-Random -Minimum 20000 -Maximum 40000
$folder = Join-Path $root ('Logs\Playtests\{0:yyyyMMdd-HHmmss}-{1}-{2}' -f (Get-Date), $Scenario, $port)

$processes = @()
for ($i = 0; $i -lt $Players; $i++) {
    $own = Join-Path $folder "player$i"
    New-Item -ItemType Directory -Force $own | Out-Null
    $arguments = @(
        '-scenario', $Scenario, '-player', $i, '-players', $Players, '-device', $Device, '-quality', $Quality,
        '-out', "`"$own`"", '-logFile', "`"$own\player.log`"",
        '-screen-fullscreen', '0', '-screen-width', $Width, '-screen-height', $Height, '-port', $port
    )
    if ($Hour -ge 0) { $arguments += @('-hour', $Hour.ToString([Globalization.CultureInfo]::InvariantCulture)) }
    if ($Level -gt 1) { $arguments += @('-level', $Level) }
    if ($ProgressFrom) { $arguments += @('-progress', "`"$(Join-Path (Resolve-Path $ProgressFrom) "player$i\progress")`"") }
    if (($InWheelchair -join ',') -split ',' -contains "$i") { $arguments += '-wheelchair' }
    if ($Players -gt 1) {
        $arguments += @('-latency', $Latency, '-loss', $Loss)
        # The host writes the code in that file. Each one needs a profile, or Unity takes them for the same person.
        $arguments += if ($Online) { @('-codeFile', "`"$folder\code.txt`"", '-profile', "player$i") }
            elseif ($i -eq 0) { @('-host') } else { @('-join', '127.0.0.1') }
        if ($BreakSync) { $arguments += @('-breakSync', $BreakSync) }
    }
    $processes += Start-Game $arguments
}

$failures = @()
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
for ($i = 0; $i -lt $Players; $i++) {
    $left = [Math]::Max(0, [int] ($deadline - (Get-Date)).TotalMilliseconds)
    if (-not $processes[$i].WaitForExit($left)) {
        $processes[$i].Kill()
        $failures += "player${i}: the game did not end in $TimeoutSeconds seconds"
    }
}

Write-Host "$Scenario, $Players player(s), latency $Latency ms, loss $Loss%"
$shots = @{}
for ($i = 0; $i -lt $Players; $i++) {
    $own = Join-Path $folder "player$i"
    $file = Join-Path $own 'result.json'
    if (-not (Test-Path $file)) {
        $failures += "player${i}: no result, exit code $($processes[$i].ExitCode)"
        continue
    }

    $result = Get-Content $file -Raw | ConvertFrom-Json
    $frames = $result.frames
    Write-Host ("  player{0}: {1} checks in {2:0.0} s. Frames: average {3:0.0} ms, 95% under {4:0.0} ms, worst {5:0.0} ms ({6}, {7}x{8}, {9})" -f `
            $i, $result.checks, $result.seconds, $frames.averageMs, $frames.p95Ms, $frames.worstMs,
        $result.quality, $result.width, $result.height, $result.gpu)
    if (-not $result.passed) { $failures += "player${i}: $($result.failure)" }
    foreach ($line in $result.errors) { Write-Host "    Error in log: $line" -ForegroundColor Red }
    # The engine's own errors, like a shader that doesn't work, never get to the scripts.
    foreach ($line in (Select-String -Path (Join-Path $own 'player.log') -Pattern '^ERROR: .*' | Select-Object -First 5)) {
        $failures += "player${i}: $($line.Matches[0].Value)"
    }
    foreach ($shot in $result.screenshots) {
        if (-not $shots.ContainsKey($shot)) { $shots[$shot] = @() }
        $shots[$shot] += Join-Path $own $shot
    }
}

foreach ($shot in $shots.Keys) {
    if ($shots[$shot].Count -gt 1) {
        $joined = Join-Path $folder $shot
        Join-Shots $shots[$shot] $joined
        Write-Host "  Shot: $joined"
    }
    else { Write-Host "  Shot: $($shots[$shot][0])" }
}

if ($Players -gt 1) {
    $compare = Start-Game @('-batchmode', '-nographics', '-compareSync', "`"$folder`"", '-logFile', "`"$folder\compare.log`"")
    if (-not $compare.WaitForExit(60000)) { $compare.Kill() }
    for ($i = 1; $i -lt $Players; $i++) {
        $file = Join-Path $folder "player$i\sync-report.json"
        if (-not (Test-Path $file)) {
            $failures += "player${i}: the comparison left no report. Log: $folder\compare.log"
            continue
        }
        $report = Get-Content $file -Raw | ConvertFrom-Json
        Write-Host "  Sync host and player${i}: $($report.moveSamples) positions, $($report.facts) facts, $($report.events) events"
        foreach ($line in $report.movement) { Write-Host "    $line" }
        foreach ($line in $report.differences) { $failures += "player$i out of sync. $line" }
    }
}

Clear-SavedWindow

Write-Host "  Folder: $folder"
if ($failures.Count -eq 0) {
    Write-Host 'PASSED' -ForegroundColor Green
    exit 0
}
foreach ($failure in $failures) { Write-Host "FAILED: $failure" -ForegroundColor Red }
exit 1
