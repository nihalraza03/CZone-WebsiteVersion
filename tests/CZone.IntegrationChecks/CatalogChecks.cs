using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CZone.Contracts;
using Microsoft.Data.SqlClient;
using SkiaSharp;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone2Checks
{
    private async Task CatalogAndConcurrency()
    {
        using var brandResponse = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("CHECK-Brand-" + suffix), inventory);
        await Expect(brandResponse, 201, "InventoryManager creates brand");
        var brand = (await brandResponse.Content.ReadFromJsonAsync<LookupDto>())!;
        using var categoryResponse = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/categories", new LookupInput("CHECK-Category-" + suffix), inventory);
        await Expect(categoryResponse, 201, "InventoryManager creates category");
        var category = (await categoryResponse.Content.ReadFromJsonAsync<LookupDto>())!;
        using var duplicateName = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("  " + brand.Name.ToLowerInvariant() + "  "), admin);
        await Expect(duplicateName, 409, "normalized brand uniqueness");
        using var changedBrand = await check.Call(InventoryUrl, HttpMethod.Put, $"/api/v1/brands/{brand.Id}", new LookupInput(brand.Name + " edited"), inventory, brand.Version);
        await Expect(changedBrand, 200, "version-protected brand edit");
        using var staleBrand = await check.Call(InventoryUrl, HttpMethod.Put, $"/api/v1/brands/{brand.Id}", new LookupInput(brand.Name), inventory, brand.Version);
        await Expect(staleBrand, 412, "stale brand edit");

        async Task<ProductDto> Create(string label, int stock = 10, decimal price = 100m, string? name = null)
        {
            var input = new CreateProductRequest($"CHECK-{label}-{suffix}", name ?? "CHECK " + label, null, brand.Id, category.Id, price, stock, 3);
            using var created = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products", input, inventory);
            await Expect(created, 201, "product creation");
            return (await created.Content.ReadFromJsonAsync<ProductDto>())!;
        }
        async Task<ProductDto> Read(Guid id)
        {
            using var response = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/products/{id}", token: admin);
            await Expect(response, 200, "read product");
            Require(response.Headers.ETag is { IsWeak: false }, "Product detail is missing a strong ETag.");
            return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
        }
        var product = await Create("stock", 10, 1.005m);
        Require(product.UnitPrice == 1.01m && product.OnHand == 10 && product.Reserved == 0 && product.Available == 10, "Authoritative product price/stock values are incorrect.");
        var update = new UpdateProductRequest(product.Name + " edited", "Version test", brand.Id, category.Id, 2.50m, 3, true);
        using var saved = await check.Call(InventoryUrl, HttpMethod.Put, $"/api/v1/products/{product.Id}", update, admin, product.Version);
        await Expect(saved, 200, "product edit");
        using var stale = await check.Call(InventoryUrl, HttpMethod.Put, $"/api/v1/products/{product.Id}", update, admin, product.Version);
        await Expect(stale, 412, "unchanged payload with stale version");
        using var duplicate = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products",
            new CreateProductRequest(product.Sku.ToLowerInvariant(), "Duplicate", null, brand.Id, category.Id, 10m, 0, 0), admin);
        await Expect(duplicate, 409, "case-insensitive SKU uniqueness");
        using var negative = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products",
            new CreateProductRequest("CHECK-invalid-" + suffix, "Invalid stock", null, brand.Id, category.Id, 10m, -1, 0), admin);
        await Expect(negative, 400, "negative initial stock validation");
        using var malformed = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products", new { }, admin);
        await Expect(malformed, 400, "required API fields");
        using var injection = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products?search=" + Uri.EscapeDataString("' OR 1=1 --"), token: cashier);
        await Expect(injection, 200, "literal injection-like search");
        Require((await injection.Content.ReadFromJsonAsync<PageResult<ProductDto>>())!.TotalCount == 0, "Search text was interpreted as SQL.");
        using var invalidPage = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products?pageSize=101", token: admin);
        await Expect(invalidPage, 400, "pagination upper bound");

        var key = Guid.NewGuid();
        var repeat = new AdjustStockRequest(2, "Integration duplicate-request fixture");
        var replays = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => check.Call(InventoryUrl, HttpMethod.Post,
            $"/api/v1/products/{product.Id}/stock-adjustments", repeat, admin, key: key)));
        try
        {
            var ids = new HashSet<Guid>();
            foreach (var response in replays) { await Expect(response, 200, "concurrent stock idempotency"); ids.Add((await response.Content.ReadFromJsonAsync<StockAdjustmentDto>())!.Id); }
            Require(ids.Count == 1 && (await Read(product.Id)).OnHand == 12, "Repeated adjustment produced duplicate stock effects.");
        }
        finally { foreach (var response in replays) response.Dispose(); }
        using var conflict = await check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{product.Id}/stock-adjustments",
            new AdjustStockRequest(3, repeat.Reason), admin, key: key);
        await Expect(conflict, 409, "different payload with reused adjustment key");

        var contested = await Create("contested", 10);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => check.Call(InventoryUrl, HttpMethod.Post,
            $"/api/v1/products/{contested.Id}/stock-adjustments", new AdjustStockRequest(-3, "Concurrent physical stock removal"), inventory, key: Guid.NewGuid())));
        try
        {
            Require(attempts.Count(response => response.StatusCode == HttpStatusCode.OK) == 3 &&
                attempts.Count(response => response.StatusCode == HttpStatusCode.Conflict) == 3 && (await Read(contested.Id)).OnHand == 1,
                "Concurrent removals did not preserve nonnegative stock with exactly three accepted effects.");
        }
        finally { foreach (var response in attempts) response.Dispose(); }
        var bounded = await Create("bounded", int.MaxValue);
        using var overflow = await check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{bounded.Id}/stock-adjustments",
            new AdjustStockRequest(1, "Verify integer upper bound"), admin, key: Guid.NewGuid());
        await Expect(overflow, 409, "stock integer upper bound");
        Require((await Read(bounded.Id)).OnHand == int.MaxValue, "Overflow attempt changed stock.");

        await using (var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb"))
        {
            await using var reservationFixture = connection.CreateCommand();
            reservationFixture.CommandText = "UPDATE [inventory].[Products] SET [Reserved]=5 WHERE [Id]=@id";
            reservationFixture.Parameters.AddWithValue("@id", product.Id); await reservationFixture.ExecuteNonQueryAsync();
        }
        using var reservedConflict = await check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{product.Id}/stock-adjustments",
            new AdjustStockRequest(-8, "Must preserve reserved quantity"), admin, key: Guid.NewGuid());
        await Expect(reservedConflict, 409, "stock cannot fall below reserved counter fixture");

        var hidden = await Create("inactive");
        using var deactivate = await check.Call(InventoryUrl, HttpMethod.Put, $"/api/v1/products/{hidden.Id}",
            new UpdateProductRequest(hidden.Name, null, brand.Id, category.Id, 100m, 3, false), inventory, hidden.Version);
        await Expect(deactivate, 200, "product deactivation preserves record");
        using var cashierHidden = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/products/{hidden.Id}", token: cashier);
        await Expect(cashierHidden, 404, "Cashier active-catalog restriction");
        Require(!(await Read(hidden.Id)).IsActive, "Deactivated product was deleted or remained active.");

        var picture = await Create("image");
        async Task<HttpResponseMessage> Upload(byte[] data, string token, string version, string filename = "untrusted.jpg")
        {
            using var content = new MultipartFormDataContent(); content.Add(new ByteArrayContent(data), "file", filename);
            return await check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{picture.Id}/image", content, token, version);
        }
        foreach (var format in new[] { SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp })
        {
            using var bitmap = new SKBitmap(16, 16); bitmap.Erase(SKColors.CornflowerBlue);
            using var image = SKImage.FromBitmap(bitmap); using var encoded = image.Encode(format, 90);
            using var response = await Upload(encoded.ToArray(), inventory, (await Read(picture.Id)).Version, "not-an-image.txt");
            await Expect(response, 200, "actual image content accepted independently of extension");
        }
        using var svg = await Upload(System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"), admin, (await Read(picture.Id)).Version);
        await Expect(svg, 415, "SVG rejected despite JPEG filename");
        using var oversized = await Upload(new byte[5 * 1024 * 1024 + 1], admin, (await Read(picture.Id)).Version);
        await Expect(oversized, 413, "5 MiB file limit");
        using (var bitmap = new SKBitmap(4100, 4100))
        {
            bitmap.Erase(SKColors.White); using var image = SKImage.FromBitmap(bitmap); using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            using var tooManyPixels = await Upload(png.ToArray(), admin, (await Read(picture.Id)).Version);
            await Expect(tooManyPixels, 400, "16 MP decoded size limit");
        }
        using var imageRead = await check.Call(InventoryUrl, HttpMethod.Get, $"/api/v1/products/{picture.Id}/image", token: cashier);
        await Expect(imageRead, 200, "authorized image stream");
        Require(imageRead.Content.Headers.ContentType?.MediaType == "image/png", "Uploaded image was not sanitized to PNG.");

        xssProductId = (await Create("xss", name: "<script>window.czoneXssWasExecuted=true;</script>")).Id;
        using var summary = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/reports/stock/summary", token: inventory);
        await Expect(summary, 200, "real Inventory report summary");
        using var cashierReport = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/reports/stock/summary", token: cashier);
        await Expect(cashierReport, 403, "Cashier cannot read stock reports");
        using var spec = await check.Http.GetAsync(InventoryUrl + "/openapi/v1.json");
        await Expect(spec, 200, "OpenAPI document");
        using var document = JsonDocument.Parse(await spec.Content.ReadAsStringAsync());
        Require(document.RootElement.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _), "OpenAPI bearer scheme missing.");
        var adjustmentOperation = document.RootElement.GetProperty("paths").GetProperty("/api/v1/products/{id}/stock-adjustments").GetProperty("post");
        Require(adjustmentOperation.GetProperty("parameters").EnumerateArray().Any(parameter => parameter.GetProperty("name").GetString() == "Idempotency-Key"), "OpenAPI idempotency header missing.");
        Pass("real SQL catalog CRUD/uniqueness/validation; strong version conflicts; concurrent idempotent/limited stock adjustments; safe image validation/streaming; real summary and OpenAPI");
    }
}
