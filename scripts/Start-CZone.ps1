[CmdletBinding()]
param([switch]$NoBuild, [switch]$ForTests, [switch]$WithObservability)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'AppSet.ps1')
$stateDirectory = Join-Path $repositoryRoot '.local'
$stateFile = Join-Path $stateDirectory $(if ($ForTests) { 'test-processes.json' } else { 'processes.json' })
$logPrefix = if ($ForTests) { 'tests-' } else { '' }
New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null
# A second startup must not overwrite the first startup's process ownership file.
$startupLock = [System.IO.File]::Open((Join-Path $stateDirectory 'startup.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$started = @()
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousProfile = $env:CZONE_TEST_PROFILE
$previousTelemetry = $env:Telemetry__OtlpEndpoint
$previousMail = $env:Mail__Transport
try {
    if (Test-Path -LiteralPath $stateFile) { throw 'An app-set state file exists. Run scripts/Stop-CZone.ps1 before starting again.' }
    dotnet dev-certs https --check --trust
    if ($LASTEXITCODE -ne 0) { throw 'A trusted HTTPS development certificate is required. Run dotnet dev-certs https --trust.' }
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln')
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    $apps = @(Get-CZoneApps $repositoryRoot -ForTests:$ForTests)
    foreach ($app in $apps) {
        if (!(Test-Path -LiteralPath $app.Dll)) { throw "Build output is missing: $($app.Name). Run dotnet build." }
        $listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $app.Port)
        try { $listener.Start() } finally { $listener.Stop() }
    }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:CZONE_TEST_PROFILE = if ($ForTests) { 'true' } else { $null }
    if ($WithObservability) {
        $env:Telemetry__OtlpEndpoint = 'http://127.0.0.1:4317'
        $env:Mail__Transport = 'LocalSmtp'
    }
    foreach ($app in $apps) {
        $process = Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @('"' + $app.Dll + '"', '--urls', "https://localhost:$($app.Port)") -WorkingDirectory $app.Directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $stateDirectory "$logPrefix$($app.Name).log") -RedirectStandardError (Join-Path $stateDirectory "$logPrefix$($app.Name).error.log")
        $started += [pscustomobject]@{ Name = $app.Name; Pid = $process.Id; StartedUtcTicks = $process.StartTime.ToUniversalTime().Ticks.ToString(); Dll = $app.Dll; WithObservability = [bool]$WithObservability }
        ConvertTo-Json -InputObject @($started) | Set-Content -LiteralPath $stateFile -Encoding UTF8
    }
    foreach ($app in $apps) {
        $deadline = [DateTime]::UtcNow.AddSeconds(45)
        while ((Get-CZoneHttpStatus "https://localhost:$($app.Port)/health/live") -ne 200) {
            $entry = $started | Where-Object Name -eq $app.Name
            if (!(Get-Process -Id $entry.Pid -ErrorAction SilentlyContinue) -or [DateTime]::UtcNow -gt $deadline) { throw "$($app.Name) failed to start. Inspect .local/$($app.Name).error.log and .log." }
            Start-Sleep -Milliseconds 250
        }
        $ready = Get-CZoneHttpStatus "https://localhost:$($app.Port)/health/ready"
        Write-Host "$($app.Name): live=200, ready=$ready"
    }
    Write-Host "Open https://localhost:$($apps[0].Port) . Ready=200 means the configured local database probe succeeded."
    Write-Host 'Logs: .local/*.log . Stop: .\scripts\Stop-CZone.ps1'
}
catch {
    # Only roll back processes recorded by this particular attempt.
    if ($started.Count -gt 0) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests:$ForTests }
    throw
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:CZONE_TEST_PROFILE = $previousProfile
    $env:Telemetry__OtlpEndpoint = $previousTelemetry
    $env:Mail__Transport = $previousMail
    $startupLock.Dispose()
}
