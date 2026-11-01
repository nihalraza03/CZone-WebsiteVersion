using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using CZone.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using SkiaSharp;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public static class CatalogFormChecks
{
    public static async Task RunAsync()
    {
        using var check = new CheckSupport();
        using var mvc = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
            { BaseAddress = new Uri(WebUrl), Timeout = TimeSpan.FromSeconds(15) };
        var prefix = "M3-MVC-" + Guid.NewGuid().ToString("N")[..10];
        var token = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
        var lookups = new Dictionary<string, LookupDto>();
        var unused = new Dictionary<string, LookupDto>();
        static string Hidden(string html, string name) => WebUtility.HtmlDecode(Regex.Match(html,
            "name=\"" + Regex.Escape(name) + "\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        async Task<HttpResponseMessage> Post(string path, string html, Dictionary<string, string> fields)
        {
            fields["__RequestVerificationToken"] = Hidden(html, "__RequestVerificationToken");
            Require(fields["__RequestVerificationToken"].Length > 20, "Real MVC antiforgery field missing.");
            return await mvc.PostAsync(path, new FormUrlEncodedContent(fields));
        }
        async Task<LookupDto> Lookup(string kind, Guid? id = null)
        {
            using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/" + kind, token: token);
            await Expect(response, 200, "persisted MVC lookup");
            return (await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Single(item => id.HasValue ? item.Id == id : item.Name == prefix + "-" + kind);
        }
        async Task<ProductDto> Product(Guid id)
        {
            using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products/" + id, token: token);
            await Expect(response, 200, "persisted MVC product");
            return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
        }
        static void ReturnedFilters(HttpResponseMessage response, string kind, string search, string status)
        {
            var query = QueryHelpers.ParseQuery(new Uri(new Uri(WebUrl), response.Headers.Location!).Query);
            Require(query["kind"] == kind && query["search"] == search && query["status"] == status, "Catalog action lost its return filters.");
        }
        static string Rows(string html) => Regex.Match(html, "<tbody>(.*?)</tbody>", RegexOptions.Singleline).Groups[1].Value;
        async Task ChangeStatus(string kind, LookupDto item, bool active)
        {
            var html = await mvc.GetStringAsync($"/Catalog/Status?kind={kind}&id={item.Id}&isActive={active}&search={prefix}&status=all");
            Require(Hidden(html, "Version") == item.Version && (await Lookup(kind, item.Id)).Version == item.Version, "Status confirmation GET changed the entry.");
            var fields = new Dictionary<string, string> { ["Kind"] = kind, ["Id"] = item.Id.ToString(), ["Version"] = item.Version,
                ["IsActive"] = active.ToString(), ["Search"] = prefix, ["Status"] = "all", ["Name"] = "must-not-rename" };
            using (var response = await mvc.PostAsync("/Catalog/Status", new FormUrlEncodedContent(fields)))
                await Expect(response, 400, "status antiforgery enforcement");
            using (var response = await Post("/Catalog/Status", html, fields))
            { await Expect(response, 302, "explicit MVC lifecycle action"); ReturnedFilters(response, kind, prefix, "all"); }
            var saved = await Lookup(kind, item.Id);
            Require(saved.IsActive == active && saved.Name == item.Name && saved.Version != item.Version, "Status action renamed the entry or failed to persist its state/version.");
            using (var response = await Post("/Catalog/Status", html, fields))
            {
                await Expect(response, 200, "stale status confirmation");
                var error = await response.Content.ReadAsStringAsync();
                Require(error.Contains("record changed", StringComparison.Ordinal) && Hidden(error, "Version") == item.Version, "Stale status confirmation silently refreshed its version.");
            }
            fields.Remove("Version");
            using (var response = await Post("/Catalog/Status", html, fields))
            {
                await Expect(response, 200, "missing status version");
                Require((await response.Content.ReadAsStringAsync()).Contains("Reload the confirmation page", StringComparison.Ordinal), "Missing status version feedback absent.");
            }
            fields["Version"] = saved.Version; fields.Remove("IsActive");
            using (var response = await Post("/Catalog/Status", html, fields))
            {
                await Expect(response, 200, "missing target status");
                Require((await response.Content.ReadAsStringAsync()).Contains("Choose Deactivate or Reactivate", StringComparison.Ordinal) && (await Lookup(kind, item.Id)).Version == saved.Version,
                    "Missing status target changed data.");
            }
        }
        try
        {
            var login = await mvc.GetStringAsync("/Account/SignIn");
            using (var response = await Post("/Account/SignIn", login, new() { ["Username"] = "inventory", ["Password"] = check.Identity["Seed:InventoryPassword"]! }))
                await Expect(response, 302, "MVC catalog sign-in");
            foreach (var kind in new[] { "brands", "categories" })
            {
                var html = await mvc.GetStringAsync("/Catalog?kind=" + kind);
                var fields = new Dictionary<string, string> { ["Kind"] = kind, ["Name"] = prefix + "-" + kind, ["IsActive"] = "true" };
                if (kind == "brands") fields["Version"] = ""; // Actual create form posts an empty hidden field; omission must also work.
                using (var response = await Post("/Catalog/Save", html, fields)) await Expect(response, 302, "MVC " + kind + " create without version");
                var saved = await Lookup(kind);
                html = await mvc.GetStringAsync($"/Catalog?kind={kind}&id={saved.Id}");
                Require(Hidden(html, "Version") == saved.Version, "Lookup edit did not retain its real version.");
                fields["Id"] = saved.Id.ToString(); fields["Version"] = saved.Version; fields["Name"] += "-edited";
                using (var response = await Post("/Catalog/Save", html, fields)) await Expect(response, 302, "MVC lookup edit with version");
                foreach (var missing in new[] { false, true })
                {
                    if (missing) fields.Remove("Version");
                    using var response = await Post("/Catalog/Save", html, fields);
                    await Expect(response, 200, "MVC lookup rejects stale/missing version");
                    Require((await response.Content.ReadAsStringAsync()).Contains(missing ? "If-Match version is required" : "record changed", StringComparison.Ordinal), "Lookup edit lost its concurrency protection.");
                    Require((await Lookup(kind, saved.Id)).Version != saved.Version, "Lookup stale edit overwrote its version.");
                }
                using var invalid = await Post("/Catalog/Save", html, new() { ["Kind"] = kind, ["Name"] = "", ["Version"] = "" });
                await Expect(invalid, 200, "required lookup name");
                Require((await invalid.Content.ReadAsStringAsync()).Contains("Name field is required", StringComparison.Ordinal), "Lookup name validation was disabled.");

                // Use real MVC forms for the daily catalog lifecycle and search/status filters.
                saved = await Lookup(kind, saved.Id);
                using (var response = await Post("/Catalog/Save", html, new() { ["Kind"] = kind, ["Name"] = saved.Name, ["IsActive"] = "true" }))
                {
                    await Expect(response, 200, "duplicate catalog name");
                    Require((await response.Content.ReadAsStringAsync()).Contains("unique value", StringComparison.Ordinal), "Duplicate name feedback missing.");
                }
                var extraName = prefix + "-" + kind + "-inactive";
                using (var response = await Post("/Catalog/Save", html, new() { ["Kind"] = kind, ["Name"] = extraName, ["IsActive"] = "false" }))
                    await Expect(response, 302, "inactive lookup creation");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/" + kind, token: token))
                {
                    await Expect(response, 200, "inactive lookup fixture read");
                    unused[kind] = (await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Single(item => item.Name == extraName);
                }
                html = await mvc.GetStringAsync($"/Catalog?kind={kind}&search={prefix.ToLowerInvariant()}&status=active");
                Require(Rows(html).Contains(saved.Name, StringComparison.Ordinal) && !Rows(html).Contains(extraName, StringComparison.Ordinal), "Active/case-insensitive name filter failed.");
                html = await mvc.GetStringAsync($"/Catalog?kind={kind}&search={prefix}&status=inactive");
                Require(!Rows(html).Contains(saved.Name, StringComparison.Ordinal) && Rows(html).Contains(extraName, StringComparison.Ordinal), "Inactive name filter failed.");
                var none = await mvc.GetStringAsync($"/Catalog?kind={kind}&search={prefix}-no-match&status=all");
                Require(none.Contains("No matching entries", StringComparison.Ordinal) && none.Contains("Clear filters", StringComparison.Ordinal), "Filtered empty state missing.");
                using (var response = await mvc.GetAsync($"/Catalog?kind={kind}&status=invalid")) await Expect(response, 400, "invalid catalog status filter");
                using (var response = await mvc.GetAsync($"/Catalog?kind={kind}&search=" + new string('x', 151))) await Expect(response, 400, "oversized catalog search");
                await ChangeStatus(kind, saved, false);
                saved = await Lookup(kind, saved.Id);
                html = await mvc.GetStringAsync($"/Catalog?kind={kind}&search={prefix}&status=inactive");
                Require(Rows(html).Contains(saved.Name, StringComparison.Ordinal) && html.Contains("Reactivate " + saved.Name, StringComparison.Ordinal), "Inactive entry cannot be found/reactivated.");
                await ChangeStatus(kind, saved, true);
                lookups[kind] = await Lookup(kind, saved.Id);
            }
            var brand = lookups["brands"];
            var category = lookups["categories"];
            var browse = $"/Products?page=1&search={prefix}&brand={brand.Id}&category={category.Id}&sort=price&descending=True&active=";
            void ReturnedProductFilters(HttpResponseMessage response, string expected)
            {
                var destination = new Uri(new Uri(WebUrl), response.Headers.Location!);
                Require(destination.Host == "localhost" && destination.AbsolutePath.StartsWith("/Products/Details/", StringComparison.Ordinal) &&
                    QueryHelpers.ParseQuery(destination.Query)["ReturnUrl"] == expected, "Product mutation lost or escaped its inventory return context.");
            }
            var productHtml = await mvc.GetStringAsync("/Products/Create?returnUrl=" + Uri.EscapeDataString(browse));
            Require(Hidden(productHtml, "ReturnUrl") == browse, "Create lost its inventory return context.");
            var productFields = new Dictionary<string, string> { ["Version"] = "", ["Sku"] = prefix, ["Name"] = prefix,
                ["BrandId"] = brand.Id.ToString(), ["CategoryId"] = category.Id.ToString(), ["UnitPrice"] = "10.00", ["InitialStock"] = "2", ["ReorderThreshold"] = "0", ["IsActive"] = "true", ["ReturnUrl"] = browse };
            Guid productId;
            using (var response = await Post("/Products/Save", productHtml, productFields))
            { await Expect(response, 302, "MVC product create without version"); ReturnedProductFilters(response, browse); productId = Guid.Parse(new Uri(new Uri(WebUrl), response.Headers.Location!).AbsolutePath.Split('/').Last()); }
            var product = await Product(productId);
            productHtml = await mvc.GetStringAsync("/Products/Edit/" + productId + "?returnUrl=" + Uri.EscapeDataString(browse));
            Require(Hidden(productHtml, "ReturnUrl") == browse, "Edit lost its inventory return context.");
            Require(Hidden(productHtml, "Version") == product.Version, "Product edit did not retain its real version.");
            productFields["Id"] = productId.ToString(); productFields["Version"] = product.Version; productFields["Name"] += "-edited";
            using (var response = await Post("/Products/Save", productHtml, productFields))
            { await Expect(response, 302, "MVC product edit with version"); ReturnedProductFilters(response, browse); }
            foreach (var missing in new[] { false, true })
            {
                if (missing) productFields.Remove("Version");
                using var response = await Post("/Products/Save", productHtml, productFields);
                await Expect(response, 200, "MVC product rejects stale/missing version");
                Require((await response.Content.ReadAsStringAsync()).Contains(missing ? "If-Match version is required" : "record changed", StringComparison.Ordinal), "Product edit lost its concurrency protection.");
                Require((await Product(productId)).Name == prefix + "-edited", "Stale product form overwrote saved data.");
                Require(Hidden(await response.Content.ReadAsStringAsync(), "ReturnUrl") == browse, "Validation error lost the inventory return context.");
            }
            foreach (var unsafeReturn in new[] { "https://example.invalid/", "//example.invalid/", "/\\example.invalid/", "/Account/SignIn", "/Products/../Account/SignIn" })
            {
                var html = await mvc.GetStringAsync("/Products/Edit/" + productId + "?returnUrl=" + Uri.EscapeDataString(unsafeReturn));
                Require(Hidden(html, "ReturnUrl") == "/Products", "Unsafe/non-inventory return URL was accepted.");
            }
            productFields["Version"] = (await Product(productId)).Version; productFields["ReturnUrl"] = "https://example.invalid/";
            using (var response = await Post("/Products/Save", productHtml, productFields))
            { await Expect(response, 302, "tampered return URL on save"); ReturnedProductFilters(response, "/Products"); }
            productFields["ReturnUrl"] = browse;
            var details = await mvc.GetStringAsync("/Products/Details/" + productId + "?returnUrl=" + Uri.EscapeDataString(browse));
            Require(Hidden(details, "ReturnUrl") == browse, "Detail/image form lost inventory return context.");
            using (var bitmap = new SKBitmap(2, 2))
            using (var image = SKImage.FromBitmap(bitmap))
            using (var png = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var upload = new MultipartFormDataContent())
            {
                var file = new ByteArrayContent(png.ToArray()); file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                upload.Add(file, "file", "catalog-check.png");
                upload.Add(new StringContent(productId.ToString()), "id");
                upload.Add(new StringContent((await Product(productId)).Version), "version");
                upload.Add(new StringContent(browse), "ReturnUrl");
                upload.Add(new StringContent(Hidden(details, "__RequestVerificationToken")), "__RequestVerificationToken");
                using var response = await mvc.PostAsync("/Products/Upload", upload);
                await Expect(response, 302, "MVC product image upload");
                ReturnedProductFilters(response, browse);
            }
            Require((await Product(productId)).HasImage, "MVC upload did not persist product image metadata.");
            using (var response = await mvc.GetAsync("/Products/Image/" + productId))
            { await Expect(response, 200, "MVC product image read"); Require(response.Content.Headers.ContentType?.MediaType == "image/png", "Uploaded image was not served as clean PNG."); }
            var adjustment = await mvc.GetStringAsync("/Products/Adjust/" + productId + "?returnUrl=" + Uri.EscapeDataString(browse));
            Require(Hidden(adjustment, "ReturnUrl") == browse, "Stock form lost inventory return context.");
            var stockFields = new Dictionary<string, string> { ["ProductId"] = productId.ToString(), ["Key"] = Hidden(adjustment, "Key"), ["Delta"] = "5", ["Reason"] = "Synthetic inventory receipt", ["ReturnUrl"] = browse };
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var response = await Post("/Products/Adjust", adjustment, stockFields);
                await Expect(response, 302, "MVC stock adjustment and retry");
                ReturnedProductFilters(response, browse);
            }
            Require((await Product(productId)).OnHand == 7, "Repeated MVC stock adjustment applied twice.");
            adjustment = await mvc.GetStringAsync("/Products/Adjust/" + productId);
            stockFields["Key"] = Hidden(adjustment, "Key"); stockFields["Delta"] = "-8";
            using (var response = await Post("/Products/Adjust", adjustment, stockFields))
            { await Expect(response, 200, "invalid MVC stock adjustment"); Require((await response.Content.ReadAsStringAsync()).Contains("stock limits", StringComparison.Ordinal), "Blocked stock adjustment feedback missing."); }
            var inventoryHtml = await mvc.GetStringAsync($"/Products?search={prefix}&brand={brand.Id}&category={category.Id}&active=true");
            Require(inventoryHtml.Contains(productId.ToString(), StringComparison.Ordinal), "Created stock cannot be found with name/brand/category filters.");
            product = await Product(productId);
            productFields["Version"] = product.Version; productFields["IsActive"] = "false";
            using (var response = await Post("/Products/Save", productHtml, productFields)) await Expect(response, 302, "MVC product deactivation");
            inventoryHtml = await mvc.GetStringAsync($"/Products?search={prefix}&active=false");
            Require(inventoryHtml.Contains(productId.ToString(), StringComparison.Ordinal) && inventoryHtml.Contains("Product is inactive.", StringComparison.Ordinal) && !(await Product(productId)).CanOrder, "Inactive product status/search explanation failed.");
            Require((await mvc.GetStringAsync($"/Products?search={prefix}&active=")).Contains(productId.ToString(), StringComparison.Ordinal), "MVC All products omitted the inactive fixture.");
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/products?search={prefix}&active=", token: token))
            {
                await Expect(response, 200, "API All products filter");
                Require((await response.Content.ReadFromJsonAsync<PageResult<ProductDto>>())!.Items.Any(item => item.Id == productId), "API All products omitted the inactive fixture.");
            }
            productFields["Version"] = (await Product(productId)).Version; productFields["IsActive"] = "true";
            using (var response = await Post("/Products/Save", productHtml, productFields)) await Expect(response, 302, "MVC product reactivation");
            var cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            foreach (var kind in new[] { "brands", "categories" })
            {
                var item = await Lookup(kind, lookups[kind].Id);
                await ChangeStatus(kind, item, false);
                product = await Product(productId);
                Require(product.IsActive && !product.CanOrder && product.OnHand == 7, "Lookup deactivation changed stock/product status or allowed ordering.");
                Require(kind == "brands" ? !product.BrandIsActive && product.CategoryIsActive : product.BrandIsActive && !product.CategoryIsActive,
                    "Availability response did not include actual lookup states.");
                var unavailable = await mvc.GetStringAsync("/Products/Details/" + productId);
                Require(unavailable.Contains(kind == "brands" ? "Brand is inactive." : "Category is inactive.", StringComparison.Ordinal) &&
                    unavailable.Contains(kind == "brands" ? "Review brand" : "Review category", StringComparison.Ordinal), "Unavailable detail omitted the reason/recovery action.");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products/" + productId, token: cashier))
                    await Expect(response, 404, "Cashier cannot select deactivated lookup products");
                await ChangeStatus(kind, await Lookup(kind, item.Id), true);
                Require((await Product(productId)).CanOrder, "Lookup reactivation did not restore stocked active product availability.");
                var entry = unused[kind];
                var confirmation = await mvc.GetStringAsync($"/Catalog/Delete?kind={kind}&id={entry.Id}&search={prefix}&status=inactive");
                using var deleted = await Post("/Catalog/Delete", confirmation, new() { ["Kind"] = kind, ["Id"] = entry.Id.ToString(), ["Version"] = entry.Version, ["Search"] = prefix, ["Status"] = "inactive" });
                await Expect(deleted, 302, "MVC unused inactive lookup deletion"); ReturnedFilters(deleted, kind, prefix, "inactive");
            }
            adjustment = await mvc.GetStringAsync("/Products/Adjust/" + productId);
            stockFields["Key"] = Hidden(adjustment, "Key"); stockFields["Delta"] = "-7";
            using (var response = await Post("/Products/Adjust", adjustment, stockFields)) await Expect(response, 302, "zero-stock availability fixture");
            Require((await Product(productId)).Available == 0 && (await mvc.GetStringAsync("/Products/Details/" + productId)).Contains("Out of stock.", StringComparison.Ordinal),
                "Zero-stock product did not explain its availability.");
            await BrowserChecks.RunAsync(check.Identity, Path.GetFullPath(".local/inventory-usability-browser"), Guid.Empty, inventoryProduct: await Product(productId));
            Pass("inventory usability: return filters through create/detail/edit/errors/save/image/stock, unsafe destination rejection, actual inactive product/brand/category and zero-stock explanations");
            Pass("InventoryManager real MVC daily stock journey: lookup/product create/edit, required/duplicate names, search/status filters, confirmed deactivate/reactivate, missing/stale versions and antiforgery; product image; idempotent stock receipt and blocked negative stock; product/lookup availability and Cashier selection; unused deletion with return filters");
        }
        finally
        {
            await using var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb");
            var imageKeys = new List<string>();
            await using (var images = connection.CreateCommand())
            {
                images.CommandText = "SELECT [ImageKey] FROM [inventory].[Products] WHERE [NormalizedSku] LIKE @prefix AND [ImageKey] IS NOT NULL";
                images.Parameters.AddWithValue("@prefix", prefix.ToUpperInvariant() + "%");
                await using var reader = await images.ExecuteReaderAsync();
                while (await reader.ReadAsync()) imageKeys.Add(reader.GetString(0));
            }
            await using var cleanup = connection.CreateCommand();
            cleanup.CommandText = "DELETE a FROM [inventory].[StockAdjustments] a JOIN [inventory].[Products] p ON p.[Id] = a.[ProductId] WHERE p.[NormalizedSku] LIKE @prefix; DELETE FROM [inventory].[Products] WHERE [NormalizedSku] LIKE @prefix; DELETE FROM [inventory].[Brands] WHERE [NormalizedName] LIKE @prefix; DELETE FROM [inventory].[Categories] WHERE [NormalizedName] LIKE @prefix;";
            cleanup.Parameters.AddWithValue("@prefix", prefix.ToUpperInvariant() + "%");
            await cleanup.ExecuteNonQueryAsync();
            var testRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZoneTests");
            Require(string.Equals(check.Inventory["LocalProfile:DataRoot"], testRoot, StringComparison.OrdinalIgnoreCase), "Refusing image cleanup outside the isolated test profile.");
            foreach (var key in imageKeys)
            {
                Require(Regex.IsMatch(key, "^[a-f0-9]{32}\\.png$"), "Unexpected fixture image key.");
                File.Delete(Path.Combine(testRoot, "Inventory", "images", key));
            }
        }
    }
}
