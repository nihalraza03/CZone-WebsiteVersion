using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using CZone.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public static class CatalogDeletionChecks
{
    public static async Task RunAsync()
    {
        using var check = new CheckSupport();
        using var mvc = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
            { BaseAddress = new Uri(WebUrl), Timeout = TimeSpan.FromSeconds(20) };
        var prefix = "V12-DEL-" + Guid.NewGuid().ToString("N")[..10];
        var admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
        var inventory = (await check.Login("inventory", check.Identity["Seed:InventoryPassword"]!)).AccessToken;
        var cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
        static string Hidden(string html, string name) => WebUtility.HtmlDecode(Regex.Match(html,
            "name=\"" + Regex.Escape(name) + "\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        async Task<HttpResponseMessage> Post(string path, string html, Dictionary<string, string> fields)
        {
            fields["__RequestVerificationToken"] = Hidden(html, "__RequestVerificationToken");
            Require(fields["__RequestVerificationToken"].Length > 20, "Delete form antiforgery field missing.");
            return await mvc.PostAsync(path, new FormUrlEncodedContent(fields));
        }
        async Task<LookupDto> Create(string kind, string suffix)
        {
            using var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/" + kind,
                new LookupInput(prefix + suffix), admin);
            await Expect(response, 201, "delete lookup fixture");
            return (await response.Content.ReadFromJsonAsync<LookupDto>())!;
        }
        async Task<bool> Exists(string kind, Guid id)
        {
            using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/" + kind, token: admin);
            await Expect(response, 200, "delete persisted lookup check");
            return (await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Any(item => item.Id == id);
        }
        async Task<int> DeletionAudit(Guid id)
        {
            await using var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb");
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM [inventory].[AuditEvents] WHERE [EntityId] = @id AND [Action] IN ('BrandDeleted','CategoryDeleted') AND [Outcome] = 'Succeeded' AND [ActorId] <> '' AND [TraceId] <> ''";
            command.Parameters.AddWithValue("@id", id.ToString());
            return (int)(await command.ExecuteScalarAsync())!;
        }
        async Task Error(HttpResponseMessage response, int status, string code)
        {
            await Expect(response, status, "catalog deletion " + code);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Require(json.RootElement.GetProperty("code").GetString() == code, "Delete returned the wrong safe error code.");
        }
        try
        {
            await WrappedSqlConflictAsync(check);
            var login = await mvc.GetStringAsync("/Account/SignIn");
            using (var response = await Post("/Account/SignIn", login, new() { ["Username"] = "admin", ["Password"] = check.Identity["Seed:AdminPassword"]! }))
                await Expect(response, 302, "delete MVC sign-in");
            var usedBrand = await Create("brands", "-used-brand-" + new string('B', 100));
            var usedCategory = await Create("categories", "-used-category-" + new string('C', 100));
            await BrowserChecks.RunAsync(check.Identity, Path.GetFullPath(".local/catalog-delete-browser"), Guid.Empty,
                catalogEntries: [usedBrand, usedCategory]);
            foreach (var kind in new[] { "brands", "categories" })
            {
                using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/" + kind, token: admin);
                await Expect(response, 200, "post-browser lookup version");
                var item = (await response.Content.ReadFromJsonAsync<LookupDto[]>())!.Single(item => item.Id == (kind == "brands" ? usedBrand.Id : usedCategory.Id));
                if (kind == "brands") usedBrand = item; else usedCategory = item;
            }
            foreach (var kind in new[] { "brands", "categories" })
            {
                var item = await Create(kind, "-" + kind);
                var path = "/api/v1/" + kind + "/" + item.Id;
                var confirmation = $"/Catalog/Delete?kind={kind}&id={item.Id}";
                var html = await mvc.GetStringAsync(confirmation);
                Require(html.Contains(item.Name, StringComparison.Ordinal) && html.Contains(">Cancel</a>", StringComparison.Ordinal) &&
                    Hidden(html, "Version") == item.Version && await Exists(kind, item.Id), "Delete GET must name the entry, offer Cancel and preserve data/version.");
                _ = await mvc.GetStringAsync("/Catalog?kind=" + kind); // Follow the cancellation destination without submitting.
                Require(await Exists(kind, item.Id), "Cancellation deleted a lookup.");
                var fields = new Dictionary<string, string> { ["Kind"] = kind, ["Id"] = item.Id.ToString(), ["Version"] = item.Version };
                using (var response = await mvc.PostAsync("/Catalog/Delete", new FormUrlEncodedContent(fields)))
                    await Expect(response, 400, "delete MVC antiforgery enforcement");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, path, token: cashier, version: item.Version))
                    await Expect(response, 403, "Cashier cannot delete catalog");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, path, token: admin))
                    await Error(response, 400, "VALIDATION_FAILED");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, path, token: admin, version: "invalid"))
                    await Error(response, 400, "VALIDATION_FAILED");
                LookupDto edited;
                using (var response = await check.Call(InventoryUrl, HttpMethod.Put, path, new LookupInput(item.Name, false), admin, item.Version))
                {
                    await Expect(response, 200, "edit during delete confirmation");
                    edited = (await response.Content.ReadFromJsonAsync<LookupDto>())!;
                }
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, path, token: admin, version: item.Version))
                    await Error(response, 412, "VERSION_CONFLICT");
                using (var response = await Post("/Catalog/Delete", html, fields))
                {
                    await Expect(response, 200, "stale MVC delete");
                    var error = await response.Content.ReadAsStringAsync();
                    Require(error.Contains("record changed", StringComparison.Ordinal) && Hidden(error, "Version") == item.Version, "Stale delete silently replaced the reviewed version.");
                }
                fields.Remove("Version");
                using (var response = await Post("/Catalog/Delete", html, fields))
                {
                    await Expect(response, 200, "missing MVC delete version");
                    Require((await response.Content.ReadAsStringAsync()).Contains("Reload the confirmation page", StringComparison.Ordinal), "Missing version feedback absent.");
                }
                Require(await Exists(kind, item.Id) && await DeletionAudit(item.Id) == 0, "Rejected deletion changed data or wrote a success audit.");
                html = await mvc.GetStringAsync(confirmation);
                fields["Version"] = Hidden(html, "Version");
                Require(fields["Version"] == edited.Version, "Reload did not use current version.");
                using (var response = await Post("/Catalog/Delete", html, fields)) await Expect(response, 302, "unused MVC lookup deletion");
                Require(!await Exists(kind, item.Id) && await DeletionAudit(item.Id) == 1, "Delete and retained success audit must both persist.");
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, path, token: admin, version: edited.Version))
                    await Error(response, 404, "NOT_FOUND");
                using (var response = await Post("/Catalog/Delete", html, fields)) await Expect(response, 302, "duplicate MVC delete reload");
                Require(await DeletionAudit(item.Id) == 1, "Repeated delete wrote a second success audit.");
                var managerItem = await Create(kind, "-manager-" + kind);
                using (var response = await check.Call(InventoryUrl, HttpMethod.Delete, "/api/v1/" + kind + "/" + managerItem.Id, token: inventory, version: managerItem.Version))
                    await Expect(response, 204, "InventoryManager unused deletion");

                // Verify both active and inactive references, including the actual blocked MVC form.
                var used = kind == "brands" ? usedBrand : usedCategory;
                using var created = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products",
                    new CreateProductRequest(prefix + "-" + kind, prefix, null, usedBrand.Id, usedCategory.Id, 10m, 0, 0), admin);
                await Expect(created, 201, "referenced deletion fixture");
                var product = (await created.Content.ReadFromJsonAsync<ProductDto>())!;
                foreach (var active in new[] { true, false })
                {
                    if (!active)
                    {
                        using var changed = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/products/" + product.Id,
                            new UpdateProductRequest(product.Name, null, usedBrand.Id, usedCategory.Id, 10m, 0, false), admin, product.Version);
                        await Expect(changed, 200, "inactive reference fixture");
                    }
                    using var rejected = await check.Call(InventoryUrl, HttpMethod.Delete, "/api/v1/" + kind + "/" + used.Id, token: admin, version: used.Version);
                    await Error(rejected, 409, "ENTRY_IN_USE");
                }
                html = await mvc.GetStringAsync($"/Catalog/Delete?kind={kind}&id={used.Id}");
                using (var response = await Post("/Catalog/Delete", html, new() { ["Kind"] = kind, ["Id"] = used.Id.ToString(), ["Version"] = used.Version }))
                {
                    await Expect(response, 200, "in-use MVC delete");
                    var error = await response.Content.ReadAsStringAsync();
                    Require(error.Contains("Deactivate it instead", StringComparison.Ordinal) && error.Contains("deactivate it</a>", StringComparison.Ordinal), "In-use delete lacks recovery guidance.");
                }
                Require(await Exists(kind, used.Id) && await DeletionAudit(used.Id) == 0, "In-use entry or audit changed.");

                foreach (var reassign in new[] { false, true })
                for (var round = 0; round < 4; round++)
                {
                    var raced = await Create(kind, "-race-" + kind + round + (reassign ? "-reassign" : "-create"));
                    var sku = prefix + "-race-" + kind + round;
                    if (reassign)
                    {
                        using var current = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products/" + product.Id, token: admin);
                        await Expect(current, 200, "reassignment race product version");
                        product = (await current.Content.ReadFromJsonAsync<ProductDto>())!;
                        sku = product.Sku;
                    }
                    var create = reassign
                        ? check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/products/" + product.Id,
                            new UpdateProductRequest(product.Name, null, kind == "brands" ? raced.Id : usedBrand.Id,
                                kind == "categories" ? raced.Id : usedCategory.Id, 10m, 0, true), admin, product.Version)
                        : check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products",
                            new CreateProductRequest(sku, prefix, null, kind == "brands" ? raced.Id : usedBrand.Id,
                                kind == "categories" ? raced.Id : usedCategory.Id, 10m, 0, 0), admin);
                    var delete = check.Call(InventoryUrl, HttpMethod.Delete, "/api/v1/" + kind + "/" + raced.Id, token: admin, version: raced.Version);
                    await Task.WhenAll(create, delete);
                    using var creation = await create; using var deletion = await delete;
                    var referenceSaved = (int)creation.StatusCode == (reassign ? 200 : 201);
                    if (!referenceSaved && (int)creation.StatusCode is not (400 or 409))
                        await Expect(creation, reassign ? 200 : 201, "reference/delete race " + (reassign ? "reassignment" : "creation"));
                    if ((int)deletion.StatusCode is not (204 or 409))
                        await Expect(deletion, 204, "reference/delete race deletion");
                    var retained = await Exists(kind, raced.Id);
                    Require(retained == (deletion.StatusCode != HttpStatusCode.NoContent) &&
                        await DeletionAudit(raced.Id) == (retained ? 0 : 1), "Race deletion/audit outcome disagrees with persisted data.");
                    await using var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb");
                    await using var command = connection.CreateCommand();
                    command.CommandText = "SELECT COUNT(*) FROM [inventory].[Products] p LEFT JOIN [inventory].[Brands] b ON b.[Id] = p.[BrandId] LEFT JOIN [inventory].[Categories] c ON c.[Id] = p.[CategoryId] WHERE p.[Sku] = @sku AND (b.[Id] IS NULL OR c.[Id] IS NULL)";
                    command.Parameters.AddWithValue("@sku", sku);
                    Require((int)(await command.ExecuteScalarAsync())! == 0 && (!referenceSaved || retained), "Race left a product without its lookup.");
                }
            }
            Pass("catalog delete: real MVC confirmation/cancel/antiforgery, unused and inactive entries, stale/missing/malformed versions, Admin/InventoryManager/Cashier, active/inactive product protection, repeat deletion, atomic retained audit; 8 real SQL reference/create and 8 reassignment/delete races");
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

    private static async Task WrappedSqlConflictAsync(CheckSupport check)
    {
        await using var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb");
        await using var command = connection.CreateCommand();
        command.CommandText = "THROW 51001, 'Synthetic catalog retry conflict.', 1;";
        try { await command.ExecuteNonQueryAsync(); throw new CheckFailure("Synthetic SQL conflict was not raised."); }
        catch (SqlException sql) when (sql.Number == 51001)
        {
            // Match EF's observed transient-error wrapper without relying on a deadlock winning a particular race.
            var context = new ExceptionContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [])
            { Exception = new InvalidOperationException("EF transient wrapper", new DbUpdateException("EF update wrapper", sql)) };
            new ApiExceptionFilter(NullLogger<ApiExceptionFilter>.Instance).OnException(context);
            Require(context.ExceptionHandled && context.Result is ObjectResult { StatusCode: 409, Value: ProblemDetails details } &&
                details.Extensions["code"]?.ToString() == "RETRY_REQUIRED" && !details.Title!.Contains("Synthetic", StringComparison.Ordinal),
                "Deeply wrapped SQL retry conflict must return safe 409 ProblemDetails.");
        }
        Pass("deterministic real SQL retry error inside EF-style nested exceptions maps to safe 409 RETRY_REQUIRED");
    }
}
