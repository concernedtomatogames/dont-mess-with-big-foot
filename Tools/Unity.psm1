# Shared by the scripts in this folder: finds the right Unity version and runs it without a window.

$ProjectRoot = Split-Path $PSScriptRoot -Parent

function Get-ProjectRoot { $ProjectRoot }

function Get-UnityPath {
    $versionFile = Join-Path $ProjectRoot 'ProjectSettings\ProjectVersion.txt'
    $version = (Select-String -Path $versionFile -Pattern '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value.Trim()
    $path = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
    if ($env:UNITY_PATH) { $path = $env:UNITY_PATH }
    if (-not (Test-Path $path)) { throw "Unity $version not found at $path. Install it or set UNITY_PATH." }
    $path
}

# The lock file stays behind after a crash. It only matters if an editor still holds it.
function Test-ProjectIsLocked {
    $lock = Join-Path $ProjectRoot 'Temp\UnityLockfile'
    if (-not (Test-Path $lock)) { return $false }
    try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Close() }
    catch { return Test-Path $lock }
    $false
}

# Runs Unity in batch mode and returns its exit code. Prints compile errors, which Unity hides in the log.
function Invoke-Unity {
    param([string[]] $Arguments, [string] $LogFile, [int] $TimeoutMinutes = 30)

    # Unity needs a few seconds to let go of the project after a previous run.
    $deadline = (Get-Date).AddSeconds(45)
    while (Test-ProjectIsLocked) {
        if ((Get-Date) -gt $deadline) { throw 'The project is open in the Unity editor. Close it and try again.' }
        Start-Sleep -Milliseconds 500
    }

    New-Item -ItemType Directory -Force (Split-Path $LogFile -Parent) | Out-Null
    $all = @('-batchmode', '-projectPath', $ProjectRoot, '-logFile', $LogFile) + $Arguments
    # Start-Process joins arguments with spaces without quoting them.
    $line = ($all | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $process = Start-Process (Get-UnityPath) -ArgumentList $line -PassThru -WindowStyle Hidden
    $null = $process.Handle # Without this, ExitCode is empty after the process ends.
    if (-not $process.WaitForExit($TimeoutMinutes * 60000)) {
        $process.Kill()
        throw "Unity did not finish in $TimeoutMinutes minutes. Log: $LogFile"
    }

    if (Test-Path $LogFile) {
        Select-String -Path $LogFile -Pattern 'error CS\d+' | ForEach-Object { $_.Line.Trim() } |
            Select-Object -Unique | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    }
    $process.ExitCode
}

Export-ModuleMember -Function Get-ProjectRoot, Get-UnityPath, Invoke-Unity
