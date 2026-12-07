namespace HelpDesk.Application.Features.Support;

public sealed record QueuedTicketDto(
    int QueuePosition,
    int TicketId,
    string TicketNumber,
    string Title,
    string Category,
    string Priority,
    string DepartmentName,
    string CreatedByName,
    DateTime QueuedAtUtc,
    DateTime CreatedAtUtc);

public sealed record AssignmentLogItemDto(
    int Id,
    int TicketId,
    string TicketNumber,
    string EventType,
    string? AssignedToName,
    string? PreviousAssignedToName,
    string? Reason,
    int? SupportWorkloadAtTime,
    DateTime CreatedAtUtc);

public sealed record AssignmentQueueOverviewDto(
    bool AutoAssignmentEnabled,
    int QueuedCount,
    int CriticalQueuedCount,
    int HighQueuedCount,
    int MediumQueuedCount,
    int LowQueuedCount,
    IReadOnlyList<QueuedTicketDto> QueuedTickets,
    IReadOnlyList<AssignmentLogItemDto> RecentAssignmentLogs);

public sealed record QueueProcessResultDto(
    int ProcessedCount,
    int AssignedCount,
    int RemainingQueuedCount);
