using System.Diagnostics;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using CZone.Contracts;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public static class BrowserChecks
{
    public static async Task RunAsync(IConfiguration credentials, string outputDirectory, Guid xssProductId, CZone.Contracts.ProductDto? checkoutProduct = null, Guid? historyOrderId = null, bool reports=false,
        CZone.Contracts.LookupDto[]? catalogEntries = null, CZone.Contracts.ProductDto? inventoryProduct = null, bool usability = false, bool redesign = false)
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
        if (!File.Exists(executable)) throw new CheckFailure("Installed Edge is required for the documented browser verification.");
        Directory.CreateDirectory(outputDirectory);
        var profile = Path.Combine(outputDirectory, "profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var argument in new[] { "--headless=new", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", "--user-data-dir=" + profile, "about:blank" }) start.ArgumentList.Add(argument);
        using var browser = Process.Start(start) ?? throw new CheckFailure("Could not launch installed Edge.");
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(usability ? 8 : 5));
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
            await client.Call("Emulation.setFocusEmulationEnabled", new { enabled = true }); // Otherwise Edge hides the page when the screen is off or locked.
            foreach (var width in new[] { 390, 768, 1366 })
            {
                await client.Viewport(width);
                await client.Navigate("/Account/SignIn");
                await CheckPage(client, outputDirectory, "sign-in", width);
            }
            if (redesign) await CheckPasswordVisibilityAsync(client, "Password");
            await SignIn(client, "admin", credentials["Seed:AdminPassword"]!);
            if (redesign)
            {
                await RedesignScenarioAsync(client, credentials, outputDirectory);
                return;
            }
            if (inventoryProduct is not null)
            {
                await InventoryUsabilityScenarioAsync(client, outputDirectory, inventoryProduct);
                return;
            }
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
            if(usability) await AccountReviewAsync(client,credentials,outputDirectory);
        }
        finally
        {
            if (!browser.HasExited) browser.Kill(entireProcessTree: true);
            await DeleteProfileAsync(profile);
        }
    }

    // An Edge profile can reach hundreds of MB. Edge may hold its files briefly after it is stopped.
    private static async Task DeleteProfileAsync(string profile)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try { Directory.Delete(profile, recursive: true); return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { await Task.Delay(250); }
        }
        Console.WriteLine("NOTE the temporary Edge profile could not be deleted: " + profile);
    }

    private static async Task InventoryUsabilityScenarioAsync(BrowserProtocol browser, string output, CZone.Contracts.ProductDto product)
    {
        var browse = $"/Products?page=1&search={Uri.EscapeDataString(product.Sku)}&brand={product.BrandId}&category={product.CategoryId}&sort=price&descending=true&active=";
        async Task Follow(string selector)
        {
            var href = (await browser.Evaluate($"document.querySelector({JsonSerializer.Serialize(selector)}).href")).GetString()!;
            await browser.Evaluate($"document.querySelector({JsonSerializer.Serialize(selector)}).click(); true");
            await browser.WaitForPath(new Uri(href).AbsolutePath);
        }
        async Task CheckReturn()
        {
            var href = (await browser.Evaluate("[...document.querySelectorAll('main a')].find(a=>a.textContent.trim()==='Back to results').href")).GetString()!;
            var uri = new Uri(href); var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
            Require(uri.AbsolutePath == "/Products" && query["search"] == product.Sku && query["brand"] == product.BrandId.ToString() &&
                query["category"] == product.CategoryId.ToString() && query["sort"] == "price" &&
                query["descending"].ToString().Equals("true", StringComparison.OrdinalIgnoreCase) && query["page"] == "1" && query.ContainsKey("active") && query["active"] == "",
                "Browser product journey lost inventory context: path=" + uri.AbsolutePath + "; keys=" + string.Join(',', query.Keys) +
                "; all-status=" + (query.ContainsKey("active") && query["active"].ToString() == "") + "; descending=" + query["descending"] + ".");
        }
        foreach (var width in new[] { 390, 768, 1366 })
        {
            await browser.Viewport(width); await browser.Navigate(browse);
            await CheckPage(browser, output, "filtered-inventory", width);
            Require((await browser.Evaluate("document.querySelectorAll('tbody tr').length === 1 && document.querySelector('tbody').textContent.includes('Out of stock.')")).GetBoolean(), "Filtered list did not explain the actual zero-stock fixture.");
            await Follow("tbody a");
            await CheckPage(browser, output, "product-detail", width); await CheckReturn();
            Require((await browser.Evaluate("document.querySelector('main').textContent.includes('Out of stock.')")).GetBoolean(), "Detail omitted the stock explanation.");
            await Follow("a[href*='/Products/Edit/']");
            await CheckPage(browser, output, "edit-product", width); await CheckReturn();
            Require((await browser.Evaluate("document.querySelector('main').textContent.includes('Choosing an inactive brand or category') && document.querySelector('input[name=\"ReturnUrl\"]').value.startsWith('/Products?')")).GetBoolean(), "Edit omitted lookup guidance or return context.");
            await Follow("a[href*='/Products/Details/']");
            await CheckReturn();
            await Follow("a[href*='/Products/Adjust/']");
            await CheckPage(browser, output, "adjust-stock", width);
            Require((await browser.Evaluate("document.querySelector('input[name=\"ReturnUrl\"]').value.includes('active=')")).GetBoolean(), "Stock form lost all-status return context.");
            await Follow("a[href*='/Products/Details/']"); await CheckReturn();
            await browser.Evaluate("[...document.querySelectorAll('main a')].find(a=>a.textContent.trim()==='Back to results').click(); true");
            await browser.WaitForPath("/Products");
            Require((await browser.Evaluate("document.querySelector('#Search').value === " + JsonSerializer.Serialize(product.Sku) + " && document.querySelector('#Sort').value === 'price' && document.querySelector('#Active').value === ''")).GetBoolean(), "Back to results did not restore the filtered inventory form.");
        }
        Pass("browser: 12 inventory list/detail/edit/stock layouts at 390/768/1366; actual View/Edit/Cancel/Adjust/Back links retain all filters, sort/page and all-status context; availability and lookup guidance");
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
                if (width == 390)
                    Require((await browser.Evaluate("document.querySelector('tbody td').getBoundingClientRect().width >= 150 && getComputedStyle(document.querySelector('tbody td:nth-child(2)')).display === 'none' && getComputedStyle(document.querySelector('tbody td:first-child .badge')).display !== 'none'")).GetBoolean(), "Mobile lookup row did not give long names readable space/status.");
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
        await browser.Navigate("/Reports/Stock");
        Require((await browser.Evaluate("document.querySelector('#Brand').tagName==='SELECT' && document.querySelector('#Category').tagName==='SELECT' && document.querySelector('#Brand').options.length>1")).GetBoolean(),"Stock report still requires typed lookup identifiers.");
        await browser.Evaluate("document.querySelector('#Search').value='usability-definitely-no-match';document.querySelector('main form').requestSubmit();true");
        await WaitFor(browser,"document.querySelector('main').textContent.includes('No matching active products')","Filtered report empty state missing.");
        Require((await browser.Evaluate("new URL(document.querySelector('a[href*=\"StockCsv\"]').href).searchParams.get('search')==='usability-definitely-no-match'")).GetBoolean(),"Stock export lost visible report filters.");
        await browser.Navigate("/Reports/Sales?from=2027-02-01&to=2027-01-01");
        Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors') && document.querySelector('#From').value==='2027-02-01' && document.querySelector('#To').value==='2027-01-01'")).GetBoolean(),"Invalid report period lost error focus or filters.");
        await browser.Navigate("/Reports/Sales?from=2027-01-10&to=2027-01-10");
        Require((await browser.Evaluate("fetch(document.querySelector('a[href*=\"SalesCsv\"]').href).then(async r=>r.ok && r.headers.get('content-type').includes('text/csv') && !(await r.text()).includes('+923001234567'))")).GetBoolean(),"MVC sales export did not deliver a masked CSV.");
        await SignOut(browser);
        await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        await browser.Navigate("/Reports/Sales?from=2027-01-10&to=2027-01-10");
        Require((await browser.Evaluate("document.body.textContent.includes('120.00') && document.body.textContent.includes('80.00')")).GetBoolean(),"Cashier report did not show owned sales/cash figures.");
        await browser.Navigate("/Audit","/Account/AccessDenied"); await SignOut(browser);
        await SignIn(browser,"inventory",credentials["Seed:InventoryPassword"]!);
        await browser.Navigate("/Reports/Stock");
        await Milestone3Checks.RestartOrdersAsync(service:"Inventory.Api",stopOnly:true);
        try
        {
            await browser.Navigate("/Reports/Stock");
            Require((await browser.Evaluate("document.querySelector('main').textContent.includes('Stock report unavailable') && document.activeElement.classList.contains('validation-summary-errors')")).GetBoolean(),"Report outage did not show focused recovery feedback.");
        }
        finally { await Milestone3Checks.RestartOrdersAsync(service:"Inventory.Api"); }
        await browser.Navigate("/Reports/Stock"); await browser.Navigate("/Reports/Sales","/Account/AccessDenied"); await SignOut(browser);
        Pass("browser: sales/stock/audit at three widths, lookup selectors/empty filters/export context, invalid dates/error focus, masked MVC CSV, report dependency outage/recovery, Cashier figures and role denials");
    }

    private static async Task HistoryScenarioAsync(BrowserProtocol browser, IConfiguration credentials, string output, Guid id)
    {
        await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        foreach(var page in new[]{("order-history","/Orders"),("order-detail","/Orders/Details/"+id),("receipt","/Orders/Receipt/"+id)})
        foreach(var width in new[]{390,768,1366}) { await browser.Viewport(width); await browser.Navigate(page.Item2); await CheckPage(browser,output,page.Item1,width); }
        Require((await browser.Evaluate("!document.documentElement.outerHTML.includes('+923001234567') && document.body.textContent.includes('PKR')")).GetBoolean(),"Receipt HTML leaked phone or omitted currency.");
        await browser.Call("Emulation.setEmulatedMedia",new { media="print" });
        Require((await browser.Evaluate("getComputedStyle(document.querySelector('.topbar')).display === 'none' && getComputedStyle(document.querySelector('#print-receipt')).display === 'none' && getComputedStyle(document.querySelector('.skip-link')).display === 'none'")).GetBoolean(),"Receipt print stylesheet did not hide controls/navigation/focused skip link.");
        var printLayout = await browser.Evaluate("new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve({width:innerWidth,scroll:document.documentElement.scrollWidth,height:document.documentElement.scrollHeight}))))");
        Require(printLayout.GetProperty("scroll").GetInt32() <= printLayout.GetProperty("width").GetInt32(), "Receipt print media overflowed the viewport.");
        var printShot = await browser.Call("Page.captureScreenshot", new { format = "png", captureBeyondViewport = true,
            clip = new { x = 0, y = 0, width = printLayout.GetProperty("width").GetInt32(), height = printLayout.GetProperty("height").GetInt32(), scale = 1 } });
        await File.WriteAllBytesAsync(Path.Combine(output, "receipt-print-1366.png"), Convert.FromBase64String(printShot.GetProperty("data").GetString()!));
        await File.WriteAllTextAsync(Path.Combine(output, "receipt-print-layout.json"), printLayout.GetRawText());
        await browser.Call("Emulation.setEmulatedMedia",new { media="screen" });
        await browser.Navigate("/Orders/Details/"+id);
        await browser.Evaluate("document.querySelector('#Amount').value='101.00';true");
        Require((await browser.Evaluate("document.querySelector('#Amount').validity.rangeOverflow && document.querySelector('#payment-guidance').textContent.includes('100.00')")).GetBoolean(),"Payment form omitted its current balance limit.");
        var paymentKey=(await browser.Evaluate("document.querySelector('#Key').value")).GetString();
        await browser.Evaluate("document.querySelector('#cash-payment-form').submit();true");
        await WaitFor(browser,"document.readyState==='complete' && !!document.querySelector('.validation-summary-errors')","Server overpayment feedback missing.");
        Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors') && document.querySelector('#Amount').value==='101.00' && document.querySelector('#Key').value==="+JsonSerializer.Serialize(paymentKey))).GetBoolean(),"Overpayment feedback lost focus, amount or retry reference.");
        await browser.Navigate("/Orders/Details/"+id);
        await browser.Evaluate("document.querySelector('#Amount').value='12.50';document.querySelector('#Key').remove();document.querySelector('#cash-payment-form').submit();true");
        await WaitFor(browser,"document.readyState==='complete' && document.body.textContent.includes('payment reference is missing')","Missing payment reference was not rejected.");
        Require((await browser.Evaluate("document.querySelector('#Key').value==='00000000-0000-0000-0000-000000000000' && document.querySelector('#cash-payment-form button').disabled")).GetBoolean(),"Missing payment reference was silently replaced.");
        await browser.Navigate("/Orders/Details/"+id);
        paymentKey=(await browser.Evaluate("document.querySelector('#Key').value")).GetString();
        await Milestone3Checks.RestartOrdersAsync(stopOnly:true);
        try
        {
            var action=(await browser.Evaluate("document.querySelector('#cash-payment-form').action")).GetString()!;
            await browser.Evaluate("document.querySelector('#Amount').value='12.50';document.querySelector('#cash-payment-form').requestSubmit();true");
            await browser.WaitForPath(new Uri(action).AbsolutePath);
            Require((await browser.Evaluate("document.querySelector('h1').textContent==='Order unavailable' && document.querySelector('#Key').value==="+JsonSerializer.Serialize(paymentKey)+" && document.querySelector('#Amount').value==='12.50' && document.body.textContent.includes('Retry same payment')")).GetBoolean(),"Uncertain payment lost its original amount/reference.");
        }
        finally { await Milestone3Checks.RestartOrdersAsync(); }
        await browser.Evaluate("document.querySelector('main form').requestSubmit();true");
        var recorded=false;
        for(var attempt=0;attempt<100;attempt++) { await Task.Delay(100); try { recorded=(await browser.Evaluate("document.readyState==='complete' && document.body.textContent.includes('Cash payment recorded') && document.body.textContent.includes('87.50')")).GetBoolean(); } catch(CheckFailure) { } if(recorded) break; }
        Require(recorded,"MVC cash payment/redirect did not display the persisted balance.");
        await SignOut(browser);
        await SignIn(browser,"inventory",credentials["Seed:InventoryPassword"]!);
        await browser.Navigate("/Orders","/Account/AccessDenied");
        await SignOut(browser);
        Pass("browser: history/detail/receipt at 390/768/1366, masked receipt/print, balance guidance, server overpayment and error focus, missing key rejection, API-outage same-payment retry, real cash effect and InventoryManager denial");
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
        await browser.Evaluate("document.querySelector('.add-cart[data-id=\""+product.Id+"\"]').click();true");
        Require((await browser.Evaluate("document.activeElement.classList.contains('cart-quantity') && document.querySelector('#cart-announcement').textContent.includes('Added')")).GetBoolean(),"Add-to-cart focus/announcement failed.");
        await browser.Evaluate("document.querySelector('.remove-cart').click();true");
        Require((await browser.Evaluate("document.activeElement.id==='checkout-search' && document.querySelector('#cart-announcement').textContent.includes('Removed')")).GetBoolean(),"Remove-cart focus/announcement failed.");
        await browser.Evaluate("document.querySelector('.add-cart[data-id=\""+product.Id+"\"]').click();document.querySelector('#DiscountAmount').value='11';document.querySelector('#DiscountAmount').dispatchEvent(new Event('input',{bubbles:true}));true");
        Require((await browser.Evaluate("document.querySelector('#confirm-checkout').disabled && document.querySelector('#cart-feedback').textContent.includes('discount cannot exceed')")).GetBoolean(),"Discount feedback was not specific.");
        await browser.Evaluate("document.querySelector('#DiscountAmount').value='0';document.querySelector('#InitialPaidAmount').value='11';document.querySelector('#InitialPaidAmount').dispatchEvent(new Event('input',{bubbles:true}));true");
        Require((await browser.Evaluate("document.querySelector('#confirm-checkout').disabled && document.querySelector('#cart-feedback').textContent.includes('payment cannot exceed')")).GetBoolean(),"Payment feedback was not specific.");
        await browser.Evaluate("document.querySelector('#InitialPaidAmount').value='0';window.czoneRealFetch=window.fetch;window.czoneOldReady=false;window.fetch=async(...args)=>{const response=await window.czoneRealFetch(...args);if(String(args[0]).includes('no-match')){const body=await response.text();window.czoneOldReady=true;await new Promise(r=>setTimeout(r,500));return new Response(body,{status:response.status,headers:response.headers});}return response;};document.querySelector('#checkout-search').value='no-match';document.querySelector('#checkout-search-button').click();true");
        await WaitFor(browser,"window.czoneOldReady","Delayed real search fixture did not start.");
        await browser.Evaluate("document.querySelector('#checkout-search').value="+JsonSerializer.Serialize(product.Sku)+";document.querySelector('#checkout-search-button').click();true");
        await WaitFor(browser,"!!document.querySelector('.add-cart[data-id=\""+product.Id+"\"]') && document.querySelector('#checkout-results').getAttribute('aria-busy')==='false'","Latest search did not complete.");
        await Task.Delay(600);
        Require((await browser.Evaluate("!!document.querySelector('.add-cart[data-id=\""+product.Id+"\"]')")).GetBoolean(),"Older search replaced the latest real results.");
        await browser.Evaluate("window.fetch=()=>Promise.reject(new TypeError('Synthetic network outage'));document.querySelector('#checkout-search-button').click();true");
        await WaitFor(browser,"document.querySelector('#search-feedback').textContent.includes('unavailable')","Search outage feedback missing.");
        Require((await browser.Evaluate("document.querySelector('#checkout-cart').rows.length===1")).GetBoolean(),"Search outage discarded the cart.");
        await browser.Evaluate("window.fetch=window.czoneRealFetch;document.querySelector('#CustomerName').value='M3-MissingReference';document.querySelector('#CustomerPhone').value='03001234567';document.querySelector('#IdempotencyKey').remove();document.querySelector('#checkout-form').submit();true");
        await WaitFor(browser,"document.readyState==='complete' && document.body.textContent.includes('checkout reference is missing')","Missing checkout reference was not rejected.");
        Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors') && document.querySelector('#IdempotencyKey').value==='00000000-0000-0000-0000-000000000000' && document.querySelector('#confirm-checkout').disabled")).GetBoolean(),"Missing checkout reference was silently replaced or errors were unfocused.");
        await browser.Navigate("/Checkout");
        await browser.Evaluate("document.querySelector('#checkout-search').value="+JsonSerializer.Serialize(product.Sku)+";document.querySelector('#checkout-search-button').click();true");
        await WaitFor(browser,"!!document.querySelector('.add-cart[data-id=\""+product.Id+"\"]')","Fresh checkout fixture not found.");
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
            if (product.OnHand==1)
            {
                await ReservedAvailabilityAsync(browser,credentials,output,product);
                await browser.Navigate(path);
                await browser.Evaluate("window.czonePollFetch=window.fetch;window.fetch=()=>Promise.reject(new TypeError('Synthetic poll outage'));true");
                await WaitFor(browser,"document.querySelector('#processing-message').textContent.includes('temporarily unavailable')","Polling outage did not explain recovery.");
                await browser.Evaluate("window.fetch=window.czonePollFetch;true");
            }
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
        if(product.OnHand==1) await CancellationReviewAsync(browser,credentials,product);
    }

    private static async Task ReservedAvailabilityAsync(BrowserProtocol browser,IConfiguration credentials,string output,ProductDto product)
    {
        using var check=new CheckSupport();
        var admin=(await check.Login("admin",credentials["Seed:AdminPassword"]!)).AccessToken;
        async Task<ProductDto> Read()
        {
            using var response=await check.Call(CheckSupport.InventoryUrl,HttpMethod.Get,"/api/v1/products/"+product.Id,token:admin);
            await Expect(response,200,"reserved availability fixture");return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
        }
        var current=await Read();
        for(var attempt=0;attempt<60 && current.Reserved!=1;attempt++){await Task.Delay(100);current=await Read();}
        Require(current.OnHand==1 && current.Reserved==1 && current.Available==0,"Live checkout did not reserve all fixture stock.");
        await SignIn(browser,"admin",credentials["Seed:AdminPassword"]!);
        foreach(var width in new[]{390,768,1366})
        {
            await browser.Viewport(width);await browser.Navigate("/Products/Details/"+product.Id);
            await CheckPage(browser,output,"fully-reserved-stock",width);
            Require((await browser.Evaluate("document.querySelector('main').textContent.includes('All stock is currently reserved.')")).GetBoolean(),"Fully reserved stock explanation missing.");
        }
        async Task SetProduct(bool active)
        {
            var item=await Read();using var response=await check.Call(CheckSupport.InventoryUrl,HttpMethod.Put,"/api/v1/products/"+item.Id,
                new UpdateProductRequest(item.Name,item.Description,item.BrandId,item.CategoryId,item.UnitPrice,item.ReorderThreshold,active),admin,item.Version);
            await Expect(response,200,"compound availability product status");
        }
        async Task SetBrand(bool active)
        {
            using var response=await check.Call(CheckSupport.InventoryUrl,HttpMethod.Get,"/api/v1/brands",token:admin);
            await Expect(response,200,"compound availability brand read");var brand=(await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Single(item=>item.Id==product.BrandId);
            using var changed=await check.Call(CheckSupport.InventoryUrl,HttpMethod.Put,"/api/v1/brands/"+brand.Id,new LookupInput(brand.Name,active),admin,brand.Version);
            await Expect(changed,200,"compound availability brand status");
        }
        try
        {
            await SetProduct(false);await SetBrand(false);await browser.Navigate("/Products/Details/"+product.Id);
            Require((await browser.Evaluate("['Product is inactive.','Brand is inactive.','All stock is currently reserved.'].every(t=>document.querySelector('main').textContent.includes(t))")).GetBoolean(),"Compound availability omitted a blocking reason.");
        }
        finally { await SetBrand(true);await SetProduct(true); }
        await SignOut(browser);await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        Pass("live checkout reservation: fully reserved stock at three viewports and compound product/brand/reservation reasons, with original fixture states restored");
    }

    private static async Task CancellationReviewAsync(BrowserProtocol browser,IConfiguration credentials,ProductDto product)
    {
        await SignIn(browser,"cashier",credentials["Seed:CashierPassword"]!);
        using var check=new CheckSupport();var admin=(await check.Login("admin",credentials["Seed:AdminPassword"]!)).AccessToken;
        using(var stock=await check.Call(CheckSupport.InventoryUrl,HttpMethod.Post,"/api/v1/products/"+product.Id+"/stock-adjustments",new AdjustStockRequest(1,"Synthetic cancellation review receipt"),admin,key:Guid.NewGuid()))
            await Expect(stock,200,"cancellation fixture receipt");
        await browser.Navigate("/Checkout");
        await browser.Evaluate("document.querySelector('#checkout-search').value="+JsonSerializer.Serialize(product.Sku)+";document.querySelector('#checkout-search-button').click();true");
        await WaitFor(browser,"!!document.querySelector('.add-cart[data-id=\""+product.Id+"\"]')","Cancellation product not found.");
        await browser.Evaluate("document.querySelector('.add-cart[data-id=\""+product.Id+"\"]').click();document.querySelector('#CustomerName').value='M3-Cancel Review';document.querySelector('#CustomerPhone').value='03001234567';true");
        var root=Path.Combine(credentials["LocalProfile:DataRoot"]!,"fault-barriers");Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(Path.Combine(root,"after-reserve.pause"),"armed");
        try
        {
            await browser.Evaluate("document.querySelector('#checkout-form').requestSubmit();true");
            await WaitFor(browser,"!!document.querySelector('#order-status[data-pending=\"true\"]')","Cancellation order did not reach Pending.");
            await browser.Evaluate("document.querySelector('form[action*=\"/Checkout/Cancel\"]').requestSubmit();true");
            await WaitFor(browser,"document.querySelector('#processing-state')?.textContent.trim()==='Cancelled'","Pending order cancellation was not reflected.");
            Require((await browser.Evaluate("!document.querySelector('#cash-payment-form') && document.body.textContent.includes('Cancellation recorded')")).GetBoolean(),"Cancelled order showed incorrect next action.");
        }
        finally { await Milestone3Checks.RestartOrdersAsync("after-reserve"); }
        await SignOut(browser);
        Pass("cart focus/specific validation, real delayed-search ordering/search outage, missing checkout key, pending polling outage and actual pending cancellation");
    }

    private static async Task RedesignScenarioAsync(BrowserProtocol browser, IConfiguration credentials, string output)
    {
        foreach (var width in new[] { 390, 768, 1366 })
        {
            await browser.Viewport(width);
            foreach (var page in new[] { ("overview", "/"), ("inventory", "/Products"), ("add-product", "/Products/Create"), ("checkout", "/Checkout"), ("reports", "/Reports/Sales") })
            {
                await browser.Navigate(page.Item2);
                await CheckPage(browser, output, page.Item1, width);
            }
        }
        await browser.Navigate("/Products?sort=price&descending=true&active=");
        Require((await browser.Evaluate("document.querySelectorAll('.inventory-table tbody tr').length > 0")).GetBoolean(), "Redesign check needs seeded test products.");
        var sku = (await browser.Evaluate("document.querySelector('.inventory-product small').textContent")).GetString()!;
        await browser.Evaluate("document.body.dataset.submitting='true';document.querySelector('#Search').value=" + JsonSerializer.Serialize(sku) + ";document.querySelector('.inventory-filters button[type=submit]').click();true");
        await WaitFor(browser, "!document.body.dataset.submitting && !!document.querySelector('.inventory-table')", "Inventory filter submission did not complete.");
        Require((await browser.Evaluate("(()=>{const q=Object.fromEntries([...new URLSearchParams(location.search)].map(([k,v])=>[k.toLowerCase(),v]));return q.descending?.toLowerCase()==='true' && q.active==='' && document.querySelectorAll('.inventory-table tbody tr').length===1})()")).GetBoolean(), "Inventory filtering lost direction/all-status or returned the wrong product count.");
        var href = (await browser.Evaluate("document.querySelector('.product-name').href")).GetString()!;
        await browser.Evaluate("document.querySelector('.product-name').click();true");
        await browser.WaitForPath(new Uri(href).AbsolutePath);
        Require((await browser.Evaluate("document.querySelector('h1').textContent.trim().length>0 && [...document.querySelectorAll('main a')].some(a=>a.textContent==='Back to results')")).GetBoolean(), "Product name link did not open details with return context.");
        foreach (var width in new[] { 390, 1366 })
        {
            await browser.Viewport(width);
            await browser.Navigate("/Products?search=czone-ui-no-match-" + Guid.NewGuid().ToString("N"));
            Require((await browser.Evaluate("document.querySelector('.empty-state').textContent.includes('No matching products') && !!document.querySelector('.empty-state a')")).GetBoolean(), "Empty inventory lacks a recovery action.");
            await CheckPage(browser, output, "empty-inventory", width);
        }
        var productId = new Uri(href).Segments.Last();
        foreach (var width in new[] { 390, 768, 1366 })
        foreach (var page in new[] { ("product-details", "/Products/Details/" + productId), ("edit-product", "/Products/Edit/" + productId), ("adjust-stock", "/Products/Adjust/" + productId),
            ("brands", "/Catalog?kind=brands"), ("categories", "/Catalog?kind=categories"), ("change-password", "/Account/ChangePassword") })
        {
            await browser.Viewport(width);
            await browser.Navigate(page.Item2);
            await CheckPage(browser, output, page.Item1, width);
        }
        await CheckPasswordVisibilityAsync(browser, "CurrentPassword");
        await CheckPasswordVisibilityAsync(browser, "NewPassword");
        foreach (var width in new[] { 390, 768, 1366 })
        foreach (var page in new[] { ("staff", "/Staff"), ("stock-report", "/Reports/Stock"), ("audit", "/Audit"), ("order-history", "/Orders"), ("system-health", "/SystemHealth"), ("staff-create", "/Staff/Create") })
        {
            await browser.Viewport(width);
            await browser.Navigate(page.Item2);
            await CheckPage(browser, output, page.Item1, width);
        }
        await CheckPasswordVisibilityAsync(browser, "Password");
        await browser.Navigate("/SystemHealth");
        await WaitFor(browser, "!document.querySelector('#health-updates').hidden", "System health update control was not enabled.");
        Require(!(await browser.Evaluate("document.hidden")).GetBoolean(), "The test browser is hidden, so System health correctly pauses its updates.");
        var firstCheck = (await browser.Evaluate("document.querySelector('#health-latest time').dateTime")).GetString()!;
        await browser.Evaluate("document.querySelector('#health-updates').click();document.querySelector('#health-updates').click();true");
        await WaitFor(browser, "document.querySelector('#health-latest time').dateTime!==" + JsonSerializer.Serialize(firstCheck), "System health did not update without a page reload.");
        Require((await browser.Evaluate("document.querySelectorAll('#health-latest .text-bg-success').length>=4 && document.querySelector('#health-latest .store-summary dd').textContent==='4 of 4' && !document.querySelector('#health-latest .alert')")).GetBoolean(), "System health did not report four running services.");
        await browser.Call("Network.enable");
        await browser.Call("Network.setBlockedURLs", new { urls = new[] { "*/SystemHealth/Latest*" } });
        await browser.Evaluate("document.querySelector('#health-updates').click();document.querySelector('#health-updates').click();true");
        await WaitFor(browser, "!!document.querySelector('[data-health-stale]')", "System health did not warn about a lost update.");
        await browser.Call("Network.setBlockedURLs", new { urls = Array.Empty<string>() });
        await WaitFor(browser, "!document.querySelector('[data-health-stale]') && document.querySelector('#health-updates').getAttribute('aria-pressed')==='false'", "System health did not recover by itself after a lost update.", 150);
        await browser.Call("Network.disable");
        await SignOut(browser);
        foreach (var role in new[] { ("cashier", "Seed:CashierPassword"), ("inventory", "Seed:InventoryPassword") })
        {
            await SignIn(browser, role.Item1, credentials[role.Item2]!);
            await browser.Viewport(1366);
            await browser.Navigate("/Products");
            Require((await browser.Evaluate("!!document.querySelector('.page-actions a[href*=Create]')")).GetBoolean() == (role.Item1 == "inventory"), "Inventory editor controls do not match the role.");
            await CheckPage(browser, output, role.Item1 + "-inventory", 1366);
            await browser.Navigate("/");
            Require((await browser.Evaluate("!document.querySelector('.milestone-list') && document.querySelectorAll('.quick-actions a').length>0")).GetBoolean(), "Dashboard still shows implementation milestones or lacks role actions.");
            await CheckPage(browser, output, role.Item1 + "-overview", 1366);
            Require((await browser.Evaluate("!document.querySelector('.sidebar a[href=\"/SystemHealth\"]')")).GetBoolean(), "System health link is shown to a non-Admin role.");
            await browser.Navigate("/SystemHealth", "/Account/AccessDenied");
            await browser.Navigate("/SystemHealth/Latest", "/Account/AccessDenied");
            await SignOut(browser);
        }
        foreach (var width in new[] { 390, 768, 1366 })
        foreach (var page in new[] { ("forgot-password", "/Account/ForgotPassword"), ("reset-password", "/Account/ResetPassword") })
        {
            await browser.Viewport(width);
            await browser.Navigate(page.Item2);
            await CheckPage(browser, output, page.Item1, width);
        }
        await CheckPasswordVisibilityAsync(browser, "NewPassword");
        await browser.Navigate("/Account/SignIn");
        await browser.Evaluate("document.querySelector('#Username').value='ui-no-such-staff';document.querySelector('#Password').value='Ui-fake-password-123!';document.querySelector('form[action=\"/Account/SignIn\"]').requestSubmit();true");
        await WaitFor(browser, "!!document.querySelector('.validation-summary-errors') && document.activeElement.classList.contains('validation-summary-errors')", "Sign-in error summary did not receive focus.");
        Require((await browser.Evaluate("document.querySelector('#Username').value==='ui-no-such-staff' && document.querySelector('#Password').value==='' && document.querySelector('#Password').type==='password'")).GetBoolean(), "Failed sign-in did not retain username and clear/mask password.");
        await browser.Viewport(390);
        await CheckPage(browser, output, "sign-in-error", 390);
        await browser.Navigate("/Account/ForgotPassword");
        await browser.Evaluate("document.querySelector('#Email').value='not-an-email';document.querySelector('form[action=\"/Account/ForgotPassword\"]').submit();true");
        await WaitFor(browser, "!!document.querySelector('.validation-summary-errors') && document.activeElement.classList.contains('validation-summary-errors')", "Recovery email validation did not receive focus.");
        await CheckPage(browser, output, "recovery-error", 390);
        await browser.Navigate("/Account/ResetPassword");
        await browser.Evaluate("document.querySelector('#NewPassword').value='short';document.querySelector('form[action=\"/Account/ResetPassword\"]').submit();true");
        await WaitFor(browser, "!!document.querySelector('.validation-summary-errors') && document.activeElement.classList.contains('validation-summary-errors')", "Reset validation did not receive focus.");
        Require((await browser.Evaluate("document.querySelector('#NewPassword').value===''")).GetBoolean(), "Reset error echoed password input.");
        await CheckPage(browser, output, "reset-error", 390);
        Pass("redesign: 69 page/viewport cases; Admin-only self-updating system health; sampled contrast/local assets, workspace and focused-account keyboard navigation, three-role controls, inventory filters/links, staff/report/audit layouts, password visibility and safe account validation; no order/stock/password changes");
    }

    private static async Task CheckPasswordVisibilityAsync(BrowserProtocol browser, string id)
    {
        var target = JsonSerializer.Serialize(id);
        var click = await browser.Evaluate($"(()=>{{const b=document.querySelector('[aria-controls=\"'+{target}+'\"][data-password-toggle]');b.click();return {{type:document.getElementById({target}).type,count:document.querySelectorAll('[data-password-toggle]').length}};}})()");
        Require(click.GetProperty("type").GetString() == "text", "Password visibility did not toggle by click: " + click.GetRawText());
        await browser.Evaluate($"document.querySelector('[aria-controls=\"'+{target}+'\"][data-password-toggle]').click();true");
        await browser.Evaluate($"document.getElementById({target}).value='Ui-fake-visibility-123!';document.querySelector('[aria-controls=\"'+{target}+'\"][data-password-toggle]').focus();true");
        await browser.Key("Enter", 13);
        var visible = await browser.Evaluate($"({{type:document.getElementById({target}).type,pressed:document.querySelector('[aria-controls=\"'+{target}+'\"]').getAttribute('aria-pressed'),focus:document.activeElement.tagName,script:typeof errorSummary}})");
        Require(visible.GetProperty("type").GetString() == "text" && visible.GetProperty("pressed").GetString() == "true", "Password visibility did not toggle by keyboard: " + id + " " + visible.GetRawText());
        await browser.Evaluate("window.dispatchEvent(new PageTransitionEvent('pageshow',{persisted:true}));true");
        Require((await browser.Evaluate($"document.getElementById({target}).type==='password' && document.querySelector('[aria-controls=\"'+{target}+'\"]').getAttribute('aria-pressed')==='false'")).GetBoolean(), "Pageshow handler did not mask the password again.");
        await browser.Evaluate($"document.getElementById({target}).value='';true");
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
        await CheckContrast(browser, label);
        var layout = await browser.Evaluate("document.fonts.ready.then(()=>({width:innerWidth,scroll:document.documentElement.scrollWidth,bootstrap:typeof bootstrap,icons:getComputedStyle(document.querySelector('.sidebar .nav-link i,main .bi'),'::before').fontFamily,external:performance.getEntriesByType('resource').filter(r=>!r.name.startsWith(location.origin)).length}))");
        var screenshot = await browser.Call("Page.captureScreenshot", new { format = "png", captureBeyondViewport = true });
        await File.WriteAllBytesAsync(Path.Combine(output, $"{label}-{width}.png"), Convert.FromBase64String(screenshot.GetProperty("data").GetString()!));
        Require(layout.GetProperty("scroll").GetInt32() <= width && layout.GetProperty("bootstrap").GetString() == "object" &&
            layout.GetProperty("icons").GetString()!.Contains("bootstrap-icons", StringComparison.Ordinal) && layout.GetProperty("external").GetInt32() == 0,
            $"{label} {width}px: overflow or local asset failure (scroll={layout.GetProperty("scroll")}, bundle={layout.GetProperty("bootstrap")}, external={layout.GetProperty("external")}).");
        if ((await browser.Evaluate("!!document.querySelector('.validation-summary-errors')")).GetBoolean())
        {
            Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors')")).GetBoolean(),label+": error summary did not receive focus.");
            await browser.Evaluate("document.querySelector('.skip-link').focus();true");
        }
        else await browser.Key("Tab", 9);
        Require((await browser.Evaluate("document.activeElement.classList.contains('skip-link')")).GetBoolean(), $"{label} {width}px: skip-link focus failed.");
        if (width < 992)
        {
            if (!(await browser.Evaluate("!!document.querySelector('[aria-label=\"Open navigation\"]')")).GetBoolean())
            {
                Require((await browser.Evaluate("document.body.classList.contains('account-layout') && !!document.querySelector('.account-brand') && !document.querySelector('.sidebar')")).GetBoolean(), "Missing mobile navigation outside the focused account layout.");
                return;
            }
            await browser.Evaluate("document.querySelector('[aria-label=\"Open navigation\"]').click(); true");
            await WaitFor(browser, "document.querySelector('#navigation').classList.contains('show') && document.activeElement.id === 'navigation'", "Mobile navigation did not open/focus.");
            await browser.Key("Escape", 27);
            await WaitFor(browser, "!document.querySelector('#navigation').classList.contains('show') && document.activeElement.getAttribute('aria-label') === 'Open navigation'", "Mobile navigation did not close/restore focus.");
        }
    }

    private static async Task WaitFor(BrowserProtocol browser, string expression, string label, int attempts=100)
    {
        for (var attempt=0;attempt<attempts;attempt++)
        {
            try { if ((await browser.Evaluate(expression)).GetBoolean()) return; } catch (CheckFailure) { }
            await Task.Delay(100);
        }
        throw new CheckFailure(label);
    }

    private static async Task CheckContrast(BrowserProtocol browser, string label)
    {
        var failures=await browser.Evaluate("""
            (()=>{
                const rgb=s=>(s.match(/[\d.]+/g)||[]).map(Number);
                const over=(a,b)=>{const t=a[3]??1;return [0,1,2].map(i=>a[i]*t+b[i]*(1-t));};
                const lum=c=>c.map(v=>{v/=255;return v<=.04045?v/12.92:((v+.055)/1.055)**2.4;}).reduce((n,v,i)=>n+v*[.2126,.7152,.0722][i],0);
                return [...document.querySelectorAll('main h1,main h2,main h3,main p,main label,main a,main button,main th,main td,main dt,main dd')]
                    .filter(e=>e.getClientRects().length && e.textContent.trim() && !e.closest('[disabled],[aria-hidden="true"]') && getComputedStyle(e).visibility==='visible')
                    .slice(0,200).flatMap(e=>{
                        const style=getComputedStyle(e), parents=[];for(let p=e;p;p=p.parentElement) parents.unshift(p);
                        let bg=[255,255,255];for(const p of parents) bg=over(rgb(getComputedStyle(p).backgroundColor),bg);
                        const fg=over(rgb(style.color),bg),a=lum(fg),b=lum(bg),ratio=(Math.max(a,b)+.05)/(Math.min(a,b)+.05);
                        const large=parseFloat(style.fontSize)>=24 || (parseFloat(style.fontSize)>=18.66 && parseInt(style.fontWeight)>=700);
                        return ratio+.01>=(large?3:4.5)?[]:[{tag:e.tagName,classes:e.className,ratio:Math.round(ratio*100)/100}];
                    });
            })()
            """);
        Require(failures.GetArrayLength()==0,label+": sampled main-content text contrast failed: "+failures.GetRawText());
    }

    private static async Task AccountReviewAsync(BrowserProtocol browser, IConfiguration credentials, string output)
    {
        await SignIn(browser,"admin",credentials["Seed:AdminPassword"]!);
        foreach(var page in new[]{("account-change","/Account/ChangePassword"),("staff-create","/Staff/Create")})
        foreach(var width in new[]{390,768,1366}) { await browser.Viewport(width);await browser.Navigate(page.Item2);await CheckPage(browser,output,page.Item1,width); }
        await browser.Navigate("/Staff/Create");
        await browser.Evaluate("document.querySelector('form[action=\"/Staff/Save\"]').submit(); true");
        await WaitFor(browser,"document.readyState==='complete' && !!document.querySelector('.validation-summary-errors')","Staff invalid form feedback missing.");
        Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors') && document.querySelector('input[type=password]').value === ''")).GetBoolean(),"Staff validation focus/password clearing failed.");
        await SignOut(browser);
        foreach(var page in new[]{("account-recovery","/Account/ForgotPassword"),("account-reset","/Account/ResetPassword")})
        foreach(var width in new[]{390,768,1366}) { await browser.Viewport(width);await browser.Navigate(page.Item2);await CheckPage(browser,output,page.Item1,width); }
        await browser.Navigate("/Account/SignIn");
        await browser.Evaluate("document.querySelector('#Username').value='usability-no-such-user';document.querySelector('#Password').value='synthetic-wrong-password';document.querySelector('form[action=\"/Account/SignIn\"]').requestSubmit();true");
        await WaitFor(browser,"document.readyState==='complete' && !!document.querySelector('.validation-summary-errors')","Sign-in failure feedback missing.");
        Require((await browser.Evaluate("document.activeElement.classList.contains('validation-summary-errors') && document.querySelector('#Username').value==='usability-no-such-user' && document.querySelector('#Password').value===''")).GetBoolean(),"Sign-in errors lost focus/input or retained password.");
        await browser.Navigate("/Account/ForgotPassword");
        await browser.Evaluate("document.querySelector('#Email').value='usability-missing@czone.example.invalid';document.querySelector('form').requestSubmit();true");
        await WaitFor(browser,"document.body.textContent.includes('If the account is eligible')","Generic recovery feedback missing.");
        Require((await browser.Evaluate("document.body.textContent.includes('administrator') && !document.body.textContent.includes('does not exist')")).GetBoolean(),"Recovery revealed account existence or omitted next action.");
        Pass("account/staff review: 12 layouts, failed sign-in/staff validation focus and secret clearing, generic recovery feedback; sampled text contrast on reviewed pages");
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
            do
            {
                var receive = socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                // With the screen off, Edge can leave a screenshot waiting a minute for a new frame. Bringing the page forward draws one.
                while (method == "Page.captureScreenshot" && await Task.WhenAny(receive, Task.Delay(2000, cancellationToken)) != receive)
                    await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id = ++sequence, method = "Page.bringToFront" }), WebSocketMessageType.Text, true, cancellationToken);
                received = await receive; message.Write(buffer, 0, received.Count);
            } while (!received.EndOfMessage);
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
        await Call("Input.dispatchKeyEvent", new { type = "keyDown", key, code = key, windowsVirtualKeyCode = code, text = key == "Enter" ? "\r" : "" });
        await Call("Input.dispatchKeyEvent", new { type = "keyUp", key, code = key, windowsVirtualKeyCode = code });
    }
}
