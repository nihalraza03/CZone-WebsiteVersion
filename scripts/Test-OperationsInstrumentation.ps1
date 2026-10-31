[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
if (!$NoBuild) {
    dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}
dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --operations-unit
if ($LASTEXITCODE -ne 0) { throw 'Operations instrumentation checks failed.' }
