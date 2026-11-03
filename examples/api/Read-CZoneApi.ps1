[CmdletBinding()]
param([switch]$ForTests, [PSCredential]$Credential)
$ErrorActionPreference = 'Stop'
$offset = if ($ForTests) { 7110 } else { 7100 }
$identity = "https://localhost:$($offset + 1)"
$inventory = "https://localhost:$($offset + 2)"
$orders = "https://localhost:$($offset + 3)"
if (!$Credential) { $Credential = Get-Credential -Message 'CZone staff credentials for this installation. Tokens/passwords will not be printed.' }
if (!$Credential) { throw 'No credentials supplied.' }
$loginBody = $null
$session = $null
$headers = $null
try {
    $loginBody = @{username=$Credential.UserName;password=$Credential.GetNetworkCredential().Password} | ConvertTo-Json -Compress
    $session = Invoke-RestMethod -Uri ($identity + '/api/v1/auth/login') -Method Post -ContentType 'application/json' -Body $loginBody
    $loginBody = $null
    $headers = @{Authorization='Bearer ' + $session.accessToken}
    $me = Invoke-RestMethod -Uri ($identity + '/api/v1/auth/me') -Headers $headers
    if ($me.id -ne $session.user.id) { throw 'Authenticated profile mismatch.' }
    $products = Invoke-RestMethod -Uri ($inventory + '/api/v1/products?page=1&pageSize=5') -Headers $headers
    $lookups = Invoke-RestMethod -Uri ($inventory + '/api/v1/brands') -Headers $headers
    $checkedDetail = $false
    if (@($products.items).Count) {
        $detail = Invoke-WebRequest -Uri ($inventory + '/api/v1/products/' + $products.items[0].id) -Headers $headers -UseBasicParsing
        if ($detail.Headers.ETag -notmatch '^"[^"\r\n]+"$') { throw 'Expected a strong product ETag.' }
        $checkedDetail = $true
    }
    $orderCount = $null
    if (@($me.roles | Where-Object { $_ -in @('Admin','Cashier') }).Count) {
        $history = Invoke-RestMethod -Uri ($orders + '/api/v1/orders?page=1&pageSize=5') -Headers $headers
        $orderCount = $history.totalCount
    }
    # Counts/flags only: never echo token responses, customer rows or credentials.
    [pscustomobject]@{
        Profile = $(if ($ForTests) {'isolated tests'} else {'development'})
        Roles = @($me.roles)
        ProductCount = $products.totalCount
        VisibleBrands = @($lookups).Count
        ProductETagChecked = $checkedDetail
        VisibleOrderCount = $orderCount
        Scope = 'Business reads and sign-in only; no catalog/stock/order/payment mutation. Null order count means this role does not read Orders; empty catalogs skip the ETag read.'
    }
} catch {
    $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 'unavailable' }
    throw "API example failed (HTTP $status). Check trusted HTTPS, running services, this profile's credentials and role. No response body, password or token is printed."
} finally {
    # Managed strings/framework buffers cannot be securely erased; keep this session private.
    $loginBody=$null; $session=$null; $headers=$null; $Credential=$null
}
