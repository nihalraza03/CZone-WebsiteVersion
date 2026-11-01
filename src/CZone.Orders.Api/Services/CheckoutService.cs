using System.Diagnostics;
using System.Text.Json;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CZone.Orders.Api.Services;

public sealed class CheckoutService(OrdersDbContext database, PhoneCipher phones)
{
    public async Task<(Guid Id, bool Created)> AcceptAsync(CheckoutRequest request, Guid actor, Guid key, CancellationToken cancellationToken)
    {
        if (key == Guid.Empty) throw new ApiFault(400, "VALIDATION_FAILED", "A UUID Idempotency-Key is required.");
        var input = CheckoutRules.Normalize(request);
        var fingerprint = CheckoutRules.Fingerprint(input);
        var existing = await database.Orders.AsNoTracking().SingleOrDefaultAsync(order => order.CreatedByUserId == actor && order.IdempotencyKey == key, cancellationToken);
        if (existing is not null) return Replay(existing, fingerprint);
        var now = await WorkflowSql.UtcNowAsync(database, cancellationToken);
        var order = new Order { CreatedByUserId = actor, IdempotencyKey = key, RequestFingerprint = fingerprint,
            CustomerName = input.CustomerName, CartJson = JsonSerializer.Serialize(input.Items), DiscountAmount = input.DiscountAmount,
            InitialPaidAmount = input.InitialPaidAmount, ExpectedGrandTotal = input.ExpectedGrandTotal, CreatedAtUtc = now,
            NextAttemptAtUtc = now, OriginTraceParent = Activity.Current?.Id };
        order.OrderNumber = "CZ-" + order.Id.ToString("N").ToUpperInvariant();
        phones.Encrypt(order, input.CustomerPhone);
        database.Orders.Add(order);
        database.AuditEvents.Add(new AuditEvent { ActorId = actor.ToString(), Action = "CheckoutAccepted", EntityId = order.Id.ToString(),
            Outcome = "Pending", TraceId = Activity.Current?.TraceId.ToString() ?? "" });
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            database.ChangeTracker.Clear();
            existing = await database.Orders.AsNoTracking().SingleAsync(item => item.CreatedByUserId == actor && item.IdempotencyKey == key, cancellationToken);
            return Replay(existing, fingerprint);
        }
        return (order.Id, true);
    }
    private static (Guid Id, bool Created) Replay(Order order, string fingerprint) => order.RequestFingerprint == fingerprint
        ? (order.Id, false) : throw new ApiFault(409, "IDEMPOTENCY_CONFLICT", "This checkout key already has a different request. Retry its original values or begin a fresh order.");
    private IQueryable<Order> Visible(Guid actor, bool admin) => database.Orders.AsNoTracking().Where(order => admin || order.CreatedByUserId == actor);
    public async Task<OrderStatusDto> StatusAsync(Guid id, Guid actor, bool admin, CancellationToken cancellationToken)
        => Dto(await Visible(actor, admin).SingleOrDefaultAsync(order => order.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Order not found."));
    public async Task<OrderDetailDto> DetailAsync(Guid id, Guid actor, bool admin, CancellationToken cancellationToken)
    {
        var order = await Visible(actor, admin).Include(order => order.Items).SingleOrDefaultAsync(order => order.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Order not found.");
        return new(Dto(order), phones.Decrypt(order), order.Items.OrderBy(line => line.ProductId)
            .Select(line => new OrderLineDto(line.ProductId, line.Sku, line.Name, line.Quantity, line.UnitPrice, line.LineTotal)).ToArray());
    }
    public async Task<OrderStatusDto> CancelAsync(Guid id, Guid actor, bool admin, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var now = await WorkflowSql.UtcNowAsync(database, cancellationToken);
        var changed = await database.Orders.Where(order => order.Id == id && (admin || order.CreatedByUserId == actor) && order.State == "Pending")
            .ExecuteUpdateAsync(update => update.SetProperty(order => order.State, "Cancelled").SetProperty(order => order.Intent, "Release")
                .SetProperty(order => order.NextAttemptAtUtc, now).SetProperty(order => order.LeaseToken, (Guid?)null)
                .SetProperty(order => order.LeaseUntilUtc, (DateTimeOffset?)null), cancellationToken);
        var result = await StatusAsync(id, actor, admin, cancellationToken);
        if (changed == 0 && result.State != "Cancelled") throw new ApiFault(409, "INVALID_ORDER_STATE", "Only a Pending order can be cancelled. Refresh its status before taking payment.");
        if (changed == 1) database.AuditEvents.Add(new AuditEvent { ActorId = actor.ToString(), Action = "OrderCancelled", EntityId = id.ToString(), Outcome = "Cancelled",
            TraceId = Activity.Current?.TraceId.ToString() ?? "" });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
    internal static OrderStatusDto Dto(Order order) => new(order.Id, order.OrderNumber, order.State,
        order.State != "Confirmed" ? "NotRecorded" : order.GrandTotal == order.PaidAmount ? "Paid" : order.PaidAmount == 0 ? "Unpaid" : "PartiallyPaid", order.CustomerName, order.MaskedPhone,
        order.Subtotal, order.DiscountAmount, order.GrandTotal, order.PaidAmount, order.GrandTotal - order.PaidAmount, order.FailureCode,
        order.CreatedAtUtc, order.ConfirmedAtUtc, $"/api/v1/orders/{order.Id}/status");
}
