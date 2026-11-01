using System.Security.Claims;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Inventory.Api.Controllers;

[ApiController, Route("api/v1/products"), Authorize(Policy = ApiSecurity.Staff)]
public sealed class ProductsController(CatalogService catalog) : ControllerBase
{
    private bool Editor => User.IsInRole(StaffRoles.Admin) || User.IsInRole(StaffRoles.InventoryManager);
    [HttpGet]
    public async Task<ActionResult<PageResult<ProductDto>>> List(CancellationToken cancellationToken, int page = 1, int pageSize = 20,
        string? search = null, Guid? brand = null, Guid? category = null, bool? active = true, string sort = "name", bool descending = false)
    {
        // Preserve the documented empty status for all products instead of the optional parameter default.
        if (Request.Query.ContainsKey("active") && Request.Query["active"].ToString().Length == 0) active = null;
        return Ok(await catalog.ListAsync(Editor, page, pageSize, search, brand, category, active, sort, descending, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var item = await catalog.GetAsync(id, Editor, cancellationToken);
        Response.Headers.ETag = '"' + item.Version + '"';
        return Ok(item);
    }

    [HttpPost, Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest input, CancellationToken cancellationToken)
    {
        var item = await catalog.CreateAsync(input, User.FindFirstValue("sub")!, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<ProductDto>> Update(Guid id, UpdateProductRequest input, CancellationToken cancellationToken)
    {
        var version = CatalogService.ParseVersion(Request.Headers.IfMatch);
        var item = await catalog.UpdateAsync(id, input, version, User.FindFirstValue("sub")!, cancellationToken);
        Response.Headers.ETag = '"' + item.Version + '"';
        return Ok(item);
    }

    [HttpPost("{id:guid}/stock-adjustments"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<StockAdjustmentDto>> Adjust(Guid id, AdjustStockRequest input, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(Request.Headers["Idempotency-Key"], out var key) || key == Guid.Empty)
            throw new ApiFault(400, "VALIDATION_FAILED", "A UUID Idempotency-Key header is required.");
        return Ok(await catalog.AdjustAsync(id, input, key, User.FindFirstValue("sub")!, cancellationToken));
    }
}

[ApiController, Route("api/v1"), Authorize(Policy = ApiSecurity.Staff)]
public sealed class LookupsController(CatalogService catalog) : ControllerBase
{
    private bool Editor => User.IsInRole(StaffRoles.Admin) || User.IsInRole(StaffRoles.InventoryManager);
    [HttpGet("brands")]
    public async Task<ActionResult<IReadOnlyList<LookupDto>>> Brands(CancellationToken cancellationToken) => Ok(await catalog.BrandsAsync(Editor, cancellationToken));
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<LookupDto>>> Categories(CancellationToken cancellationToken) => Ok(await catalog.CategoriesAsync(Editor, cancellationToken));
    [HttpPost("brands"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<LookupDto>> CreateBrand(LookupInput input, CancellationToken cancellationToken)
        => StatusCode(201, await catalog.SaveBrandAsync(null, input, null, User.FindFirstValue("sub")!, cancellationToken));
    [HttpPost("categories"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<LookupDto>> CreateCategory(LookupInput input, CancellationToken cancellationToken)
        => StatusCode(201, await catalog.SaveCategoryAsync(null, input, null, User.FindFirstValue("sub")!, cancellationToken));
    [HttpPut("brands/{id:guid}"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<LookupDto>> UpdateBrand(Guid id, LookupInput input, CancellationToken cancellationToken)
        => Ok(await catalog.SaveBrandAsync(id, input, CatalogService.ParseVersion(Request.Headers.IfMatch), User.FindFirstValue("sub")!, cancellationToken));
    [HttpPut("categories/{id:guid}"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<LookupDto>> UpdateCategory(Guid id, LookupInput input, CancellationToken cancellationToken)
        => Ok(await catalog.SaveCategoryAsync(id, input, CatalogService.ParseVersion(Request.Headers.IfMatch), User.FindFirstValue("sub")!, cancellationToken));

    [HttpDelete("brands/{id:guid}"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    [ProducesResponseType(204), ProducesResponseType(404)]
    public async Task<IActionResult> DeleteBrand(Guid id, CancellationToken cancellationToken)
    {
        await catalog.DeleteBrandAsync(id, CatalogService.ParseVersion(Request.Headers.IfMatch), User.FindFirstValue("sub")!, cancellationToken);
        return NoContent();
    }
    [HttpDelete("categories/{id:guid}"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    [ProducesResponseType(204), ProducesResponseType(404)]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken cancellationToken)
    {
        await catalog.DeleteCategoryAsync(id, CatalogService.ParseVersion(Request.Headers.IfMatch), User.FindFirstValue("sub")!, cancellationToken);
        return NoContent();
    }

    [HttpGet("reports/stock/summary"), Authorize(Policy = ApiSecurity.CatalogEditor)]
    public async Task<ActionResult<StockSummary>> Summary(CancellationToken cancellationToken) => Ok(await catalog.SummaryAsync(cancellationToken));
}
