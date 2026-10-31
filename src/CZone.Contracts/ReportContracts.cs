namespace CZone.Contracts;

public sealed record SalesDay(DateOnly Date, int OrderCount, decimal SalesTotal);
public sealed record SalesReport(DateOnly From, DateOnly To, int ConfirmedCount, decimal SalesTotal, decimal CashCollected,
    decimal OutstandingBalance, IReadOnlyList<SalesDay> DailySales, IReadOnlyList<OrderStatusDto> RecentOrders, DateTimeOffset CheckedAtUtc);
public sealed record StockRow(Guid Id, string Sku, string Name, string Brand, string Category, int OnHand, int Reserved,
    int Available, int ReorderThreshold, bool LowStock);
public sealed record StockReport(PageResult<StockRow> Products, DateTimeOffset CheckedAtUtc);
public sealed record AuditRow(Guid Id, DateTimeOffset OccurredAtUtc, string ActorId, string Action, string EntityId, string Outcome, string TraceId);
