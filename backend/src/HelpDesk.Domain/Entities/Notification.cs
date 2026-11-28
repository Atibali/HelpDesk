using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// In-app notification sent to a user when ticket assignment, status, or review events occur.
/// </summary>
public class Notification
{
    public int Id { get; set; }
    public int RecipientUserId { get; set; }
    public int? TicketId { get; set; }
    public NotificationEventType EventType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public User RecipientUser { get; set; } = null!;
    public Ticket? Ticket { get; set; }
}
