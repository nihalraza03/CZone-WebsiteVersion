namespace CZone.Web.Models;

public sealed record ServiceStatus(string Name, bool Live, bool Ready);

public sealed record DashboardViewModel(IReadOnlyList<ServiceStatus> Services, DateTimeOffset CheckedAtUtc,
    CZone.Contracts.StockSummary? Stock = null, string? StockError = null,
    CZone.Contracts.SalesReport? Sales = null, string? SalesError = null);
