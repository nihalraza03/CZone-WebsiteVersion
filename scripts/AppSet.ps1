function Get-CZoneApps {
    param([string]$RepositoryRoot, [switch]$ForTests)
    $names = @('Web', 'Identity.Api', 'Inventory.Api', 'Orders.Api')
    for ($index = 0; $index -lt $names.Count; $index++) {
        $name = 'CZone.' + $names[$index]
        [pscustomobject]@{
            Name = $name
            Port = $(if ($ForTests) { 7110 + $index } else { 7100 + $index })
            Directory = Join-Path $RepositoryRoot "src/$name"
            Dll = Join-Path $RepositoryRoot "src/$name/bin/Debug/net10.0/$name.dll"
        }
    }
}

function Get-CZoneHttpStatus {
    param([string]$Uri)
    try {
        return [int](Invoke-WebRequest -Uri $Uri -UseBasicParsing -TimeoutSec 5).StatusCode
    }
    catch {
        if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }
        return 0
    }
}
