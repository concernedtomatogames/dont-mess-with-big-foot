<#
.SYNOPSIS
Prints the bugs reported with F8 in the game. Each one is a folder with report.md and picture.png.
.EXAMPLE
Tools/bugs.ps1
.EXAMPLE
Tools/bugs.ps1 -Fixed 2026-12-30_23-05-09
Moves a report to the folder "fixed", once its bug is gone.
#>
param(
    [string] $Fixed = '',
    [string] $Folder = (Join-Path $env:USERPROFILE "AppData\LocalLow\Concerned Tomato Games\Don't Mess With Big Foot\bugs")
)

$ErrorActionPreference = 'Stop'
if ($Fixed) {
    $report = Join-Path $Folder $Fixed
    if ($Fixed -ne (Split-Path $Fixed -Leaf) -or -not (Test-Path (Join-Path $report 'report.md'))) { throw "There is no open report called $Fixed" }
    $done = Join-Path $Folder 'fixed'
    New-Item -ItemType Directory -Force $done | Out-Null
    Move-Item $report $done
    Write-Host "Moved $Fixed to $done"
    exit 0
}

$open = @(Get-ChildItem $Folder -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path (Join-Path $_.FullName 'report.md') })
foreach ($one in $open) {
    Write-Host "=================== $($one.Name)"
    Write-Host (Get-Content (Join-Path $one.FullName 'report.md') -Raw -Encoding UTF8)
    Write-Host "Picture: $(Join-Path $one.FullName 'picture.png')`n"
}
Write-Host "$($open.Count) open reports in $Folder"
exit 0
