namespace HelpDesk.Domain.Enums;

/// <summary>
/// Ticket urgency levels ordered from lowest (1) to highest (4) for priority queue ordering.
/// </summary>
public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}
