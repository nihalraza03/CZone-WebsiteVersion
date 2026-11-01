using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

[Authorize(Roles = "Admin,Cashier")]
public sealed class CheckoutController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var form = new CheckoutForm(); await PopulateAsync(form, cancellationToken); return View(form);
    }
    [HttpGet]
    public async Task<IActionResult> Find(string? search, CancellationToken cancellationToken)
    {
        if (search?.Length > 150) return BadRequest();
        var result = await api.SendAsync<PageResult<ProductDto>>("Inventory", HttpMethod.Get,
            "/api/v1/products?active=true&pageSize=20&search=" + Uri.EscapeDataString(search ?? ""), cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) return StatusCode(result.Status, new { message = result.Error });
        return Ok(result.Value!.Items.Select(item => new { item.Id, item.Sku, item.Name, price = item.UnitPrice.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), item.Available, item.CanOrder }));
    }
    [HttpPost]
    public async Task<IActionResult> Submit(CheckoutForm form, CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType || !Request.Form.ContainsKey(nameof(form.IdempotencyKey)) || form.IdempotencyKey == Guid.Empty)
        {
            form.IdempotencyKey = Guid.Empty;
            ModelState.Remove(nameof(form.IdempotencyKey));
            ModelState.AddModelError("", "The checkout reference is missing. Check order history before starting a new order.");
        }
        if (ModelState.IsValid)
        {
            var request = new CheckoutRequest(form.CustomerName, form.CustomerPhone,
                form.Items.Select(item => new CartLine(item.ProductId, item.Quantity)).ToArray(), form.DiscountAmount, form.InitialPaidAmount, form.ExpectedGrandTotal);
            var result = await api.SendAsync<OrderStatusDto>("Orders", HttpMethod.Post, "/api/v1/orders", request, key: form.IdempotencyKey, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Value is not null) return RedirectToAction(nameof(Status), new { id = result.Value.Id });
            ShowError(result);
            if (result.Status >= 500) return View("Retry", form);
        }
        // Keep the same request key after an uncertain response; never instruct a duplicate checkout.
        await PopulateAsync(form, cancellationToken);
        return View(nameof(Index), form);
    }
    [HttpGet]
    public async Task<IActionResult> Status(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.SendAsync<OrderStatusDto>("Orders", HttpMethod.Get, $"/api/v1/orders/{id}/status", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { ShowError(result); return View((OrderStatusDto?)null); }
        return View(result.Value);
    }
    [HttpGet]
    public async Task<IActionResult> Poll(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.SendAsync<OrderStatusDto>("Orders", HttpMethod.Get, $"/api/v1/orders/{id}/status", cancellationToken: cancellationToken);
        if (!result.Success) return StatusCode(result.Status, new { message = result.Error });
        return Ok(result.Value);
    }
    [HttpPost]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.SendAsync<OrderStatusDto>("Orders", HttpMethod.Post, $"/api/v1/orders/{id}/cancel", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        TempData[result.Success ? "Success" : "Error"] = result.Success ? "Cancellation recorded. Any reserved stock will be released automatically." : result.Error;
        return RedirectToAction(nameof(Status), new { id });
    }
    private async Task PopulateAsync(CheckoutForm form, CancellationToken cancellationToken)
    {
        var products = await api.SendAsync<PageResult<ProductDto>>("Inventory", HttpMethod.Get, "/api/v1/products?active=true&pageSize=20", cancellationToken: cancellationToken);
        form.Products = products.Value?.Items ?? [];
        if (!products.Success) ShowError(products);
        // Retry lines may not be in the first page. Retrieve their current display prices for review.
        foreach (var line in form.Items.Take(100))
        {
            if (form.Products.Any(item => item.Id == line.ProductId)) continue;
            var product = await api.SendAsync<ProductDto>("Inventory", HttpMethod.Get, "/api/v1/products/" + line.ProductId, cancellationToken: cancellationToken);
            if (product.Value is not null) form.Products = form.Products.Append(product.Value).ToArray();
        }
    }
}
