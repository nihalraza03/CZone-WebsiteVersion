[CmdletBinding()]
param([switch]$NoBuild, [switch]$WithRuntime)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedApps = $false
try {
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') verify-tests
    if ($LASTEXITCODE -ne 0) { throw 'Dedicated test database verification failed.' }
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild
    $startedApps = $true
    Push-Location $repositoryRoot
    try {
        $mode = if ($WithRuntime) { '--recovery-runtime' } else { '--recovery-snapshot' }
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') $mode
        if ($LASTEXITCODE -ne 0) { throw 'Recovery snapshot checks failed; see the safe assertion and retained private proof directory.' }
    } finally { Pop-Location }
} finally {
    try { if ($startedApps) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests } }
    finally { $testLock.Dispose() }
}
