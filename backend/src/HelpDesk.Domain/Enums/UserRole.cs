namespace HelpDesk.Domain.Enums;

/// <summary>
/// System roles controlling API authorization, dashboard views, and ticket scope.
/// Values align with seeded records in the Roles table.
/// </summary>
public enum UserRole
{
    Employee = 1,
    SupportTeam = 2,
    ReportingHead = 3,
    Admin = 4
}
