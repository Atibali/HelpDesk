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
    IReadOnlyList<NotificationDto> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
