<#
.SYNOPSIS
Runs the project's tests without opening the editor. Exits with 0 if all of them pass, 1 if not.
.DESCRIPTION
Edit mode and play mode tests share one Unity launch, because launching takes longer than the tests.
.EXAMPLE
Tools/run-tests.ps1
.EXAMPLE
Tools/run-tests.ps1 -Mode EditMode -Filter LaunchOptions
.EXAMPLE
Tools/run-tests.ps1 -Build
Also makes the build for Tools/playtest.ps1, if the tests pass.
#>
param(
    [ValidateSet('All', 'EditMode', 'PlayMode')] [string] $Mode = 'All',
    # Only tests whose full name matches this regular expression.
    [string] $Filter = '',
    [switch] $Build,
    # First run the "Rebuild" commands of the Tools/Big Foot menu, for the assets that are made by code.
    [switch] $Rebuild,
    # The same without the forest and the characters: the camera, the photographer and everything else in the scene.
    [switch] $RebuildInterface,
    # Only the photographer, the menu and the studio. It changes much less of the scene.
    [switch] $RebuildPeople
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force

$folder = Join-Path (Get-ProjectRoot) 'Logs\Tests'
$log = Join-Path $folder 'unity.log'
$modes = if ($Mode -eq 'All') { @('EditMode', 'PlayMode') } else { @($Mode) }
# Old results must never pass for new ones.
if (Test-Path $folder) { Get-ChildItem $folder -Filter *.xml | Remove-Item }

$arguments = @('-executeMethod', 'DontMess.Editor.TestCommand.Run', '-tests', ($modes -join ','), '-results', $folder)
if ($Filter) { $arguments += @('-filter', $Filter) }
if ($Rebuild) { $arguments += '-rebuildAssets' }
if ($RebuildInterface) { $arguments += '-rebuildInterface' }
if ($RebuildPeople) { $arguments += '-rebuildPeople' }
$exitCode = Invoke-Unity -Arguments $arguments -LogFile $log

$passed = 0
$failed = 0
$missing = $false
foreach ($current in $modes) {
    $results = Join-Path $folder "$current.xml"
    if (-not (Test-Path $results)) {
        Write-Host "${current}: no results" -ForegroundColor Red
        $missing = $true
        continue
    }

    [xml] $xml = Get-Content $results -Raw
    $run = $xml.'test-run'
    $passed += [int] $run.passed
    $failed += [int] $run.failed
    Write-Host "${current}: $($run.passed) passed, $($run.failed) failed, $($run.skipped) skipped"
    foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
        Write-Host "  FAILED $($case.fullname)" -ForegroundColor Red
        Write-Host "    $($case.failure.message.InnerText.Trim())"
    }
}

# Zero tests is a failure too: it means a wrong filter or a broken test assembly.
if ($exitCode -eq 0 -and -not $missing -and $failed -eq 0 -and $passed -gt 0) {
    if (-not $Build) { exit 0 }
    # In a launch of its own, so the memory used by the tests is free again.
    & (Join-Path $PSScriptRoot 'build.ps1')
    exit $LASTEXITCODE
}
Write-Host "FAILED. Unity exited with $exitCode. Log: $log" -ForegroundColor Red
exit 1
