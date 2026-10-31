using System.Net.Http.Json;
using System.Text;
using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private async Task CheckoutRulesAsync()
    {
        var product = await ProductAsync("totals", 20, 10m);
        var cases = new[] { (Quantity: 2, Discount: 1.01m, Paid: 5m, Grand: 18.99m, Payment: "PartiallyPaid"),
            (Quantity: 1, Discount: 0m, Paid: 0m, Grand: 10m, Payment: "Unpaid"), (Quantity: 1, Discount: 10m, Paid: 0m, Grand: 0m, Payment: "Paid") };
        foreach (var item in cases)
        {
            var submitted = await SubmitAsync(Request(product, item.Quantity, item.Discount, item.Paid));
            var confirmed = await TerminalAsync(submitted.Id);
            Require(confirmed.State == "Confirmed" && confirmed.GrandTotal == item.Grand && confirmed.PaidAmount == item.Paid &&
                confirmed.DueAmount == item.Grand - item.Paid && confirmed.PaymentStatus == item.Payment && !confirmed.MaskedPhone.Contains("3001234567", StringComparison.Ordinal), "Confirmed financial/masking rules failed.");
            using var detail = await check.Call(OrdersUrl, HttpMethod.Get, "/api/v1/orders/" + submitted.Id, token: cashier);
            await Expect(detail, 200, "authorized full-phone detail");
            var record = (await detail.Content.ReadFromJsonAsync<OrderDetailDto>())!;
            Require(record.CustomerPhone == "+923001234567" && record.Items is [{ UnitPrice: 10m }] && record.Items[0].Quantity == item.Quantity, "Authoritative item/phone snapshot failed.");
            Require(Convert.ToDecimal(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COALESCE(SUM([Amount]),0) FROM [orders].[Payments] WHERE [OrderId]=@id", submitted.Id)) == item.Paid, "Initial payment persistence differs from order.");
            using var cannotCancel = await check.Call(OrdersUrl, HttpMethod.Post, $"/api/v1/orders/{submitted.Id}/cancel", token: cashier);
            await Expect(cannotCancel, 409, "confirmed order immutable");
        }
        foreach (var invalid in new[] { Request(product) with { ExpectedGrandTotal = 9m }, Request(product) with { DiscountAmount = 11m }, Request(product) with { InitialPaidAmount = 11m } })
        {
            var before = await ReadProductAsync(product.Id);
            var failed = await TerminalAsync((await SubmitAsync(invalid)).Id);
            Require(failed.State == "Failed", "Invalid authoritative totals were confirmed.");
            await WaitForReleaseAsync(failed.Id);
            var after = await ReadProductAsync(product.Id);
            Require(after.OnHand == before.OnHand && after.Reserved == 0, "Financial failure leaked stock.");
        }
        var otherPassword = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)) + "Aa1!";
        using var user = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/users", new CreateStaffRequest("m3-owner-" + suffix, "m3-owner-" + suffix + "@czone.example.invalid", otherPassword, ["Cashier"]), admin);
        await Expect(user, 201, "second cashier");
        var other = (await check.Login("m3-owner-" + suffix, otherPassword)).AccessToken;
        var own = await TerminalAsync((await SubmitAsync(Request(product))).Id);
        foreach (var path in new[] { "/api/v1/orders/" + own.Id, $"/api/v1/orders/{own.Id}/status" })
        {
            using var hidden = await check.Call(OrdersUrl, HttpMethod.Get, path, token: other); await Expect(hidden, 404, "cross-cashier lookup");
            using var visible = await check.Call(OrdersUrl, HttpMethod.Get, path, token: admin); await Expect(visible, 200, "Admin order lookup");
        }
        using var hiddenCancel = await check.Call(OrdersUrl, HttpMethod.Post, $"/api/v1/orders/{own.Id}/cancel", token: other);
        await Expect(hiddenCancel, 404, "cross-cashier cancellation");
        var stored = await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT [PhoneCiphertext] FROM [orders].[Orders] WHERE [Id]=@id", own.Id);
        Require(stored is byte[] bytes && !Encoding.UTF8.GetString(bytes).Contains("3001234567", StringComparison.Ordinal), "Database contains the plaintext phone.");
        Pass("confirmed snapshots and zero/partial/full-discount totals/payments; price/discount/overpayment failure and release; encrypted SQL data and ownership");
    }
    private async Task WaitForReleaseAsync(Guid id)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(35);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (Convert.ToString(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT [Intent] FROM [orders].[Orders] WHERE [Id]=@id", id)) == "Done") return;
            await Task.Delay(300);
        }
        throw new CheckFailure("Terminal release intent did not reconcile.");
    }
    private async Task LoadAndReplayAsync()
    {
        var product = await ProductAsync("load", 10, 10m);
        using var limit = new SemaphoreSlim(50);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var orders = await Task.WhenAll(Enumerable.Range(0, 100).Select(async _ =>
        {
            await limit.WaitAsync();
            try { return await SubmitAsync(Request(product)); }
            finally { limit.Release(); }
        }));
        var terminal = await Task.WhenAll(orders.Select(order => TerminalAsync(order.Id)));
        var stock = await ReadProductAsync(product.Id);
        Require(orders.Select(order => order.Id).Distinct().Count() == 100 && terminal.Count(order => order.State == "Confirmed") == 10 &&
            terminal.Count(order => order.State == "Failed" && order.FailureCode == "INSUFFICIENT_STOCK") == 90 && stock.OnHand == 0 && stock.Reserved == 0,
            "100 orders at concurrency 50 did not yield exactly ten confirmations/ninety stock failures and zero remaining/reserved stock.");
        Pass("100 distinct orders at concurrency 50: exactly 10 Confirmed/90 stock Failed, OnHand=0/Reserved=0 (observed " + timer.Elapsed.TotalSeconds.ToString("F1") + " seconds including reconciliation)");
        var replayProduct = await ProductAsync("replay", 20, 10m);
        var key = Guid.NewGuid(); var original = Request(replayProduct, 2, 0, 5m);
        var equivalent = original with { CustomerName = " M3-Customer ", CustomerPhone = "+923001234567", Items = [new(replayProduct.Id, 1), new(replayProduct.Id, 1)],
            DiscountAmount = 0.000m, InitialPaidAmount = 5.000m, ExpectedGrandTotal = 20.0000m };
        var replies = await Task.WhenAll(Enumerable.Range(0, 12).Select(index => SubmitAsync(index % 2 == 0 ? original : equivalent, key)));
        Require(replies.Select(order => order.Id).Distinct().Count() == 1, "Concurrent equivalent checkout keys created duplicate orders.");
        var confirmed = await TerminalAsync(replies[0].Id);
        await RestartOrdersAsync();
        Require((await SubmitAsync(equivalent, key)).Id == confirmed.Id && (await ReadProductAsync(replayProduct.Id)).OnHand == 18,
            "Restart replay duplicated the stock effect.");
        Require(Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Payments] WHERE [OrderId]=@id", confirmed.Id)) == 1, "Restart replay duplicated initial payment.");
        using var conflict = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", original with { CustomerName = "M3-Different" }, cashier, key: key);
        await Expect(conflict, 409, "different payload under existing checkout key");
        using var detail = await check.Call(OrdersUrl, HttpMethod.Get, "/api/v1/orders/" + confirmed.Id, token: cashier);
        await Expect(detail, 200, "encrypted phone after app restart");
        Require((await detail.Content.ReadFromJsonAsync<OrderDetailDto>())!.CustomerPhone == "+923001234567", "Restart lost the phone encryption key.");
        Pass("concurrent canonical checkout replay and post-restart replay: one order, one stock effect, one initial payment; preserved phone key");
    }
}
