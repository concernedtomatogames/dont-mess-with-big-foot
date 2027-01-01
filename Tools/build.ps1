<#
.SYNOPSIS
Makes a build, without running any test. Exits with 0 if it works, 1 if not.
.DESCRIPTION
Playtest is for Tools/playtest.ps1. Development has the profiler and the bug reports. Production is the one for people:
without bots, bug reports or launch options. Profiled has the bots and the profiler, for playtest.ps1 -Profiled. Each one goes
to its own folder in Builds.
.EXAMPLE
Tools/build.ps1
.EXAMPLE
Tools/build.ps1 -Kind Production
.EXAMPLE
Tools/build.ps1 -Threads 0
Uses the whole processor. It can run out of memory: 4 threads already needed more than 10 GB.
#>
param([int] $Threads = 2, [ValidateSet('Playtest', 'Development', 'Production', 'Profiled')] [string] $Kind = 'Playtest')

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force

# Two launches, so the memory of the compilers is free again before the scenes and the shaders.
$steps = @('PlaytestCode', 'Playtest')
if ($Kind -ne 'Playtest') { $steps = @($Kind) }
elseif (-not (Test-Path (Join-Path (Get-ProjectRoot) 'Builds\Playtest\DontMess.exe'))) { $steps = @('Playtest') }
# A production build starts from nothing, and Burst then forgets what it compiled for the other kinds, which costs the next one
# more than 5 minutes. The compiled code stays in the folder, so it is enough to put the index back.
$index = Join-Path (Get-ProjectRoot) 'Library\BurstCache\Windows-Intel\BurstCacheManifest.cm'
$savedIndex = $null
if ($Kind -eq 'Production' -and (Test-Path $index)) { $savedIndex = [IO.File]::ReadAllBytes($index) }

foreach ($step in $steps) {
    $log = Join-Path (Get-ProjectRoot) "Logs\Build\$step.log"
    try { $exitCode = Invoke-Unity -Arguments @('-quit', '-nographics', '-executeMethod', "DontMess.Editor.GameBuild.$step") -LogFile $log -Threads $Threads }
    finally { if ($savedIndex) { [IO.File]::WriteAllBytes($index, $savedIndex) } }
    if ($exitCode -ne 0 -and $step -eq 'PlaytestCode' -and (Select-String -Path $log -Pattern 'Need to do a complete player export', 'Please build without' -Quiet)) {
        # The saved fields of a script changed, so the code can't be built alone. The next step builds everything.
        continue
    }
    if ($exitCode -ne 0) {
        Write-Host "BUILD FAILED. Unity exited with $exitCode. Log: $log" -ForegroundColor Red
        exit 1
    }
}

Write-Host "Build ready in Builds/$Kind"
exit 0
