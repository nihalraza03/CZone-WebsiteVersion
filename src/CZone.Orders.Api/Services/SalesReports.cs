using System.Data;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CZone.Orders.Api.Services;

public sealed class SalesReports(OrdersDbContext database)
{
    private IQueryable<Order> Sales(Guid actor, bool admin, ReportWindow window, Guid? creator) => database.Orders.AsNoTracking()
        .Where(order => order.State == "Confirmed" && (admin || order.CreatedByUserId == actor) && (!creator.HasValue || order.CreatedByUserId == creator)
            && order.ConfirmedAtUtc >= window.Start && order.ConfirmedAtUtc < window.End);
    public async Task<SalesReport> GetAsync(Guid actor, bool admin, DateOnly? from, DateOnly? to, Guid? creator, CancellationToken token)
    {
        var window = ReportWindow.Create(from, to);
        // SERIALIZABLE keeps the multiple aggregate reads consistent with concurrent payment/order inserts.
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var sales = Sales(actor, admin, window, creator);
        var count = await sales.CountAsync(token);
        var total = await sales.SumAsync(order => (decimal?)order.GrandTotal, token) ?? 0;
        var due = await sales.SumAsync(order => (decimal?)(order.GrandTotal - order.PaidAmount), token) ?? 0;
        var cash = await (from payment in database.Payments.AsNoTracking() join order in database.Orders.AsNoTracking() on payment.OrderId equals order.Id
                          where order.State == "Confirmed" && (admin || order.CreatedByUserId == actor) && (!creator.HasValue || order.CreatedByUserId == creator)
                              && payment.OccurredAtUtc >= window.Start && payment.OccurredAtUtc < window.End
                          select (decimal?)payment.Amount).SumAsync(token) ?? 0;
        var daily = await database.Database.SqlQuery<SalesDay>($"""
            SELECT CONVERT(date, [ConfirmedAtUtc] AT TIME ZONE 'Pakistan Standard Time') AS [Date], COUNT(*) AS [OrderCount], SUM([GrandTotal]) AS [SalesTotal]
            FROM [orders].[Orders] WHERE [State]='Confirmed' AND [ConfirmedAtUtc]>={window.Start} AND [ConfirmedAtUtc]<{window.End}
              AND ({admin}=1 OR [CreatedByUserId]={actor}) AND ({creator.HasValue}=0 OR [CreatedByUserId]={creator.GetValueOrDefault()})
            GROUP BY CONVERT(date, [ConfirmedAtUtc] AT TIME ZONE 'Pakistan Standard Time')
            """).OrderBy(day => day.Date).ToArrayAsync(token);
        var recent = await sales.OrderByDescending(order => order.ConfirmedAtUtc).ThenBy(order => order.Id).Take(10).ToArrayAsync(token);
        await transaction.CommitAsync(token);
        return new(window.From, window.To, count, total, cash, due, daily, recent.Select(CheckoutService.Dto).ToArray(), DateTimeOffset.UtcNow);
    }
    public async Task<byte[]> ExportAsync(Guid actor, bool admin, DateOnly? from, DateOnly? to, Guid? creator, CancellationToken token)
    {
        var rows = await Sales(actor, admin, ReportWindow.Create(from, to), creator).OrderBy(order => order.ConfirmedAtUtc).ThenBy(order => order.Id)
            .Take(ReportCsv.RowLimit + 1).ToArrayAsync(token);
        if (rows.Length > ReportCsv.RowLimit) throw new ApiFault(409, "EXPORT_LIMIT", "Narrow the date range or cashier filter: exports permit at most 5000 rows.");
        return ReportCsv.Write(new[] { new[] { "Order", "Confirmed UTC", "Cashier ID", "Customer", "Masked phone", "Sales PKR", "Paid to date PKR", "Due now PKR" } }.Concat(rows.Select(order => new[]
        { order.OrderNumber, order.ConfirmedAtUtc!.Value.ToString("O"), order.CreatedByUserId.ToString(), order.CustomerName, order.MaskedPhone,
            ReportCsv.Money(order.GrandTotal), ReportCsv.Money(order.PaidAmount), ReportCsv.Money(order.GrandTotal-order.PaidAmount) })));
    }
}
