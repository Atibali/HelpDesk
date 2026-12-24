using HelpDesk.Application.Features.Admin;

namespace HelpDesk.Application.Common.Interfaces;

/// <summary>
/// Tracks and surfaces security-relevant events, rate-limit rejections, and brute-force alerts.
/// </summary>
public interface ISecurityMonitor
{
    void RecordEvent(
        string eventType,
        string severity,
        string? clientIp,
        int? userId,
        string? userEmail,
        string? path,
        string detail);

    bool IsClientIpFlagged(string? clientIp);

    SecurityMonitoringSummaryDto GetSummary(
        int page = 1,
        int pageSize = 50,
        string? eventType = null,
        string? severity = null,
        string? search = null);
}
