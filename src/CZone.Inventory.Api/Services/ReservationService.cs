using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CZone.Inventory.Api.Services;

public sealed class ReservationService(InventoryDbContext database)
{
    public async Task<ReservationDto> ReserveAsync(Guid orderId, ReserveRequest request, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty || request.Items is null || request.Items.Length is < 1 or > 1000 || request.Items.Any(item => item is null || item.ProductId == Guid.Empty || item.Quantity <= 0))
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose valid products and positive quantities.");
        var grouped = request.Items.GroupBy(item => item.ProductId).OrderBy(group => group.Key)
            .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => (long)item.Quantity) }).ToArray();
        if (grouped.Length > 100 || grouped.Any(item => item.Quantity > int.MaxValue))
            throw new ApiFault(400, "VALIDATION_FAILED", "Use at most 100 products and valid combined quantities.");
        var lines = grouped.Select(item => new CartLine(item.ProductId, (int)item.Quantity)).ToArray();
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(lines)));
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await WorkflowSql.LockAsync(database, "reservation:" + orderId, cancellationToken);
        var now = await WorkflowSql.UtcNowAsync(database, cancellationToken);
        var existing = await database.Reservations.Include(item => item.Items).SingleOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestFingerprint is not null && existing.RequestFingerprint != fingerprint)
                throw new ApiFault(409, "IDEMPOTENCY_CONFLICT", "This reservation already has different items.");
            var originalState = existing.State;
            await ExpireAsync(existing, now, cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            RecordTransition(originalState, existing.State);
            return Dto(existing);
        }
        var reservation = new Reservation { OrderId = orderId, RequestFingerprint = fingerprint, CreatedAtUtc = now, ExpiresAtUtc = now.AddSeconds(120) };
        foreach (var line in lines)
        {
            // Deterministic product order and conditional SQL protect all service instances.
            var changed = await database.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE p SET [Reserved] = p.[Reserved] + {line.Quantity}
                FROM [inventory].[Products] p WITH (UPDLOCK)
                JOIN [inventory].[Brands] b WITH (HOLDLOCK) ON b.[Id]=p.[BrandId]
                JOIN [inventory].[Categories] c WITH (HOLDLOCK) ON c.[Id]=p.[CategoryId]
                WHERE p.[Id]={line.ProductId} AND p.[IsActive]=1 AND b.[IsActive]=1 AND c.[IsActive]=1
                  AND p.[OnHand]-p.[Reserved]>={line.Quantity};
                """, cancellationToken);
            if (changed != 1)
            {
                BusinessMetrics.StockConflicts.Add(1);
                throw new ApiFault(409, "INSUFFICIENT_STOCK", "A product is unavailable or has insufficient stock.");
            }
            var product = await database.Products.AsNoTracking().SingleAsync(item => item.Id == line.ProductId, cancellationToken);
            reservation.Items.Add(new ReservationItem { OrderId = orderId, ProductId = product.Id, Quantity = line.Quantity,
                Sku = product.Sku, Name = product.Name, UnitPrice = product.UnitPrice });
        }
        database.Reservations.Add(reservation);
        Audit(reservation, "ReservationCreated");
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RecordTransition(null, reservation.State);
        return Dto(reservation);
    }

    public async Task<ReservationDto> TransitionAsync(Guid orderId, string operation, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty) throw new ApiFault(400, "VALIDATION_FAILED", "A valid order ID is required.");
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await WorkflowSql.LockAsync(database, "reservation:" + orderId, cancellationToken);
        var now = await WorkflowSql.UtcNowAsync(database, cancellationToken);
        var reservation = await database.Reservations.Include(item => item.Items).SingleOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);
        var originalState = reservation?.State;
        if (reservation is null)
        {
            if (operation != "release") throw new ApiFault(404, "NOT_FOUND", "Reservation not found.");
            reservation = new Reservation { OrderId = orderId, State = "Released", CreatedAtUtc = now, TerminalAtUtc = now };
            database.Reservations.Add(reservation);
            Audit(reservation, "ReservationTombstoneCreated");
        }
        else
        {
            await ExpireAsync(reservation, now, cancellationToken);
            if (reservation.State == "Active" && operation is "commit" or "release")
                await FinishAsync(reservation, operation == "commit" ? "Committed" : "Released", now, cancellationToken);
        }
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RecordTransition(originalState, reservation.State);
        return Dto(reservation);
    }

    private Task ExpireAsync(Reservation item, DateTimeOffset now, CancellationToken cancellationToken)
        => item.State == "Active" && item.ExpiresAtUtc <= now ? FinishAsync(item, "Expired", now, cancellationToken) : Task.CompletedTask;

    private static void RecordTransition(string? previous, string current)
    {
        if (previous != current) BusinessMetrics.Reservations.Add(1, new KeyValuePair<string, object?>("outcome", current));
    }

    private async Task FinishAsync(Reservation reservation, string state, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var item in reservation.Items.OrderBy(item => item.ProductId))
        {
            var query = database.Products.Where(product => product.Id == item.ProductId && product.Reserved >= item.Quantity);
            var changed = state == "Committed"
                ? await query.ExecuteUpdateAsync(update => update.SetProperty(product => product.Reserved, product => product.Reserved - item.Quantity)
                    .SetProperty(product => product.OnHand, product => product.OnHand - item.Quantity), cancellationToken)
                : await query.ExecuteUpdateAsync(update => update.SetProperty(product => product.Reserved, product => product.Reserved - item.Quantity), cancellationToken);
            if (changed != 1) throw new InvalidOperationException("Reservation stock invariant failed.");
        }
        reservation.State = state; reservation.TerminalAtUtc = now;
        Audit(reservation, "Reservation" + state);
    }
    private void Audit(Reservation item, string action) => database.AuditEvents.Add(new AuditEvent { ActorId = "czone-orders", Action = action,
        EntityId = item.OrderId.ToString(), Outcome = item.State, TraceId = Activity.Current?.TraceId.ToString() ?? "" });
    private static ReservationDto Dto(Reservation item) => new(item.OrderId, item.State, item.ExpiresAtUtc,
        item.Items.OrderBy(line => line.ProductId).Select(line => new ReservationLine(line.ProductId, line.Sku, line.Name, line.Quantity, line.UnitPrice)).ToArray());
}

public sealed class ReservationExpiryWorker(IServiceScopeFactory scopes, ILogger<ReservationExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var database = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
                var now = await WorkflowSql.UtcNowAsync(database, stoppingToken);
                var ids = await database.Reservations.AsNoTracking().Where(item => item.State == "Active" && item.ExpiresAtUtc <= now)
                    .OrderBy(item => item.ExpiresAtUtc).Select(item => item.OrderId).Take(100).ToArrayAsync(stoppingToken);
                foreach (var id in ids)
                {
                    using var operation = scopes.CreateScope();
                    await operation.ServiceProvider.GetRequiredService<ReservationService>().TransitionAsync(id, "inspect", stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Reservation expiry pass could not finish; persisted reservations will be scanned again."); }
        }
    }
}
