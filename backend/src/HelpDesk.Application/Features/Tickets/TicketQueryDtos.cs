using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Tickets;

public sealed class TicketFilterQuery
{
    public string? Search { get; set; }
    public TicketStatus? Status { get; set; }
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
    string? ResolvedByName);

public sealed record TicketCommentDto(
    int Id,
    int AuthorUserId,
    string AuthorName,
    string AuthorRole,
    string CommentText,
    bool IsInternalNote,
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
    IReadOnlyList<AssignmentLogItemDto> AssignmentLogs);
