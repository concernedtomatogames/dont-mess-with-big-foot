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

# The processors to use for that many threads, as a bit mask. Windows lists the two halves of a core next to each other, so
# the first threads go to different cores. With the first two processors, a whole build ran on a single core.
function Get-ThreadMask([int] $Threads) {
    $processors = [Environment]::ProcessorCount
    $cores = (Get-CimInstance Win32_Processor | Measure-Object NumberOfCores -Sum).Sum
    $order = @(0..($processors - 1))
    if ($processors -eq 2 * $cores) { $order = @($order | Where-Object { $_ % 2 -eq 0 }) + @($order | Where-Object { $_ % 2 -eq 1 }) }
    $mask = [long] 0
    $order | Select-Object -First $Threads | ForEach-Object { $mask = $mask -bor ([long] 1 -shl $_) }
    $mask
}

# Runs Unity in batch mode and returns its exit code. Prints compile errors, which Unity hides in the log.
function Invoke-Unity {
    param(
        [string[]] $Arguments, [string] $LogFile, [int] $TimeoutMinutes = 30,
        # Processor threads Unity may use, 0 for all. Each one compiles something of its own, so fewer need less memory.
        [int] $Threads = 0
    )

    # Unity needs a few seconds to let go of the project after a previous run.
    $deadline = (Get-Date).AddSeconds(45)
    while (Test-ProjectIsLocked) {
        if ((Get-Date) -gt $deadline) { throw 'The project is open in the Unity editor. Close it and try again.' }
        Start-Sleep -Milliseconds 500
    }

    New-Item -ItemType Directory -Force (Split-Path $LogFile -Parent) | Out-Null
    $all = @('-batchmode', '-projectPath', $ProjectRoot, '-logFile', $LogFile) + $Arguments
    if ($Threads -gt 0) { $all += @('-job-worker-count', "$Threads") }
    # Start-Process joins arguments with spaces without quoting them.
    $line = ($all | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
    # Unity and the compilers it starts inherit the limit from this process.
    $self = [Diagnostics.Process]::GetCurrentProcess()
    $before = $self.ProcessorAffinity
    try {
        if ($Threads -gt 0 -and $Threads -lt [Environment]::ProcessorCount) {
            $self.ProcessorAffinity = [IntPtr] (Get-ThreadMask $Threads)
        }
        $process = Start-Process (Get-UnityPath) -ArgumentList $line -PassThru -WindowStyle Hidden
    }
    finally { $self.ProcessorAffinity = $before }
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
