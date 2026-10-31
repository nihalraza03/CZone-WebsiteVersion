using System.Security.Claims;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CZone.Inventory.Api.Controllers;

[ApiController, Route("api/v1/products/{id:guid}/image"), Authorize(Policy = ApiSecurity.Staff)]
public sealed class ProductImagesController(ProductImages images) : ControllerBase
{
    [HttpPost, Authorize(Policy = ApiSecurity.CatalogEditor), EnableRateLimiting("image-uploads")]
    [RequestSizeLimit(ProductImages.UploadLimit + 131072), RequestFormLimits(MultipartBodyLengthLimit = ProductImages.UploadLimit + 131072)]
    public async Task<ActionResult<ProductDto>> Upload(Guid id, [FromForm] IFormFile file, CancellationToken cancellationToken)
        => Ok(await images.UploadAsync(id, file, CatalogService.ParseVersion(Request.Headers.IfMatch), User.FindFirstValue("sub")!, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var editor = User.IsInRole(StaffRoles.Admin) || User.IsInRole(StaffRoles.InventoryManager);
        var stream = await images.OpenAsync(id, editor, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        if (stream is not null) return File(stream, "image/png");
        return Content("<svg xmlns='http://www.w3.org/2000/svg' width='240' height='180' viewBox='0 0 240 180'><rect width='240' height='180' fill='#f1f5fb'/><path d='m90 65 30-15 30 15v45l-30 15-30-15zM90 65l30 15 30-15m-30 15v45' fill='none' stroke='#60789f' stroke-width='3'/></svg>", "image/svg+xml");
    }
}
