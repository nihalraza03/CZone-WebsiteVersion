using System.Net;
using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private async Task ReservationRulesAsync()
    {
        var product = await ProductAsync("reservation", 20);
        var absent = ReservationId();
        foreach (var human in new[] { admin, cashier, inventory })
        foreach (var operation in new[] { "", "/commit", "/release" })
        {
            using var rejected = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + absent + operation,
                operation == "" ? new ReserveRequest([new CartLine(product.Id, 1)]) : null, human);
            await Expect(rejected, 403, "human token rejected by internal mutations");
        }
        using var machineOrder = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", Request(product), machine, key: Guid.NewGuid());
        await Expect(machineOrder, 403, "machine cannot act as cashier");
        using var inventoryOrder = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", Request(product), inventory, key: Guid.NewGuid());
        await Expect(inventoryOrder, 403, "InventoryManager cannot sell");
        Require((await TransitionAsync(absent, "release")).State == "Released", "Missing reservation did not create a release tombstone.");
        Require((await ReserveAsync(absent, new CartLine(product.Id, 1))).State == "Released" && (await ReadProductAsync(product.Id)).Reserved == 0, "Late reserve recreated a tombstone.");
        var missingStock = await ProductAsync("empty", 0);
        var partial = ReservationId();
        using var rejectedCart = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + partial,
            new ReserveRequest([new(product.Id, 2), new(missingStock.Id, 1)]), machine);
        await Expect(rejectedCart, 409, "atomic unavailable cart");
        Require((await ReadProductAsync(product.Id)).Reserved == 0, "Partial reservation leaked stock.");
        var id = ReservationId();
        var active = await ReserveAsync(id, new CartLine(product.Id, 1), new CartLine(product.Id, 1));
        Require(active.State == "Active" && active.Items is [{ Quantity: 2 }] && (await ReadProductAsync(product.Id)).Reserved == 2, "Reserve combine/snapshot failed.");
        using var different = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + id, new ReserveRequest([new(product.Id, 3)]), machine);
        await Expect(different, 409, "reservation fingerprint conflict");
        var competing = await Task.WhenAll(TransitionAsync(id, "commit"), TransitionAsync(id, "release"), TransitionAsync(id, "commit"));
        Require(competing.Select(item => item.State).Distinct().Count() == 1, "Commit/release did not return one immutable terminal outcome.");
        var after = await ReadProductAsync(product.Id);
        Require(after.Reserved == 0 && after.OnHand == (competing[0].State == "Committed" ? 18 : 20), "Commit/release changed stock more than once.");
        var expired = ReservationId();
        await ReserveAsync(expired, new CartLine(product.Id, 1));
        await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "UPDATE [inventory].[Reservations] SET [ExpiresAtUtc]=DATEADD(second,-1,SYSUTCDATETIME()) WHERE [OrderId]=@id", expired);
        var expiryRace = await Task.WhenAll(TransitionAsync(expired, "commit"), TransitionAsync(expired, "release"), TransitionAsync(expired, "inspect"));
        Require(expiryRace.All(item => item.State == "Expired") && (await ReadProductAsync(product.Id)).OnHand == after.OnHand, "Expired reservation committed or changed physical stock.");
        var retained = await ProductAsync("snapshot", 5, 12m);
        var captured = ReservationId();
        await ReserveAsync(captured, new CartLine(retained.Id, 1));
        using var deactivate = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/products/" + retained.Id,
            new UpdateProductRequest("Changed after reservation", null, brand, category, 99m, 0, false), admin, (await ReadProductAsync(retained.Id)).Version);
        await Expect(deactivate, 200, "deactivation with an active reservation");
        var committed = await TransitionAsync(captured, "commit");
        Require(committed.State == "Committed" && committed.Items[0].UnitPrice == 12m && committed.Items[0].Name == retained.Name, "Existing reservation lost captured terms after deactivation.");
        using var inactive = await check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + ReservationId(), new ReserveRequest([new CartLine(retained.Id, 1)]), machine);
        await Expect(inactive, 409, "deactivated product blocks new reservation");
        var shared = await ProductAsync("adjust-reserve", 10);
        var sharedId = ReservationId();
        var stockRace = await Task.WhenAll(
            check.Call(InventoryUrl, HttpMethod.Put, "/api/v1/internal/reservations/" + sharedId, new ReserveRequest([new(shared.Id, 7)]), machine),
            check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{shared.Id}/stock-adjustments", new AdjustStockRequest(-5, "M3 concurrent physical adjustment"), admin, key: Guid.NewGuid()));
        try
        {
            Require(stockRace.Count(response => response.StatusCode == HttpStatusCode.OK) == 1 && stockRace.Count(response => response.StatusCode == HttpStatusCode.Conflict) == 1,
                "Competing reservation and physical adjustment both spent the same stock.");
            var remaining = await ReadProductAsync(shared.Id);
            Require(remaining.OnHand >= remaining.Reserved && remaining.Reserved >= 0, "Stock/reserved invariant failed under cross-operation contention.");
            await TransitionAsync(sharedId, "release");
        }
        finally { foreach (var response in stockRace) response.Dispose(); }
        Pass("machine/human RBAC; atomic multi-line reserve; duplicate-line snapshot/fingerprint; release tombstone; commit/release/expiry races and retained terms");
    }
}
