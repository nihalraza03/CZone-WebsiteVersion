[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$assets = Get-Content -LiteralPath (Join-Path $repositoryRoot 'docs/frontend-assets.json') -Raw | ConvertFrom-Json
$stagingDirectory = Join-Path $repositoryRoot '.local/asset-restore'
New-Item -ItemType Directory -Path $stagingDirectory -Force | Out-Null
foreach ($asset in $assets) {
    $temporaryFile = Join-Path $stagingDirectory ([System.IO.Path]::GetRandomFileName())
    Invoke-WebRequest -Uri $asset.Url -OutFile $temporaryFile -UseBasicParsing
    if ((Get-FileHash -LiteralPath $temporaryFile -Algorithm SHA256).Hash -ne $asset.Sha256) { throw "Asset hash mismatch: $($asset.Path). Original asset retained." }
    $destination = Join-Path $repositoryRoot "src/CZone.Web/wwwroot/$($asset.Path)"
    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
    Move-Item -LiteralPath $temporaryFile -Destination $destination -Force
    Write-Host "Restored $($asset.Path)"
}
