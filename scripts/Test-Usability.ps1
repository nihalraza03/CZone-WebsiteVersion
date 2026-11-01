[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedHere = $false
try {
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') verify-tests
    if ($LASTEXITCODE -ne 0) { throw 'Dedicated test database verification failed.' }
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild
    $startedHere = $true
    Push-Location $repositoryRoot
    try {
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --usability
        if ($LASTEXITCODE -ne 0) { throw 'Usability checks failed; inspect the safe check label and test logs.' }
    } finally { Pop-Location }
} finally {
    if ($startedHere) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests }
    $testLock.Dispose()
}
