using System.Net;
using System.Net.Http.Json;
using HelpDesk.IntegrationTests.Infrastructure;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HelpDesk.IntegrationTests;

public sealed class AuthenticationTicketStoreIntegrationTests
{
    [Fact]
    public async Task LoginTicket_IsReadableBySecondBackendInstance()
    {
        var database = $"SharedSession_{Guid.NewGuid():N}";
        using var first = new HelpDeskWebApplicationFactory(database);
        using var client = first.CreateSecureClient();
        using var login = await first.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var second = new HelpDeskWebApplicationFactory(database);
        using var secondClient = second.CreateSecureClient();
        secondClient.DefaultRequestHeaders.Add("Cookie", login.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("__Host-HelpDesk.Session=", StringComparison.Ordinal)).Split(';')[0]);
        var me = await secondClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Logout_ImmediatelyRevokesTicket()
    {
        using var factory = new HelpDeskWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Content = JsonContent.Create(new { });
        using var logout = await client.SendAsync(request);
        Assert.True(logout.StatusCode == HttpStatusCode.OK, await logout.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ExpiredTicket_IsRejectedAndRemoved()
    {
        using var factory = new HelpDeskWebApplicationFactory();
        using var client = factory.CreateSecureClient();
        using var login = await factory.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
        var cookie = login.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("__Host-HelpDesk.Session=", StringComparison.Ordinal)).Split(';')[0];

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
            var row = await db.AuthenticationSessions.SingleAsync();
            row.IdleExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using var expiredClient = factory.CreateSecureClient();
        expiredClient.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await expiredClient.GetAsync("/api/auth/me")).StatusCode);
        using var verifyScope = factory.Services.CreateScope();
        Assert.Empty(await verifyScope.ServiceProvider.GetRequiredService<HelpDeskDbContext>().AuthenticationSessions.ToListAsync());
    }

    [Fact]
    public async Task AbsoluteExpiry_IsRejectedEvenWhenIdleExpiryIsInFuture()
    {
        using var factory = new HelpDeskWebApplicationFactory();
        using var client = factory.CreateSecureClient();
        using var login = await factory.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
        var cookie = login.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("__Host-HelpDesk.Session=", StringComparison.Ordinal)).Split(';')[0];
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
            var row = await db.AuthenticationSessions.SingleAsync();
            row.AbsoluteExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using var expiredClient = factory.CreateSecureClient();
        expiredClient.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await expiredClient.GetAsync("/api/auth/me")).StatusCode);
    }
}
