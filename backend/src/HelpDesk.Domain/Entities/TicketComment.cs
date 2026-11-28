namespace HelpDesk.Domain.Entities;

/// <summary>
/// User or support update comment posted on a ticket.
/// </summary>
public class TicketComment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int AuthorUserId { get; set; }
    public string CommentText { get; set; } = string.Empty;
    public bool IsInternalNote { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public Ticket Ticket { get; set; } = null!;
    public User AuthorUser { get; set; } = null!;
}
