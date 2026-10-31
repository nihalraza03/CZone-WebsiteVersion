using System.Diagnostics;
using System.Text.Json;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CZone.Orders.Api.Services;

public sealed class OrderWorkflow(OrdersDbContext database, InventoryClient inventory, IConfiguration configuration, ILogger<OrderWorkflow> logger)
{
    public static readonly ActivitySource Activities = new("CZone.Checkout");

    public async Task AdvanceAsync(Guid id, CancellationToken cancellationToken)
    {
        var now = await WorkflowSql.UtcNowAsync(database, cancellationToken);
        var lease = Guid.NewGuid();
        var claimed = await database.Orders.Where(order => order.Id == id && order.Intent != "Done" && order.NextAttemptAtUtc <= now &&
                (order.LeaseUntilUtc == null || order.LeaseUntilUtc < now))
            .ExecuteUpdateAsync(update => update.SetProperty(order => order.LeaseToken, lease)
                .SetProperty(order => order.LeaseUntilUtc, now.AddSeconds(20)).SetProperty(order => order.Attempts, order => order.Attempts + 1), cancellationToken);
        if (claimed != 1) return;
        try
        {
            var order = await database.Orders.Include(order => order.Items).SingleAsync(order => order.Id == id, cancellationToken);
            ActivityContext.TryParse(order.OriginTraceParent, null, out var origin);
            using var activity = Activities.StartActivity("checkout.advance", ActivityKind.Internal,
                Activity.Current?.Context ?? default, links: origin != default ? [new ActivityLink(origin)] : null);
            if (order.Intent == "Release") { await ReleaseAsync(order, cancellationToken); return; }
            ReservationDto reservation;
            if (order.State == "Pending")
            {
                try
                {
                    reservation = await inventory.CallAsync(id, "reserve", JsonSerializer.Deserialize<CartLine[]>(order.CartJson)!, cancellationToken);
                }
                catch (RemoteFailure failure) when (failure.Status is 400 or 409 && failure.Code is "INSUFFICIENT_STOCK" or "VALIDATION_FAILED")
                {
                    Fail(order, failure.Code); await SaveAsync(order, cancellationToken); await ReleaseAsync(order, cancellationToken); return;
                }
                await BarrierAsync(order, "after-reserve", cancellationToken);
                if (reservation.State is "Released" or "Expired")
                { Fail(order, "RESERVATION_EXPIRED"); order.Intent = "Done"; await SaveAsync(order, cancellationToken); return; }
                if (reservation.State != "Active") throw new RemoteFailure(503, "UNEXPECTED_RESERVATION_STATE");
                try
                {
                    var totals = CheckoutRules.Totals(reservation.Items, order.DiscountAmount, order.InitialPaidAmount);
                    if (totals.GrandTotal != order.ExpectedGrandTotal) throw new ApiFault(409, "PRICE_CHANGED", "Catalog prices changed. Review and submit a fresh request.");
                    order.Subtotal = totals.Subtotal; order.GrandTotal = totals.GrandTotal;
                    foreach (var line in reservation.Items)
                        order.Items.Add(new OrderItem { OrderId = id, ProductId = line.ProductId, Sku = line.Sku, Name = line.Name,
                            Quantity = line.Quantity, UnitPrice = line.UnitPrice, LineTotal = line.UnitPrice * line.Quantity });
                }
                catch (ApiFault fault)
                { Fail(order, fault.Code); await SaveAsync(order, cancellationToken); await ReleaseAsync(order, cancellationToken); return; }
                order.State = "Confirming"; order.Intent = "Commit";
                Audit(order, "CommitIntentPersisted");
                await SaveAsync(order, cancellationToken); // Competes with cancellation through SQL rowversion.
                await BarrierAsync(order, "after-confirming", cancellationToken);
            }
            else if (order.State == "Confirming") reservation = await inventory.CallAsync(id, "inspect", null, cancellationToken);
            else return;

            if (reservation.State == "Active") reservation = await inventory.CallAsync(id, "commit", null, cancellationToken);
            if (reservation.State == "Committed")
            {
                await BarrierAsync(order, "after-commit", cancellationToken);
                await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
                order.State = "Confirmed"; order.Intent = "Done"; order.FailureCode = null;
                order.ConfirmedAtUtc = await WorkflowSql.UtcNowAsync(database, cancellationToken);
                order.PaidAmount = order.InitialPaidAmount;
                if (order.InitialPaidAmount > 0)
                    database.Payments.Add(new Payment { OrderId = id, IdempotencyKey = id, Amount = order.InitialPaidAmount,
                        RecordedByUserId = order.CreatedByUserId, OccurredAtUtc = order.ConfirmedAtUtc.Value });
                Audit(order, "OrderConfirmed");
                await SaveAsync(order, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                BusinessMetrics.CheckoutOutcomes.Add(1, new KeyValuePair<string, object?>("outcome", "Confirmed"));
            }
            else if (reservation.State is "Released" or "Expired")
            { Fail(order, "RESERVATION_EXPIRED"); order.Intent = "Done"; await SaveAsync(order, cancellationToken); }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (DbUpdateConcurrencyException) { /* Cancellation or another lease owner won; reread on the next pass. */ }
        catch (Exception)
        {
            logger.LogWarning("Checkout pass did not finish. Durable intent will be reconciled; no remote failure is assumed from a timeout.");
            using var bounded = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            try
            {
                await database.Orders.Where(order => order.Id == id && order.LeaseToken == lease && order.Intent != "Done")
                    .ExecuteUpdateAsync(update => update.SetProperty(order => order.LastSafeError, "DEPENDENCY_OR_CONFLICT")
                        .SetProperty(order => order.NextAttemptAtUtc, DateTimeOffset.UtcNow.AddSeconds(2 + Random.Shared.NextDouble() * 3)), bounded.Token);
            }
            catch (Exception) { /* An unavailable database retains the lease/intent for later recovery. */ }
        }
        finally
        {
            using var bounded = new CancellationTokenSource(TimeSpan.FromMilliseconds(350));
            try
            {
                await database.Orders.Where(order => order.Id == id && order.LeaseToken == lease)
                    .ExecuteUpdateAsync(update => update.SetProperty(order => order.LeaseToken, (Guid?)null)
                        .SetProperty(order => order.LeaseUntilUtc, (DateTimeOffset?)null), bounded.Token);
            }
            catch (Exception) { /* Lease expires; no secret/state is replaced. */ }
        }
    }
    private async Task ReleaseAsync(Order order, CancellationToken cancellationToken)
    {
        var result = await inventory.CallAsync(order.Id, "release", null, cancellationToken);
        if (result.State is not ("Released" or "Expired")) throw new RemoteFailure(503, "UNEXPECTED_RESERVATION_STATE");
        order.Intent = "Done";
        await SaveAsync(order, cancellationToken);
    }
    private void Fail(Order order, string code)
    {
        order.State = "Failed"; order.Intent = "Release"; order.FailureCode = code;
        Audit(order, "OrderFailed");
    }
    private async Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        var failed = order.State == "Failed" && database.Entry(order).Property(item => item.State).OriginalValue != "Failed";
        order.LastSafeError = null;
        await database.SaveChangesAsync(cancellationToken);
        if (failed) BusinessMetrics.CheckoutOutcomes.Add(1, new KeyValuePair<string, object?>("outcome", "Failed"));
    }
    private void Audit(Order order, string action) => database.AuditEvents.Add(new AuditEvent { ActorId = order.CreatedByUserId.ToString(),
        EntityId = order.Id.ToString(), Action = action, Outcome = order.State, TraceId = Activity.Current?.TraceId.ToString() ?? "" });
    private async Task BarrierAsync(Order order, string point, CancellationToken cancellationToken)
    {
        // Only isolated test processes recognize local fault barriers. No public fault-injection endpoint exists.
        if (Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") != "true") return;
        var root = Path.Combine(configuration["LocalProfile:DataRoot"]!, "fault-barriers");
        if (!File.Exists(Path.Combine(root, point + ".pause"))) return;
        await File.WriteAllTextAsync(Path.Combine(root, order.Id.ToString("N") + "-" + point + ".reached"), "reached", cancellationToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }
}

public sealed class CheckoutWorker(IServiceScopeFactory scopes, ILogger<CheckoutWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scan = scopes.CreateScope();
                var database = scan.ServiceProvider.GetRequiredService<OrdersDbContext>();
                var now = await WorkflowSql.UtcNowAsync(database, stoppingToken);
                BusinessMetrics.SetUnresolved(await database.Orders.LongCountAsync(order => order.Intent != "Done", stoppingToken));
                var ids = await database.Orders.AsNoTracking().Where(order => order.Intent != "Done" && order.NextAttemptAtUtc <= now &&
                        (order.LeaseUntilUtc == null || order.LeaseUntilUtc < now))
                    .OrderBy(order => order.NextAttemptAtUtc).Select(order => order.Id).Take(100).ToArrayAsync(stoppingToken);
                await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = stoppingToken }, async (id, token) =>
                {
                    using var operation = scopes.CreateScope();
                    await operation.ServiceProvider.GetRequiredService<OrderWorkflow>().AdvanceAsync(id, token);
                });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { BusinessMetrics.SetUnresolved(-1); logger.LogWarning("Checkout scan could not finish. Persisted work remains eligible for recovery."); }
        }
    }
}
