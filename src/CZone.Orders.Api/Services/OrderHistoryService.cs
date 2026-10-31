using System.Data;
using System.Diagnostics;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CZone.Orders.Api.Services;

public sealed class OrderHistoryService(OrdersDbContext database, CheckoutService checkout)
{
    private IQueryable<Order> Visible(Guid actor, bool admin) => database.Orders.AsNoTracking().Where(order => admin || order.CreatedByUserId == actor);
    public async Task<PageResult<OrderStatusDto>> ListAsync(Guid actor, bool admin, int page, int pageSize, string? number,
        string? state, string? paymentStatus, DateOnly? from, DateOnly? to, Guid? creator, CancellationToken token)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100 || number?.Length > 40 ||
            (state is not null && state is not ("Pending" or "Confirming" or "Confirmed" or "Failed" or "Cancelled")) ||
            (paymentStatus is not null && paymentStatus is not ("Paid" or "PartiallyPaid" or "Unpaid" or "NotRecorded")) ||
            (from.HasValue && to.HasValue && from > to) || to == DateOnly.MaxValue)
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose valid filters, dates and page size (maximum 100).");
        var query = Visible(actor, admin);
        if (!string.IsNullOrWhiteSpace(number)) query = query.Where(order => order.OrderNumber.Contains(number.Trim()));
        if (state is not null) query = query.Where(order => order.State == state);
        if (creator.HasValue) query = query.Where(order => order.CreatedByUserId == creator);
        if (paymentStatus is not null) query = paymentStatus switch
        {
            "NotRecorded" => query.Where(order => order.State != "Confirmed"),
            "Paid" => query.Where(order => order.State == "Confirmed" && order.PaidAmount == order.GrandTotal),
            "Unpaid" => query.Where(order => order.State == "Confirmed" && order.GrandTotal > 0 && order.PaidAmount == 0),
            _ => query.Where(order => order.State == "Confirmed" && order.PaidAmount > 0 && order.PaidAmount < order.GrandTotal)
        };
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
        if (from.HasValue) { var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(from.Value.ToDateTime(TimeOnly.MinValue), zone)); query = query.Where(order => order.CreatedAtUtc >= start); }
        if (to.HasValue) { var end = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), zone)); query = query.Where(order => order.CreatedAtUtc < end); }
        var count = await query.CountAsync(token);
        var rows = await query.OrderByDescending(order => order.CreatedAtUtc).ThenByDescending(order => order.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(token);
        return new(rows.Select(CheckoutService.Dto).ToArray(), count, page, pageSize);
    }
    public async Task<OrderHistoryDetailDto> DetailAsync(Guid id, Guid actor, bool admin, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var detail = await checkout.DetailAsync(id, actor, admin, token);
        var creator = await Visible(actor, admin).Where(order => order.Id == id).Select(order => order.CreatedByUserId).SingleAsync(token);
        var count = await database.Payments.CountAsync(payment => payment.OrderId == id, token);
        var payments = await database.Payments.AsNoTracking().Where(payment => payment.OrderId == id).OrderByDescending(payment => payment.OccurredAtUtc).ThenByDescending(payment => payment.Id).Take(100)
            .Select(payment => new PaymentDto(payment.Id, payment.Amount, payment.Kind, payment.RecordedByUserId, payment.OccurredAtUtc)).ToArrayAsync(token);
        await transaction.CommitAsync(token);
        return new(detail, creator, payments, count);
    }
    public async Task<ReceiptDto> ReceiptAsync(Guid id, Guid actor, bool admin, CancellationToken token)
    {
        // Receipt never calls phone decryption or carries a full-phone DTO.
        var order = await Visible(actor, admin).Include(order => order.Items).SingleOrDefaultAsync(order => order.Id == id, token)
            ?? throw new ApiFault(404, "NOT_FOUND", "Order not found.");
        if (order.State != "Confirmed") throw new ApiFault(409, "INVALID_ORDER_STATE", "Only a confirmed sale has a receipt.");
        return new(CheckoutService.Dto(order), order.CreatedByUserId, order.Items.OrderBy(line => line.ProductId)
            .Select(line => new OrderLineDto(line.ProductId, line.Sku, line.Name, line.Quantity, line.UnitPrice, line.LineTotal)).ToArray());
    }
    public async Task<PaymentDto> PayAsync(Guid id, CashPaymentRequest input, Guid key, Guid actor, bool admin, CancellationToken token)
    {
        var amount = CheckoutRules.Money(input.Amount);
        if (key == Guid.Empty || amount <= 0) throw new ApiFault(400, "VALIDATION_FAILED", "A UUID request key and a positive cash amount are required.");
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        await WorkflowSql.LockAsync(database, "payment:" + id, token);
        var order = await database.Orders.SingleOrDefaultAsync(order => order.Id == id && (admin || order.CreatedByUserId == actor), token)
            ?? throw new ApiFault(404, "NOT_FOUND", "Order not found.");
        var existing = await database.Payments.AsNoTracking().SingleOrDefaultAsync(payment => payment.OrderId == id && payment.IdempotencyKey == key, token);
        if (existing is not null)
        {
            if (existing.Amount != amount || existing.RecordedByUserId != actor || existing.Kind != "AdditionalCash")
                throw new ApiFault(409, "IDEMPOTENCY_CONFLICT", "This payment key already has another amount or recorder.");
            await transaction.CommitAsync(token); return Payment(existing);
        }
        if (order.State != "Confirmed") throw new ApiFault(409, "INVALID_ORDER_STATE", "Payments require a confirmed order.");
        if (amount > order.GrandTotal - order.PaidAmount) throw new ApiFault(409, "OVERPAYMENT", "Cash amount exceeds the remaining balance.");
        var payment = new Payment { OrderId = id, IdempotencyKey = key, Kind = "AdditionalCash", Amount = amount,
            RecordedByUserId = actor, OccurredAtUtc = await WorkflowSql.UtcNowAsync(database, token) };
        database.Payments.Add(payment); order.PaidAmount += amount;
        database.AuditEvents.Add(new AuditEvent { ActorId = actor.ToString(), Action = "CashPaymentRecorded", EntityId = id.ToString(), Outcome = "Succeeded",
            TraceId = Activity.Current?.TraceId.ToString() ?? "" });
        await database.SaveChangesAsync(token); await transaction.CommitAsync(token);
        return Payment(payment);
    }
    private static PaymentDto Payment(Payment payment) => new(payment.Id, payment.Amount, payment.Kind, payment.RecordedByUserId, payment.OccurredAtUtc);
}
