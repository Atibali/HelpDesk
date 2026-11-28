namespace HelpDesk.Domain.Enums;

/// <summary>
/// Ticket lifecycle states enforced by backend workflow rules.
/// </summary>
public enum TicketStatus
{
    Open = 1,
    Assigned = 2,
    InProgress = 3,
    Resolved = 4,
    Closed = 5,
    Reopened = 6
}
