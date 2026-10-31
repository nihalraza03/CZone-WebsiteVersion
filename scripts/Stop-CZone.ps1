[CmdletBinding()]
param([switch]$ForTests)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$stateFile = Join-Path $repositoryRoot $(if ($ForTests) { '.local/test-processes.json' } else { '.local/processes.json' })
if (!(Test-Path -LiteralPath $stateFile)) { Write-Host 'No CZone app set is recorded.'; return }
$entries = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
foreach ($entry in $entries) {
    $process = Get-Process -Id $entry.Pid -ErrorAction SilentlyContinue
    if (!$process) { continue }
    $command = (Get-CimInstance Win32_Process -Filter "ProcessId = $($entry.Pid)").CommandLine
    if ($process.StartTime.ToUniversalTime().Ticks.ToString() -ne $entry.StartedUtcTicks -or $process.ProcessName -ne 'dotnet' -or !$command -or !$command.Contains($entry.Dll)) {
        throw "Refusing to stop PID $($entry.Pid): it no longer matches the recorded CZone process. State file retained."
    }
    Stop-Process -Id $entry.Pid
    $process.WaitForExit(10000) | Out-Null
    if (!$process.HasExited) { throw "PID $($entry.Pid) did not stop. State file retained." }
    Write-Host "Stopped $($entry.Name) (PID $($entry.Pid))."
}
Remove-Item -LiteralPath $stateFile
