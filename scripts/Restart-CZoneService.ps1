[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidateSet('Identity.Api','Inventory.Api','Orders.Api')][string]$Service, [switch]$ForTests,
    [switch]$StopOnly,
    [ValidateSet('after-reserve','after-confirming','after-commit')][string]$ClearTestBarrier,
    [ValidateRange(0,10)][int]$DelaySeconds = 0)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'AppSet.ps1')
$stateFile = Join-Path $repositoryRoot $(if ($ForTests) { '.local/test-processes.json' } else { '.local/processes.json' })
$operationLock = [System.IO.File]::Open((Join-Path $repositoryRoot '.local/startup.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousProfile = $env:CZONE_TEST_PROFILE
$previousTelemetry = $env:Telemetry__OtlpEndpoint
$previousMail = $env:Mail__Transport
try {
    if ($StopOnly -and (!$ForTests -or $DelaySeconds -gt 0 -or $ClearTestBarrier)) { throw 'StopOnly is supported only for isolated tests, without delay/barrier options.' }
    if ($ClearTestBarrier -and (!$ForTests -or $Service -ne 'Orders.Api')) { throw 'Fault barriers are supported only for isolated Orders tests.' }
    if ($DelaySeconds -gt 0 -and !$ForTests) { throw 'Delayed restarts are supported only for isolated tests.' }
    if (!(Test-Path -LiteralPath $stateFile)) { throw 'Start a recorded CZone app set first.' }
    $entries = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
    $entry = $entries | Where-Object Name -eq "CZone.$Service"
    if (!$entry) { throw 'Service is not recorded in this app set.' }
    $process = Get-Process -Id $entry.Pid -ErrorAction SilentlyContinue
    if ($process) {
        $command = (Get-CimInstance Win32_Process -Filter "ProcessId = $($entry.Pid)").CommandLine
        if ($process.StartTime.ToUniversalTime().Ticks.ToString() -ne $entry.StartedUtcTicks -or $process.ProcessName -ne 'dotnet' -or !$command -or !$command.Contains($entry.Dll)) { throw 'Refusing to stop a process whose recorded ownership no longer matches.' }
        Stop-Process -Id $entry.Pid
        $null = $process.WaitForExit(10000)
        if (!$process.HasExited) { throw 'The recorded service did not stop.' }
    }
    if ($StopOnly) {
        Write-Host "Stopped the recorded isolated $($entry.Name); ownership state retained for restart or app-set shutdown."
        return
    }
    if ($ClearTestBarrier) {
        $barrier = Join-Path $env:LOCALAPPDATA "CZoneTests/fault-barriers/$ClearTestBarrier.pause"
        if (Test-Path -LiteralPath $barrier) { Remove-Item -LiteralPath $barrier }
    }
    if ($DelaySeconds -gt 0) { Start-Sleep -Seconds $DelaySeconds }
    $app = @(Get-CZoneApps $repositoryRoot -ForTests:$ForTests) | Where-Object Name -eq $entry.Name
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:CZONE_TEST_PROFILE = if ($ForTests) { 'true' } else { $null }
    if ($entry.WithObservability) {
        $env:Telemetry__OtlpEndpoint = 'http://127.0.0.1:4317'
        $env:Mail__Transport = 'LocalSmtp'
    }
    $logPrefix = if ($ForTests) { 'tests-' } else { '' }
    # Append restart output to a separate file so interrupted-operation diagnostics are retained.
    $restartId = [Guid]::NewGuid().ToString('N').Substring(0,8)
    $next = Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @('"' + $app.Dll + '"', '--urls', "https://localhost:$($app.Port)") -WorkingDirectory $app.Directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $repositoryRoot ".local/$logPrefix$($app.Name)-$restartId.log") -RedirectStandardError (Join-Path $repositoryRoot ".local/$logPrefix$($app.Name)-$restartId.error.log")
    $entry.Pid = $next.Id
    $entry.StartedUtcTicks = $next.StartTime.ToUniversalTime().Ticks.ToString()
    ConvertTo-Json -InputObject @($entries) | Set-Content -LiteralPath $stateFile -Encoding UTF8
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while ((Get-CZoneHttpStatus "https://localhost:$($app.Port)/health/live") -ne 200) {
        if ($next.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw 'Restart did not become live; ownership state is retained for shutdown.' }
        Start-Sleep -Milliseconds 200
    }
    Write-Host "Restarted $($app.Name) with recorded ownership; live=200."
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:CZONE_TEST_PROFILE = $previousProfile
    $env:Telemetry__OtlpEndpoint = $previousTelemetry
    $env:Mail__Transport = $previousMail
    $operationLock.Dispose()
}
