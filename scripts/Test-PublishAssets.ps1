[CmdletBinding()]
param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$output = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $repositoryRoot 'artifacts/web' }
dotnet publish (Join-Path $repositoryRoot 'src/CZone.Web') --configuration Release --output $output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
foreach ($asset in @('lib/bootstrap/dist/css/bootstrap.min.css', 'lib/bootstrap/dist/js/bootstrap.bundle.min.js', 'lib/bootstrap-icons/font/bootstrap-icons.min.css', 'lib/bootstrap-icons/font/fonts/bootstrap-icons.woff2', 'lib/bootstrap-icons/font/fonts/bootstrap-icons.woff', 'css/site.css', 'js/site.js', 'js/checkout.js', 'js/orders.js', 'js/system-health.js', 'lib/bootstrap/LICENSE', 'lib/bootstrap/POPPER-LICENSE.md', 'lib/bootstrap-icons/LICENSE')) {
    $sourceFile = Join-Path $repositoryRoot "src/CZone.Web/wwwroot/$asset"
    $publishedFile = Join-Path $output "wwwroot/$asset"
    if (!(Test-Path -LiteralPath $sourceFile) -or !(Test-Path -LiteralPath $publishedFile)) { throw "Required source/published asset missing: $asset" }
    if ((Get-FileHash -LiteralPath $sourceFile).Hash -ne (Get-FileHash -LiteralPath $publishedFile).Hash) { throw "Published asset differs from source: $asset" }
}
Write-Host 'PASS all required local CSS, JS, fonts and licences are present in published output.'
