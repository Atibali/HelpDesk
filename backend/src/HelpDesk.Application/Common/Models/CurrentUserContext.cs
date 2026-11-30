using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Common.Models;

public sealed record CurrentUserContext(int UserId, string Role, int? DepartmentId)
{
    public bool IsAdmin => string.Equals(Role, nameof(UserRole.Admin), StringComparison.OrdinalIgnoreCase);
    public bool IsReportingHead => string.Equals(Role, nameof(UserRole.ReportingHead), StringComparison.OrdinalIgnoreCase);
}
