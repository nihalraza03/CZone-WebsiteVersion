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
    public async Task<IActionResult> Index(CancellationToken cancellationToken, string kind = "brands", Guid? id = null,
        string? search = null, string status = "all")
    {
        if (kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(search, status)) return BadRequest();
        var result = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) ShowError(result);
        var item = result.Value?.FirstOrDefault(item => item.Id == id);
        if (id.HasValue && result.Success && item is null) TempData["Error"] = "This entry no longer exists. The catalog has been reloaded.";
        return View(new LookupForm { Kind = kind, Search = search, Status = status, TotalCount = result.Value?.Length ?? 0,
            Id = item?.Id, Name = item?.Name ?? "", Version = item?.Version ?? "", IsActive = item?.IsActive ?? true,
            Items = Filter(result.Value, search, status) });
    }
    [HttpGet]
    public async Task<IActionResult> Delete(string kind, Guid id, CancellationToken cancellationToken, string? search = null, string status = "all")
    {
        if (kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(search, status)) return BadRequest();
        var result = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { TempData["Error"] = result.Error; return RedirectToAction(nameof(Index), new { kind, search, status }); }
        var item = result.Value?.FirstOrDefault(item => item.Id == id);
        if (item is null) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind, search, status }); }
        return View(new DeleteLookupForm { Kind = kind, Id = id, Name = item.Name, Version = item.Version, Search = search, Status = status });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteLookupForm form, CancellationToken cancellationToken)
    {
        if (form.Kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(form.Search, form.Status)) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<object>("Inventory", HttpMethod.Delete, $"/api/v1/{form.Kind}/{form.Id}",
                version: form.Version, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Catalog entry deleted."; return RedirectToAction(nameof(Index), new { kind = form.Kind, form.Search, form.Status }); }
            if (result.Status == 404) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind = form.Kind, form.Search, form.Status }); }
            ShowError(result);
        }
        var items = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + form.Kind, cancellationToken: cancellationToken);
        var readAccess = await CheckAccessAsync(items.Status); if (readAccess is not null) return readAccess;
        form.Name = items.Value?.FirstOrDefault(item => item.Id == form.Id)?.Name;
        // Keep the submitted version on errors: a conflict requires a deliberate reload/review.
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Status(string kind, Guid id, bool isActive, CancellationToken cancellationToken,
        string? search = null, string status = "all")
    {
        if (kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(search, status)) return BadRequest();
        var result = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { TempData["Error"] = result.Error; return RedirectToAction(nameof(Index), new { kind, search, status }); }
        var item = result.Value?.FirstOrDefault(item => item.Id == id);
        if (item is null) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind, search, status }); }
        return View(new LookupStatusForm { Kind = kind, Id = id, Name = item.Name, Version = item.Version,
            IsActive = isActive, Search = search, Status = status });
    }

    [HttpPost]
    public async Task<IActionResult> Status(LookupStatusForm form, CancellationToken cancellationToken)
    {
        if (form.Kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(form.Search, form.Status)) return BadRequest();
        var items = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + form.Kind, cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(items.Status); if (access is not null) return access;
        if (!items.Success) { ShowError(items); return View(form); }
        var item = items.Value?.FirstOrDefault(item => item.Id == form.Id);
        if (item is null) { TempData["Error"] = "This entry no longer exists. The catalog has been reloaded."; return RedirectToAction(nameof(Index), new { kind = form.Kind, form.Search, form.Status }); }
        form.Name = item.Name;
        if (ModelState.IsValid)
        {
            // Reuse the version-checked API update. Never take a replacement name/version from the POST.
            var result = await api.SendAsync<LookupDto>("Inventory", HttpMethod.Put, $"/api/v1/{form.Kind}/{form.Id}",
                new LookupInput(item.Name, form.IsActive!.Value), version: form.Version, cancellationToken: cancellationToken);
            access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success)
            {
                TempData["Success"] = form.IsActive.Value ? "Catalog entry reactivated." : "Catalog entry deactivated. Products using it cannot be ordered until it is active again.";
                return RedirectToAction(nameof(Index), new { kind = form.Kind, form.Search, form.Status });
            }
            ShowError(result);
        }
        return View(form);
    }

    [HttpPost]
    public async Task<IActionResult> Save(LookupForm form, CancellationToken cancellationToken)
    {
        if (form.Kind is not ("brands" or "categories")) return NotFound();
        if (!ValidFilter(form.Search, form.Status)) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await api.SendAsync<LookupDto>("Inventory", form.Id.HasValue ? HttpMethod.Put : HttpMethod.Post,
                "/api/v1/" + form.Kind + (form.Id.HasValue ? "/" + form.Id : ""), new LookupInput(form.Name, form.IsActive),
                version: form.Id.HasValue ? form.Version : null, cancellationToken: cancellationToken);
            var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
            if (result.Success) { TempData["Success"] = "Catalog entry saved."; return RedirectToAction(nameof(Index), new { kind = form.Kind, form.Search, form.Status }); }
            ShowError(result);
        }
        var items = await api.SendAsync<LookupDto[]>("Inventory", HttpMethod.Get, "/api/v1/" + form.Kind, cancellationToken: cancellationToken);
        var readAccess = await CheckAccessAsync(items.Status); if (readAccess is not null) return readAccess;
        form.TotalCount = items.Value?.Length ?? 0;
        form.Items = Filter(items.Value, form.Search, form.Status);
        return View("Index", form);
    }

    private static bool ValidFilter(string? search, string status) => search?.Length is not > 150 && status is "all" or "active" or "inactive";
    private static IReadOnlyList<LookupDto>? Filter(LookupDto[]? items, string? search, string status)
        => items?.Where(item => (string.IsNullOrWhiteSpace(search) || item.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)) &&
            (status == "all" || item.IsActive == (status == "active"))).ToArray();
}
