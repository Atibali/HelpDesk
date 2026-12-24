using System.Collections.Concurrent;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Features.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HelpDesk.Infrastructure.Security;

/// <summary>
/// Thread-safe in-memory security event monitor with sliding-window brute-force detection
/// and structured security logging.
/// </summary>
public sealed class InMemorySecurityMonitor(
    ILogger<InMemorySecurityMonitor> logger,
    IConfiguration configuration) : ISecurityMonitor
{
    private const int MaxStoredEvents = 500;
    private readonly ConcurrentQueue<SecurityEventRecord> _events = new();
    private readonly ConcurrentDictionary<string, Queue<DateTime>> _failedLoginsByIp = new();
    private readonly ConcurrentDictionary<string, DateTime> _flaggedIps = new();

    private long _totalFailedLogins;
    private long _totalSuccessfulLogins;
    private long _totalRateLimitRejections;
    private long _totalCsrfFailures;
    private long _totalUnauthorizedAttempts;
    private long _totalForbiddenAttempts;

    private int BruteForceThreshold => Math.Max(3, configuration.GetValue<int?>("SecurityMonitoring:BruteForceFailureThreshold") ?? 5);
    private TimeSpan BruteForceWindow => TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue<int?>("SecurityMonitoring:BruteForceWindowMinutes") ?? 5));
    private TimeSpan FlagDuration => TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue<int?>("SecurityMonitoring:IpFlagDurationMinutes") ?? 15));

    public void RecordEvent(
        string eventType,
        string severity,
        string? clientIp,
        int? userId,
        string? userEmail,
        string? path,
        string detail)
    {
        var nowUtc = DateTime.UtcNow;
        var normalizedIp = string.IsNullOrWhiteSpace(clientIp) ? "unknown" : clientIp.Trim();

        switch (eventType)
        {
            case "AuthLoginFailed":
                Interlocked.Increment(ref _totalFailedLogins);
                TrackBruteForce(normalizedIp, nowUtc, path);
                break;
            case "AuthLoginSucceeded":
                Interlocked.Increment(ref _totalSuccessfulLogins);
                break;
            case "RateLimitExceeded":
                Interlocked.Increment(ref _totalRateLimitRejections);
                break;
            case "CsrfValidationFailed":
                Interlocked.Increment(ref _totalCsrfFailures);
                break;
            case "UnauthorizedAccess":
                Interlocked.Increment(ref _totalUnauthorizedAttempts);
                break;
            case "ForbiddenAccess":
                Interlocked.Increment(ref _totalForbiddenAttempts);
                break;
        }

        EnqueueEvent(new SecurityEventRecord(
            TimestampUtc: nowUtc,
            EventType: eventType,
            Severity: severity,
            ClientIp: normalizedIp,
            UserId: userId,
            UserEmail: userEmail,
            Path: path,
            Detail: detail));

        if (string.Equals(severity, "Critical", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(severity, "Error", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError(
                "SecurityEvent {SecurityEventType} Severity={Severity} ClientIp={ClientIp} UserId={UserId} Path={Path} Detail={Detail}",
                eventType, severity, normalizedIp, userId, path, detail);
        }
        else if (string.Equals(severity, "Warning", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                "SecurityEvent {SecurityEventType} Severity={Severity} ClientIp={ClientIp} UserId={UserId} Path={Path} Detail={Detail}",
                eventType, severity, normalizedIp, userId, path, detail);
        }
        else
        {
            logger.LogInformation(
                "SecurityEvent {SecurityEventType} Severity={Severity} ClientIp={ClientIp} UserId={UserId} Path={Path} Detail={Detail}",
                eventType, severity, normalizedIp, userId, path, detail);
        }
    }

    public bool IsClientIpFlagged(string? clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp))
        {
            return false;
        }

        var normalizedIp = clientIp.Trim();
        if (_flaggedIps.TryGetValue(normalizedIp, out var expiresAtUtc))
        {
            if (expiresAtUtc > DateTime.UtcNow)
            {
                return true;
            }

            _flaggedIps.TryRemove(normalizedIp, out _);
        }

        return false;
    }

    public SecurityMonitoringSummaryDto GetSummary(
        int page = 1,
        int pageSize = 50,
        string? eventType = null,
        string? severity = null,
        string? search = null)
    {
        var nowUtc = DateTime.UtcNow;
        var activeFlagged = new List<string>();
        foreach (var entry in _flaggedIps)
        {
            if (entry.Value > nowUtc)
            {
                activeFlagged.Add(entry.Key);
            }
            else
            {
                _flaggedIps.TryRemove(entry.Key, out _);
            }
        }

        IEnumerable<SecurityEventRecord> query = _events.ToArray().Reverse();

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            var normalizedType = eventType.Trim();
            query = query.Where(e => string.Equals(e.EventType, normalizedType, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(severity))
        {
            var normalizedSeverity = severity.Trim();
            query = query.Where(e => string.Equals(e.Severity, normalizedSeverity, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                (e.ClientIp?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.UserEmail?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.Path?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                e.Detail.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = query.ToList();
        var totalEventCount = filtered.Count;
        var normalizedSize = Math.Clamp(pageSize, 1, MaxStoredEvents);
        var totalPages = totalEventCount == 0 ? 1 : (int)Math.Ceiling(totalEventCount / (double)normalizedSize);
        var normalizedPage = Math.Clamp(page < 1 ? 1 : page, 1, totalPages);

        var recent = filtered
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .ToList();

        return new SecurityMonitoringSummaryDto(
            TotalFailedLogins: Interlocked.Read(ref _totalFailedLogins),
            TotalSuccessfulLogins: Interlocked.Read(ref _totalSuccessfulLogins),
            TotalRateLimitRejections: Interlocked.Read(ref _totalRateLimitRejections),
            TotalCsrfFailures: Interlocked.Read(ref _totalCsrfFailures),
            TotalUnauthorizedAttempts: Interlocked.Read(ref _totalUnauthorizedAttempts),
            TotalForbiddenAttempts: Interlocked.Read(ref _totalForbiddenAttempts),
            ActiveBruteForceAlerts: activeFlagged.Count,
            FlaggedClientIps: activeFlagged,
            RecentEvents: recent,
            Page: normalizedPage,
            PageSize: normalizedSize,
            TotalEventCount: totalEventCount);
    }

    private void TrackBruteForce(string clientIp, DateTime nowUtc, string? path)
    {
        if (string.Equals(clientIp, "unknown", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var queue = _failedLoginsByIp.GetOrAdd(clientIp, _ => new Queue<DateTime>());
        var triggerAlert = false;
        var window = BruteForceWindow;
        var threshold = BruteForceThreshold;

        lock (queue)
        {
            queue.Enqueue(nowUtc);
            while (queue.Count > 0 && nowUtc - queue.Peek() > window)
            {
                queue.Dequeue();
            }

            if (queue.Count >= threshold)
            {
                var wasAlreadyFlagged = _flaggedIps.TryGetValue(clientIp, out var existingExpiry) && existingExpiry > nowUtc;
                _flaggedIps[clientIp] = nowUtc.Add(FlagDuration);
                triggerAlert = !wasAlreadyFlagged;
            }
        }

        if (triggerAlert)
        {
            var detail = $"Client IP exceeded {threshold} failed login attempts within {window.TotalMinutes:0.#} minute(s).";
            EnqueueEvent(new SecurityEventRecord(
                TimestampUtc: nowUtc,
                EventType: "BruteForceAlert",
                Severity: "Critical",
                ClientIp: clientIp,
                UserId: null,
                UserEmail: null,
                Path: path,
                Detail: detail));

            logger.LogError(
                "SecurityEvent BruteForceAlert Severity=Critical ClientIp={ClientIp} Path={Path} Detail={Detail}",
                clientIp, path, detail);
        }
    }

    private void EnqueueEvent(SecurityEventRecord record)
    {
        _events.Enqueue(record);
        while (_events.Count > MaxStoredEvents && _events.TryDequeue(out _))
        {
        }
    }
}
