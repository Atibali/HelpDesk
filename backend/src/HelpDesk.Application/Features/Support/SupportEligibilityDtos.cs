using System.ComponentModel.DataAnnotations;
using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Support;

public sealed record SupportMemberStatusDto(
    int UserId,
    string EmployeeCode,
    string FullName,
    string Email,
    string? DepartmentName,
    bool IsUserActive,
    bool IsAvailable,
    bool IsEligibleForAutoAssign,
    int MaxActiveTickets,
    int ActiveTicketCount,
    int RemainingCapacity,
    bool IsCurrentlyEligible,
    string EligibilityReason,
    string? SpecialtyCategory,
    DateTime? LastAssignedAtUtc,
    int? DepartmentId = null,
    IReadOnlyList<string>? SkillCategories = null,
    bool CanHandleCrossDepartment = true);

public sealed record SupportCapacitySummaryDto(
    int TotalMembers,
    int AvailableCount,
    int EligibleNowCount,
    int AtCapacityCount,
    int DefaultSupportCapacity,
    bool AutoAssignmentEnabled);

public sealed record SupportOverviewDto(
    SupportCapacitySummaryDto Summary,
    IReadOnlyList<SupportMemberStatusDto> Members);

public sealed class UpdateAvailabilityRequest
{
    public bool IsAvailable { get; set; }
}

public sealed class UpdateSupportMemberConfigRequest
{
    public bool IsAvailable { get; set; }
    public bool IsEligibleForAutoAssign { get; set; }

    [Range(1, 50, ErrorMessage = "Max active tickets must be between 1 and 50.")]
    public int MaxActiveTickets { get; set; } = 3;

    public TicketCategory? SpecialtyCategory { get; set; }

    public List<TicketCategory>? SkillCategories { get; set; }

    public bool? CanHandleCrossDepartment { get; set; }
}

public sealed class UpdateSupportSettingsRequest
{
    [Range(1, 50, ErrorMessage = "Default support capacity must be between 1 and 50.")]
    public int DefaultSupportCapacity { get; set; } = 3;

    public bool AutoAssignmentEnabled { get; set; } = true;
}

public sealed record SupportWorkloadStatsDto(
    int ActiveCount,
    int AssignedCount,
    int InProgressCount,
    int ReopenedCount,
    int ResolvedCount,
    int ClosedCount,
    int CriticalActiveCount,
    int HighActiveCount,
    double UtilizationPercent);

public sealed record SupportAssignedTicketDto(
    int Id,
    string TicketNumber,
    string Title,
    string Category,
    string Priority,
    string Status,
    string ReviewStatus,
    string DepartmentName,
    string CreatedByName,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? AssignedAtUtc,
    int AttachmentCount,
    int CommentCount,
    bool CanStartWork,
    bool CanResolve,
    bool CanClose,
    bool CanComment);

public sealed record SupportDashboardDto(
    SupportMemberStatusDto Profile,
    SupportWorkloadStatsDto Workload,
    PagedResult<SupportAssignedTicketDto> AssignedTickets);
