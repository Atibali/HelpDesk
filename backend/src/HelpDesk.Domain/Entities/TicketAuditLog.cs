using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Immutable chronological audit record capturing ticket activity, actor, and before/after values.
/// </summary>
public class TicketAuditLog
{
    public long Id { get; set; }
    public int TicketId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public int? ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string? ActorRole { get; set; }
    public AuditActionType ActionType { get; set; }
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Notes { get; set; }
    public bool IsRestricted { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User? ActorUser { get; set; }
}
