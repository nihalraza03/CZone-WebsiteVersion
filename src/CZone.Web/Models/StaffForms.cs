using System.ComponentModel.DataAnnotations;
using CZone.Contracts;

namespace CZone.Web.Models;

public sealed class StaffForm
{
    public Guid? Id { get; set; }
    [Required, StringLength(100, MinimumLength = 3)] public string Username { get; set; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [StringLength(200, MinimumLength = 12), DataType(DataType.Password)] public string? Password { get; set; }
    [MinLength(1), MaxLength(3)] public string[] Roles { get; set; } = [StaffRoles.Cashier];
    public bool IsActive { get; set; } = true;
}
public sealed record StaffListViewModel(PageResult<StaffProfile>? Staff, PaginationViewModel? Pagination);
