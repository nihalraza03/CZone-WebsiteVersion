using System.Security.Claims;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Orders.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Orders.Api.Controllers;
[ApiController, Route("api/v1/reports/sales"), Authorize(Policy="sales-staff"), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class SalesReportsController(SalesReports reports) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SalesReport>> Get(CancellationToken cancellationToken, DateOnly? from=null, DateOnly? to=null, Guid? creator=null)
        => Ok(await reports.GetAsync(Guid.Parse(User.FindFirstValue("sub")!),User.IsInRole(StaffRoles.Admin),from,to,creator,cancellationToken));
    [HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken, DateOnly? from=null, DateOnly? to=null, Guid? creator=null)
        => File(await reports.ExportAsync(Guid.Parse(User.FindFirstValue("sub")!),User.IsInRole(StaffRoles.Admin),from,to,creator,cancellationToken),"text/csv; charset=utf-8","czone-sales.csv");
}
