[CmdletBinding()]
param([switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
$evidenceDirectory = Join-Path $repositoryRoot '.local/benchmark-evidence'
New-Item -ItemType Directory -Path $evidenceDirectory -Force | Out-Null
$testLock = [IO.File]::Open((Join-Path $repositoryRoot '.local/integration-checks.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$startedApps = $false
$previousTelemetry = $env:Telemetry__OtlpEndpoint
try {
    if (!$NoBuild) {
        dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    # Verify existing restricted connections; never reset/recreate databases for a benchmark.
    dotnet (Join-Path $repositoryRoot 'tools/CZone.DatabaseSetup/bin/Debug/net10.0/CZone.DatabaseSetup.dll') verify-tests
    if ($LASTEXITCODE -ne 0) { throw 'Dedicated test database verification failed.' }
    $runStamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
    foreach ($name in @('environment', 'result', 'failure', 'cleanup')) {
        $previousEvidence = Join-Path $evidenceDirectory ($name + '.json')
        if (Test-Path -LiteralPath $previousEvidence) {
            Move-Item -LiteralPath $previousEvidence -Destination (Join-Path $evidenceDirectory ($name + '-' + $runStamp + '.json'))
        }
    }
    $os = Get-CimInstance Win32_OperatingSystem
    $computer = Get-CimInstance Win32_ComputerSystem
    $hardware = [ordered]@{
        CapturedAtUtc = [DateTime]::UtcNow.ToString('o')
        OS = $os.Caption; Version = $os.Version; Build = $os.BuildNumber
        CPU = @(Get-CimInstance Win32_Processor | Select-Object Name, NumberOfCores, NumberOfLogicalProcessors)
        RAMBytes = $computer.TotalPhysicalMemory; FreeRAMKiB = $os.FreePhysicalMemory
        Disks = @(Get-CimInstance Win32_DiskDrive | Select-Object Model, MediaType, Size)
        SDK = (& dotnet --version)
        DockerProcesses = @(Get-Process -Name 'Docker Desktop', 'com.docker.backend' -ErrorAction SilentlyContinue).Count
        RunningWSL = @((& wsl --list --running --quiet) -replace "`0", '' | Where-Object { $_.Trim() })
        BuildConfiguration = 'Debug'; Environment = 'Development'; OTLPExport = $false
    }
    $hardware | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $evidenceDirectory 'environment.json') -Encoding UTF8
    if ($hardware.DockerProcesses -ne 0 -or $hardware.RunningWSL.Count -ne 0) { throw 'Stop Docker Desktop/WSL first for the documented no-container benchmark profile.' }
    $env:Telemetry__OtlpEndpoint = ''
    & (Join-Path $PSScriptRoot 'Start-CZone.ps1') -ForTests -NoBuild
    $startedApps = $true
    Push-Location $repositoryRoot
    try {
        dotnet (Join-Path $repositoryRoot 'tests/CZone.IntegrationChecks/bin/Debug/net10.0/CZone.IntegrationChecks.dll') --reference-benchmark
        if ($LASTEXITCODE -ne 0) { throw 'Reference benchmark failed or missed a target. Read .local/benchmark-evidence/result.json and the safe assertion label.' }
    } finally { Pop-Location }
} finally {
    try { if ($startedApps) { & (Join-Path $PSScriptRoot 'Stop-CZone.ps1') -ForTests } }
    finally { $env:Telemetry__OtlpEndpoint = $previousTelemetry; $testLock.Dispose() }
}
