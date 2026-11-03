[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$started = $false
$previousTelemetry = $env:Telemetry__OtlpEndpoint
Push-Location $repositoryRoot
try {
    if (!$NoBuild) {
        dotnet build CZone.sln --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    dotnet tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll verify-tests
    if ($LASTEXITCODE -ne 0) { throw 'Existing isolated SQL TLS/permissions must pass before API reference checks.' }
    $env:Telemetry__OtlpEndpoint = ''
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild
    $started = $true
    dotnet tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll --api-reference
    if ($LASTEXITCODE -ne 0) { throw 'API reference checks failed; see the safe assertion label.' }
    $settings = Get-Content (Join-Path $env:APPDATA 'Microsoft/UserSecrets/CZone.Identity.Api-tests/secrets.json') -Raw | ConvertFrom-Json
    foreach ($user in @(@{Name='admin';Key='Seed:AdminPassword';Role='Admin'},@{Name='cashier';Key='Seed:CashierPassword';Role='Cashier'},@{Name='inventory';Key='Seed:InventoryPassword';Role='InventoryManager'})) {
        $secure = ConvertTo-SecureString $settings.($user.Key) -AsPlainText -Force
        try {
            $credential = [PSCredential]::new($user.Name,$secure)
            $result = & (Join-Path $repositoryRoot 'examples/api/Read-CZoneApi.ps1') -ForTests -Credential $credential
            if ($result.Roles -notcontains $user.Role -or (($user.Role -eq 'InventoryManager') -ne ($null -eq $result.VisibleOrderCount))) { throw 'PowerShell example role/read scope differs.' }
            if ($result.ProductCount -gt 0 -and !$result.ProductETagChecked) { throw 'PowerShell example skipped a populated catalog detail.' }
            $result
        } finally { $credential=$null; $secure.Dispose() }
    }
    Write-Host 'PASS actual PowerShell API example for Admin, Cashier and InventoryManager. No password/token/customer row was printed.'
} finally {
    try { if ($started) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests } }
    finally { $env:Telemetry__OtlpEndpoint=$previousTelemetry; Pop-Location; $testLock.Dispose() }
}
