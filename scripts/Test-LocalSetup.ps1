[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$proofRoot = Join-Path $repositoryRoot ('.local/setup-checks/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $proofRoot -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$oldAppData = $env:APPDATA
$oldLocalAppData = $env:LOCALAPPDATA
function Invoke-SetupCase([string]$Name, [string]$Script, [string[]]$Arguments, [int]$Expected) {
    $log = Join-Path $proofRoot ($Name + '.log')
    $errorLog = Join-Path $proofRoot ($Name + '.error.log')
    $parameters = @('-NoProfile','-ExecutionPolicy','RemoteSigned','-File',('"' + (Join-Path $PSScriptRoot $Script) + '"')) + $Arguments
    $process = Start-Process powershell.exe -ArgumentList $parameters -WorkingDirectory $repositoryRoot -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $log -RedirectStandardError $errorLog
    if ($process.ExitCode -ne $Expected) { throw "Setup case $Name expected exit $Expected; got $($process.ExitCode). Inspect its private log." }
    Write-Host "PASS $Name (exit $Expected as expected)."
}
try {
    Push-Location $repositoryRoot
    try {
        if (!$NoBuild) {
            dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
            if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
        }
        dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') verify-tests
        if ($LASTEXITCODE -ne 0) { throw 'Isolated test SQL verification failed.' }
        $env:APPDATA = Join-Path $proofRoot 'simulated-user/AppData'
        $env:LOCALAPPDATA = Join-Path $proofRoot 'simulated-user/Local'
        New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA -Force | Out-Null
        Invoke-SetupCase 'empty-local-inspection' 'Test-CZoneEnvironment.ps1' @('-ForTests') 0
        Invoke-SetupCase 'existing-sql-with-missing-local-state' 'Setup-CZone.ps1' @('-Initialize','-ForTests','-NoBuild') 1
        $secretRoot = Join-Path $env:APPDATA 'Microsoft/UserSecrets'
        if (Test-Path -LiteralPath $secretRoot) { throw 'Refused setup generated private configuration.' }
        $partial = Join-Path $secretRoot 'CZone.Identity.Api-tests/secrets.json'
        New-Item -ItemType Directory -Path (Split-Path $partial -Parent) -Force | Out-Null
        '{}' | Set-Content -LiteralPath $partial -Encoding UTF8
        Invoke-SetupCase 'partial-local-state-refused' 'Setup-CZone.ps1' @('-Initialize','-ForTests','-NoBuild') 1
        if (@(Get-ChildItem -LiteralPath $secretRoot -Recurse -File).Count -ne 1 -or (Test-Path (Join-Path $env:LOCALAPPDATA 'CZoneTests'))) { throw 'Partial-state refusal changed private state.' }
        $env:APPDATA = $oldAppData
        $env:LOCALAPPDATA = $oldLocalAppData
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --setup-repeat
        if ($LASTEXITCODE -ne 0) { throw 'Repeat-setup preservation check failed.' }
        Write-Host 'PASS simulated missing/partial-state guards and two existing-profile setup passes. Fresh Windows installation is not claimed.'
    } finally { Pop-Location }
} finally {
    $env:APPDATA = $oldAppData
    $env:LOCALAPPDATA = $oldLocalAppData
    $testLock.Dispose()
}
