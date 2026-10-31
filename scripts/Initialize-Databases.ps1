[CmdletBinding()]
param([switch]$ForTests, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$previousProfile = $env:CZONE_TEST_PROFILE
$profile = if ($ForTests) { 'tests' } else { 'development' }
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$setupLock = [System.IO.File]::Open((Join-Path $repositoryRoot ".local/database-setup-$profile.lock"), 'OpenOrCreate', 'ReadWrite', 'None')
try {
    & (Join-Path $PSScriptRoot 'Initialize-LocalSecrets.ps1') -ForTests:$ForTests
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln')
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
    $mode = if ($ForTests) { 'provision-tests' } else { 'provision' }
    dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') $mode
    if ($LASTEXITCODE -ne 0) { throw 'Provisioning or credential isolation failed. No database was deleted.' }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:CZONE_TEST_PROFILE = if ($ForTests) { 'true' } else { $null }
    foreach ($service in @('Identity', 'Inventory', 'Orders')) {
        $database = "CZone${service}" + $(if ($ForTests) { 'TestDb' } else { 'Db' })
        $connection = "Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=$database;Integrated Security=True;Encrypt=True;TrustServerCertificate=False"
        dotnet tool run dotnet-ef database update --project (Join-Path $repositoryRoot "src/CZone.$service.Api") --no-build --connection $connection
        if ($LASTEXITCODE -ne 0) { throw "$service migration failed." }
    }
    foreach ($service in @('Identity', 'Inventory')) {
        dotnet (Join-Path $repositoryRoot "src/CZone.$service.Api/bin/Debug/net10.0/CZone.$service.Api.dll") --seed
        if ($LASTEXITCODE -ne 0) { throw "$service synthetic seed failed." }
    }
    Write-Host "PASS $profile databases migrated, restricted credentials verified, and synthetic seeds preserved/created."
}
finally {
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $env:CZONE_TEST_PROFILE = $previousProfile
    $setupLock.Dispose()
}
