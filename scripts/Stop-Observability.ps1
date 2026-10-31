[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker is not installed/on PATH.' }
# Stop containers belonging to this Compose project. Preserve all metrics, traces, mail and operator data.
docker compose -f (Join-Path $repositoryRoot 'infra/compose.yaml') --profile observability --profile mail stop
if ($LASTEXITCODE -ne 0) { throw 'Infrastructure shutdown failed.' }
Write-Host 'CZone operations containers stopped; volumes and secrets preserved. Stop-CZone.ps1 separately stops the native apps.'
