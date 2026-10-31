using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Data;
using CZone.Orders.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks : IDisposable
{
    private const string OrdersUrl = "https://localhost:7113";
    private readonly CheckSupport check = new();
    private readonly string suffix = Guid.NewGuid().ToString("N")[..10];
    private string admin = "", cashier = "", machine = "", inventory = "";
    private Guid brand, category;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task RunAsync(bool browserOnly = false)
    {
        check.Http.Timeout = TimeSpan.FromSeconds(45);
        await CleanupAsync();
        try
        {
            UnitRulesAndCipher();
            admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            inventory = (await check.Login("inventory", check.Identity["Seed:InventoryPassword"]!)).AccessToken;
            using var auth = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/service-token", new ServiceTokenRequest("czone-orders", check.Orders["Identity:ClientSecret"]!));
            await Expect(auth, 200, "machine issuance");
            machine = (await auth.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
            using var b = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("M3-Brand-" + suffix), admin);
            await Expect(b, 201, "fixture brand"); brand = (await b.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            using var c = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/categories", new LookupInput("M3-Category-" + suffix), admin);
            await Expect(c, 201, "fixture category"); category = (await c.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            if (!browserOnly)
            {
            await ReservationRulesAsync();
            await CheckoutRulesAsync();
            await DependencyOutageAsync();
            await LoadAndReplayAsync();
            await RestartRecoveryAsync();
            await BackupRestoreAsync();
            }
            var xss = await ProductAsync("browser-encoded", 1);
            using (var encoded = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/products/" + xss.Id,
                new UpdateProductRequest("<script>window.czoneXssWasExecuted=true;</script>", null, brand, category, 10m, 0, true), admin, xss.Version))
                await Expect(encoded, 200, "encoded browser fixture");
            var browserProduct = await ProductAsync("browser", 5);
            await BrowserChecks.RunAsync(check.Identity, Path.GetFullPath(".local/milestone3-browser"), xss.Id, browserProduct);
        }
        finally { await CleanupAsync(); }
    }
    private void UnitRulesAndCipher()
    {
        Require(CheckoutRules.Money(1.005m) == 1.01m, "Money midpoint policy failed.");
        var id = Guid.NewGuid();
        var request = new CheckoutRequest("  M3-Customer  ", "03001234567", [new(id, 1), new(id, 2)], 1.005m, 0, 28.99m);
        var normalized = CheckoutRules.Normalize(request);
        Require(normalized.CustomerName == "M3-Customer" && normalized.CustomerPhone == "+923001234567" && normalized.Items is [{ Quantity: 3 }], "Normalization failed.");
        Require(CheckoutRules.Fingerprint(normalized) == CheckoutRules.Fingerprint(CheckoutRules.Normalize(normalized)), "Canonical fingerprint is unstable.");
        var plainMoney = normalized with { DiscountAmount = 1m, InitialPaidAmount = 5m, ExpectedGrandTotal = 29m };
        var scaledMoney = normalized with { DiscountAmount = 1.00m, InitialPaidAmount = 5.000m, ExpectedGrandTotal = 29.0000m };
        Require(CheckoutRules.Fingerprint(plainMoney) == CheckoutRules.Fingerprint(scaledMoney), "Equivalent decimal scales changed the request fingerprint.");
        var total = CheckoutRules.Totals([new(id, "SKU", "Name", 3, 10m)], 1.01m, 0);
        Require(total is (30m, 28.99m), "Authoritative financial calculation failed.");
        foreach (var invalid in new[] { request with { CustomerPhone = "not a phone" }, request with { Items = [new(id, 0)] },
                     request with { DiscountAmount = -1 }, request with { Items = [new(id, int.MaxValue), new(id, 1)] } })
        {
            try { _ = CheckoutRules.Normalize(invalid); throw new CheckFailure("Invalid checkout input was accepted."); } catch (ApiFault) { }
        }
        using var cipher = new PhoneCipher(check.Orders);
        var order = new Order { Id = id };
        cipher.Encrypt(order, "+923001234567");
        var nonce = order.PhoneNonce.ToArray();
        Require(cipher.Decrypt(order) == "+923001234567" && !Encoding.UTF8.GetString(order.PhoneCiphertext).Contains("3001234567", StringComparison.Ordinal), "Phone encryption round trip failed.");
        cipher.Encrypt(order, "+923001234567");
        Require(!order.PhoneNonce.SequenceEqual(nonce) && order.PhoneNonce.Length == 12 && order.PhoneTag.Length == 16, "Nonce/tag contract failed.");
        void RejectTamper(Action mutate, Action restore)
        {
            mutate();
            try { _ = cipher.Decrypt(order); throw new CheckFailure("Tampered encrypted phone was accepted."); }
            catch (ApiFault fault) { Require(fault.Code == "ENCRYPTED_DATA_UNAVAILABLE", "Unsafe crypto failure."); }
            finally { restore(); }
        }
        RejectTamper(() => order.PhoneTag[0] ^= 1, () => order.PhoneTag[0] ^= 1);
        RejectTamper(() => order.PhoneCiphertext[0] ^= 1, () => order.PhoneCiphertext[0] ^= 1);
        RejectTamper(() => order.Id = Guid.NewGuid(), () => order.Id = id);
        var key = order.PhoneKeyId;
        RejectTamper(() => order.PhoneKeyId = "unknown", () => order.PhoneKeyId = key);
        using var reopened = new PhoneCipher(check.Orders);
        Require(reopened.Decrypt(order) == "+923001234567", "Persistent phone key could not reopen ciphertext.");
        var missing = Path.Combine(check.Orders["LocalProfile:DataRoot"]!, "missing-key-" + suffix + ".json");
        try { using var rejected = new PhoneCipher(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Encryption:KeyFile"] = missing }).Build()); throw new CheckFailure("Missing key was silently replaced."); }
        catch (FileNotFoundException) { Require(!File.Exists(missing), "Missing-key check created a key."); }
        Pass("decimal rounding/normalization/fingerprint rules; AES-GCM round trip/fresh nonce/tag/cipher/AAD/unknown-key rejection; persisted and missing key behavior");
    }
    private async Task<ProductDto> ProductAsync(string label, int stock = 10, decimal price = 10m)
    {
        using var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products",
            new CreateProductRequest("M3-" + label + "-" + suffix, "M3-" + label, null, brand, category, price, stock, 0), admin);
        await Expect(response, 201, "fixture product");
        return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
    }
    private async Task<ProductDto> ReadProductAsync(Guid id)
    {
        using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products/" + id, token: admin);
        await Expect(response, 200, "read stock"); return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
    }
    private static Guid ReservationId() => Guid.Parse("c303e000" + Guid.NewGuid().ToString("N")[8..]);
    private async Task<ReservationDto> ReserveAsync(Guid id, params CartLine[] lines)
    {
        using var response = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + id, new ReserveRequest(lines), machine);
        await Expect(response, 200, "reserve"); return (await response.Content.ReadFromJsonAsync<ReservationDto>())!;
    }
    private async Task<ReservationDto> TransitionAsync(Guid id, string operation)
    {
        using var response = await check.Call(InventoryUrl, operation == "inspect" ? HttpMethod.Get : HttpMethod.Put,
            "/api/v1/internal/reservations/" + id + (operation == "inspect" ? "" : "/" + operation), token: machine);
        await Expect(response, 200, "reservation " + operation); return (await response.Content.ReadFromJsonAsync<ReservationDto>())!;
    }
    private static CheckoutRequest Request(ProductDto product, int quantity = 1, decimal discount = 0, decimal paid = 0)
        => new("M3-Customer", "03001234567", [new(product.Id, quantity)], discount, paid, quantity * product.UnitPrice - discount);
    private async Task<OrderStatusDto> SubmitAsync(CheckoutRequest request, Guid? key = null, string? token = null)
    {
        using var response = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", request, token ?? cashier, key: key ?? Guid.NewGuid());
        Require((int)response.StatusCode is 200 or 201 or 202 or 409, "Checkout did not return a durable resource (status " + (int)response.StatusCode + ").");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement.TryGetProperty("order", out var nested) ? nested : body.RootElement;
        Require(root.TryGetProperty("id", out _), "Checkout conflict did not include its durable resource.");
        return root.Deserialize<OrderStatusDto>(Json)!;
    }
    private async Task<OrderStatusDto> StatusAsync(Guid id, string? token = null)
    {
        using var response = await check.Call(OrdersUrl, HttpMethod.Get, $"/api/v1/orders/{id}/status", token: token ?? cashier);
        await Expect(response, 200, "status lookup"); return (await response.Content.ReadFromJsonAsync<OrderStatusDto>())!;
    }
    private async Task<OrderStatusDto> TerminalAsync(Guid id, int seconds = 90, string? token = null)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(seconds);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var status = await StatusAsync(id, token);
            if (status.State is not ("Pending" or "Confirming")) return status;
            await Task.Delay(300);
        }
        throw new CheckFailure("Durable checkout did not reconcile within the test deadline.");
    }
    private async Task<object?> ScalarAsync(IConfiguration settings, string database, string sql, Guid? id = null)
    {
        await using var connection = await check.OpenDatabase(settings, database);
        await using var command = connection.CreateCommand(); command.CommandText = sql;
        if (id.HasValue) command.Parameters.AddWithValue("@id", id.Value);
        return await command.ExecuteScalarAsync();
    }
    internal static async Task RestartOrdersAsync(string? point = null, string service = "Orders.Api", int delaySeconds = 0, bool stopOnly = false)
    {
        // Don't await redirected pipe EOF: on Windows a restarted child can inherit an extra pipe handle.
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", Path.GetFullPath("scripts/Restart-CZoneService.ps1"), "-Service", service, "-ForTests" }) start.ArgumentList.Add(arg);
        if (delaySeconds > 0) { start.ArgumentList.Add("-DelaySeconds"); start.ArgumentList.Add(delaySeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        if (point is not null) { start.ArgumentList.Add("-ClearTestBarrier"); start.ArgumentList.Add(point); }
        if (stopOnly) start.ArgumentList.Add("-StopOnly");
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Require(process.ExitCode == 0, "Owned Orders restart failed; inspect the restart helper/state.");
    }
    private async Task CleanupAsync()
    {
        var barriers = Path.Combine(check.Orders["LocalProfile:DataRoot"]!, "fault-barriers");
        if (Directory.Exists(barriers)) foreach (var path in Directory.GetFiles(barriers, "*.pause")) File.Delete(path);
        // Cancel unfinished fixture work before deletion, so a live worker cannot create stock effects after cleanup.
        await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "UPDATE [orders].[Orders] SET [State]='Cancelled',[Intent]='Release',[NextAttemptAtUtc]=SYSUTCDATETIME(),[LeaseToken]=NULL,[LeaseUntilUtc]=NULL WHERE [CustomerName] LIKE 'M3-%' AND [State]='Pending';");
        var cleanupDeadline = DateTimeOffset.UtcNow.AddSeconds(35);
        while (Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Orders] WHERE [CustomerName] LIKE 'M3-%' AND [Intent]<>'Done'")) != 0)
        {
            if (DateTimeOffset.UtcNow > cleanupDeadline) throw new CheckFailure("Fixture cleanup retained unfinished orders for diagnosis; recovery did not settle them.");
            await Task.Delay(300);
        }
        var ownedIds = new List<Guid>();
        await using (var connection = await check.OpenDatabase(check.Orders, "CZoneOrdersTestDb"))
        {
            await using var command = connection.CreateCommand(); command.CommandText = "SELECT [Id] FROM [orders].[Orders] WHERE [CustomerName] LIKE 'M3-%'";
            await using var reader = await command.ExecuteReaderAsync(); while (await reader.ReadAsync()) ownedIds.Add(reader.GetGuid(0));
        }
        await using (var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb"))
        foreach (var batch in ownedIds.Chunk(200))
        {
            await using var command = connection.CreateCommand();
            var names = batch.Select((id, index) => { var name = "@id" + index; command.Parameters.AddWithValue(name, id); return name; });
            command.CommandText = "DELETE FROM [inventory].[Reservations] WHERE [OrderId] IN (" + string.Join(',', names) + ")";
            await command.ExecuteNonQueryAsync();
        }
        await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "DELETE FROM [orders].[Orders] WHERE [CustomerName] LIKE 'M3-%';");
        await ScalarAsync(check.Identity, "CZoneIdentityTestDb", "DELETE FROM [identity].[AspNetUsers] WHERE [NormalizedUserName] LIKE 'M3-%';");
        await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", """
            DELETE r FROM [inventory].[Reservations] r WHERE CONVERT(varchar(36),r.[OrderId]) LIKE 'c303e000-%'
                OR EXISTS (SELECT 1 FROM [inventory].[ReservationItems] i JOIN [inventory].[Products] p ON p.[Id]=i.[ProductId] WHERE i.[OrderId]=r.[OrderId] AND p.[NormalizedSku] LIKE 'M3-%');
            DELETE a FROM [inventory].[StockAdjustments] a JOIN [inventory].[Products] p ON p.[Id]=a.[ProductId] WHERE p.[NormalizedSku] LIKE 'M3-%';
            DELETE FROM [inventory].[Products] WHERE [NormalizedSku] LIKE 'M3-%';
            DELETE FROM [inventory].[Brands] WHERE [NormalizedName] LIKE 'M3-%';
            DELETE FROM [inventory].[Categories] WHERE [NormalizedName] LIKE 'M3-%';
            """);
    }
    public void Dispose() => check.Dispose();
}
