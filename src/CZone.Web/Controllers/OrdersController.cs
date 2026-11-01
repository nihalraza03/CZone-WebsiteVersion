using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

[Authorize(Roles = "Admin,Cashier")]
public sealed class OrdersController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(OrderListViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var query = model.PageUrl(model.Page).Replace("/Orders?", "/api/v1/orders?", StringComparison.Ordinal);
        var result = await api.SendAsync<PageResult<OrderStatusDto>>("Orders", HttpMethod.Get, query, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        model.Orders = result.Value; if (!result.Success) ShowError(result);
        return View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var form = new CashPaymentForm { Id = id }; await PopulateAsync(form, cancellationToken); return View(form);
    }
    [HttpPost]
    public async Task<IActionResult> Pay(CashPaymentForm form, CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType || !Request.Form.ContainsKey(nameof(form.Key)) || form.Key == Guid.Empty)
        {
            form.Key = Guid.Empty;
            ModelState.Remove(nameof(form.Key));
            ModelState.AddModelError("", "The payment reference is missing. Check cash entries, then reopen the order before recording another payment.");
        }
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<PaymentDto>("Orders", HttpMethod.Post, $"/api/v1/orders/{form.Id}/payments", new CashPaymentRequest(form.Amount), key: form.Key, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Cash payment recorded. A retry of this key has no additional effect."; return RedirectToAction(nameof(Details), new { id = form.Id }); }
            ShowError(result); form.RetryLocked = result.Status >= 500;
        }
        await PopulateAsync(form, cancellationToken); return View(nameof(Details), form);
    }
    [HttpGet]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.SendAsync<ReceiptDto>("Orders", HttpMethod.Get, $"/api/v1/orders/{id}/receipt", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { ShowError(result); return View((ReceiptDto?)null); }
        return View(result.Value);
    }
    private async Task PopulateAsync(CashPaymentForm form, CancellationToken token)
    {
        var result = await api.SendAsync<OrderHistoryDetailDto>("Orders", HttpMethod.Get, $"/api/v1/orders/{form.Id}/history-detail", cancellationToken: token);
        if (result.Status == 401) { await CheckAccessAsync(401); ModelState.AddModelError("", "Sign in again to view this order."); }
        form.Record = result.Value; if (!result.Success) ShowError(result);
    }
}
