using System.ComponentModel.DataAnnotations;

namespace CZone.Contracts;

public static class StaffRoles
{
    public const string Admin = "Admin";
    public const string InventoryManager = "InventoryManager";
    public const string Cashier = "Cashier";
    public const string CatalogEditors = Admin + "," + InventoryManager;
    public static readonly string[] All = [Admin, InventoryManager, Cashier];
}

public sealed record LoginRequest(
    [Required, StringLength(100)] string Username,
    [Required, StringLength(200)] string Password);

public sealed record StaffProfile(Guid Id, string Username, string Email, IReadOnlyList<string> Roles, bool IsActive);
public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, StaffProfile? User);
public sealed record ServiceTokenRequest(
    [Required, StringLength(100)] string ClientId,
    [Required, StringLength(200)] string ClientSecret);
public sealed record CreateStaffRequest(
    [Required, StringLength(100, MinimumLength = 3)] string Username,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(200, MinimumLength = 12)] string Password,
    [Required, MinLength(1), MaxLength(3)] string[] Roles);
public sealed record UpdateStaffRequest(bool IsActive, [Required, MinLength(1), MaxLength(3)] string[] Roles);
public sealed record ChangePasswordRequest(
    [Required, StringLength(200)] string CurrentPassword,
    [Required, StringLength(200, MinimumLength = 12)] string NewPassword);
public sealed record ForgotPasswordRequest([Required, EmailAddress, StringLength(254)] string Email);
public sealed record ResetPasswordRequest(
    Guid UserId, [Required, StringLength(4000)] string Token,
    [Required, StringLength(200, MinimumLength = 12)] string NewPassword);
