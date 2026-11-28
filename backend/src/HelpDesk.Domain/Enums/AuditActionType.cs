namespace HelpDesk.Domain.Enums;

/// <summary>
/// Immutable ticket audit action classifications for the activity timeline and audit trail.
/// </summary>
public enum AuditActionType
{
    Created = 1,
    Assigned = 2,
    Queued = 3,
    Reassigned = 4,
    StatusChanged = 5,
    PriorityChanged = 6,
    CategoryChanged = 7,
    Resolved = 8,
    Reopened = 9,
    Closed = 10,
    Reviewed = 11,
    AttachmentAdded = 12,
    AttachmentRemoved = 13,
    CommentAdded = 14,
    Updated = 15
}
