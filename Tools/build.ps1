<#
.SYNOPSIS
Makes the build for Tools/playtest.ps1, without running any test. Exits with 0 if it works, 1 if not.
.EXAMPLE
Tools/build.ps1
.EXAMPLE
Tools/build.ps1 -Threads 0
Uses the whole processor. Faster, but it needs several GB of free memory.
#>
param([int] $Threads = 2)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force

# Two launches, so the memory of the compilers is free again before the scenes and the shaders.
$steps = @('PlaytestCode', 'Playtest')
if (-not (Test-Path (Join-Path (Get-ProjectRoot) 'Builds\Playtest\DontMess.exe'))) { $steps = @('Playtest') }
foreach ($step in $steps) {
    $log = Join-Path (Get-ProjectRoot) "Logs\Build\$step.log"
    $exitCode = Invoke-Unity -Arguments @('-quit', '-nographics', '-executeMethod', "DontMess.Editor.GameBuild.$step") -LogFile $log -Threads $Threads
    if ($exitCode -ne 0 -and $step -eq 'PlaytestCode' -and (Select-String -Path $log -Pattern 'Need to do a complete player export' -Quiet)) {
        # The saved fields of a script changed, so the code can't be built alone. The next step builds everything.
        continue
    }
    if ($exitCode -ne 0) {
        Write-Host "BUILD FAILED. Unity exited with $exitCode. Log: $log" -ForegroundColor Red
        exit 1
    }
}

Write-Host 'Build ready in Builds/Playtest'
exit 0
