using HelpDesk.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace HelpDesk.UnitTests.Security;

public sealed class InMemorySecurityMonitorTests
{
    [Fact]
    public void RecordEvent_TracksCountersAndFlagsBruteForceIp()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SecurityMonitoring:BruteForceFailureThreshold"] = "3",
                ["SecurityMonitoring:BruteForceWindowMinutes"] = "5",
                ["SecurityMonitoring:IpFlagDurationMinutes"] = "15"
            })
            .Build();

        var monitor = new InMemorySecurityMonitor(NullLogger<InMemorySecurityMonitor>.Instance, config);

        monitor.RecordEvent("AuthLoginFailed", "Warning", "192.0.2.10", null, "a@b.com", "/api/auth/login", "Bad password");
        monitor.RecordEvent("AuthLoginFailed", "Warning", "192.0.2.10", null, "a@b.com", "/api/auth/login", "Bad password");
        Assert.False(monitor.IsClientIpFlagged("192.0.2.10"));

        monitor.RecordEvent("AuthLoginFailed", "Warning", "192.0.2.10", null, "a@b.com", "/api/auth/login", "Bad password");
        Assert.True(monitor.IsClientIpFlagged("192.0.2.10"));

        monitor.RecordEvent("RateLimitExceeded", "Warning", "192.0.2.10", null, null, "/api/tickets", "Too many requests");
        monitor.RecordEvent("CsrfValidationFailed", "Warning", "192.0.2.11", 5, "u@b.com", "/api/tickets", "Missing CSRF");

        var summary = monitor.GetSummary();
        Assert.Equal(3, summary.TotalFailedLogins);
        Assert.Equal(1, summary.TotalRateLimitRejections);
        Assert.Equal(1, summary.TotalCsrfFailures);
        Assert.Equal(1, summary.ActiveBruteForceAlerts);
        Assert.Contains("192.0.2.10", summary.FlaggedClientIps);
        Assert.Contains(summary.RecentEvents, e => e.EventType == "BruteForceAlert" && e.Severity == "Critical");
    }
}
