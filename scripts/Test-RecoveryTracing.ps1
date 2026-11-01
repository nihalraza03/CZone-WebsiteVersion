[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedApps = $false
$startedInfrastructure = $false
try {
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') verify-tests
    if ($LASTEXITCODE -ne 0) { throw 'Dedicated test database verification failed.' }
    $startedInfrastructure = $true
    & (Join-Path $PSScriptRoot 'Start-Observability.ps1')
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild -WithObservability
    $startedApps = $true
    Push-Location $repositoryRoot
    try {
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --recovery-tracing
        if ($LASTEXITCODE -ne 0) { throw 'Exported recovery trace checks failed; inspect the safe assertion label.' }
    } finally { Pop-Location }
} finally {
    try { if ($startedApps) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests } }
    finally {
        try { if ($startedInfrastructure) { & (Join-Path $PSScriptRoot 'Stop-Observability.ps1') } }
        finally { $testLock.Dispose() }
    }
}
