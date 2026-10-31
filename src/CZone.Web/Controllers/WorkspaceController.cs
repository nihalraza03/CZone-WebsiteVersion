using CZone.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

public abstract class WorkspaceController : Controller
{
    protected async Task<IActionResult?> CheckAccessAsync(int status)
    {
        if (status == 401) { await HttpContext.SignOutAsync(); return Challenge(); }
        return status == 403 ? Forbid() : null;
    }
    protected void ShowError<T>(ApiResponse<T> response)
        => ModelState.AddModelError("", response.Error + (response.TraceId is not null ? $" Reference: {response.TraceId}" : ""));
}
