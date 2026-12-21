using System.Net;
using System.Net.Http.Json;
using HelpDesk.IntegrationTests.Infrastructure;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HelpDesk.IntegrationTests;

public sealed class DevelopmentSqlDatabaseAuthVerificationTests
{
    private static readonly string? DevelopmentConnection = Environment.GetEnvironmentVariable("HELPDESK_DEVELOPMENT_SQL_CONNECTION");

    [DevelopmentDatabaseFact]
    public async Task DevelopmentDatabase_LoginRefreshAndLogoutUsePersistedTicket()
    {
        Assert.False(string.IsNullOrWhiteSpace(DevelopmentConnection));
        var connection = new SqlConnectionStringBuilder(DevelopmentConnection);
        Assert.Equal("HelpDeskDb", connection.InitialCatalog);
        var keyRing = Path.Combine(Path.GetTempPath(), $"HelpDesk-DevDb-Verification-{Guid.NewGuid():N}");

        using var factory = new HelpDeskWebApplicationFactory("DevelopmentDatabaseVerification", DevelopmentConnection, dataProtectionKeyRingPath: keyRing);
        int sessionsBeforeLogin;
        using (var scope = factory.Services.CreateScope())
            sessionsBeforeLogin = await scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>().AuthenticationSessions.CountAsync();
        using var client = factory.CreateSecureClient();
        using var login = await factory.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var sessionCookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-HelpDesk.Session=", StringComparison.Ordinal)).Split(';')[0];
        Assert.True(sessionCookie.Split('=', 2)[1].Length > 30);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
            Assert.Equal(sessionsBeforeLogin + 1, await db.AuthenticationSessions.CountAsync());
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        var csrf = await HelpDeskWebApplicationFactory.GetCsrfTokenAsync(client);
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Content = JsonContent.Create(new { }) };
        logout.Headers.Add("X-CSRF-TOKEN", csrf);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(logout)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        Assert.Equal(sessionsBeforeLogin, await verifyDb.AuthenticationSessions.CountAsync());
    }

    private sealed class DevelopmentDatabaseFactAttribute : FactAttribute
    {
        public DevelopmentDatabaseFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(DevelopmentConnection)) Skip = "Set HELPDESK_DEVELOPMENT_SQL_CONNECTION to run the Development database verification.";
        }
    }
}
