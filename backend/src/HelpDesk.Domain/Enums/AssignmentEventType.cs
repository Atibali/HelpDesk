namespace HelpDesk.Domain.Enums;

/// <summary>
/// Assignment queue and auto-assignment event classifications.
/// </summary>
public enum AssignmentEventType
{
    AutoAssigned = 1,
    Queued = 2,
    Reassigned = 3,
    Unassigned = 4
}
