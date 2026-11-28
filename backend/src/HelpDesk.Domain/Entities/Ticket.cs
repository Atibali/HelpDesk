using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Core IT Help Desk ticket capturing issue details, lifecycle state, assignment queue, and review status.
/// </summary>
public class Ticket
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Open;

    public int DepartmentId { get; set; }
    public int CreatedByUserId { get; set; }
    public int? AssignedToUserId { get; set; }
    public DateTime? AssignedAtUtc { get; set; }

    public bool IsQueuedForAssignment { get; set; }
    public DateTime? QueuedAtUtc { get; set; }

    public string? ResolutionNotes { get; set; }
    public int? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }

    public int? ClosedByUserId { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    public DateTime? ReopenedAtUtc { get; set; }
    public int ReopenCount { get; set; }

    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Pending;
    public int? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewRemarks { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Department Department { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public User? AssignedToUser { get; set; }
    public User? ResolvedByUser { get; set; }
    public User? ClosedByUser { get; set; }
    public User? ReviewedByUser { get; set; }

    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketAssignmentLog> AssignmentLogs { get; set; } = new List<TicketAssignmentLog>();
    public ICollection<TicketAuditLog> AuditLogs { get; set; } = new List<TicketAuditLog>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
