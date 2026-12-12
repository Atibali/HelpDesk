namespace HelpDesk.Domain.Enums;

/// <summary>
/// Notification event categories triggered by ticket lifecycle actions.
/// </summary>
public enum NotificationEventType
{
    TicketCreated = 1,
    TicketAssigned = 2,
    TicketQueued = 3,
    StatusChanged = 4,
    TicketResolved = 5,
    TicketReopened = 6,
    TicketClosed = 7,
    TicketReviewed = 8,
    CommentAdded = 9,
    TicketUpdated = 10
}
