namespace HelpDesk.Api.Authorization;

public static class AuthorizationPolicies
{
    public const string AdminOnly = nameof(AdminOnly);
    public const string ReportingHeadOnly = nameof(ReportingHeadOnly);
    public const string ReportingHeadOrAdmin = nameof(ReportingHeadOrAdmin);
    public const string SupportOrAdmin = nameof(SupportOrAdmin);
}
