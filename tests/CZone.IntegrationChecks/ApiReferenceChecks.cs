using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public static class ApiReferenceChecks
{
    public static async Task RunAsync()
    {
        using var check = new CheckSupport();
        const string orders = "https://localhost:7113";
        var counts = new Dictionary<string, int>();
        var documents = new Dictionary<string, JsonDocument>();
        try
        {
            foreach (var (name, url) in new[] { ("Identity", IdentityUrl), ("Inventory", InventoryUrl), ("Orders", orders) })
            {
                using var response = await check.Http.GetAsync(url + "/openapi/v1.json");
                await Expect(response, 200, "Development OpenAPI " + name);
                var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                documents[name] = document;
                var root = document.RootElement;
                Require(root.GetProperty("info").GetProperty("title").GetString() == "CZone." + name + ".Api", "OpenAPI service title differs.");
                var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
                Require(bearer.GetProperty("scheme").GetString() == "bearer", "OpenAPI bearer scheme missing.");
                counts[name] = root.GetProperty("paths").EnumerateObject().Sum(path => path.Value.EnumerateObject().Count(method => method.Name is "get" or "post" or "put" or "patch" or "delete"));
            }
            JsonElement Operation(string service, string path, string method) => documents[service].RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);
            void Protected(string service, string path, string method, string policy)
            {
                var operation = Operation(service, path, method);
                Require(operation.GetProperty("security").EnumerateArray().Any(item => item.TryGetProperty("Bearer", out _)) &&
                    operation.GetProperty("description").GetString()!.Contains(policy, StringComparison.Ordinal), "OpenAPI protected policy missing.");
            }
            void Header(string service, string path, string method, string name)
            {
                Require(Operation(service, path, method).GetProperty("parameters").EnumerateArray().Any(item =>
                    item.GetProperty("name").GetString() == name && item.GetProperty("in").GetString() == "header" && item.GetProperty("required").GetBoolean()), "OpenAPI required concurrency header missing.");
            }
            Protected("Identity", "/api/v1/users", "get", "admin");
            Protected("Inventory", "/api/v1/products", "post", "catalog-editor");
            Protected("Inventory", "/api/v1/internal/reservations/{orderId}", "get", "orders-reservations");
            Protected("Orders", "/api/v1/orders", "get", "sales-staff");
            Header("Inventory", "/api/v1/products/{id}", "put", "If-Match");
            Header("Inventory", "/api/v1/brands/{id}", "delete", "If-Match");
            Header("Inventory", "/api/v1/categories/{id}", "delete", "If-Match");
            Header("Inventory", "/api/v1/products/{id}/image", "post", "If-Match");
            Header("Inventory", "/api/v1/products/{id}/stock-adjustments", "post", "Idempotency-Key");
            Header("Orders", "/api/v1/orders", "post", "Idempotency-Key");
            Header("Orders", "/api/v1/orders/{id}/payments", "post", "Idempotency-Key");
            var admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            var cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            var inventory = (await check.Login("inventory", check.Identity["Seed:InventoryPassword"]!)).AccessToken;
            using (var anonymous = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products")) await Expect(anonymous, 401, "anonymous catalog challenge");
            using (var forbidden = await check.Call(IdentityUrl, HttpMethod.Get, "/api/v1/users", token: cashier)) await Expect(forbidden, 403, "Cashier cannot list staff");
            using (var forbidden = await check.Call(orders, HttpMethod.Get, "/api/v1/orders", token: inventory)) await Expect(forbidden, 403, "InventoryManager cannot read Orders");
            using (var invalid = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products?page=0", token: admin))
            {
                await Expect(invalid, 400, "invalid catalog pagination");
                using var problem = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
                Require(problem.RootElement.GetProperty("code").GetString() == "VALIDATION_FAILED" && problem.RootElement.TryGetProperty("traceId", out _) &&
                    invalid.Headers.TryGetValues("X-Trace-Id", out var trace) && Regex.IsMatch(trace.Single(), "\\A[0-9a-f]{32}\\z"), "Safe error/trace contract differs.");
            }
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products?page=1&pageSize=5", token: cashier))
            {
                await Expect(response, 200, "Cashier catalog read");
                var page = (await response.Content.ReadFromJsonAsync<PageResult<ProductDto>>())!;
                Require(page.Page == 1 && page.PageSize == 5 && page.Items.Count <= 5 && page.Items.All(item => item.IsActive), "Documented catalog page/visibility differs.");
                if (page.Items.Count > 0)
                {
                    using var detail = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/products/{page.Items[0].Id}", token: cashier);
                    await Expect(detail, 200, "product ETag read");
                    var product = (await detail.Content.ReadFromJsonAsync<ProductDto>())!;
                    Require(detail.Headers.ETag is { IsWeak: false } etag && etag.Tag == '"' + product.Version + '"', "ETag/body rowversion differs.");
                }
            }
            foreach (var (url, path, token) in new[] { (orders, "/api/v1/orders?page=1&pageSize=5", cashier), (InventoryUrl, "/api/v1/reports/stock", inventory), (orders, "/api/v1/reports/sales", cashier), (IdentityUrl, "/api/v1/users?page=1&pageSize=5", admin) })
            { using var response = await check.Call(url, HttpMethod.Get, path, token: token); await Expect(response, 200, "documented authorized read"); }
            var missing = Guid.NewGuid();
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/internal/reservations/{missing}", token: admin)) await Expect(response, 403, "human Admin cannot call internal reservations");
            string machine;
            using (var response = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/service-token", new ServiceTokenRequest("czone-orders", check.Orders["Identity:ClientSecret"]!)))
            { await Expect(response, 200, "Orders machine identity"); machine = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken; }
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/internal/reservations/{missing}", token: machine)) await Expect(response, 404, "machine may inspect an absent reservation without creating it");
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products", token: machine)) await Expect(response, 403, "machine cannot act as human staff");
            var folder = Path.Combine(".local", "api-reference-proof", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "result.json"), JsonSerializer.Serialize(new { VerifiedAtUtc = DateTimeOffset.UtcNow, OpenApiOperations = counts, Scope = "existing isolated TestDb apps; documented reads, OpenAPI headers/policies, safe errors and token-kind denials; no business mutation/replay suite" }));
            Pass("API reference: three live OpenAPI documents, concurrency/security declarations, authorized reads, strong ETag, safe errors and human/machine boundaries");
        }
        finally { foreach (var document in documents.Values) document.Dispose(); }
    }
}
