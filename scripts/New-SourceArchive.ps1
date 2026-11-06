[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$runId = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8)
$work = Join-Path $repositoryRoot ".local/package-build/$runId"
$stage = Join-Path $work 'CZone-Web-v1.2'
$output = Join-Path $repositoryRoot "artifacts/handover/$runId"
$rar = Join-Path $env:ProgramFiles 'WinRAR/rar.exe'
if (!(Test-Path -LiteralPath $rar)) { throw 'RAR writer missing. Install/use an authorized RAR writer; ZIP must not be renamed to RAR.' }
foreach ($path in @($work,$output)) { if (Test-Path -LiteralPath $path) { throw 'New package directory already exists.' } }
New-Item -ItemType Directory -Path $stage,$output | Out-Null
$utf8 = [Text.UTF8Encoding]::new($false)
$files = [Collections.Generic.List[string]]::new()
$fixed = @('global.json','Directory.Build.props','src/Directory.Build.targets','CZone.slnLaunch',
    'docs/frontend-assets.json','docs/licenses/SkiaSharp-LICENSE.txt','docs/licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt')
$setup = @('Setup-CZone.ps1','Test-CZoneEnvironment.ps1','Initialize-Databases.ps1','Initialize-LocalSecrets.ps1','Configure-LocalSql.ps1','Show-DemoAccess.ps1')
foreach ($file in $fixed) { $files.Add($file) }
foreach ($file in $setup) { $files.Add('scripts/' + $file) }
$roots = @('src/CZone.Web','src/CZone.Identity.Api','src/CZone.Inventory.Api','src/CZone.Orders.Api','src/CZone.Contracts','src/Shared','tools/CZone.DatabaseSetup')
$extensions = @('.cs','.csproj','.cshtml','.css','.js','.ico','.woff','.woff2')
$jsonNames = @('appsettings.json','appsettings.Development.json','launchSettings.json','packages.lock.json')
foreach ($root in $roots) {
    foreach ($file in (Get-ChildItem -LiteralPath (Join-Path $repositoryRoot $root) -Recurse -File -Force)) {
        $relative = $file.FullName.Substring($repositoryRoot.Length + 1).Replace('\','/')
        if ($relative -match '/(bin|obj|\.vs|\.local)/') { continue }
        # The former Home/NewOrder view is an unused disabled M1 preview; its action redirects to Checkout.
        if ($relative -eq 'src/CZone.Web/Views/Home/NewOrder.cshtml') { continue }
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Refusing a source link in the package.' }
        $allowed = $file.Extension -in $extensions -or ($file.Extension -eq '.json' -and $file.Name -in $jsonNames) -or
            $relative -in @('src/CZone.Web/wwwroot/lib/bootstrap/LICENSE','src/CZone.Web/wwwroot/lib/bootstrap/POPPER-LICENSE.md','src/CZone.Web/wwwroot/lib/bootstrap-icons/LICENSE')
        if (!$allowed) { throw "Unreviewed file under source allowlist: $relative" }
        if ($file.Name -like 'appsettings*.json') {
            # Runtime credentials belong in per-user storage, never these distributed defaults.
            if ([IO.File]::ReadAllText($file.FullName) -match '(?i)"[^"\r\n]*(?:password|clientsecret|certificatethumbprint|connectionstrings|encryption:keyfile)[^"\r\n]*"\s*:') {
                throw "Sensitive configuration key requires review before packaging: $relative"
            }
        }
        $files.Add($relative)
    }
}
foreach ($relative in $files) {
    $source = Join-Path $repositoryRoot $relative
    $target = Join-Path $stage $relative
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Required package file missing: $relative" }
    New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target
}
Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs/packaging/START-HERE.md') -Destination (Join-Path $stage 'START-HERE.md')
$manifest = Get-Content (Join-Path $repositoryRoot 'dotnet-tools.json') -Raw | ConvertFrom-Json
$tools = [ordered]@{version=1;isRoot=$true;tools=[ordered]@{'dotnet-ef'=$manifest.tools.'dotnet-ef'}}
[IO.File]::WriteAllText((Join-Path $stage 'dotnet-tools.json'), ($tools | ConvertTo-Json -Depth 8), $utf8)
Push-Location $stage
try {
    dotnet new sln --name CZone --format sln
    if ($LASTEXITCODE -ne 0) { throw 'Could not create package-only solution.' }
    $projects = @('src/CZone.Web/CZone.Web.csproj','src/CZone.Identity.Api/CZone.Identity.Api.csproj',
        'src/CZone.Inventory.Api/CZone.Inventory.Api.csproj','src/CZone.Orders.Api/CZone.Orders.Api.csproj',
        'src/CZone.Contracts/CZone.Contracts.csproj','tools/CZone.DatabaseSetup/CZone.DatabaseSetup.csproj')
    dotnet sln CZone.sln add $projects
    if ($LASTEXITCODE -ne 0) { throw 'Could not add the six required projects.' }
} finally { Pop-Location }
$inventory = @(Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
    [pscustomobject]@{Path=$_.FullName.Substring($stage.Length+1).Replace('\','/');Sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash;Bytes=$_.Length}
})
[IO.File]::WriteAllText((Join-Path $output 'package-files.json'), (ConvertTo-Json -InputObject $inventory -Depth 4), $utf8)
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$zipPath = Join-Path $output 'CZone-Web-v1.2-source.zip'
$zipFile = [IO.File]::Open($zipPath, 'CreateNew', 'ReadWrite', 'None')
try {
    $zip = [IO.Compression.ZipArchive]::new($zipFile, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($item in $inventory) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $stage $item.Path), ('CZone-Web-v1.2/' + $item.Path), [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
} finally { $zipFile.Dispose() }
$rarPath = Join-Path $output 'CZone-Web-v1.2-source.rar'
Push-Location $work
try {
    & $rar a -cfg- -r -idq $rarPath 'CZone-Web-v1.2'
    if ($LASTEXITCODE -ne 0) { throw 'RAR creation failed.' }
} finally { Pop-Location }
$sums = @($rarPath,$zipPath) | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash + '  ' + [IO.Path]::GetFileName($_) }
[IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'), $sums, $utf8)
Write-Host "Prepared $($inventory.Count) allowlisted files. Exact-archive validation and friend IDE acceptance are still required."
Write-Output $output
