using System.Security.Claims;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Identity.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CZone.Identity.Api.Controllers;

[ApiController, Route("api/v1/auth")]
public sealed class AccountsController(AccountService accounts) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request) => Ok(await accounts.LoginAsync(request));

    [HttpPost("service-token"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<ActionResult<AccessTokenResponse>> MachineLogin(ServiceTokenRequest request, CancellationToken cancellationToken)
        => Ok(await accounts.MachineLoginAsync(request, cancellationToken));

    [HttpGet("me"), Authorize(Policy = ApiSecurity.Staff)]
    public async Task<ActionResult<StaffProfile>> Me() => Ok(await accounts.MeAsync(Guid.Parse(User.FindFirstValue("sub")!)));

    [HttpPost("change-password"), Authorize(Policy = ApiSecurity.Staff)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        await accounts.ChangePasswordAsync(Guid.Parse(User.FindFirstValue("sub")!), request);
        return NoContent();
    }

    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request)
    {
        await accounts.ForgotPasswordAsync(request);
        return Accepted(new { message = "If the account is eligible, a reset message will be delivered." });
    }

    [HttpPost("reset-password"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        await accounts.ResetPasswordAsync(request);
        return NoContent();
    }
}

[ApiController, Route("api/v1/users"), Authorize(Policy = ApiSecurity.Admin)]
public sealed class UsersController(AccountService accounts) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StaffProfile>> Get(Guid id) => Ok(await accounts.MeAsync(id));
    [HttpGet]
    public async Task<ActionResult<PageResult<StaffProfile>>> List(CancellationToken cancellationToken, int page = 1, int pageSize = 20)
        => Ok(await accounts.ListAsync(page, pageSize, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<StaffProfile>> Create(CreateStaffRequest request)
        => StatusCode(201, await accounts.CreateAsync(request, User.FindFirstValue("sub")!));

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<StaffProfile>> Update(Guid id, UpdateStaffRequest request)
        => Ok(await accounts.UpdateAsync(id, request, User.FindFirstValue("sub")!));
}
