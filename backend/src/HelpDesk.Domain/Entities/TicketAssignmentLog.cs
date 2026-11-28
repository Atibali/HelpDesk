using HelpDesk.Domain.Enums;

namespace HelpDesk.Domain.Entities;

/// <summary>
/// Tracks automatic assignment, queuing, and reassignment decisions for a ticket.
/// </summary>
public class TicketAssignmentLog
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int? AssignedToUserId { get; set; }
    public int? PreviousAssignedToUserId { get; set; }
    public AssignmentEventType EventType { get; set; }
    public string? Reason { get; set; }
    public int? SupportWorkloadAtTime { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Ticket Ticket { get; set; } = null!;
    public User? AssignedToUser { get; set; }
    public User? PreviousAssignedToUser { get; set; }
}
