using System.Security.Claims;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Orders.Api.Controllers;

[ApiController, Route("api/v1/orders"), Authorize(Policy = "sales-staff")]
public sealed class OrdersController(CheckoutService checkout, IServiceScopeFactory scopes) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue("sub")!);
    private bool Admin => User.IsInRole(StaffRoles.Admin);
    [HttpPost, ProducesResponseType<OrderStatusDto>(201), ProducesResponseType<OrderStatusDto>(202), ProducesResponseType<OrderStatusDto>(200)]
    public async Task<ActionResult<OrderStatusDto>> Create(CheckoutRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(Request.Headers["Idempotency-Key"], out var key)) throw new ApiFault(400, "VALIDATION_FAILED", "A UUID Idempotency-Key is required.");
        var accepted = await checkout.AcceptAsync(request, Actor, key, cancellationToken);
        using (var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            budget.CancelAfter(TimeSpan.FromMilliseconds(800));
            using var scope = scopes.CreateScope();
            try { await scope.ServiceProvider.GetRequiredService<OrderWorkflow>().AdvanceAsync(accepted.Id, budget.Token); }
            catch (OperationCanceledException) when (budget.IsCancellationRequested) { }
            // A transient failure after durable acceptance returns the stable resource, never a new checkout instruction.
            catch (Exception) { }
        }
        var status = await checkout.StatusAsync(accepted.Id, Actor, Admin, cancellationToken);
        Response.Headers.Location = status.StatusUrl;
        if (status.State is "Pending" or "Confirming") return StatusCode(202, status);
        if (accepted.Created && status.State == "Failed") return new ObjectResult(new ProblemDetails
        {
            Status = 409, Title = "Checkout could not be confirmed. Review the order before submitting a fresh request.",
            Extensions = { ["code"] = status.FailureCode, ["order"] = status, ["traceId"] = System.Diagnostics.Activity.Current?.TraceId.ToString() }
        }) { StatusCode = 409, ContentTypes = { "application/problem+json" } };
        return StatusCode(accepted.Created && status.State == "Confirmed" ? 201 : 200, status);
    }
    [HttpGet("{id:guid}/status")]
    public async Task<ActionResult<OrderStatusDto>> Status(Guid id, CancellationToken cancellationToken) => Ok(await checkout.StatusAsync(id, Actor, Admin, cancellationToken));
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDetailDto>> Detail(Guid id, CancellationToken cancellationToken) => Ok(await checkout.DetailAsync(id, Actor, Admin, cancellationToken));
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<OrderStatusDto>> Cancel(Guid id, CancellationToken cancellationToken) => Ok(await checkout.CancelAsync(id, Actor, Admin, cancellationToken));
}
