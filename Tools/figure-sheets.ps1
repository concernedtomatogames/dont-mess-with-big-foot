<#
.SYNOPSIS
Draws every character in every hat and outfit, on foot and in the wheelchair, and in all the glasses, in Logs/Figures. Look at them after changing a
character, clothes or a pose.
.EXAMPLE
Tools/figure-sheets.ps1
.EXAMPLE
Tools/figure-sheets.ps1 -Sheets hands
.EXAMPLE
Tools/figure-sheets.ps1 -Sheets clothes -People Painter,Rocker
#>
param(
    # clothes: every combination. angles: each outfit from all sides, also in the forest. hands: from near, with and without gloves.
    # glasses: the head from near, each pair with every hat.
    [ValidateSet('clothes', 'angles', 'hands', 'glasses')] [string[]] $Sheets = @('clothes', 'angles', 'hands', 'glasses'),
    # Only these characters, for example Painter,Rocker. Everyone if it is empty.
    [string[]] $People = @()
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force
$folder = Join-Path (Get-ProjectRoot) 'Logs\Figures'
if (Test-Path $folder) { Get-ChildItem $folder -Filter *.png | Remove-Item }
$exitCode = Invoke-Unity -LogFile (Join-Path $folder 'unity.log') -Arguments @(
    '-executeMethod', 'DontMess.Editor.FigureSheet.Run', '-out', $folder, '-sheets', ($Sheets -join ','), '-people', ($People -join ','), '-quit')
Get-ChildItem $folder -Filter *.png | ForEach-Object { $_.FullName }
exit $exitCode
