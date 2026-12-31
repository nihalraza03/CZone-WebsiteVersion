using CZone.Contracts;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

[Authorize(Roles = StaffRoles.Admin)]
public sealed class SystemHealthController(MonitoringClient monitoring) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await monitoring.GetAsync(cancellationToken));

    // The page script requests this section every ten seconds.
    [HttpGet]
    public async Task<IActionResult> Latest(CancellationToken cancellationToken) => PartialView("_Latest", await monitoring.GetAsync(cancellationToken));
}
