namespace HelpDesk.Domain.Entities;

/// <summary>
/// Metadata and storage reference for a file attached to a ticket.
/// </summary>
public class TicketAttachment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int UploadedByUserId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User UploadedByUser { get; set; } = null!;
}
