using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace CZone.Web.Controllers;

[Authorize]
public sealed class ReportsController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public IActionResult Index()=>RedirectToAction(User.IsInRole("InventoryManager")?nameof(Stock):nameof(Sales));
    [HttpGet,Authorize(Roles="Admin,Cashier")]
    public async Task<IActionResult> Sales(ReportsViewModel model,CancellationToken cancellationToken)
    {
        if(!ModelState.IsValid) return View(model);
        var result=await api.SendAsync<SalesReport>("Orders",HttpMethod.Get,model.Query("/api/v1/reports/sales"),cancellationToken:cancellationToken);
        var access=await CheckAccessAsync(result.Status); if(access is not null) return access;
        model.Sales=result.Value; if(!result.Success) ShowError(result);
        return View(model);
    }
    [HttpGet,Authorize(Roles="Admin,InventoryManager")]
    public async Task<IActionResult> Stock(ReportsViewModel model,CancellationToken cancellationToken)
    {
        var brands=await api.SendAsync<LookupDto[]>("Inventory",HttpMethod.Get,"/api/v1/brands",cancellationToken:cancellationToken);
        var categories=await api.SendAsync<LookupDto[]>("Inventory",HttpMethod.Get,"/api/v1/categories",cancellationToken:cancellationToken);
        var lookupAccess=await CheckAccessAsync(brands.Status); if(lookupAccess is not null) return lookupAccess;
        lookupAccess=await CheckAccessAsync(categories.Status); if(lookupAccess is not null) return lookupAccess;
        model.Brands=brands.Value??[]; model.Categories=categories.Value??[];
        if(!brands.Success) ShowError(brands); if(!categories.Success) ShowError(categories);
        if(!ModelState.IsValid) return View(model);
        var result=await api.SendAsync<StockReport>("Inventory",HttpMethod.Get,model.Query("/api/v1/reports/stock"),cancellationToken:cancellationToken);
        var access=await CheckAccessAsync(result.Status); if(access is not null) return access;
        model.Stock=result.Value; if(!result.Success) ShowError(result);
        return View(model);
    }
    [HttpGet,Authorize(Roles="Admin,Cashier")]
    public Task<IActionResult> SalesCsv(ReportsViewModel model,CancellationToken cancellationToken)=>Download(model,"Orders","sales",cancellationToken);
    [HttpGet,Authorize(Roles="Admin,InventoryManager")]
    public Task<IActionResult> StockCsv(ReportsViewModel model,CancellationToken cancellationToken)=>Download(model,"Inventory","stock",cancellationToken);
    private async Task<IActionResult> Download(ReportsViewModel model,string service,string report,CancellationToken token)
    {
        if(!ModelState.IsValid) return BadRequest("Invalid export filters.");
        var result=await api.DownloadAsync(service,model.Query($"/api/v1/reports/{report}/export"),token);
        var access=await CheckAccessAsync(result.Status); if(access is not null) return access;
        if(!result.Success) { TempData["Error"]=result.Error; return Redirect(model.Query("/Reports/"+(report=="sales"?"Sales":"Stock"))); }
        return File(result.Value!,"text/csv; charset=utf-8","czone-"+report+".csv");
    }
}
