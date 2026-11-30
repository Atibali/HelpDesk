using System.ComponentModel.DataAnnotations;

namespace HelpDesk.Application.Features.Departments;

public sealed record DepartmentDto(
    int Id,
    string Code,
    string Name,
    string? Description,
    int? ReportingHeadId,
    string? ReportingHeadName,
    bool IsActive,
    int MemberCount);

public sealed class CreateDepartmentRequest
{
    [Required(ErrorMessage = "Department code is required.")]
    [MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department name is required.")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public int? ReportingHeadId { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class UpdateDepartmentRequest
{
    [Required(ErrorMessage = "Department code is required.")]
    [MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department name is required.")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public int? ReportingHeadId { get; set; }

    public bool IsActive { get; set; } = true;
}
