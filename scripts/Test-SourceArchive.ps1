[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'AppSet.ps1')
$package = [IO.Path]::GetFullPath($PackageDirectory)
$manifest = Get-Content -LiteralPath (Join-Path $package 'package-files.json') -Raw | ConvertFrom-Json
$expected = @{}
foreach ($item in $manifest) {
    if ($expected.ContainsKey($item.Path)) { throw 'Duplicate manifest path.' }
    $expected[$item.Path] = $item
}
$proof = Join-Path $repositoryRoot ('.local/archive-checks/' + [Guid]::NewGuid().ToString('N'))
$zipExtract = Join-Path $proof 'ZIP path with spaces'
$rarExtract = Join-Path $proof 'RAR path with spaces'
New-Item -ItemType Directory -Path $zipExtract,$rarExtract | Out-Null
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem,System.Net.Http
function Assert-SafeEntry([string]$Name) {
    $name = $Name.Replace('\','/').TrimEnd('/')
    if ($name -notmatch '^CZone-Web-v1\.2(?:/[A-Za-z0-9_. /-]+)?$' -or $name.Split('/') -contains '..' -or $name.Split('/') -contains '.') { throw 'Unsafe archive entry.' }
    if ($name -match '(?i)/(?:bin|obj|\.git|\.vs|\.local|tests|infra|CZone\.KeyRecovery)(?:/|$)' -or $name -match '(?i)\.(?:dll|exe|pdb|bak|mdf|ldf|eml|pfx|p12|pem|key|czonekeys|user|log)$') { throw 'Private/generated/unnecessary archive entry.' }
    if ($name -eq 'CZone-Web-v1.2/src/CZone.Web/Views/Home/NewOrder.cshtml') { throw 'Obsolete disabled checkout preview must not be handed over.' }
}
$zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $package 'CZone-Web-v1.2-source.zip'))
try {
    if ($zip.Entries.Count -ne $manifest.Count) { throw 'ZIP file count differs from allowlist.' }
    $seen = @{}
    foreach ($entry in $zip.Entries) {
        Assert-SafeEntry $entry.FullName
        $relative = $entry.FullName.Substring('CZone-Web-v1.2/'.Length)
        if (!$expected.ContainsKey($relative) -or $seen.ContainsKey($relative) -or $entry.Length -ne $expected[$relative].Bytes) { throw 'ZIP entry differs from allowlist.' }
        $seen[$relative] = $true
    }
} finally { $zip.Dispose() }
[IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $package 'CZone-Web-v1.2-source.zip'), $zipExtract)
$rar = Join-Path $env:ProgramFiles 'WinRAR/rar.exe'
& $rar t -cfg- -idq (Join-Path $package 'CZone-Web-v1.2-source.rar')
if ($LASTEXITCODE -ne 0) { throw 'RAR integrity check failed.' }
$rarEntries = @(& $rar lb -cfg- (Join-Path $package 'CZone-Web-v1.2-source.rar'))
if ($LASTEXITCODE -ne 0) { throw 'RAR listing failed.' }
foreach ($entry in $rarEntries) { Assert-SafeEntry $entry }
& $rar x -cfg- -idq -o- (Join-Path $package 'CZone-Web-v1.2-source.rar') ($rarExtract + '\')
if ($LASTEXITCODE -ne 0) { throw 'RAR extraction failed.' }
foreach ($directory in @($zipExtract,$rarExtract)) {
    $root = Join-Path $directory 'CZone-Web-v1.2'
    $actual = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force)
    if ($actual.Count -ne $manifest.Count) { throw 'Extracted file count differs from allowlist.' }
    foreach ($file in $actual) {
        $relative = $file.FullName.Substring($root.Length+1).Replace('\','/')
        if (!$expected.ContainsKey($relative) -or (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $expected[$relative].Sha256) { throw 'Extracted file hash differs.' }
    }
}
Write-Host "PASS exact ZIP/RAR integrity, entry boundaries and $($manifest.Count) matching extracted file hashes."
$root = Join-Path $zipExtract 'CZone-Web-v1.2'
$solution = [IO.File]::ReadAllText((Join-Path $root 'CZone.sln'))
$projects = @([regex]::Matches($solution, 'Project\("[^"]+"\) = "[^"]+", "([^"]+\.csproj)"') | ForEach-Object { $_.Groups[1].Value })
if ($projects.Count -ne 6 -or $solution -match 'IntegrationChecks|KeyRecovery') { throw 'Packaged solution must contain the six required projects only.' }
foreach ($project in $projects) {
    $projectPath = Join-Path $root $project
    if (!(Test-Path -LiteralPath $projectPath)) { throw 'Packaged project missing.' }
    $xml = [xml][IO.File]::ReadAllText($projectPath)
    foreach ($reference in $xml.SelectNodes('//ProjectReference')) {
        $resolved = [IO.Path]::GetFullPath((Join-Path (Split-Path $projectPath -Parent) $reference.Include))
        if (!$resolved.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $resolved)) { throw 'Broken/escaping packaged project reference.' }
    }
}
$tools = Get-Content -LiteralPath (Join-Path $root 'dotnet-tools.json') -Raw | ConvertFrom-Json
if (@($tools.tools.PSObject.Properties).Count -ne 1 -or !$tools.tools.'dotnet-ef') { throw 'Packaged tool manifest must contain only EF.' }
$launch = Get-Content -LiteralPath (Join-Path $root 'CZone.slnLaunch') -Raw | ConvertFrom-Json
if (@($launch[0].Projects).Count -ne 4) { throw 'Four-app IDE profile missing.' }
foreach ($project in $launch[0].Projects) { if ($project.Action -ne 'Start' -or !(Test-Path -LiteralPath (Join-Path $root $project.Path))) { throw 'Broken IDE launch reference.' } }
foreach ($script in (Get-ChildItem (Join-Path $root 'scripts') -Filter '*.ps1')) {
    $parseErrors = $null
    [void][Management.Automation.Language.Parser]::ParseFile($script.FullName, [ref]$null, [ref]$parseErrors)
    if ($parseErrors.Count) { throw 'Packaged PowerShell parse failed.' }
}
foreach ($link in [regex]::Matches([IO.File]::ReadAllText((Join-Path $root 'START-HERE.md')), '\[[^\]]+\]\(([^)]+)\)')) {
    $target = $link.Groups[1].Value
    if ($target -notmatch '^https://' -and !(Test-Path -LiteralPath (Join-Path $root $target))) { throw 'Recipient guide links to an omitted file.' }
}
Write-Host 'PASS six-project dependency closure, four-app profile, EF-only manifest, script syntax and guide links.'
Push-Location $root
try {
    dotnet restore CZone.sln --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Exact ZIP locked restore failed.' }
    dotnet build CZone.sln --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Exact ZIP Debug build failed.' }
    dotnet build CZone.sln --no-restore --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Exact ZIP Release build failed.' }
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Packaged EF tool restore failed.' }
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $vs = & $vswhere -latest -products Microsoft.VisualStudio.Product.Community Microsoft.VisualStudio.Product.Professional Microsoft.VisualStudio.Product.Enterprise -requires Microsoft.VisualStudio.Workload.NetWeb -property installationPath
    if (!$vs) { throw 'Visual Studio web workload missing for package MSBuild verification.' }
    & (Join-Path $vs 'MSBuild/Current/Bin/MSBuild.exe') CZone.sln /t:Build /p:Configuration=Debug /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw 'Exact ZIP Visual Studio MSBuild failed.' }
    & (Join-Path $root 'scripts/Setup-CZone.ps1') -ForVisualStudio
    Write-Host 'PASS exact ZIP build/tool restore and packaged inspection against existing owner configuration; not fresh initialization.'
} finally { Pop-Location }
$lock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$saved = @{}
foreach ($name in @('ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','CZONE_TEST_PROFILE','Telemetry__OtlpEndpoint','Mail__Transport')) { $saved[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
$owned = @()
try {
    $apps = @(Get-CZoneApps $root -ForTests)
    if (@([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -in 7110..7113 }).Count) { throw 'Dedicated test ports occupied; refusing archive startup.' }
    $env:ASPNETCORE_ENVIRONMENT='Development'; $env:DOTNET_ENVIRONMENT='Development'; $env:CZONE_TEST_PROFILE='true'
    $env:Telemetry__OtlpEndpoint=''; $env:Mail__Transport='Pickup'
    foreach ($app in $apps) {
        $process = Start-Process -FilePath (Get-Command dotnet).Source -ArgumentList @('"' + $app.Dll + '"','--urls',"https://localhost:$($app.Port)") -WorkingDirectory $app.Directory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $proof ($app.Name+'.log')) -RedirectStandardError (Join-Path $proof ($app.Name+'.error.log'))
        $owned += $process
        @($owned | ForEach-Object { [pscustomobject]@{Pid=$_.Id;StartedUtcTicks=$_.StartTime.ToUniversalTime().Ticks.ToString()} }) | ConvertTo-Json | Set-Content (Join-Path $proof 'apps.json') -Encoding UTF8
    }
    foreach ($app in $apps) {
        $deadline=[DateTime]::UtcNow.AddSeconds(45)
        while ((Get-CZoneHttpStatus "https://localhost:$($app.Port)/health/ready") -ne 200) {
            if ([DateTime]::UtcNow -gt $deadline -or @($owned | Where-Object HasExited).Count) { throw 'Packaged app readiness failed; inspect private archive-check logs.' }
            Start-Sleep -Milliseconds 250
        }
    }
    $handler = [Net.Http.HttpClientHandler]::new(); $handler.AllowAutoRedirect=$false
    $browser = [Net.Http.HttpClient]::new($handler); $browser.BaseAddress=[Uri]'https://localhost:7110'
    try {
        $html=$browser.GetStringAsync('/Account/SignIn').GetAwaiter().GetResult()
        $token=[Net.WebUtility]::HtmlDecode([regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value)
        if ($token.Length -lt 20) { throw 'Packaged MVC antiforgery missing.' }
        $secrets=Get-Content (Join-Path $env:APPDATA 'Microsoft/UserSecrets/CZone.Identity.Api-tests/secrets.json') -Raw | ConvertFrom-Json
        $fields=[Collections.Generic.Dictionary[string,string]]::new()
        $fields['Username']='cashier'; $fields['Password']=$secrets.'Seed:CashierPassword'; $fields['__RequestVerificationToken']=$token
        $content=[Net.Http.FormUrlEncodedContent]::new($fields)
        try { $response=$browser.PostAsync('/Account/SignIn',$content).GetAwaiter().GetResult(); try { if ([int]$response.StatusCode -ne 302) { throw 'Packaged MVC sign-in failed.' } } finally { $response.Dispose() } } finally { $content.Dispose() }
        foreach ($path in @('/Orders','/Products','/Checkout','/Reports/Sales','/lib/bootstrap/dist/css/bootstrap.min.css','/lib/bootstrap-icons/font/fonts/bootstrap-icons.woff2')) {
            $response=$browser.GetAsync($path).GetAwaiter().GetResult()
            try { if ([int]$response.StatusCode -ne 200) { throw 'Packaged MVC page/static asset failed.' } } finally { $response.Dispose() }
        }
        foreach ($asset in @('css/site.css','js/site.js','js/checkout.js','js/orders.js')) {
            $bytes=$browser.GetByteArrayAsync('/'+$asset).GetAwaiter().GetResult()
            $sha=[Security.Cryptography.SHA256]::Create()
            try { $hash=[BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','') } finally { $sha.Dispose() }
            if ($hash -ne $expected['src/CZone.Web/wwwroot/'+$asset].Sha256) { throw 'Served custom UI asset differs from exact archive manifest.' }
        }
        $redirect=$browser.GetAsync('/Home/NewOrder').GetAwaiter().GetResult()
        try { if ([int]$redirect.StatusCode -ne 302 -or $redirect.Headers.Location.OriginalString -ne '/Checkout') { throw 'Former preview route does not redirect to active checkout.' } } finally { $redirect.Dispose() }
    } finally { $browser.Dispose() }
    Write-Host 'PASS four exact-ZIP apps ready, real MVC antiforgery sign-in, orders/inventory/checkout/sales pages and exact custom UI CSS/JS plus local Bootstrap/font over trusted HTTPS.'
} finally {
    $stopFailed=$false
    foreach ($process in $owned) {
        try { if (!$process.HasExited) { $process.Kill() }; if (!$process.WaitForExit(15000)) { $stopFailed=$true }; $process.Dispose() } catch { $stopFailed=$true }
    }
    foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name,$saved[$name],'Process') }
    $lock.Dispose()
    if ($stopFailed) { throw 'Owned archive app stop failed; retain apps.json and inspect before another run.' }
    Remove-Item -LiteralPath (Join-Path $proof 'apps.json') -ErrorAction SilentlyContinue
}
[IO.File]::WriteAllText((Join-Path $proof 'result.json'), (@{VerifiedAtUtc=[DateTime]::UtcNow.ToString('o');PackageDirectory=$package;Files=$manifest.Count;ZipRarHashesMatched=$true;DebugReleaseBuild=$true;PackagedDoctor=$true;PackagedApps=$true;Scope='same Windows user and existing test databases; clean friend Visual Studio setup/run/debug/stop remains pending'} | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
Write-Host "PASS scoped archive checks. Safe summary: $proof/result.json. Friend Visual Studio acceptance remains pending."
