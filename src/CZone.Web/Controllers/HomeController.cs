using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using CZone.Web.Models;
using CZone.Web.Services;
using CZone.Contracts;
using Microsoft.AspNetCore.Authorization;

namespace CZone.Web.Controllers;

public class HomeController(ServiceStatusClient services, CZoneApiClient api) : WorkspaceController
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var health = services.GetAsync(cancellationToken);
        ApiResponse<StockSummary>? stock = null;
        Task<ApiResponse<StockSummary>>? stockTask = null;
        Task<ApiResponse<SalesReport>>? salesTask = null;
        if (User.IsInRole(StaffRoles.Admin) || User.IsInRole(StaffRoles.InventoryManager))
        {
            stockTask = api.SendAsync<StockSummary>("Inventory", HttpMethod.Get, "/api/v1/reports/stock/summary", cancellationToken: cancellationToken);
        }
        if(User.IsInRole("Admin") || User.IsInRole("Cashier")) salesTask=api.SendAsync<SalesReport>("Orders",HttpMethod.Get,"/api/v1/reports/sales",cancellationToken:cancellationToken);
        if(stockTask is not null) {
            stock = await stockTask;
            var access = await CheckAccessAsync(stock.Status); if (access is not null) return access;
        }
        var sales=salesTask is null?null:await salesTask;
        if(sales is not null) { var access=await CheckAccessAsync(sales.Status); if(access is not null) return access; }
        return View(new DashboardViewModel(await health, DateTimeOffset.UtcNow, stock?.Value, stock?.Error,sales?.Value,sales?.Error));
    }

    [Authorize(Roles = StaffRoles.Admin + "," + StaffRoles.Cashier)]
    public IActionResult NewOrder() => RedirectToAction("Index", "Checkout");

    [AllowAnonymous, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
