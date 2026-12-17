using System.ComponentModel.DataAnnotations;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Users;

public sealed record RoleDto(int Id, string Name, string Description);

public sealed record UserListItemDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string Email,
    int RoleId,
    string RoleName,
    int? DepartmentId,
    string? DepartmentName,
    bool IsActive,
    DateTime? LastLoginAtUtc,
    DateTime CreatedAtUtc,
    int? SupportMaxActiveTickets,
    bool? SupportIsAvailable,
    IReadOnlyList<string>? SupportSkillCategories = null,
    bool? SupportCanHandleCrossDepartment = null);

public sealed class UserFilterQuery
{
    public string? Search { get; set; }
    public int? RoleId { get; set; }
    public int? DepartmentId { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class CreateUserRequest
{
    [Required(ErrorMessage = "Employee code is required.")]
    [MaxLength(30)]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    [MaxLength(128)]
    public string Password { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "A valid role is required.")]
    public int RoleId { get; set; }

    public int? DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(1, 50, ErrorMessage = "Max active tickets must be between 1 and 50.")]
    public int? MaxActiveTickets { get; set; }

    public List<TicketCategory>? SkillCategories { get; set; }

    public bool? CanHandleCrossDepartment { get; set; }
}

public sealed class UpdateUserRequest
{
    [Required(ErrorMessage = "Employee code is required.")]
    [MaxLength(30)]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "A valid role is required.")]
    public int RoleId { get; set; }

    public int? DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(1, 50, ErrorMessage = "Max active tickets must be between 1 and 50.")]
    public int? MaxActiveTickets { get; set; }

    public List<TicketCategory>? SkillCategories { get; set; }

    public bool? CanHandleCrossDepartment { get; set; }
}

public sealed class UpdateUserStatusRequest
{
    public bool IsActive { get; set; }
}

public sealed class ResetPasswordRequest
{
    [Required(ErrorMessage = "New password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    [MaxLength(128)]
    public string NewPassword { get; set; } = string.Empty;
}
