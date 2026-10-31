using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace CZone.Web.Controllers;
[Authorize(Roles="Admin")]
public sealed class AuditController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(AuditViewModel model,CancellationToken cancellationToken)
    {
        if(model.Service is not ("Identity" or "Inventory" or "Orders")) return BadRequest("Choose a known CZone service.");
        if(ModelState.IsValid) {
            var result=await api.SendAsync<PageResult<AuditRow>>(model.Service,HttpMethod.Get,model.Query("/api/v1/audit"),cancellationToken:cancellationToken);
            var access=await CheckAccessAsync(result.Status); if(access is not null) return access;
            model.Events=result.Value; if(!result.Success) ShowError(result);
        }
        return View(model);
    }
}
