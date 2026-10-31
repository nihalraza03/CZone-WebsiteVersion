[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$secretFile = Join-Path $env:APPDATA 'Microsoft/UserSecrets/CZone.Identity.Api-development/secrets.json'
if (!(Test-Path -LiteralPath $secretFile)) { throw 'Initialize the development configuration first.' }
$settings = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
Write-Host 'Initial development credentials. Changed/reset account passwords are not recovered by this command.'
foreach ($account in @(@('admin','AdminPassword'), @('inventory','InventoryPassword'), @('cashier','CashierPassword'))) {
    $property = 'Seed:' + $account[1]
    Write-Host ("{0}: {1}" -f $account[0], $settings.$property)
}
Write-Host 'Do not paste these credentials into source, commits, screenshots or chat.'
