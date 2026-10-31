#Requires -RunAsAdministrator
[CmdletBinding()]
param([switch]$Apply, [switch]$EnableSqlLogins)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$connectionCheck = Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll'
if ($Apply -and !(Test-Path -LiteralPath $connectionCheck)) {
    throw 'Build the setup connection checker first: dotnet build tools/CZone.DatabaseSetup'
}

# Only the local default development instance is supported. No firewall rules are added.
$instanceId = (Get-ItemProperty -LiteralPath 'HKLM:/SOFTWARE/Microsoft/Microsoft SQL Server/Instance Names/SQL').MSSQLSERVER
if (!$instanceId) { throw 'The default MSSQLSERVER instance was not found.' }
$sqlPath = "HKLM:/SOFTWARE/Microsoft/Microsoft SQL Server/$instanceId/MSSQLServer"
$networkPath = "$sqlPath/SuperSocketNetLib"
$tcpPath = "$networkPath/Tcp"
$service = Get-CimInstance Win32_Service -Filter "Name='MSSQLSERVER'"
if (!$service) { throw 'MSSQLSERVER service was not found.' }
$ipKeys = @(Get-ChildItem -LiteralPath $tcpPath | Where-Object PSChildName -ne 'IPAll')
$loopback = @($ipKeys | Where-Object { (Get-ItemProperty -LiteralPath $_.PSPath).IpAddress -in @('127.0.0.1', '::1') })
if ($loopback.Count -eq 0) { throw 'SQL has no loopback IP configuration. Inspect SQL Server Configuration Manager before applying changes.' }

Write-Host "Instance: $instanceId; service account: $($service.StartName)"
Write-Host 'Plan: create/reuse a CZone development TLS certificate; trust its public certificate locally; grant SQL read access to its private key.'
Write-Host 'Bind that certificate, require encryption, enable TCP 1433 on loopback IPs only, and restart MSSQLSERVER.'
if ($EnableSqlLogins) { Write-Host 'Also enable mixed authentication for separate restricted CZone SQL logins. This does not enable or use sa.' }
if (!$Apply) { Write-Host 'Preview only. To apply this local development setup, add -Apply (and -EnableSqlLogins for the CZone app credentials).'; return }

$backupDirectory = Join-Path $env:ProgramData ('CZone/sql-setup/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $backupDirectory -Force | Out-Null
$backupFile = Join-Path $backupDirectory 'MSSQLServer-before.reg'
& reg.exe export "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\$instanceId\MSSQLServer" $backupFile /y | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Registry backup failed; no changes applied.' }
Write-Host "Rollback backup: $backupFile"
$rootStore = $null
$newTrust = $false
try {
    $certificate = Get-ChildItem Cert:/LocalMachine/My | Where-Object { $_.FriendlyName -eq 'CZone local SQL development' -and $_.NotAfter -gt (Get-Date).AddDays(30) -and $_.HasPrivateKey } | Sort-Object NotAfter -Descending | Select-Object -First 1
    if (!$certificate) {
        $dnsNames = @($env:COMPUTERNAME, [System.Net.Dns]::GetHostEntry('').HostName, 'localhost') | Select-Object -Unique
        $certificate = New-SelfSignedCertificate -Type SSLServerAuthentication -Subject "CN=$env:COMPUTERNAME" -DnsName $dnsNames -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeySpec KeyExchange -Provider 'Microsoft RSA SChannel Cryptographic Provider' -KeyExportPolicy NonExportable -CertStoreLocation Cert:/LocalMachine/My -FriendlyName 'CZone local SQL development' -NotAfter (Get-Date).AddYears(1)
    }
    $privateKey = $certificate.PrivateKey
    if ($privateKey -isnot [System.Security.Cryptography.RSACryptoServiceProvider] -or $privateKey.CspKeyContainerInfo.KeyNumber -ne 'Exchange') { throw 'Certificate must use a legacy CSP exchange key, as required by SQL Server.' }
    $keyFile = Join-Path $env:ProgramData ('Microsoft/Crypto/RSA/MachineKeys/' + $privateKey.CspKeyContainerInfo.UniqueKeyContainerName)
    $acl = Get-Acl -LiteralPath $keyFile
    $acl.AddAccessRule([System.Security.AccessControl.FileSystemAccessRule]::new($service.StartName, 'Read', 'Allow'))
    Set-Acl -LiteralPath $keyFile -AclObject $acl

    # Trust the public certificate only. Never export the private key into the repository.
    $publicCertificate = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($certificate.RawData)
    $rootStore = [System.Security.Cryptography.X509Certificates.X509Store]::new('Root', 'LocalMachine')
    $rootStore.Open('ReadWrite')
    if ($rootStore.Certificates.Find('FindByThumbprint', $certificate.Thumbprint, $false).Count -eq 0) {
        $rootStore.Add($publicCertificate)
        $newTrust = $true
    }
    Set-ItemProperty -LiteralPath $networkPath -Name Certificate -Value $certificate.Thumbprint.ToLowerInvariant()
    Set-ItemProperty -LiteralPath $networkPath -Name ForceEncryption -Value 1
    Set-ItemProperty -LiteralPath $tcpPath -Name Enabled -Value 1
    Set-ItemProperty -LiteralPath $tcpPath -Name ListenOnAllIPs -Value 0
    foreach ($key in $ipKeys) {
        $isLoopback = (Get-ItemProperty -LiteralPath $key.PSPath).IpAddress -in @('127.0.0.1', '::1')
        Set-ItemProperty -LiteralPath $key.PSPath -Name Enabled -Value ([int]$isLoopback)
        if ($isLoopback) {
            Set-ItemProperty -LiteralPath $key.PSPath -Name TcpDynamicPorts -Value ''
            Set-ItemProperty -LiteralPath $key.PSPath -Name TcpPort -Value '1433'
        }
    }
    if ($EnableSqlLogins) { Set-ItemProperty -LiteralPath $sqlPath -Name LoginMode -Value 2 }
    Restart-Service -Name MSSQLSERVER
    (Get-Service MSSQLSERVER).WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
    # Windows can report Running before SQL opens its client listener. Probe the listener,
    # then retry complete encrypted SQL connections instead of one premature attempt.
    Write-Host 'Waiting for SQL TCP readiness (the Windows Running status alone is not sufficient)...'
    $listenerDeadline = [DateTime]::UtcNow.AddSeconds(45)
    $listening = $false
    while (!$listening -and [DateTime]::UtcNow -lt $listenerDeadline) {
        $probe = [System.Net.Sockets.TcpClient]::new()
        try {
            $connect = $probe.ConnectAsync('localhost', 1433)
            $listening = $connect.Wait(1000) -and $probe.Connected
        }
        catch { $listening = $false }
        finally { $probe.Dispose() }
        if (!$listening) { Start-Sleep -Milliseconds 300 }
    }
    if (!$listening) { throw 'SQL did not open its local TCP listener within 45 seconds.' }
    $connected = $false
    $lastSqlOutput = @()
    for ($attempt = 1; $attempt -le 5 -and !$connected; $attempt++) {
        Write-Host "Verifying trusted encrypted SQL connection ($attempt/5)..."
        $previousErrorAction = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            $lastSqlOutput = @(& dotnet $connectionCheck check-tls 2>&1)
            $connected = $LASTEXITCODE -eq 0
        }
        finally { $ErrorActionPreference = $previousErrorAction }
        if (!$connected -and $attempt -lt 5) { Start-Sleep -Seconds 2 }
    }
    $lastSqlOutput | ForEach-Object { Write-Host $_.ToString() }
    if (!$connected) { throw 'The trusted encrypted TCP test failed after five attempts. See the client error above.' }
    Write-Host 'SQL TLS configuration succeeded. Expected query result: TCP / TRUE. No databases were created or modified.'
    Write-Host "Development certificate expires $($certificate.NotAfter.ToString('yyyy-MM-dd')). Backup path: $backupFile"
}
catch {
    $originalError = $_
    Write-Warning 'Setup failed. Restoring the previous SQL registry configuration and restarting the service.'
    & reg.exe import $backupFile | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Warning "Automatic rollback failed. Administrator backup is at $backupFile" }
    if ($newTrust -and $rootStore) { $rootStore.Remove($publicCertificate) }
    Restart-Service -Name MSSQLSERVER -ErrorAction Continue
    throw $originalError
}
finally { if ($rootStore) { $rootStore.Close() } }
