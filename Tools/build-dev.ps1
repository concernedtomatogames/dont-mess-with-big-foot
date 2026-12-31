<#
.SYNOPSIS
Makes the development build that Santiago plays, always in Builds/Development, and the desktop shortcut to it.
build.bat runs it. Exits with 0 if it works, 1 if not.
.DESCRIPTION
The shortcut always opens the same path, so it always runs the newest development build.
#>
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'Unity.psm1') -Force
$root = Get-ProjectRoot
$game = Join-Path $root 'Builds\Development\DontMess.exe'

try {
    if (Get-Process DontMess -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $game }) {
        throw 'The development version of the game is open. Close it and try again.'
    }

    $commit = git -C $root log -1 --format='%h %s'
    Write-Host "Building the development version of: $commit"
    Write-Host 'This takes a few minutes, more the first time.'

    # Unity adds the settings of some packages to this file for each build, and leaves them there.
    $settings = Join-Path $root 'ProjectSettings\ProjectSettings.asset'
    $before = [IO.File]::ReadAllBytes($settings)
    $started = Get-Date
    try { & (Join-Path $PSScriptRoot 'build.ps1') -Kind Development }
    finally { [IO.File]::WriteAllBytes($settings, $before) }
    if ($LASTEXITCODE -ne 0) { throw 'The build failed. See the message above.' }
    if (-not (Test-Path $game)) { throw "Unity says that it worked, but there is no game at $game" }
    Set-Content (Join-Path $root 'Builds\Development\version.txt') "$commit, built $(Get-Date -Format 'yyyy-MM-dd HH:mm')" -Encoding UTF8
    Write-Host ('Built in {0:m\:ss}: {1}' -f ((Get-Date) - $started), $game)

    if ($root -like '*\.claude\worktrees\*') {
        Write-Host 'This is a worktree, so the shortcut on the desktop stays as it is.'
        exit 0
    }

    $link = Join-Path ([Environment]::GetFolderPath('Desktop')) "Don't Mess With Big Foot (dev).lnk"
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    $shortcut.TargetPath = $game
    $shortcut.WorkingDirectory = Split-Path $game -Parent
    $shortcut.IconLocation = "$game,0"
    $shortcut.Description = 'The newest development build. build.bat updates it.'
    $shortcut.Save()
    Write-Host "Shortcut: $link"
    exit 0
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
