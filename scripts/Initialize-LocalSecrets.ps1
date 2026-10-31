[CmdletBinding()]
param([switch]$ForTests)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$profile = if ($ForTests) { 'tests' } else { 'development' }
$dataRoot = Join-Path $env:LOCALAPPDATA $(if ($ForTests) { 'CZoneTests' } else { 'CZone' })

function New-CZonePassword {
    $bytes = New-Object byte[] 32
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    return [Convert]::ToBase64String($bytes) + 'aA1!'
}

foreach ($service in @('Identity', 'Inventory', 'Orders')) {
    $id = "CZone.$service.Api-$profile"
    $secretFile = Join-Path $env:APPDATA "Microsoft/UserSecrets/$id/secrets.json"
    # Preserve existing credentials across restarts. Rotation is a separate explicit operation.
    if (Test-Path -LiteralPath $secretFile) {
        $existing = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
        if ($existing.'ConnectionStrings:Database') { Write-Host "Preserved $service local configuration."; continue }
    }
    $login = 'czone_' + $service.ToLowerInvariant() + $(if ($ForTests) { '_test_app' } else { '_app' })
    $database = "CZone${service}" + $(if ($ForTests) { 'TestDb' } else { 'Db' })
    $password = New-CZonePassword
    $settings = @{ 'ConnectionStrings:Database' = "Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=$database;User ID=$login;Password=$password;Encrypt=True;TrustServerCertificate=False;Connect Timeout=5" }
    if ($service -eq 'Identity') {
        $settings['Seed:AdminPassword'] = New-CZonePassword
        $settings['Seed:InventoryPassword'] = New-CZonePassword
        $settings['Seed:CashierPassword'] = New-CZonePassword
    }
    # Bulk input keeps passwords out of process arguments, tracked files and output.
    $settings | ConvertTo-Json -Compress | dotnet user-secrets set --id $id
    if ($LASTEXITCODE -ne 0) { throw "Could not save $service user-secrets." }
    Write-Host "Created $service local credentials outside the repository. Passwords were not printed."
}

$identitySecretFile = Join-Path $env:APPDATA "Microsoft/UserSecrets/CZone.Identity.Api-$profile/secrets.json"
$identitySecrets = Get-Content -LiteralPath $identitySecretFile -Raw | ConvertFrom-Json
$thumbprint = $identitySecrets.'Signing:CertificateThumbprint'
$keyDirectory = Join-Path $dataRoot 'jwt'
$publicCertificate = Join-Path $keyDirectory 'validation.cer'
if ($thumbprint) {
    $certificate = Get-Item -LiteralPath "Cert:/CurrentUser/My/$thumbprint" -ErrorAction SilentlyContinue
    if (!$certificate -or !$certificate.HasPrivateKey) { throw 'The configured JWT private key is missing. Restore the certificate; do not regenerate it automatically.' }
}
else {
    if (Test-Path -LiteralPath $publicCertificate) { throw 'JWT public key exists without signing configuration. Restore the matching private key/configuration before continuing.' }
    $certificate = New-SelfSignedCertificate -Type Custom -Subject "CN=CZone Identity signing $profile" -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyUsage DigitalSignature -KeyExportPolicy Exportable -CertStoreLocation Cert:/CurrentUser/My -FriendlyName "CZone Identity JWT signing $profile" -NotAfter (Get-Date).AddYears(1)
}
if ($certificate.NotAfter -le (Get-Date)) { throw 'The JWT signing certificate expired. Plan explicit rotation; it was not replaced.' }
New-Item -ItemType Directory -Path $keyDirectory -Force | Out-Null
Export-Certificate -Cert $certificate -FilePath $publicCertificate -Force | Out-Null
foreach ($service in @('Identity', 'Inventory', 'Orders')) {
    $settings = @{ 'Jwt:ValidationCertificatePath' = $publicCertificate; 'LocalProfile:DataRoot' = $dataRoot }
    if ($ForTests) { $settings['Jwt:Issuer'] = 'https://czone.tests.invalid'; $settings['Jwt:Audience'] = 'czone-tests-api'; $settings['Web:BaseUrl'] = 'https://localhost:7110' }
    $settings | ConvertTo-Json -Compress | dotnet user-secrets set --id "CZone.$service.Api-$profile"
    if ($LASTEXITCODE -ne 0) { throw 'Could not save JWT validation configuration.' }
}
$machineSecret = $identitySecrets.'Seed:OrdersServiceSecret'
if (!$machineSecret) { $machineSecret = New-CZonePassword }
@{ 'Signing:CertificateThumbprint' = $certificate.Thumbprint; 'Seed:OrdersServiceSecret' = $machineSecret } | ConvertTo-Json -Compress | dotnet user-secrets set --id "CZone.Identity.Api-$profile"
if ($LASTEXITCODE -ne 0) { throw 'Could not save Identity signing/service configuration.' }
@{ 'Identity:ClientId' = 'czone-orders'; 'Identity:ClientSecret' = $machineSecret } | ConvertTo-Json -Compress | dotnet user-secrets set --id "CZone.Orders.Api-$profile"
if ($LASTEXITCODE -ne 0) { throw 'Could not save Orders machine credentials.' }
Write-Host 'JWT signing key preserved in the user certificate store. Other APIs received its public certificate only. No key or credential was printed.'
if ($ForTests) {
    @{ 'Services:Identity' = 'https://localhost:7111'; 'Services:Inventory' = 'https://localhost:7112'; 'Services:Orders' = 'https://localhost:7113'; 'LocalProfile:DataRoot' = $dataRoot } | ConvertTo-Json -Compress | dotnet user-secrets set --id 'CZone.Web-tests'
    if ($LASTEXITCODE -ne 0) { throw 'Could not save isolated MVC test configuration.' }
}
