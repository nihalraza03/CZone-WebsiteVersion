[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'AppSet.ps1')
function Assert-Status([string]$Uri, [int]$Expected) {
    $actual = Get-CZoneHttpStatus $Uri
    if ($actual -ne $Expected) { throw "$Uri expected $Expected, received $actual (0 means connection/TLS failure)." }
    Write-Host "PASS $Expected $Uri"
}
foreach ($app in (Get-CZoneApps $repositoryRoot)) {
    Assert-Status "https://localhost:$($app.Port)/health/live" 200
    $ready = if ($app.Name -eq 'CZone.Web') { 200 } else { 503 }
    Assert-Status "https://localhost:$($app.Port)/health/ready" $ready
}
foreach ($path in @('/', '/Home/NewOrder', '/lib/bootstrap/dist/css/bootstrap.min.css', '/lib/bootstrap/dist/js/bootstrap.bundle.min.js', '/lib/bootstrap-icons/font/bootstrap-icons.min.css', '/lib/bootstrap-icons/font/fonts/bootstrap-icons.woff2', '/lib/bootstrap-icons/font/fonts/bootstrap-icons.woff', '/css/site.css')) {
    Assert-Status "https://localhost:7100$path" 200
}
$page = Invoke-WebRequest 'https://localhost:7100/' -UseBasicParsing
if ($page.Content -notmatch 'Workspace overview' -or ([regex]::Matches($page.Content, '>Running</span>')).Count -ne 3) { throw 'Dashboard did not render all three actual live API checks.' }
if ($page.Content -match '(src|href)="https?://') { throw 'Unexpected external runtime asset.' }
if (!$page.Headers['X-Trace-Id'] -or !$page.Headers['Content-Security-Policy']) { throw 'Expected response headers missing.' }
$order = Invoke-WebRequest 'https://localhost:7100/Home/NewOrder' -UseBasicParsing
if ($order.Content -notmatch 'fieldset disabled' -or $order.Content -notmatch 'Nothing is submitted or saved') { throw 'Order preview is not explicitly disabled.' }
Assert-Status 'https://localhost:7103/api/v1/orders' 404
try { Invoke-WebRequest 'https://localhost:7100/Home/NewOrder' -Method Post -UseBasicParsing | Out-Null; throw 'POST without antiforgery unexpectedly succeeded.' }
catch { if (!$_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne 400) { throw } }
Write-Host 'PASS shell content, local assets, headers, absent business endpoint and antiforgery rejection.'
