using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

[Authorize(Roles = StaffRoles.Admin)]
public sealed class StaffController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken, int page = 1)
    {
        var result = await api.SendAsync<PageResult<StaffProfile>>("Identity", HttpMethod.Get, $"/api/v1/users?page={page}", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) ShowError(result);
        PaginationViewModel? pagination = null;
        if (result.Value is { } staff)
        {
            var pages = Math.Max(1, (staff.TotalCount + staff.PageSize - 1) / staff.PageSize);
            pagination = new PaginationViewModel(staff.Page, pages, staff.Page > 1 ? Url.Action(nameof(Index), new { page = staff.Page - 1 }) : null,
                staff.Page < pages ? Url.Action(nameof(Index), new { page = staff.Page + 1 }) : null);
        }
        return View(new StaffListViewModel(result.Value, pagination));
    }
    [HttpGet]
    public IActionResult Create() => View("Edit", new StaffForm());
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var result = await api.SendAsync<StaffProfile>("Identity", HttpMethod.Get, $"/api/v1/users/{id}", cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success || result.Value is null) { TempData["Error"] = result.Error; return RedirectToAction(nameof(Index)); }
        var user = result.Value;
        return View(new StaffForm { Id = user.Id, Username = user.Username, Email = user.Email, IsActive = user.IsActive, Roles = user.Roles.ToArray() });
    }
    [HttpPost]
    public async Task<IActionResult> Save(StaffForm form, CancellationToken cancellationToken)
    {
        if (!form.Id.HasValue && string.IsNullOrWhiteSpace(form.Password)) ModelState.AddModelError(nameof(form.Password), "An initial password is required.");
        if (ModelState.IsValid)
        {
            object input = form.Id.HasValue ? new UpdateStaffRequest(form.IsActive, form.Roles)
                : new CreateStaffRequest(form.Username, form.Email, form.Password!, form.Roles);
            var result = await api.SendAsync<StaffProfile>("Identity", form.Id.HasValue ? HttpMethod.Patch : HttpMethod.Post,
                form.Id.HasValue ? $"/api/v1/users/{form.Id}" : "/api/v1/users", input, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Staff account saved."; return RedirectToAction(nameof(Index)); }
            ShowError(result);
        }
        ModelState.Remove(nameof(form.Password)); form.Password = null;
        return View("Edit", form);
    }
}
