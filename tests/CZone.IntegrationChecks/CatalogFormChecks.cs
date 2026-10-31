using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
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
        try
        {
            var login = await mvc.GetStringAsync("/Account/SignIn");
            using (var response = await Post("/Account/SignIn", login, new() { ["Username"] = "admin", ["Password"] = check.Identity["Seed:AdminPassword"]! }))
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
            }
            var brand = await LookupByEditedName("brands");
            var category = await LookupByEditedName("categories");
            async Task<LookupDto> LookupByEditedName(string kind)
            {
                using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/" + kind, token: token);
                await Expect(response, 200, "edited lookup reference");
                return (await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Single(item => item.Name == prefix + "-" + kind + "-edited");
            }
            var productHtml = await mvc.GetStringAsync("/Products/Create");
            var productFields = new Dictionary<string, string> { ["Version"] = "", ["Sku"] = prefix, ["Name"] = prefix,
                ["BrandId"] = brand.Id.ToString(), ["CategoryId"] = category.Id.ToString(), ["UnitPrice"] = "10.00", ["InitialStock"] = "2", ["ReorderThreshold"] = "0", ["IsActive"] = "true" };
            Guid productId;
            using (var response = await Post("/Products/Save", productHtml, productFields))
            { await Expect(response, 302, "MVC product create without version"); productId = Guid.Parse(response.Headers.Location!.OriginalString.Split('/').Last()); }
            var product = await Product(productId);
            productHtml = await mvc.GetStringAsync("/Products/Edit/" + productId);
            Require(Hidden(productHtml, "Version") == product.Version, "Product edit did not retain its real version.");
            productFields["Id"] = productId.ToString(); productFields["Version"] = product.Version; productFields["Name"] += "-edited";
            using (var response = await Post("/Products/Save", productHtml, productFields)) await Expect(response, 302, "MVC product edit with version");
            foreach (var missing in new[] { false, true })
            {
                if (missing) productFields.Remove("Version");
                using var response = await Post("/Products/Save", productHtml, productFields);
                await Expect(response, 200, "MVC product rejects stale/missing version");
                Require((await response.Content.ReadAsStringAsync()).Contains(missing ? "If-Match version is required" : "record changed", StringComparison.Ordinal), "Product edit lost its concurrency protection.");
                Require((await Product(productId)).Name == prefix + "-edited", "Stale product form overwrote saved data.");
            }
            Pass("actual MVC brand/category/product creation with empty or absent version; valid edits; stale/missing edit-version rejection; required-name validation and persisted API data");
        }
        finally
        {
            await using var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb");
            await using var cleanup = connection.CreateCommand();
            cleanup.CommandText = "DELETE FROM [inventory].[Products] WHERE [NormalizedSku] LIKE @prefix; DELETE FROM [inventory].[Brands] WHERE [NormalizedName] LIKE @prefix; DELETE FROM [inventory].[Categories] WHERE [NormalizedName] LIKE @prefix;";
            cleanup.Parameters.AddWithValue("@prefix", prefix.ToUpperInvariant() + "%");
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
