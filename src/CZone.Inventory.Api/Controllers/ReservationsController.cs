using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Inventory.Api.Controllers;

[ApiController, Route("api/v1/internal/reservations/{orderId:guid}"), Authorize(Policy = ApiSecurity.Reservations)]
public sealed class ReservationsController(ReservationService reservations) : ControllerBase
{
    [HttpPut]
    public async Task<ActionResult<ReservationDto>> Reserve(Guid orderId, ReserveRequest request, CancellationToken cancellationToken)
        => Ok(await reservations.ReserveAsync(orderId, request, cancellationToken));
    [HttpGet]
    public async Task<ActionResult<ReservationDto>> Get(Guid orderId, CancellationToken cancellationToken)
        => Ok(await reservations.TransitionAsync(orderId, "inspect", cancellationToken));
    [HttpPut("commit")]
    public async Task<ActionResult<ReservationDto>> Commit(Guid orderId, CancellationToken cancellationToken)
        => Ok(await reservations.TransitionAsync(orderId, "commit", cancellationToken));
    [HttpPut("release")]
    public async Task<ActionResult<ReservationDto>> Release(Guid orderId, CancellationToken cancellationToken)
        => Ok(await reservations.TransitionAsync(orderId, "release", cancellationToken));
}
