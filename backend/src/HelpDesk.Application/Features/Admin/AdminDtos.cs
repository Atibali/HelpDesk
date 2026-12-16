using System.ComponentModel.DataAnnotations;
using HelpDesk.Application.Features.Support;

namespace HelpDesk.Application.Features.Admin;

public sealed record AdminTicketStatsDto(
    int TotalTickets,
    int OpenCount,
    int AssignedCount,
    int InProgressCount,
    int ResolvedCount,
    int ClosedCount,
    int ReopenedCount,
    int QueuedCount,
    int PendingReviewCount,
    int ApprovedCount,
    int RejectedCount,
    int CriticalActiveCount,
    int HighActiveCount,
    int UnassignedHeadPendingCount = 0);

public sealed record AdminUserStatsDto(
    int TotalUsers,
    int ActiveUsers,
    int EmployeeCount,
    int SupportTeamCount,
    int ReportingHeadCount,
    int AdminCount,
    int ActiveDepartments);

public sealed record DepartmentTicketSummaryDto(
    int DepartmentId,
    string DepartmentCode,
    string DepartmentName,
    string? ReportingHeadName,
    int MemberCount,
    int TotalTickets,
    int ActiveTickets,
    int PendingReviewTickets,
    int ClosedTickets,
    bool HasActiveReportingHead = true);

public sealed record SystemConfigDto(
    int DefaultSupportCapacity,
    bool AutoAssignmentEnabled,
    long MaxAttachmentSizeBytes,
    string AllowedAttachmentExtensions,
    string TicketNumberPrefix,
    DateTime? LastUpdatedAtUtc);

public sealed class UpdateSystemConfigRequest
{
    [Range(1, 50, ErrorMessage = "Default support capacity must be between 1 and 50.")]
    public int DefaultSupportCapacity { get; set; } = 3;

    public bool AutoAssignmentEnabled { get; set; } = true;

    [Range(1048576, 52428800, ErrorMessage = "Max attachment size must be between 1 MB and 50 MB.")]
    public long MaxAttachmentSizeBytes { get; set; } = 10 * 1024 * 1024;

    [Required(ErrorMessage = "Allowed attachment extensions are required.")]
    [StringLength(300)]
    public string AllowedAttachmentExtensions { get; set; } = ".pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx";

    [Required(ErrorMessage = "Ticket number prefix is required.")]
    [StringLength(12, MinimumLength = 2)]
    public string TicketNumberPrefix { get; set; } = "TKT";
}

public sealed record AdminDashboardDto(
    AdminTicketStatsDto Tickets,
    AdminUserStatsDto Users,
    SupportCapacitySummaryDto Capacity,
    AssignmentQueueOverviewDto Queue,
    IReadOnlyList<DepartmentTicketSummaryDto> Departments,
    IReadOnlyList<SupportMemberStatusDto> SupportMembers,
    SystemConfigDto Settings);
