[CmdletBinding()]
param([ValidateSet('observability','mail')][string]$Profile = 'observability', [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$compose = Join-Path $repositoryRoot 'infra/compose.yaml'
if (!(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker is not installed/on PATH. Follow docs/monitoring-setup.md, then reopen the terminal.' }
docker version --format '{{.Server.Version}}'
if ($LASTEXITCODE -ne 0) { throw 'Start Docker Desktop with its WSL 2 backend and Linux containers.' }
docker compose version
if ($LASTEXITCODE -ne 0) { throw 'Docker Compose is required.' }
$directory = Join-Path $repositoryRoot '.local/observability'
$passwordPath = Join-Path $directory 'grafana-password'
if (!(Test-Path -LiteralPath $passwordPath)) {
    $volumes = @(docker volume ls --format '{{.Name}}')
    if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect existing CZone Grafana state.' }
    if ($volumes -contains 'czone-operations_grafana') { throw 'Grafana data already exists but its local password file is missing. Recover that file; do not silently replace an existing operator credential.' }
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $random = New-Object byte[] 32
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($random) } finally { $generator.Dispose() }
    [IO.File]::WriteAllText($passwordPath, [Convert]::ToBase64String($random), [Text.UTF8Encoding]::new($false))
}
docker compose --progress quiet -f $compose --profile $Profile config --quiet
if ($LASTEXITCODE -ne 0) { throw 'Compose configuration validation failed.' }
if ($ValidateOnly) { Write-Host 'Compose syntax passed; no containers were started.'; return }
if ($Profile -eq 'observability') {
    docker compose --progress quiet -f $compose --profile $Profile run --rm --no-deps collector validate --config=/etc/otelcol/config.yaml
    if ($LASTEXITCODE -ne 0) { throw 'Collector configuration validation failed.' }
    docker compose --progress quiet -f $compose --profile $Profile run --rm --no-deps --entrypoint promtool prometheus check config /etc/prometheus/prometheus.yaml
    if ($LASTEXITCODE -ne 0) { throw 'Prometheus configuration validation failed.' }
}
docker compose --progress quiet -f $compose --profile $Profile up -d
if ($LASTEXITCODE -ne 0) { throw 'Infrastructure startup failed. Inspect docker compose -f infra/compose.yaml --profile observability logs.' }
. (Join-Path $PSScriptRoot 'AppSet.ps1')
$probes = @('http://127.0.0.1:8025/api/v1/info')
if ($Profile -eq 'observability') { $probes += @('http://127.0.0.1:16686/api/v3/services', 'http://127.0.0.1:9090/-/ready', 'http://127.0.0.1:3000/api/health') }
foreach ($probe in $probes) {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    while ((Get-CZoneHttpStatus $probe) -ne 200) {
        if ([DateTime]::UtcNow -gt $deadline) { throw "Operations endpoint did not become ready: $probe. Inspect this project's container logs; volumes are preserved." }
        Start-Sleep -Milliseconds 500
    }
    Write-Host "Ready: $probe"
}
Write-Host 'Mail/alert receiver: http://localhost:8025 (local capture only, no relay).'
if ($Profile -eq 'observability') {
    Write-Host 'Grafana: http://localhost:3000 ; username: czone-operator ; password is in ignored .local/observability/grafana-password.'
    Write-Host 'Jaeger: http://localhost:16686 ; Prometheus: http://localhost:9090 .'
    Write-Host 'Start the apps with scripts/Start-CZone.ps1 -WithObservability. Startup is not proof of trace/alert acceptance; follow docs/monitoring-setup.md.'
}
