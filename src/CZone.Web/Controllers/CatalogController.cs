using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

[Authorize(Roles = StaffRoles.CatalogEditors)]
public sealed class CatalogController(CZoneApiClient api) : WorkspaceController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken, string kind = "brands", Guid? id = null)
    {
        if (kind is not ("brands" or "categories")) return NotFound();
        var result = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) ShowError(result);
        var item = result.Value?.FirstOrDefault(item => item.Id == id);
        return View(new LookupForm { Kind = kind, Id = item?.Id, Name = item?.Name ?? "", Version = item?.Version ?? "", IsActive = item?.IsActive ?? true, Items = result.Value });
    }
    [HttpGet]
    public async Task<IActionResult> Delete(string kind, Guid id, CancellationToken cancellationToken)
    {
        if (kind is not ("brands" or "categories")) return NotFound();
        var result = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { TempData["Error"] = result.Error; return RedirectToAction(nameof(Index), new { kind }); }
        var item = result.Value?.FirstOrDefault(item => item.Id == id);
        if (item is null) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind }); }
        return View(new DeleteLookupForm { Kind = kind, Id = id, Name = item.Name, Version = item.Version });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteLookupForm form, CancellationToken cancellationToken)
    {
        if (form.Kind is not ("brands" or "categories")) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<object>("Inventory", HttpMethod.Delete, $"/api/v1/{form.Kind}/{form.Id}",
                version: form.Version, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Catalog entry deleted."; return RedirectToAction(nameof(Index), new { kind = form.Kind }); }
            if (result.Status == 404) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind = form.Kind }); }
            ShowError(result);
        }
        var items = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + form.Kind, cancellationToken: cancellationToken);
        var readAccess = await CheckAccessAsync(items.Status); if (readAccess is not null) return readAccess;
        form.Name = items.Value?.FirstOrDefault(item => item.Id == form.Id)?.Name;
        // Keep the submitted version on errors: a conflict requires a deliberate reload/review.
        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Save(LookupForm form, CancellationToken cancellationToken)
    {
        if (form.Kind is not ("brands" or "categories")) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<LookupDto>("Inventory", form.Id.HasValue ? HttpMethod.Put : HttpMethod.Post,
                "/api/v1/" + form.Kind + (form.Id.HasValue ? "/" + form.Id : ""), new LookupInput(form.Name, form.IsActive),
                version: form.Id.HasValue ? form.Version : null, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Catalog entry saved."; return RedirectToAction(nameof(Index), new { kind = form.Kind }); }
            ShowError(result);
        }
        var items = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + form.Kind, cancellationToken: cancellationToken);
        form.Items = items.Value;
        return View("Index", form);
    }
}
