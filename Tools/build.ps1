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

$log = Join-Path (Get-ProjectRoot) 'Logs\Build\unity.log'
$exitCode = Invoke-Unity -Arguments @('-quit', '-nographics', '-executeMethod', 'DontMess.Editor.GameBuild.Playtest') -LogFile $log -Threads $Threads
if ($exitCode -eq 0) {
    Write-Host 'Build ready in Builds/Playtest'
    exit 0
}

Write-Host "BUILD FAILED. Unity exited with $exitCode. Log: $log" -ForegroundColor Red
exit 1
