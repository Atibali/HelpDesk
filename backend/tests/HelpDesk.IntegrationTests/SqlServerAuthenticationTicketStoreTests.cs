using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Claims;
using HelpDesk.Application.Features.Auth;
using HelpDesk.IntegrationTests.Infrastructure;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.SqlClient;

namespace HelpDesk.IntegrationTests;

public sealed class SqlServerAuthenticationTicketStoreTests
{
    private const string DatabaseName = "HelpDeskAuthIntegrationTests";
    private const string CertificatePassword = "IntegrationOnly-NotAProductionSecret-4928";
    private static readonly string? TestConnection = Environment.GetEnvironmentVariable("HELPDESK_TEST_SQL_CONNECTION");
    private static readonly string CertificatePath = CreateTestCertificate();

    [SqlServerFact]
    public async Task MigrationCreatesSessionTableAndExpiryIndexes()
    {
        using var factory = CreateFactory(RequireDedicatedTestConnection());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT i.name FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id WHERE t.name = 'AuthenticationSessions' AND i.name IS NOT NULL";
        await using var reader = await command.ExecuteReaderAsync();
        var indexes = new List<string>();
        while (await reader.ReadAsync()) indexes.Add(reader.GetString(0));
        Assert.Contains("PK_AuthenticationSessions", indexes);
        Assert.Contains("IX_AuthenticationSessions_IdleExpiresAtUtc", indexes);
        Assert.Contains("IX_AuthenticationSessions_AbsoluteExpiresAtUtc", indexes);
    }

    [SqlServerFact]
    public async Task LoginPersistsAcrossBackendRestart_WithSharedProtectedKeyRing()
    {
        var connection = RequireDedicatedTestConnection();
        string cookie;
        using (var first = CreateFactory(connection))
        {
            await ClearSessionsAsync(first);
            using var client = first.CreateSecureClient();
            using var login = await first.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            cookie = SessionCookie(login);
            using var scope = first.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
            var row = await db.AuthenticationSessions.SingleAsync();
            Assert.NotEqual(cookie.Split('=', 2)[1], row.SessionKeyHash);
            Assert.True(row.ProtectedTicket.Length > 0);
        }

        using var restarted = CreateFactory(connection);
        using var restartedClient = restarted.CreateSecureClient();
        restartedClient.DefaultRequestHeaders.Add("Cookie", cookie);
        var profile = await restartedClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        var keyFiles = Directory.EnumerateFiles(HelpDeskWebApplicationFactory.SharedSqlDataProtectionPath).ToArray();
        Assert.NotEmpty(keyFiles);
        Assert.Contains("<encryptedSecret", await File.ReadAllTextAsync(keyFiles[0]), StringComparison.OrdinalIgnoreCase);
    }

    [SqlServerFact]
    public async Task TwoBackendInstancesShareAndRevokeSession()
    {
        var connection = RequireDedicatedTestConnection();
        using var first = CreateFactory(connection);
        await ClearSessionsAsync(first);
        using var firstClient = first.CreateSecureClient();
        using var login = await first.LoginAsync(firstClient, "employee1@helpdesk.local", "Password123!");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var second = CreateFactory(connection);
        using var secondClient = second.CreateSecureClient();
        secondClient.DefaultRequestHeaders.Add("Cookie", SessionCookie(login));
        Assert.Equal(HttpStatusCode.OK, (await secondClient.GetAsync("/api/auth/me")).StatusCode);

        var csrf = await HelpDeskWebApplicationFactory.GetCsrfTokenAsync(secondClient);
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Content = JsonContent.Create(new { }) };
        logout.Headers.Add("X-CSRF-TOKEN", csrf);
        Assert.Equal(HttpStatusCode.OK, (await secondClient.SendAsync(logout)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [SqlServerFact]
    public async Task TicketRenewalSlidesIdleExpiryButKeepsAbsoluteExpiry()
    {
        using var factory = CreateFactory(RequireDedicatedTestConnection());
        await ClearSessionsAsync(factory);
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ITicketStore>();
        var issued = DateTimeOffset.UtcNow;
        var ticket = NewTicket(issued, issued.AddMinutes(2));
        var key = await store.StoreAsync(ticket);
        using var dbScope = factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        var before = await db.AuthenticationSessions.SingleAsync(x => x.SessionKeyHash == Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))));
        var originalAbsoluteExpiry = before.AbsoluteExpiresAtUtc;
        var oldIdleExpiry = before.IdleExpiresAtUtc;

        ticket.Properties.ExpiresUtc = issued.AddMinutes(20);
        await store.RenewAsync(key, ticket);

        var after = await db.AuthenticationSessions.AsNoTracking().SingleAsync(x => x.SessionKeyHash == before.SessionKeyHash);
        Assert.True(after.IdleExpiresAtUtc > oldIdleExpiry);
        Assert.Equal(originalAbsoluteExpiry, after.AbsoluteExpiresAtUtc);
        Assert.NotNull(await store.RetrieveAsync(key));
    }

    [SqlServerFact]
    public async Task IdleAndAbsoluteExpiryAreRejectedAndDeleted()
    {
        using var factory = CreateFactory(RequireDedicatedTestConnection());
        await ClearSessionsAsync(factory);
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ITicketStore>();
        var now = DateTimeOffset.UtcNow;

        var idleKey = await store.StoreAsync(NewTicket(now, now.AddMinutes(2)));
        await using (var db = await scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>().Database.BeginTransactionAsync())
        {
            var context = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
            var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(idleKey)));
            await context.AuthenticationSessions.Where(x => x.SessionKeyHash == hash).ExecuteUpdateAsync(s => s.SetProperty(x => x.IdleExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1)));
            await db.CommitAsync();
        }
        Assert.Null(await store.RetrieveAsync(idleKey));

        var absoluteKey = await store.StoreAsync(NewTicket(now, now.AddMinutes(2)));
        var absoluteHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(absoluteKey)));
        var context2 = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        await context2.AuthenticationSessions.Where(x => x.SessionKeyHash == absoluteHash).ExecuteUpdateAsync(s => s.SetProperty(x => x.AbsoluteExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1)));
        Assert.Null(await store.RetrieveAsync(absoluteKey));
    }

    private static HelpDeskWebApplicationFactory CreateFactory(string connection) => new(DatabaseName, connection, CertificatePath, CertificatePassword);

    private static async Task ClearSessionsAsync(HelpDeskWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        await db.AuthenticationSessions.ExecuteDeleteAsync();
    }

    private static string RequireDedicatedTestConnection()
    {
        if (string.IsNullOrWhiteSpace(TestConnection)) throw new InvalidOperationException("Set HELPDESK_TEST_SQL_CONNECTION to the dedicated SQL Server test database.");
        var builder = new SqlConnectionStringBuilder(TestConnection);
        if (!string.Equals(builder.InitialCatalog, DatabaseName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"SQL tests are restricted to database '{DatabaseName}'.");
        return TestConnection;
    }

    private static string SessionCookie(HttpResponseMessage response) => response.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-HelpDesk.Session=", StringComparison.Ordinal)).Split(';')[0];

    private static AuthenticationTicket NewTicket(DateTimeOffset issued, DateTimeOffset expires)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "71"), new Claim(ClaimTypes.Role, "Employee")], CookieAuthenticationDefaults.AuthenticationScheme));
        return new AuthenticationTicket(principal, new AuthenticationProperties { IssuedUtc = issued, ExpiresUtc = expires }, CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static string CreateTestCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=HelpDesk SQL Integration Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(5));
        var path = Path.Combine(Path.GetTempPath(), "HelpDeskIntegration-Sql-DataProtection.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        return path;
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(TestConnection)) Skip = "Set HELPDESK_TEST_SQL_CONNECTION to run SQL Server integration tests.";
        }
    }
}
