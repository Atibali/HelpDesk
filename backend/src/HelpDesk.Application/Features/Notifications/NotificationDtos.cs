namespace HelpDesk.Application.Features.Notifications;

public sealed record NotificationDto(
    int Id,
    int? TicketId,
    string? TicketNumber,
    string EventType,
    string Title,
    string Message,
    bool IsRead,
    DateTime? ReadAtUtc,
    DateTime CreatedAtUtc);

public sealed record NotificationSummaryDto(
    int UnreadCount,
    IReadOnlyList<NotificationDto> Items);
