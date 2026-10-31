[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedHere = $false
try {
    & (Join-Path $PSScriptRoot 'Start-Observability.ps1')
    & (Join-Path $PSScriptRoot 'Initialize-Databases.ps1') -ForTests -NoBuild:$NoBuild
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild -WithObservability
    $startedHere = $true
    Push-Location $repositoryRoot
    try {
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --operations-live
        if ($LASTEXITCODE -ne 0) { throw 'Live operational checks failed; inspect the safe assertion label.' }
    } finally { Pop-Location }
} finally {
    if ($startedHere) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests }
    $testLock.Dispose()
}
