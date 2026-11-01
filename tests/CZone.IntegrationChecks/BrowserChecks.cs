using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public static class BrowserChecks
{
    public static async Task RunAsync(IConfiguration credentials, string outputDirectory, Guid xssProductId, CZone.Contracts.ProductDto? checkoutProduct = null, Guid? historyOrderId = null, bool reports=false,
        CZone.Contracts.LookupDto[]? catalogEntries = null)
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
        if (!File.Exists(executable)) throw new CheckFailure("Installed Edge is required for the documented browser verification.");
        Directory.CreateDirectory(outputDirectory);
        var profile = Path.Combine(outputDirectory, "profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var argument in new[] { "--headless=new", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", "--user-data-dir=" + profile, "about:blank" }) start.ArgumentList.Add(argument);
        using var browser = Process.Start(start) ?? throw new CheckFailure("Could not launch installed Edge.");
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            var portFile = Path.Combine(profile, "DevToolsActivePort");
            string[] portInfo = [];
            while (portInfo.Length == 0 || !int.TryParse(portInfo[0], out _))
            {
                try { portInfo = await File.ReadAllLinesAsync(portFile, deadline.Token); }
                catch (IOException) { /* Edge may still hold/write this startup file. */ }
                if (portInfo.Length == 0 || !int.TryParse(portInfo[0], out _)) await Task.Delay(100, deadline.Token);
            }
            var port = portInfo[0];
            using var http = new HttpClient();
            using var tabResponse = await http.PutAsync($"http://localhost:{port}/json/new?about:blank", null, deadline.Token);
            using var tab = JsonDocument.Parse(await tabResponse.Content.ReadAsStringAsync(deadline.Token));
            using var socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri(tab.RootElement.GetProperty("webSocketDebuggerUrl").GetString()!), deadline.Token);
            var client = new BrowserProtocol(socket, deadline.Token);
            await client.Call("Page.enable");
            foreach (var width in new[] { 390, 768, 1366 })
            {
                await client.Viewport(width);
                await client.Navigate("/Account/SignIn");
                await CheckPage(client, outputDirectory, "sign-in", width);
            }
            await SignIn(client, "admin", credentials["Seed:AdminPassword"]!);
            if (catalogEntries is not null)
            {
                await CatalogDeletionScenarioAsync(client, credentials, outputDirectory, catalogEntries);
                return;
            }
            foreach (var page in new[] { ("overview", "/"), ("inventory", "/Products"), ("add-product", "/Products/Create"), ("staff", "/Staff"), ("order-entry", "/Checkout") })
            foreach (var width in new[] { 390, 768, 1366 })
            {
                await client.Viewport(width);
                await client.Navigate(page.Item2);
                await CheckPage(client, outputDirectory, page.Item1, width);
            }
            await client.Navigate("/Products/Details/" + xssProductId);
            Require((await client.Evaluate("typeof window.czoneXssWasExecuted === 'undefined' && document.querySelector('h1').textContent.includes('<script>')")).GetBoolean(), "Razor did not safely encode literal script-shaped product text.");
            await client.Navigate("/Products?search=definitely-no-matching-product");
            Require((await client.Evaluate("document.body.textContent.includes('No matching products')")).GetBoolean(), "Empty catalog feedback missing.");
            var cookies = await client.Call("Network.getCookies", new { urls = new[] { CheckSupport.WebUrl } });
            var session = cookies.GetProperty("cookies").EnumerateArray().Single(cookie => cookie.GetProperty("name").GetString() == "__Host-CZone.TestsSession");
            Require(session.GetProperty("secure").GetBoolean() && session.GetProperty("httpOnly").GetBoolean() && session.GetProperty("sameSite").GetString() == "Strict", "Session cookie flags are wrong.");
            Require((await client.Evaluate("localStorage.length === 0 && sessionStorage.length === 0 && !document.cookie.includes('__Host-CZone.TestsSession') && !/eyJ[A-Za-z0-9_-]+\\.eyJ[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+/.test(document.documentElement.outerHTML)")).GetBoolean(), "Browser storage/HTML exposes an API token or session reference.");
            using (var missingAntiforgery = await http.PostAsync(CheckSupport.WebUrl + "/Account/SignIn", new FormUrlEncodedContent(new Dictionary<string, string> { ["Username"] = "admin", ["Password"] = "not-a-credential" })))
                await Expect(missingAntiforgery, 400, "MVC antiforgery rejection");
            await SignOut(client);
            using (var replay = new HttpRequestMessage(HttpMethod.Get, CheckSupport.WebUrl + "/"))
            {
                replay.Headers.Add("Cookie", "__Host-CZone.TestsSession=" + session.GetProperty("value").GetString());
                using var noRedirect = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
                using var rejected = await noRedirect.SendAsync(replay);
                await Expect(rejected, 302, "logout removes server ticket");
            }
            await SignIn(client, "cashier", credentials["Seed:CashierPassword"]!);
            await client.Navigate("/Staff", "/Account/AccessDenied");
            Require((await client.Evaluate("document.body.textContent.includes('You don’t have access')")).GetBoolean(), "Cashier UI did not deny Admin page.");
            await SignOut(client);
            await SignIn(client, "inventory", credentials["Seed:InventoryPassword"]!);
            await client.Navigate("/Home/NewOrder", "/Account/AccessDenied");
            Require((await client.Evaluate("document.body.textContent.includes('You don’t have access')")).GetBoolean(), "InventoryManager UI did not deny order entry.");
            await SignOut(client);
            Pass("browser: 18 page/viewport layouts; keyboard navigation/focus; empty state; encoded text; role denials; no token storage/HTML; cookie flags; logout ticket removal; antiforgery");
            if (checkoutProduct is not null) await CheckoutScenarioAsync(client, credentials, outputDirectory, checkoutProduct);
            if (historyOrderId.HasValue) await HistoryScenarioAsync(client, credentials, outputDirectory, historyOrderId.Value);
            if(reports) await ReportScenarioAsync(client,credentials,outputDirectory);
        }
        finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
    }

    private static async Task CatalogDeletionScenarioAsync(BrowserProtocol browser, IConfiguration credentials, string output, CZone.Contracts.LookupDto[] entries)
    {
        foreach (var (kind, item) in new[] { ("brands", entries[0]), ("categories", entries[1]) })
        {
            var filters = $"kind={kind}&search={Uri.EscapeDataString(item.Name.ToLowerInvariant())}&status=active";
            var confirmation = $"/Catalog/Delete?id={item.Id}&{filters}";
            var status = $"/Catalog/Status?id={item.Id}&isActive=false&{filters}";
            foreach (var width in new[] { 390, 768, 1366 })
            {
                await browser.Viewport(width);
                await browser.Navigate("/Catalog?" + filters);
                await CheckPage(browser, output, kind, width);
                Require((await browser.Evaluate("!!document.querySelector('a[aria-label=" + JsonSerializer.Serialize("Delete " + item.Name) + "]')")).GetBoolean(), "Catalog delete control missing an accessible name.");
                Require((await browser.Evaluate("document.querySelector('#catalog-status').value === 'active' && document.querySelector('#catalog-search').value === " + JsonSerializer.Serialize(item.Name.ToLowerInvariant()) + " && document.querySelectorAll('tbody tr').length === 1")).GetBoolean(), "Catalog filters did not retain values or isolate the matching row.");
                await browser.Navigate(confirmation);
                await CheckPage(browser, output, "delete-" + kind, width);
                Require((await browser.Evaluate("document.querySelector('main h2').textContent.trim() === " + JsonSerializer.Serialize(item.Name) + " && document.querySelector('form[action=\"/Catalog/Delete\"] button').type === 'submit'")).GetBoolean(), "Delete confirmation did not identify the entry/action.");
                await browser.Navigate(status);
                await CheckPage(browser, output, "deactivate-" + kind, width);
                Require((await browser.Evaluate("document.querySelector('main h1').textContent.startsWith('Deactivate') && document.querySelector('main h2').textContent.trim() === " + JsonSerializer.Serialize(item.Name))).GetBoolean(), "Status confirmation failed to name the action/entry.");
            }
            await browser.Navigate(confirmation);
            await browser.Evaluate("[...document.querySelectorAll('a')].find(a=>a.textContent.trim()==='Cancel').focus(); true");
            await browser.Key("Enter", 13);
            await browser.WaitForPath("/Catalog");
            Require((await browser.Evaluate("location.search.includes('kind=" + kind + "')")).GetBoolean(), "Keyboard cancellation lost the catalog destination.");
            Require((await browser.Evaluate("document.querySelector('#catalog-status').value === 'active' && document.querySelector('#catalog-search').value === " + JsonSerializer.Serialize(item.Name.ToLowerInvariant()))).GetBoolean(), "Keyboard cancellation lost the selected filters.");
            await browser.Navigate(status);
            await browser.Evaluate("document.querySelector('form[action=\"/Catalog/Status\"]').requestSubmit(); true");
            await browser.WaitForPath("/Catalog");
            Require((await browser.Evaluate("document.querySelector('#catalog-status').value === 'active' && document.querySelector('main').textContent.includes('No matching entries')")).GetBoolean(), "Deactivated entry remained in the active filter.");
            await browser.Navigate("/Catalog?" + filters.Replace("status=active", "status=inactive", StringComparison.Ordinal));
            await CheckPage(browser, output, "inactive-" + kind, 1366);
            var reactivate = (await browser.Evaluate("[...document.querySelectorAll('main a')].find(a=>a.textContent.trim()==='Reactivate').href")).GetString()!;
            await browser.Evaluate("[...document.querySelectorAll('main a')].find(a=>a.textContent.trim()==='Reactivate').click(); true");
            await browser.WaitForPath(new Uri(reactivate).AbsolutePath);
            await CheckPage(browser, output, "reactivate-" + kind, 1366);
            await browser.Evaluate("document.querySelector('form[action^=\"/Catalog/Status\"]').requestSubmit(); true");
            await browser.WaitForPath("/Catalog");
            Require((await browser.Evaluate("document.querySelector('#catalog-status').value === 'inactive' && document.querySelector('main').textContent.includes('No matching entries')")).GetBoolean(), "Reactivated entry remained in the inactive filter.");
        }
        await SignOut(browser);
        await SignIn(browser, "cashier", credentials["Seed:CashierPassword"]!);
        await browser.Navigate($"/Catalog/Delete?kind=brands&id={entries[0].Id}", "/Account/AccessDenied");
        await browser.Navigate($"/Catalog/Status?kind=brands&id={entries[0].Id}&isActive=false", "/Account/AccessDenied");
        await SignOut(browser);
        Pass("browser: 22 catalog list/delete/deactivate/reactivate layouts, retained name/status filters, real lifecycle form submissions, keyboard Cancel/skip/mobile navigation, named controls and Cashier denied both confirmations");
    }

    private static async Task ReportScenarioAsync(BrowserProtocol browser,IConfiguration credentials,string output)
    {
        await SignIn(browser,"admin",credentials["Seed:AdminPassword"]!);
        foreach(var page in new[]{("sales-report","/Reports/Sales?from=2027-01-10&to=2027-01-10"),("stock-report","/Reports/Stock"),("audit-records","/Audit")})
        foreach(var width in new[]{390,768,1366}) { await browser.Viewport(width); await browser.Navigate(page.Item2); await CheckPage(browser,output,page.Item1,width); }
        foreach(var service in new[]{"Orders","Identity","Inventory"}) { await browser.Navigate("/Audit?service="+service); Require((await browser.Evaluate("document.body.textContent.includes('Audit records') && !!document.querySelector('tbody tr') && document.querySelector('#EventAction').value === ''")).GetBoolean(),"Owned service audit UI did not show persisted events with an empty action filter."); }
        await SignOut(browser);
        await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        await browser.Navigate("/Reports/Sales?from=2027-01-10&to=2027-01-10");
        Require((await browser.Evaluate("document.body.textContent.includes('120.00') && document.body.textContent.includes('80.00')")).GetBoolean(),"Cashier report did not show owned sales/cash figures.");
        await browser.Navigate("/Audit","/Account/AccessDenied"); await SignOut(browser);
        await SignIn(browser,"inventory",credentials["Seed:InventoryPassword"]!);
        await browser.Navigate("/Reports/Stock"); await browser.Navigate("/Reports/Sales","/Account/AccessDenied"); await SignOut(browser);
        Pass("browser: sales/stock/audit at 390/768/1366, all service audit views, real Cashier sales/cash figures and role denials");
    }

    private static async Task HistoryScenarioAsync(BrowserProtocol browser, IConfiguration credentials, string output, Guid id)
    {
        await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        foreach(var page in new[]{("order-history","/Orders"),("order-detail","/Orders/Details/"+id),("receipt","/Orders/Receipt/"+id)})
        foreach(var width in new[]{390,768,1366}) { await browser.Viewport(width); await browser.Navigate(page.Item2); await CheckPage(browser,output,page.Item1,width); }
        Require((await browser.Evaluate("!document.documentElement.outerHTML.includes('+923001234567') && document.body.textContent.includes('PKR')")).GetBoolean(),"Receipt HTML leaked phone or omitted currency.");
        await browser.Call("Emulation.setEmulatedMedia",new { media="print" });
        Require((await browser.Evaluate("getComputedStyle(document.querySelector('.topbar')).display === 'none' && getComputedStyle(document.querySelector('#print-receipt')).display === 'none'")).GetBoolean(),"Receipt print stylesheet did not hide controls/navigation.");
        await browser.Call("Emulation.setEmulatedMedia",new { media="screen" });
        await browser.Navigate("/Orders/Details/"+id);
        await browser.Evaluate("document.querySelector('#Amount').value='12.50'; document.querySelector('#cash-payment-form').requestSubmit(); true");
        var recorded=false;
        for(var attempt=0;attempt<100;attempt++) { await Task.Delay(100); try { recorded=(await browser.Evaluate("document.readyState==='complete' && document.body.textContent.includes('Cash payment recorded') && document.body.textContent.includes('87.50')")).GetBoolean(); } catch(CheckFailure) { } if(recorded) break; }
        Require(recorded,"MVC cash payment/redirect did not display the persisted balance.");
        await SignOut(browser);
        await SignIn(browser,"inventory",credentials["Seed:InventoryPassword"]!);
        await browser.Navigate("/Orders","/Account/AccessDenied");
        await SignOut(browser);
        Pass("browser: history/detail/receipt at 390/768/1366, masked receipt HTML, print CSS, real antiforgery cash payment and InventoryManager denial");
    }

    private static async Task CheckoutScenarioAsync(BrowserProtocol browser, IConfiguration credentials, string output, CZone.Contracts.ProductDto product)
    {
        await SignIn(browser, "cashier", credentials["Seed:CashierPassword"]!);
        await browser.Navigate("/Checkout");
        await browser.Evaluate("document.querySelector('#checkout-search').value=" + JsonSerializer.Serialize(product.Sku) + "; document.querySelector('#checkout-search-button').click(); true");
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if ((await browser.Evaluate("!!document.querySelector('.add-cart[data-id=\"" + product.Id + "\"]')")).GetBoolean()) break;
            await Task.Delay(100);
        }
        await browser.Evaluate("document.querySelector('.add-cart[data-id=\"" + product.Id + "\"]').click(); document.querySelector('#CustomerName').value='M3-Browser Customer'; document.querySelector('#CustomerPhone').value='03001234567'; document.querySelector('#DiscountAmount').value='1.00'; document.querySelector('#InitialPaidAmount').value='5.00'; document.querySelector('#InitialPaidAmount').dispatchEvent(new Event('input',{bubbles:true})); true");
        Require((await browser.Evaluate("document.querySelector('#ExpectedGrandTotal').value === '9.00' && !document.querySelector('#confirm-checkout').disabled")).GetBoolean(), "Browser cart total/confirmation feedback failed.");
        var originalKey = (await browser.Evaluate("document.querySelector('#IdempotencyKey').value")).GetString();
        await Milestone3Checks.RestartOrdersAsync(stopOnly: true);
        try
        {
            // Keep the API stopped until the retry page is actually inspected, independent of laptop timing.
            await browser.Evaluate("document.querySelector('#checkout-form').requestSubmit(); true");
            await browser.WaitForPath("/Checkout/Submit");
            Require((await browser.Evaluate("document.querySelector('h1').textContent.includes('Check the same checkout') && document.querySelector('#IdempotencyKey').value === " + JsonSerializer.Serialize(originalKey) + " && document.querySelector('#ExpectedGrandTotal').value === '9.00' && document.querySelector('input[name=\"Items[0].Quantity\"]').value === '1'")).GetBoolean(), "Uncertain MVC response did not preserve the original key/expected total/cart.");
            await CheckPage(browser, output, "checkout-retry", 1366);
        }
        finally { await Milestone3Checks.RestartOrdersAsync(); }
        var root = Path.Combine(credentials["LocalProfile:DataRoot"]!, "fault-barriers"); Directory.CreateDirectory(root);
        var barrier = Path.Combine(root, "after-reserve.pause");
        await File.WriteAllTextAsync(barrier, "armed");
        try
        {
            await browser.Evaluate("document.querySelector('#checkout-retry-form').requestSubmit(); true");
            string path = "";
            for (var attempt = 0; attempt < 150; attempt++)
            {
                try { path = (await browser.Evaluate("location.pathname")).GetString()!; } catch (CheckFailure) { }
                if (path.StartsWith("/Checkout/Status/", StringComparison.OrdinalIgnoreCase)) break;
                await Task.Delay(100);
            }
            Require(path.StartsWith("/Checkout/Status/", StringComparison.OrdinalIgnoreCase), "MVC checkout did not redirect to a stable status page.");
            await browser.WaitForPath(path);
            foreach (var width in new[] { 390, 768, 1366 })
            {
                await browser.Viewport(width); await browser.Navigate(path);
                await CheckPage(browser, output, "checkout-pending", width);
            }
            Require((await browser.Evaluate("document.querySelector('#processing-state').textContent.trim() === 'Pending' && !document.body.textContent.includes('03001234567') && !document.body.textContent.includes('+923001234567')")).GetBoolean(), "Pending page exposed full phone or invented confirmation.");
        }
        // A worker already at this crash-test barrier waits until process cancellation, not file deletion.
        // Restart in finally as well, so a failed page assertion cannot leave cleanup behind a paused worker.
        finally { await Milestone3Checks.RestartOrdersAsync("after-reserve"); }
        var confirmed = false;
        for (var attempt = 0; attempt < 80; attempt++)
        {
            await Task.Delay(500);
            try { confirmed = (await browser.Evaluate("document.querySelector('#processing-state')?.textContent.trim() === 'Confirmed'")).GetBoolean(); } catch (CheckFailure) { }
            if (confirmed) break;
        }
        Require(confirmed, "Browser polling did not show actual confirmation.");
        Require((await browser.Evaluate("document.body.textContent.includes('PKR 9.00') && document.body.textContent.includes('PKR 5.00') && document.body.textContent.includes('PKR 4.00')")).GetBoolean(), "Confirmed browser financial display failed.");
        foreach (var width in new[] { 390, 1366 })
        {
            await browser.Viewport(width); await browser.Navigate((await browser.Evaluate("location.pathname")).GetString()!);
            await CheckPage(browser, output, "checkout-confirmed", width);
        }
        await SignOut(browser);
        Pass("browser checkout: search/add cart, exact displayed total, authenticated antiforgery submit, durable pending page, masked phone and polling to actual confirmation with correct paid/due");
    }

    private static async Task SignIn(BrowserProtocol browser, string username, string password)
    {
        await browser.Navigate("/Account/SignIn");
        await browser.Evaluate("document.querySelector('#Username').value=" + JsonSerializer.Serialize(username) + "; document.querySelector('#Password').value=" + JsonSerializer.Serialize(password) + "; document.querySelector('form[action=\"/Account/SignIn\"]').requestSubmit(); true");
        await browser.WaitForPath("/");
    }
    private static async Task SignOut(BrowserProtocol browser)
    {
        await browser.Evaluate("document.querySelector('form[action=\"/Account/SignOutUser\"]').requestSubmit(); true");
        await browser.WaitForPath("/Account/SignIn");
    }
    private static async Task CheckPage(BrowserProtocol browser, string output, string label, int width)
    {
        var layout = await browser.Evaluate("document.fonts.ready.then(()=>({width:innerWidth,scroll:document.documentElement.scrollWidth,bootstrap:typeof bootstrap,icons:getComputedStyle(document.querySelector('.brand-mark i'),'::before').fontFamily,external:performance.getEntriesByType('resource').filter(r=>!r.name.startsWith(location.origin)).length}))");
        var screenshot = await browser.Call("Page.captureScreenshot", new { format = "png", captureBeyondViewport = true });
        await File.WriteAllBytesAsync(Path.Combine(output, $"{label}-{width}.png"), Convert.FromBase64String(screenshot.GetProperty("data").GetString()!));
        Require(layout.GetProperty("scroll").GetInt32() <= width && layout.GetProperty("bootstrap").GetString() == "object" &&
            layout.GetProperty("icons").GetString()!.Contains("bootstrap-icons", StringComparison.Ordinal) && layout.GetProperty("external").GetInt32() == 0,
            $"{label} {width}px: overflow or local asset failure (scroll={layout.GetProperty("scroll")}, bundle={layout.GetProperty("bootstrap")}, external={layout.GetProperty("external")}).");
        await browser.Key("Tab", 9);
        Require((await browser.Evaluate("document.activeElement.classList.contains('skip-link')")).GetBoolean(), $"{label} {width}px: skip-link focus failed.");
        if (width < 992)
        {
            await browser.Evaluate("document.querySelector('[aria-label=\"Open navigation\"]').click(); true");
            await Task.Delay(400);
            Require((await browser.Evaluate("document.querySelector('#navigation').classList.contains('show') && document.activeElement.id === 'navigation'")).GetBoolean(), "Mobile navigation did not open/focus.");
            await browser.Key("Escape", 27); await Task.Delay(400);
            Require((await browser.Evaluate("!document.querySelector('#navigation').classList.contains('show') && document.activeElement.getAttribute('aria-label') === 'Open navigation'")).GetBoolean(), "Mobile navigation did not close/restore focus.");
        }
    }
}

internal sealed class BrowserProtocol(ClientWebSocket socket, CancellationToken cancellationToken)
{
    private int sequence;
    public async Task<JsonElement> Call(string method, object? parameters = null)
    {
        var id = ++sequence;
        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = parameters ?? new { } }), WebSocketMessageType.Text, true, cancellationToken);
        var buffer = new byte[65536];
        while (true)
        {
            using var message = new MemoryStream(); WebSocketReceiveResult received;
            do { received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken); message.Write(buffer, 0, received.Count); } while (!received.EndOfMessage);
            using var json = JsonDocument.Parse(message.ToArray());
            if (!json.RootElement.TryGetProperty("id", out var actual) || actual.GetInt32() != id) continue;
            if (json.RootElement.TryGetProperty("error", out _)) throw new CheckFailure("Browser protocol command failed: " + method);
            return json.RootElement.GetProperty("result").Clone();
        }
    }
    public async Task<JsonElement> Evaluate(string expression)
    {
        var result = await Call("Runtime.evaluate", new { expression, returnByValue = true, awaitPromise = true });
        if (result.TryGetProperty("exceptionDetails", out _)) throw new CheckFailure("Browser evaluation failed.");
        return result.GetProperty("result").GetProperty("value").Clone();
    }
    public Task<JsonElement> Viewport(int width) => Call("Emulation.setDeviceMetricsOverride", new { width, height = 1100, deviceScaleFactor = 1, mobile = false });
    public async Task Navigate(string path, string? expected = null)
    {
        await Call("Page.navigate", new { url = CheckSupport.WebUrl + path }); await WaitForPath(expected ?? path);
    }
    public async Task WaitForPath(string path)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            await Task.Delay(100, cancellationToken);
            try
            {
                if ((await Evaluate("document.readyState === 'complete' && !!document.querySelector('h1') && location.pathname.toLowerCase() === " + JsonSerializer.Serialize(path.Split('?')[0].ToLowerInvariant()))).GetBoolean()) return;
            }
            catch (CheckFailure) when (attempt < 199) { }
        }
        throw new CheckFailure("Browser navigation did not reach the expected page: " + path.Split('?')[0]);
    }
    public async Task Key(string key, int code)
    {
        await Call("Input.dispatchKeyEvent", new { type = "keyDown", key, code = key, windowsVirtualKeyCode = code });
        await Call("Input.dispatchKeyEvent", new { type = "keyUp", key, code = key, windowsVirtualKeyCode = code });
    }
}
