namespace HelpDesk.Domain.Enums;

/// <summary>
/// Reporting head review and approval state for department/team tickets.
/// </summary>
public enum ReviewStatus
{
    NotRequired = 0,
    Pending = 1,
    Approved = 2,
    Rejected = 3
}
