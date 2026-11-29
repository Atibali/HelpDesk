namespace HelpDesk.Application.Features.Auth;

/// <summary>
/// Authenticated user details exposed to clients and UI state.
/// </summary>
public sealed record UserProfileDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string Role,
    int? DepartmentId,
    string? DepartmentName,
    DateTime? LastLoginAtUtc);
