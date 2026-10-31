using System.Security.Claims;
using CZone.Contracts;
using CZone.Web.Models;
using CZone.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CZone.Web.Controllers;

public sealed class AccountController(CZoneApiClient api) : WorkspaceController
{
    [AllowAnonymous, HttpGet]
    public IActionResult SignIn(string? returnUrl) => View(new SignInForm { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> SignIn(SignInForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);
        var result = await api.SendAsync<AccessTokenResponse>("Identity", HttpMethod.Post, "/api/v1/auth/login",
            new LoginRequest(form.Username, form.Password), authenticated: false, cancellationToken: cancellationToken);
        if (!result.Success || result.Value?.User is null)
        {
            ShowError(result); ModelState.Remove(nameof(form.Password)); form.Password = "";
            return View(form);
        }
        var token = result.Value;
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, token.User.Id.ToString()), new(ClaimTypes.Name, token.User.Username) };
        claims.AddRange(token.User.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var properties = new AuthenticationProperties { ExpiresUtc = token.ExpiresAtUtc, AllowRefresh = false, IsPersistent = false };
        properties.StoreTokens([new AuthenticationToken { Name = "access_token", Value = token.AccessToken }]);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
        return LocalRedirect(Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl! : Url.Action("Index", "Home")!);
    }

    [HttpPost]
    public async Task<IActionResult> SignOutUser() { await HttpContext.SignOutAsync(); return RedirectToAction(nameof(SignIn)); }
    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();
    [AllowAnonymous, HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordForm());
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);
        var result = await api.SendAsync<object>("Identity", HttpMethod.Post, "/api/v1/auth/forgot-password", new ForgotPasswordRequest(form.Email), false, cancellationToken: cancellationToken);
        if (!result.Success) ShowError(result); else form.Submitted = true;
        return View(form);
    }
    [AllowAnonymous, HttpGet]
    public IActionResult ResetPassword(Guid userId, string? token) => View(new ResetPasswordForm { UserId = userId, Token = token ?? "" });
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);
        var result = await api.SendAsync<object>("Identity", HttpMethod.Post, "/api/v1/auth/reset-password", new ResetPasswordRequest(form.UserId, form.Token, form.NewPassword), false, cancellationToken: cancellationToken);
        if (!result.Success) ShowError(result); else form.Completed = true;
        ModelState.Remove(nameof(form.NewPassword)); form.NewPassword = "";
        return View(form);
    }
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordForm());
    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);
        var result = await api.SendAsync<object>("Identity", HttpMethod.Post, "/api/v1/auth/change-password", new ChangePasswordRequest(form.CurrentPassword, form.NewPassword), cancellationToken: cancellationToken);
        var access = await CheckAccessAsync(result.Status); if (access is not null) return access;
        if (!result.Success) { ShowError(result); ModelState.Remove(nameof(form.CurrentPassword)); ModelState.Remove(nameof(form.NewPassword)); return View(new ChangePasswordForm()); }
        await HttpContext.SignOutAsync();
        TempData["Success"] = "Password changed. Sign in with your new password.";
        return RedirectToAction(nameof(SignIn));
    }
}
