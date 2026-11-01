[CmdletBinding()]
param([switch]$ForTests, [switch]$ProbeSql, [switch]$ForVisualStudio, [switch]$PassThru)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$profile = if ($ForTests) { 'tests' } else { 'development' }
$dataRoot = Join-Path $env:LOCALAPPDATA $(if ($ForTests) { 'CZoneTests' } else { 'CZone' })
$checks = [Collections.Generic.List[object]]::new()
function Add-Check([string]$Name, [bool]$Passed, [string]$Detail) {
    $checks.Add([pscustomobject]@{ Name=$Name; Passed=$Passed; Detail=$Detail })
    Write-Host "$(if ($Passed) {'PASS'} else {'FAIL'}) ${Name}: $Detail"
}
Push-Location $repositoryRoot
try {
    Add-Check 'Windows' ($env:OS -eq 'Windows_NT') 'This local profile requires Windows and DPAPI.'
    $expectedSdk = (Get-Content (Join-Path $repositoryRoot 'global.json') -Raw | ConvertFrom-Json).sdk.version
    $sdkOk = $false
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        $sdk = & dotnet --version 2>$null
        $sdkOk = $LASTEXITCODE -eq 0 -and "$sdk".Trim() -eq $expectedSdk
    }
    Add-Check 'SDK' $sdkOk "global.json requires $expectedSdk with roll-forward disabled."
    Write-Host "INFO Git: $(if (Get-Command git -ErrorAction SilentlyContinue) { 'installed' } else { 'not found; optional for building an extracted source archive' }). No repository is created or changed."
    $assetsOk = $true
    foreach ($asset in (Get-Content (Join-Path $repositoryRoot 'docs/frontend-assets.json') -Raw | ConvertFrom-Json)) {
        $assetPath = Join-Path $repositoryRoot ('src/CZone.Web/wwwroot/' + $asset.Path)
        if (!(Test-Path -LiteralPath $assetPath) -or (Get-FileHash -LiteralPath $assetPath -Algorithm SHA256).Hash -ne $asset.Sha256) { $assetsOk = $false }
    }
    Add-Check 'Local frontend assets' $assetsOk 'All pinned CSS/JS/font/license hashes must match docs/frontend-assets.json.'
    if ($sdkOk) {
        & dotnet dev-certs https --check --trust *> $null
        Add-Check 'Trusted HTTPS' ($LASTEXITCODE -eq 0) 'Checks the existing certificate; run dotnet dev-certs https --trust yourself if needed.'
    }
    if ($ForVisualStudio) {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
        $visualStudioOk = $false
        if (Test-Path -LiteralPath $vswhere) {
            $instances = & $vswhere -latest -products Microsoft.VisualStudio.Product.Community Microsoft.VisualStudio.Product.Professional Microsoft.VisualStudio.Product.Enterprise -requires Microsoft.VisualStudio.Workload.NetWeb -format json | ConvertFrom-Json
            foreach ($instance in $instances) { if ([version]$instance.installationVersion -ge [version]'18.0') { $visualStudioOk = $true } }
        }
        Add-Check 'Visual Studio' $visualStudioOk 'Visual Studio 2026 18.0+ with ASP.NET workload; owner-tested baseline is 18.11. IDE execution is a separate check.'
    }
    $secretFiles = @('Identity.Api','Inventory.Api','Orders.Api') | ForEach-Object { Join-Path $env:APPDATA "Microsoft/UserSecrets/CZone.$_-$profile/secrets.json" }
    if ($ForTests) { $secretFiles += Join-Path $env:APPDATA 'Microsoft/UserSecrets/CZone.Web-tests/secrets.json' }
    $present = @($secretFiles | Where-Object { Test-Path -LiteralPath $_ }).Count
    $localState = 'RecoveryRequired'
    if ($present -eq 0 -and !(Test-Path -LiteralPath $dataRoot)) { $localState = 'Fresh' }
    elseif ($present -eq $secretFiles.Count) {
        try {
            $configs = @($secretFiles | ForEach-Object { Get-Content -LiteralPath $_ -Raw | ConvertFrom-Json })
            foreach ($configuration in $configs) {
                if ($configuration.'LocalProfile:DataRoot' -ine $dataRoot) { throw 'Unexpected data root.' }
            }
            foreach ($configuration in $configs[0..2]) {
                if (!$configuration.'ConnectionStrings:Database' -or $configuration.'Jwt:ValidationCertificatePath' -ine (Join-Path $dataRoot 'jwt/validation.cer')) { throw 'Missing local configuration.' }
            }
            $signer = Get-Item -LiteralPath ('Cert:/CurrentUser/My/' + $configs[0].'Signing:CertificateThumbprint') -ErrorAction Stop
            if (!$signer.HasPrivateKey -or $signer.NotAfter -le (Get-Date)) { throw 'Signing key unavailable/expired.' }
            $validation = [Security.Cryptography.X509Certificates.X509Certificate2]::new((Join-Path $dataRoot 'jwt/validation.cer'))
            try { if ($validation.Thumbprint -ne $signer.Thumbprint) { throw 'Signing/validation key mismatch.' } } finally { $validation.Dispose() }
            $phonePath = Join-Path $dataRoot 'Orders/keys/phone-keys.json'
            if ($configs[2].'Encryption:KeyFile' -ine $phonePath) { throw 'Missing phone key configuration.' }
            $ring = Get-Content -LiteralPath $phonePath -Raw | ConvertFrom-Json
            if (!$ring.activeKeyId -or @($ring.keys | Where-Object id -eq $ring.activeKeyId).Count -ne 1) { throw 'Active phone key missing.' }
            Add-Type -AssemblyName System.Security
            foreach ($key in $ring.keys) {
                $clear = [Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($key.protectedKey), [Text.Encoding]::UTF8.GetBytes('CZone.PhoneKeys.v1'), [Security.Cryptography.DataProtectionScope]::CurrentUser)
                try { if ($clear.Length -ne 32) { throw 'Invalid phone key.' } } finally { [Array]::Clear($clear,0,$clear.Length) }
            }
            $localState = 'Configured'
        } catch { $localState = 'RecoveryRequired' } # Never echo a malformed secret/key value or an exception body.
    }
    Add-Check 'Local material' ($localState -ne 'RecoveryRequired') "$localState. Missing/mismatched configured keys or partial secrets require recovery; they will not be regenerated."
    $ports = if ($ForTests) { 7110..7113 } else { 7100..7103 }
    $portsInUse = @([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -in $ports } | ForEach-Object Port | Sort-Object -Unique)
    Write-Host "INFO App ports in use: $(if ($portsInUse.Count) { $portsInUse -join ',' } else { 'none' }). No processes will be stopped."
    $sql = $null
    $canInitialize = $false
    if ($ProbeSql -and $sdkOk) {
        $tool = Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll'
        if (!(Test-Path -LiteralPath $tool)) {
            Write-Host 'Building the setup inspector (repository outputs only).'
            & dotnet restore (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/CZone.DatabaseSetup.csproj') --locked-mode
            if ($LASTEXITCODE -ne 0) { throw 'Setup inspector restore failed.' }
            & dotnet build (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/CZone.DatabaseSetup.csproj') --no-restore
            if ($LASTEXITCODE -ne 0) { throw 'Setup inspector build failed.' }
        }
        $mode = if ($ForTests) { 'inspect-tests' } else { 'inspect' }
        $inspection = & dotnet $tool $mode
        if ($LASTEXITCODE -eq 0) {
            $sql = $inspection | ConvertFrom-Json
            Add-Check 'SQL TLS' ([bool]$sql.TrustedEncryptedTcp) 'Pinned IPv4 loopback, trusted certificate, encryption; current Windows SQL setup identity.'
            $existing = @($sql.Databases | Where-Object Exists).Count
            $logins = @($sql.Databases | Where-Object LoginExists).Count
            $owned = @($sql.Databases | Where-Object { $_.Exists -and $_.Owned }).Count
            $canInitialize = $localState -in @('Fresh','Configured') -and $existing -eq 0 -and $logins -eq 0
            $existingReady = $localState -eq 'Configured' -and $existing -eq 3 -and $owned -eq 3 -and $logins -eq 3
            Add-Check 'SQL/local ownership' ($canInitialize -or $existingReady) "Existing databases=$existing, matching ownership markers=$owned, expected logins=$logins. Existing server state without matching local material requires recovery."
            if ($existingReady) {
                $verify = if ($ForTests) { 'verify-tests' } else { 'verify' }
                & dotnet $tool $verify
                Add-Check 'Restricted API connections' ($LASTEXITCODE -eq 0) 'All three configured service connections must pass strict TLS and schema isolation.'
            }
        } else { Add-Check 'SQL TLS' $false 'Trusted setup connection failed. Inspect SQL/TLS/setup permissions; no server setting was changed.' }
    }
    $result = [pscustomobject]@{ Profile=$profile; LocalState=$localState; SqlProbed=[bool]$ProbeSql; CanInitialize=$canInitialize; PortsInUse=$portsInUse; Passed=(@($checks | Where-Object { !$_.Passed }).Count -eq 0); Checks=$checks; Sql=$sql }
    if (!$ProbeSql) { Write-Host 'INFO SQL is unverified. Add -ProbeSql before initializing or claiming connectivity.' }
    if (!$result.Passed) { throw 'Environment checks failed. Restore missing material or fix the reported prerequisite; no CZone initialization was performed.' }
    if ($PassThru) { return $result }
} finally { Pop-Location }
