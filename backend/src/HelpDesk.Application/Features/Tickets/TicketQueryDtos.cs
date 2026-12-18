using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Tickets;

public sealed class TicketFilterQuery
{
    public string? Search { get; set; }
    public TicketStatus? Status { get; set; }
    public ReviewStatus? ReviewStatus { get; set; }
    public TicketCategory? Category { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? DepartmentId { get; set; }
    public string? SortBy { get; set; } = "createdAt";
    public string? SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed record TicketListItemDto(
    int Id,
    string TicketNumber,
    string Title,
    string Category,
    string Priority,
    string Status,
    string ReviewStatus,
    int DepartmentId,
    string DepartmentName,
    int CreatedByUserId,
    string CreatedByName,
    int? AssignedToUserId,
    string? AssignedToName,
    bool IsQueuedForAssignment,
    string AssignmentState,
    int AttachmentCount,
    int CommentCount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string? ResolvedByName,
    string? ReviewedByName = null,
    DateTime? ReviewedAtUtc = null,
    string? ReviewRemarks = null,
    bool RequiresReportingHeadResolution = false,
    string? AssignedToDepartmentName = null,
    bool IsCrossDepartmentAssigned = false);

public sealed record TicketCommentDto(
    int Id,
    int AuthorUserId,
    string AuthorName,
    string AuthorRole,
    string CommentText,
    bool IsInternalNote,
    DateTime CreatedAtUtc);

public sealed record TicketApprovalHistoryItemDto(
    long Id,
    string ActionType,
    string ActorName,
    string? ActorRole,
    string? OldValue,
    string? NewValue,
    string? Remarks,
    DateTime CreatedAtUtc);

public sealed record TicketDetailDto(
    int Id,
    string TicketNumber,
    string Title,
    string Description,
    string Category,
    string Priority,
    string Status,
    string ReviewStatus,
    int DepartmentId,
    string DepartmentName,
    int CreatedByUserId,
    string CreatedByName,
    int? AssignedToUserId,
    string? AssignedToName,
    DateTime? AssignedAtUtc,
    bool IsQueuedForAssignment,
    string AssignmentState,
    int? QueuePosition,
    DateTime? QueuedAtUtc,
    string? ResolutionNotes,
    string? ResolvedByName,
    DateTime? ResolvedAtUtc,
    string? ClosedByName,
    DateTime? ClosedAtUtc,
    DateTime? ReopenedAtUtc,
    int ReopenCount,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewRemarks,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    bool CanUploadAttachments,
    bool CanDeleteAttachments,
    TicketAvailableActionsDto AvailableActions,
    IReadOnlyList<TicketAttachmentDto> Attachments,
    IReadOnlyList<TicketCommentDto> Comments,
    IReadOnlyList<AssignmentLogItemDto> AssignmentLogs,
    int? ReviewedByUserId = null,
    int? ReportingHeadId = null,
    string? ReportingHeadName = null,
    bool RequiresReportingHeadResolution = false,
    IReadOnlyList<TicketApprovalHistoryItemDto>? ApprovalHistory = null,
    string? AssignedToDepartmentName = null,
    bool IsCrossDepartmentAssigned = false);

public sealed class TicketAuditLogFilterQuery
{
    public AuditActionType? ActionType { get; set; }
    public string? Search { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public string? SortDir { get; set; } = "asc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record TicketAuditLogItemDto(
    long Id,
    int TicketId,
    string TicketNumber,
    int? ActorUserId,
    string ActorName,
    string? ActorRole,
    string ActionType,
    string? FieldName,
    string? OldValue,
    string? NewValue,
    string? Notes,
    bool IsRestricted,
    DateTime CreatedAtUtc);
