using System.Data;
using System.Diagnostics;
using System.Text;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Identity.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace CZone.Identity.Api.Services;

public sealed class AccountService(IdentityDbContext database, UserManager<StaffUser> users,
    TokenIssuer tokens, DevelopmentResetMail mail, IConfiguration configuration, ILogger<AccountService> logger)
{
    private static readonly StaffUser DummyUser = new();
    private static readonly PasswordHasher<StaffUser> DummyHasher = new();
    private static readonly string DummyHash = DummyHasher.HashPassword(DummyUser, Guid.NewGuid().ToString());
    private const string LoginError = "Sign-in failed. Check your credentials or try again later.";

    public async Task<AccessTokenResponse> LoginAsync(LoginRequest input)
    {
        var user = await users.FindByNameAsync(input.Username.Trim());
        if (user is null)
        {
            _ = DummyHasher.VerifyHashedPassword(DummyUser, DummyHash, input.Password);
            throw new ApiFault(401, "INVALID_CREDENTIALS", LoginError);
        }
        if (!user.IsActive || await users.IsLockedOutAsync(user))
            throw new ApiFault(401, "INVALID_CREDENTIALS", LoginError);
        if (!await users.CheckPasswordAsync(user, input.Password))
        {
            Require(await users.AccessFailedAsync(user));
            throw new ApiFault(401, "INVALID_CREDENTIALS", LoginError);
        }
        Require(await users.ResetAccessFailedCountAsync(user));
        var profile = await ProfileAsync(user);
        if (profile.Roles.Count == 0) throw new ApiFault(401, "INVALID_CREDENTIALS", LoginError);
        return tokens.Issue(profile);
    }

    public async Task<AccessTokenResponse> MachineLoginAsync(ServiceTokenRequest input, CancellationToken cancellationToken)
    {
        var client = await database.ServiceClients.SingleOrDefaultAsync(item => item.ClientId == input.ClientId, cancellationToken);
        if (client is null || !client.IsActive || client.ClientId != "czone-orders" || client.Scope != "inventory.reservations" ||
            new PasswordHasher<ServiceClient>().VerifyHashedPassword(client, client.CredentialHash, input.ClientSecret) == PasswordVerificationResult.Failed)
            throw new ApiFault(401, "INVALID_CREDENTIALS", LoginError);
        return tokens.IssueMachine();
    }

    public async Task<StaffProfile> MeAsync(Guid id) => await ProfileAsync(await FindAsync(id));

    public async Task<PageResult<StaffProfile>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100) throw new ApiFault(400, "VALIDATION_FAILED", "Invalid page or page size.");
        var count = await database.Users.CountAsync(cancellationToken);
        var records = await database.Users.AsNoTracking().OrderBy(user => user.NormalizedUserName)
            .Skip(checked((page - 1) * pageSize)).Take(pageSize).ToListAsync(cancellationToken);
        var profiles = new List<StaffProfile>();
        foreach (var user in records) profiles.Add(await ProfileAsync(user));
        return new PageResult<StaffProfile>(profiles, count, page, pageSize);
    }

    public async Task<StaffProfile> CreateAsync(CreateStaffRequest input, string actor)
    {
        ValidateRoles(input.Roles);
        await using var transaction = await database.Database.BeginTransactionAsync();
        var user = new StaffUser { Id = Guid.NewGuid(), UserName = input.Username.Trim(), Email = input.Email.Trim(), LockoutEnabled = true };
        Require(await users.CreateAsync(user, input.Password));
        Require(await users.AddToRolesAsync(user, input.Roles.Distinct()));
        Audit(actor, "AccountCreated", user.Id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return await ProfileAsync(user);
    }

    public async Task<StaffProfile> UpdateAsync(Guid id, UpdateStaffRequest input, string actor)
    {
        ValidateRoles(input.Roles);
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var user = await FindAsync(id);
        var currentRoles = await users.GetRolesAsync(user);
        if (user.IsActive && currentRoles.Contains(StaffRoles.Admin) && (!input.IsActive || !input.Roles.Contains(StaffRoles.Admin)))
        {
            var adminRole = await database.Roles.SingleAsync(role => role.NormalizedName == "ADMIN");
            var activeAdmins = await (from membership in database.UserRoles
                                      join account in database.Users on membership.UserId equals account.Id
                                      where membership.RoleId == adminRole.Id && account.IsActive
                                      select account.Id).CountAsync();
            if (activeAdmins <= 1) throw new ApiFault(409, "LAST_ADMIN", "The last active Admin cannot be disabled or demoted.");
        }
        user.IsActive = input.IsActive;
        Require(await users.UpdateAsync(user));
        Require(await users.RemoveFromRolesAsync(user, currentRoles.Except(input.Roles)));
        Require(await users.AddToRolesAsync(user, input.Roles.Except(currentRoles)));
        Require(await users.UpdateSecurityStampAsync(user));
        Audit(actor, "AccountAccessChanged", id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return await ProfileAsync(user);
    }

    public async Task ChangePasswordAsync(Guid id, ChangePasswordRequest input)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        var user = await FindAsync(id);
        if (!user.IsActive) throw new ApiFault(403, "FORBIDDEN", "This account is disabled.");
        Require(await users.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword));
        Audit(id.ToString(), "PasswordChanged", id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest input)
    {
        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is null || !user.IsActive) return;
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = (configuration["Web:BaseUrl"] ?? "https://localhost:7100") + $"/Account/ResetPassword?userId={user.Id}&token={encoded}";
        // The reset link goes only to the private local mail sink, never in an API response/log.
        try { await mail.SendAsync(user.Email!, link); }
        catch (Exception exception) when (exception is System.Net.Mail.SmtpException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Keep public acknowledgement uniform; operational logs record the delivery failure without the address/link.
            logger.LogWarning(new EventId(3002, "ResetMailDeliveryFailed"), "Local password-reset mail could not be delivered. Inspect the configured local sink.");
        }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest input)
    {
        var user = await users.FindByIdAsync(input.UserId.ToString());
        if (user is null || !user.IsActive) throw new ApiFault(400, "RESET_FAILED", "This reset request is invalid or expired.");
        string decoded;
        try { decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(input.Token)); }
        catch (FormatException) { throw new ApiFault(400, "RESET_FAILED", "This reset request is invalid or expired."); }
        await using var transaction = await database.Database.BeginTransactionAsync();
        var result = await users.ResetPasswordAsync(user, decoded, input.NewPassword);
        if (!result.Succeeded) throw new ApiFault(400, "RESET_FAILED", "This reset request is invalid, expired, already used, or the new password does not meet policy.");
        Audit(user.Id.ToString(), "PasswordReset", user.Id);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task<StaffUser> FindAsync(Guid id) => await users.FindByIdAsync(id.ToString())
        ?? throw new ApiFault(404, "NOT_FOUND", "Account not found.");
    private async Task<StaffProfile> ProfileAsync(StaffUser user) => new(user.Id, user.UserName!, user.Email!, (await users.GetRolesAsync(user)).ToArray(), user.IsActive);
    private static void ValidateRoles(string[] roles)
    {
        if (roles.Length is < 1 or > 3 || roles.Any(role => !StaffRoles.All.Contains(role)))
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose valid CZone roles.");
    }
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new ApiFault(400, "VALIDATION_FAILED", "Account change rejected: " + string.Join(" ", result.Errors.Select(error => error.Description)));
    }
    private void Audit(string actor, string action, Guid entity) => database.AuditEvents.Add(new AuditEvent
    {
        ActorId = actor, Action = action, EntityId = entity.ToString(), Outcome = "Succeeded",
        TraceId = Activity.Current?.TraceId.ToString() ?? ""
    });
}
