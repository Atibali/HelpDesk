namespace HelpDesk.Application.Features.Admin;

/// <summary>
/// Represents a recorded security-relevant event for monitoring and incident triage.
/// </summary>
public sealed record SecurityEventRecord(
    DateTime TimestampUtc,
    string EventType,
    string Severity,
    string? ClientIp,
    int? UserId,
    string? UserEmail,
    string? Path,
    string Detail);

/// <summary>
/// Aggregated security telemetry and recent events exposed to administrators.
/// </summary>
public sealed record SecurityMonitoringSummaryDto(
    long TotalFailedLogins,
    long TotalSuccessfulLogins,
    long TotalRateLimitRejections,
    long TotalCsrfFailures,
    long TotalUnauthorizedAttempts,
    long TotalForbiddenAttempts,
    int ActiveBruteForceAlerts,
    IReadOnlyList<string> FlaggedClientIps,
    IReadOnlyList<SecurityEventRecord> RecentEvents,
    int Page = 1,
    int PageSize = 15,
    int TotalEventCount = 0);
