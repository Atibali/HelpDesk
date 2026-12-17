namespace HelpDesk.Application.Features.ReportingHead;

public sealed record ReportingHeadSummaryDto(
    int DepartmentId,
    string DepartmentCode,
    string DepartmentName,
    int TotalTickets,
    int PendingReviewCount,
    int ApprovedCount,
    int RejectedCount,
    int OpenOrAssignedCount,
    int InProgressCount,
    int ResolvedCount,
    int ClosedCount,
    int ReopenedCount,
    int TeamMemberCount);

public sealed record ReportingHeadTeamMemberDto(
    int UserId,
    string EmployeeCode,
    string FullName,
    string Email,
    string RoleName,
    bool IsActive,
    int SubmittedTicketCount,
    int ActiveTicketCount);

public sealed record ReportingHeadTicketDto(
    int Id,
    string TicketNumber,
    string Title,
    string Category,
    string Priority,
    string Status,
    string ReviewStatus,
    int CreatedByUserId,
    string CreatedByName,
    string? AssignedToName,
    string? ResolvedByName,
    int AttachmentCount,
    int CommentCount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewRemarks,
    bool CanReview,
    bool CanClose,
    int? ReviewedByUserId = null,
    bool RequiresReportingHeadResolution = false,
    bool IsQueuedForAssignment = false,
    string AssignmentState = "Unassigned",
    string? AssignedToDepartmentName = null,
    bool IsCrossDepartmentAssigned = false);

public sealed record ReportingHeadDashboardDto(
    ReportingHeadSummaryDto Summary,
    IReadOnlyList<ReportingHeadTeamMemberDto> TeamMembers,
    IReadOnlyList<ReportingHeadTicketDto> Tickets);
