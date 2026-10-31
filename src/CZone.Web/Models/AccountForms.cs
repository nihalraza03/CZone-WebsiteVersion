using System.ComponentModel.DataAnnotations;

namespace CZone.Web.Models;

public sealed class SignInForm
{
    [Required, StringLength(100)] public string Username { get; set; } = "";
    [Required, StringLength(200), DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
public sealed class ForgotPasswordForm
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    public bool Submitted { get; set; }
}
public sealed class ResetPasswordForm
{
    public Guid UserId { get; set; }
    [Required, StringLength(4000)] public string Token { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 12), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
    public bool Completed { get; set; }
}
public sealed class ChangePasswordForm
{
    [Required, StringLength(200), DataType(DataType.Password)] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 12), DataType(DataType.Password)] public string NewPassword { get; set; } = "";
}
