using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private async Task DependencyOutageAsync()
    {
        var product = await ProductAsync("outage", 2);
        var restart = RestartOrdersAsync(service: "Inventory.Api", delaySeconds: 5);
        var observedDown = false;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            try { using var response = await check.Http.GetAsync(InventoryUrl + "/health/live"); observedDown = !response.IsSuccessStatusCode; }
            catch (HttpRequestException) { observedDown = true; }
            if (observedDown) break;
            await Task.Delay(100);
        }
        Require(observedDown, "Inventory outage was not observed.");
        var key = Guid.NewGuid(); var timer = System.Diagnostics.Stopwatch.StartNew();
        var accepted = await SubmitAsync(Request(product), key);
        Require(accepted.State == "Pending" && timer.Elapsed < TimeSpan.FromSeconds(2), "Inventory outage did not produce a durable Pending response within the acceptance target.");
        Require((await SubmitAsync(Request(product), key)).Id == accepted.Id, "Outage retry created another order.");
        await restart;
        var recovery = System.Diagnostics.Stopwatch.StartNew();
        var terminal = await TerminalAsync(accepted.Id, 35);
        Require(terminal.State == "Confirmed" && recovery.Elapsed < TimeSpan.FromSeconds(30) && (await ReadProductAsync(product.Id)).OnHand == 1,
            "Inventory return did not recover the durable checkout once within target.");
        Pass("real Inventory outage: durable Pending acceptance under two seconds, same-key retry and recovery after the owned API restart");
    }

    private async Task RestartRecoveryAsync()
    {
        var root = Path.Combine(check.Orders["LocalProfile:DataRoot"]!, "fault-barriers"); Directory.CreateDirectory(root);
        foreach (var point in new[] { "after-reserve", "after-confirming", "after-commit" })
        {
            var product = await ProductAsync(point, 2, 10m);
            await File.WriteAllTextAsync(Path.Combine(root, point + ".pause"), "armed");
            var accepted = await SubmitAsync(Request(product, paid: 1m));
            var reached = Path.Combine(root, accepted.Id.ToString("N") + "-" + point + ".reached");
            var deadline = DateTimeOffset.UtcNow.AddSeconds(25);
            while (!File.Exists(reached) && DateTimeOffset.UtcNow < deadline) await Task.Delay(100);
            Require(File.Exists(reached), "Fault barrier was not reached: " + point);
            var local = await StatusAsync(accepted.Id);
            Require(local.State == (point == "after-reserve" ? "Pending" : "Confirming"), "Commit intent was not durable at " + point);
            var remote = await TransitionAsync(accepted.Id, "inspect");
            Require(remote.State == (point == "after-commit" ? "Committed" : "Active"), "Unexpected remote state at " + point);
            if (point != "after-reserve")
            {
                using var rejected = await check.Call(OrdersUrl, HttpMethod.Post, $"/api/v1/orders/{accepted.Id}/cancel", token: cashier);
                await Expect(rejected, 409, "cancellation cannot pass Confirming boundary");
            }
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            await RestartOrdersAsync(point);
            var recovered = await TerminalAsync(accepted.Id, 35);
            var stock = await ReadProductAsync(product.Id);
            Require(recovered.State == "Confirmed" && stock.OnHand == 1 && stock.Reserved == 0 &&
                Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Payments] WHERE [OrderId]=@id", accepted.Id)) == 1,
                "Interrupted checkout did not recover exactly once in effect at " + point);
            Require(stopwatch.Elapsed < TimeSpan.FromSeconds(30), "Recovery exceeded the 30-second target at " + point);
            Pass("abrupt Orders restart " + point + ": recovered one confirmation/stock effect/payment in " + stopwatch.Elapsed.TotalSeconds.ToString("F1") + " seconds");
        }
        var cancellable = await ProductAsync("cancel", 2);
        await File.WriteAllTextAsync(Path.Combine(root, "after-reserve.pause"), "armed");
        var pending = await SubmitAsync(Request(cancellable));
        using var cancelled = await check.Call(OrdersUrl, HttpMethod.Post, $"/api/v1/orders/{pending.Id}/cancel", token: cashier);
        await Expect(cancelled, 200, "Pending cancellation wins");
        await RestartOrdersAsync("after-reserve");
        await WaitForReleaseAsync(pending.Id);
        Require((await StatusAsync(pending.Id)).State == "Cancelled" && (await ReadProductAsync(cancellable.Id)).OnHand == 2 &&
            (await ReadProductAsync(cancellable.Id)).Reserved == 0 && (await ReserveAsync(pending.Id, new CartLine(cancellable.Id, 1))).State == "Released",
            "Cancellation/release intent or delayed reserve tombstone failed.");
        Pass("Pending cancellation survives restart, releases stock and rejects delayed reserve recreation");
    }
}
