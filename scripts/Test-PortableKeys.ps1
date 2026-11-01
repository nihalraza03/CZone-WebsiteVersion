[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
Push-Location $repositoryRoot
try {
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --portable-keys
    if ($LASTEXITCODE -ne 0) { throw 'Portable-key checks failed; inspect the safe assertion label.' }
    Write-Host 'Synthetic local key proof only. No SQL, application startup, active key replacement or fresh-user recovery is claimed.'
} finally { Pop-Location }
