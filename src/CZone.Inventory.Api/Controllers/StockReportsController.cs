using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CZone.Inventory.Api.Controllers;
[ApiController,Route("api/v1/reports/stock"),Authorize(Policy=ApiSecurity.CatalogEditor),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class StockReportsController(InventoryDbContext database) : ControllerBase
{
    private IQueryable<StockRow> Query(string? search, Guid? brand, Guid? category, bool low)
    {
        if(search?.Length>150) throw new ApiFault(400,"VALIDATION_FAILED","Limit stock search to 150 characters.");
        var rows=database.Products.AsNoTracking().Where(item=>item.IsActive);
        if(!string.IsNullOrWhiteSpace(search)) rows=rows.Where(item=>item.Name.Contains(search.Trim()) || item.Sku.Contains(search.Trim()));
        if(brand.HasValue) rows=rows.Where(item=>item.BrandId==brand);
        if(category.HasValue) rows=rows.Where(item=>item.CategoryId==category);
        if(low) rows=rows.Where(item=>item.OnHand-item.Reserved<=item.ReorderThreshold);
        return rows.OrderBy(item=>item.NormalizedSku).Select(item=>new StockRow(item.Id,item.Sku,item.Name,item.Brand.Name,item.Category.Name,item.OnHand,item.Reserved,item.OnHand-item.Reserved,item.ReorderThreshold,item.OnHand-item.Reserved<=item.ReorderThreshold));
    }
    [HttpGet]
    public async Task<ActionResult<StockReport>> Get(CancellationToken cancellationToken,int page=1,int pageSize=20,string? search=null,Guid? brand=null,Guid? category=null,bool low=false)
    {
        if(page is <1 or >1_000_000 || pageSize is <1 or >100) throw new ApiFault(400,"VALIDATION_FAILED","Choose a valid page and size up to 100.");
        var query=Query(search,brand,category,low); var count=await query.CountAsync(cancellationToken);
        return Ok(new StockReport(new(await query.Skip((page-1)*pageSize).Take(pageSize).ToArrayAsync(cancellationToken),count,page,pageSize),DateTimeOffset.UtcNow));
    }
    [HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken,string? search=null,Guid? brand=null,Guid? category=null,bool low=false)
    {
        var rows=await Query(search,brand,category,low).Take(ReportCsv.RowLimit+1).ToArrayAsync(cancellationToken);
        if(rows.Length>ReportCsv.RowLimit) throw new ApiFault(409,"EXPORT_LIMIT","Narrow the filters: exports permit at most 5000 rows.");
        return File(ReportCsv.Write(new[]{new[]{"SKU","Product","Brand","Category","On hand","Reserved","Available","Reorder","Low stock"}}.Concat(rows.Select(row=>new[]{row.Sku,row.Name,row.Brand,row.Category,row.OnHand.ToString(),row.Reserved.ToString(),row.Available.ToString(),row.ReorderThreshold.ToString(),row.LowStock?"Yes":"No"}))),"text/csv; charset=utf-8","czone-stock.csv");
    }
}
