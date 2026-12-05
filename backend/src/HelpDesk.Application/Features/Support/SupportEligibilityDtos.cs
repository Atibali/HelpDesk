using System.ComponentModel.DataAnnotations;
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
    DateTime? LastAssignedAtUtc);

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
}

public sealed class UpdateSupportSettingsRequest
{
    [Range(1, 50, ErrorMessage = "Default support capacity must be between 1 and 50.")]
    public int DefaultSupportCapacity { get; set; } = 3;

    public bool AutoAssignmentEnabled { get; set; } = true;
}
