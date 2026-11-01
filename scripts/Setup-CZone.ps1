[CmdletBinding()]
param([switch]$Initialize, [switch]$ForTests, [switch]$ForVisualStudio, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
Push-Location $repositoryRoot
$setupLock = $null
try {
    if (!$Initialize) {
        & (Join-Path $PSScriptRoot 'Test-CZoneEnvironment.ps1') -ForTests:$ForTests -ForVisualStudio:$ForVisualStudio -ProbeSql
        Write-Host 'Inspection only. Use -Initialize for explicit migrations/seeding after all checks pass. No apps were started.'
        return
    }
    New-Item -ItemType Directory -Path (Join-Path $repositoryRoot '.local') -Force | Out-Null
    $profile = if ($ForTests) { 'tests' } else { 'development' }
    $setupLock = [IO.File]::Open((Join-Path $repositoryRoot ".local/bootstrap-$profile.lock"), 'OpenOrCreate', 'ReadWrite', 'None')
    if (!$NoBuild) {
        & dotnet restore (Join-Path $repositoryRoot 'CZone.sln') --locked-mode
        if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed.' }
        & dotnet build (Join-Path $repositoryRoot 'CZone.sln') --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }
    $environment = & (Join-Path $PSScriptRoot 'Test-CZoneEnvironment.ps1') -ForTests:$ForTests -ForVisualStudio:$ForVisualStudio -ProbeSql -PassThru
    if ($environment.PortsInUse.Count) { throw 'Stop the four app instances before migrations/seeding. Setup will not terminate IDE or script-owned processes.' }
    if (!$environment.CanInitialize -and $environment.LocalState -ne 'Configured') { throw 'Refusing initialization over missing or mismatched private state.' }
    & (Join-Path $PSScriptRoot 'Initialize-Databases.ps1') -ForTests:$ForTests -NoBuild
    $verified = & (Join-Path $PSScriptRoot 'Test-CZoneEnvironment.ps1') -ForTests:$ForTests -ForVisualStudio:$ForVisualStudio -ProbeSql -PassThru
    if ($verified.LocalState -ne 'Configured' -or $verified.CanInitialize) { throw 'Setup did not reach the configured state.' }
    Write-Host 'PASS explicit local setup. Existing keys/passwords/data preserved; no reset and no app/Docker startup. Open CZone.sln in Visual Studio and select CZone local.'
} finally {
    if ($setupLock) { $setupLock.Dispose() }
    Pop-Location
}
