using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

public sealed class ProductsController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken, int page = 1, string? search = null,
        Guid? brand = null, Guid? category = null, string sort = "name", bool descending = false, bool? active = true)
    {
        // MVC applies an optional parameter's default to empty input; an explicit empty status means all products.
        if (Request.Query.ContainsKey("active") && Request.Query["active"].ToString().Length == 0) active = null;
        var query = QueryString.Create(new Dictionary<string, string?>
        {
            ["page"] = page.ToString(), ["search"] = search, ["brand"] = brand?.ToString(), ["category"] = category?.ToString(),
            ["sort"] = sort, ["descending"] = descending.ToString(), ["active"] = active?.ToString() ?? ""
        });
        var result = await api.SendAsync<PageResult<ProductDto>>("Inventory", HttpMethod.Get, "/api/v1/products" + query, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) ShowError(result);
        var model = new ProductListViewModel { Products = result.Value, Search = search, Brand = brand, Category = category, Sort = sort, Descending = descending, Active = active,
            ReturnUrl = "/Products" + query };
        var brands = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/brands", cancellationToken: cancellationToken);
        var categories = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/categories", cancellationToken: cancellationToken);
        model.Brands = brands.Value ?? []; model.Categories = categories.Value ?? [];
        if (result.Value is { } products)
        {
            var pages = Math.Max(1, (products.TotalCount + products.PageSize - 1) / products.PageSize);
            model.Pagination = new PaginationViewModel(products.Page, pages,
                products.Page > 1 ? Url.Action(nameof(Index), new { page = products.Page - 1, search, brand, category, sort, descending, active }) : null,
                products.Page < pages ? Url.Action(nameof(Index), new { page = products.Page + 1, search, brand, category, sort, descending, active }) : null);
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken, string? returnUrl = null)
    {
        var result = await api.SendAsync<ProductDto>("Inventory", HttpMethod.Get, $"/api/v1/products/{id}", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (result.Status == 404) return NotFound();
        if (!result.Success) ShowError(result);
        return View(new ProductDetailsViewModel { Product = result.Value, ReturnUrl = InventoryReturnUrl(returnUrl) });
    }

    [Authorize(Roles = StaffRoles.CatalogEditors), HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken, string? returnUrl = null)
    {
        var model = new ProductForm { ReturnUrl = InventoryReturnUrl(returnUrl) }; await PopulateAsync(model, cancellationToken); return View("Edit", model);
    }
    [Authorize(Roles = StaffRoles.CatalogEditors), HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken, string? returnUrl = null)
    {
        var result = await api.SendAsync<ProductDto>("Inventory", HttpMethod.Get, $"/api/v1/products/{id}", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success || result.Value is null) { if (result.Status == 404) return NotFound(); ShowError(result); return View("Details", new ProductDetailsViewModel { ReturnUrl = InventoryReturnUrl(returnUrl) }); }
        var item = result.Value;
        var model = new ProductForm { Id = id, Version = item.Version, Sku = item.Sku, Name = item.Name, Description = item.Description, BrandId = item.BrandId, CategoryId = item.CategoryId, UnitPrice = item.UnitPrice, InitialStock = item.OnHand, ReorderThreshold = item.ReorderThreshold, IsActive = item.IsActive,
            ReturnUrl = InventoryReturnUrl(returnUrl) };
        await PopulateAsync(model, cancellationToken); return View(model);
    }
    [Authorize(Roles = StaffRoles.CatalogEditors), HttpPost]
    public async Task<IActionResult> Save(ProductForm model, CancellationToken cancellationToken)
    {
        model.ReturnUrl = InventoryReturnUrl(model.ReturnUrl);
        if (ModelState.IsValid)
        {
            object body = model.Id.HasValue
                ? new UpdateProductRequest(model.Name, model.Description, model.BrandId, model.CategoryId, model.UnitPrice, model.ReorderThreshold, model.IsActive)
                : new CreateProductRequest(model.Sku, model.Name, model.Description, model.BrandId, model.CategoryId, model.UnitPrice, model.InitialStock, model.ReorderThreshold, model.IsActive);
            var result = await api.SendAsync<ProductDto>("Inventory", model.Id.HasValue ? HttpMethod.Put : HttpMethod.Post,
                model.Id.HasValue ? $"/api/v1/products/{model.Id}" : "/api/v1/products", body, version: model.Id.HasValue ? model.Version : null, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Product saved."; return RedirectToAction(nameof(Details), new { id = result.Value!.Id, model.ReturnUrl }); }
            ShowError(result);
        }
        await PopulateAsync(model, cancellationToken); return View("Edit", model);
    }

    [Authorize(Roles = StaffRoles.CatalogEditors), HttpGet]
    public async Task<IActionResult> Adjust(Guid id, CancellationToken cancellationToken, string? returnUrl = null)
    {
        var result = await api.SendAsync<ProductDto>("Inventory", HttpMethod.Get, $"/api/v1/products/{id}", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { ShowError(result); return View("Details", new ProductDetailsViewModel { ReturnUrl = InventoryReturnUrl(returnUrl) }); }
        return View(new StockAdjustmentForm { ProductId = id, ProductName = result.Value!.Name, ReturnUrl = InventoryReturnUrl(returnUrl) });
    }
    [Authorize(Roles = StaffRoles.CatalogEditors), HttpPost]
    public async Task<IActionResult> Adjust(StockAdjustmentForm form, CancellationToken cancellationToken)
    {
        form.ReturnUrl = InventoryReturnUrl(form.ReturnUrl);
        if (form.Delta == 0) ModelState.AddModelError(nameof(form.Delta), "Enter a nonzero signed change.");
        if (form.Key == Guid.Empty) ModelState.AddModelError("", "The request key is missing. Reload this form.");
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<StockAdjustmentDto>("Inventory", HttpMethod.Post, $"/api/v1/products/{form.ProductId}/stock-adjustments",
                new AdjustStockRequest(form.Delta, form.Reason), key: form.Key, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Stock adjustment recorded."; return RedirectToAction(nameof(Details), new { id = form.ProductId, form.ReturnUrl }); }
            ShowError(result);
        }
        return View(form);
    }

    [Authorize(Roles = StaffRoles.CatalogEditors), HttpPost, RequestSizeLimit(5 * 1024 * 1024 + 131072)]
    public async Task<IActionResult> Upload(Guid id, string version, IFormFile? file, CancellationToken cancellationToken, string? returnUrl = null)
    {
        if (file is null || file.Length == 0) TempData["Error"] = "Choose an image to upload.";
        else
        {
            await using var stream = file.OpenReadStream();
            using var multipart = new MultipartFormDataContent();
            multipart.Add(new StreamContent(stream), "file", "upload.bin");
            var result = await api.SendAsync<ProductDto>("Inventory", HttpMethod.Post, $"/api/v1/products/{id}/image", multipart, version: version, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) TempData["Success"] = "Product image updated."; else TempData["Error"] = result.Error;
        }
        return RedirectToAction(nameof(Details), new { id, returnUrl = InventoryReturnUrl(returnUrl) });
    }
    [HttpGet]
    public async Task<IActionResult> Image(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.ImageAsync(id, cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (result.Value is null) return StatusCode(result.Status);
        Response.Headers.CacheControl = "private, no-store";
        return File(result.Value, result.Status == 200 ? "image/png" : "image/svg+xml");
    }

    // Only the inventory list can be a return destination. Never trust a posted arbitrary URL.
    private string InventoryReturnUrl(string? value)
    {
        var safe = value is { Length: <= 2048 } && Url.IsLocalUrl(value) && value.Split('?', 2)[0] is "/Products" or "/Products/Index"
            ? value : "/Products";
        // Razor prefers attempted input over the model; discard a rejected navigation value as well.
        if (value != safe) ModelState.Remove("ReturnUrl");
        return safe;
    }

    private async Task PopulateAsync(ProductForm model, CancellationToken cancellationToken)
    {
        var brands = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/brands", cancellationToken: cancellationToken);
        var categories = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/categories", cancellationToken: cancellationToken);
        model.Brands = brands.Value ?? []; model.Categories = categories.Value ?? [];
        if (!brands.Success) ShowError(brands);
        if (!categories.Success) ShowError(categories);
    }
}
