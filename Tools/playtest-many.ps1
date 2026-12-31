<#
.SYNOPSIS
Plays a scenario several times in a row. Exits with 0 only if every run passes.
.DESCRIPTION
For scenarios in which every run is different, because passing once proves little. It stops at the first failure.
It also stops with exit code 2 if Unity or Blender ran at the same time. They slow the game down so much that the result of
that match means nothing, whether it passed or not.
All the other parameters go to Tools/playtest.ps1.
.EXAMPLE
Tools/playtest-many.ps1 -Times 10 -Scenario core-loop -Players 2 -Latency 100 -Loss 2
#>
param(
    [ValidateRange(1, 100)] [int] $Times = 10,
    [Parameter(Mandatory)] [string] $Scenario,
    [int] $Players = 1,
    [int] $Latency = 0,
    [int] $Loss = 0,
    [switch] $NoBuild
)

# Nobody touches the computer for a long time, and a sleep in the middle would ruin the match. Windows only stays awake until
# this process ends, and no setting changes.
$power = Add-Type -Name Power -Namespace Playtest -PassThru -MemberDefinition `
    '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);'
$null = $power::SetThreadExecutionState([uint32] 2147483649) # Continuous, and the system is needed.

for ($run = 1; $run -le $Times; $run++) {
    Write-Host "--- Run $run of $Times"
    $watch = Start-Job {
        while ($true) {
            Get-Process Unity, blender -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name) $($_.Id)" }
            Start-Sleep -Seconds 1
        }
    }
    & (Join-Path $PSScriptRoot 'playtest.ps1') -Scenario $Scenario -Players $Players -Latency $Latency -Loss $Loss -NoBuild:$NoBuild
    $result = $LASTEXITCODE
    Stop-Job $watch
    $others = @(Receive-Job $watch | Select-Object -Unique)
    Remove-Job $watch
    if ($others.Count -gt 0) {
        $null = $power::SetThreadExecutionState([uint32] 2147483648)
        Write-Host "STOPPED: run $run of $Times doesn't count, because this also ran: $($others -join ', ')" -ForegroundColor Yellow
        exit 2
    }
    if ($result -ne 0) {
        $null = $power::SetThreadExecutionState([uint32] 2147483648)
        Write-Host "STOPPED: run $run of $Times failed" -ForegroundColor Red
        exit 1
    }
}
$null = $power::SetThreadExecutionState([uint32] 2147483648) # It may sleep again.
Write-Host "ALL $Times RUNS PASSED" -ForegroundColor Green
exit 0
