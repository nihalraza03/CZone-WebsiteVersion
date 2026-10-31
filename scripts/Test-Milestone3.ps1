[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [System.IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedHere = $false
try {
    & (Join-Path $PSScriptRoot 'Initialize-Databases.ps1') -ForTests -NoBuild:$NoBuild
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild
    $startedHere = $true
    Push-Location $repositoryRoot
    try {
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --milestone3
        if ($LASTEXITCODE -ne 0) { throw 'Milestone 3 checks failed; inspect the safe check label and .local/tests-*.log.' }
    }
    finally { Pop-Location }
}
finally {
    if ($startedHere) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests }
    $testLock.Dispose()
}
