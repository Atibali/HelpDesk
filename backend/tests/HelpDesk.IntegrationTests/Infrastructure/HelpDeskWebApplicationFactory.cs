using System.Net.Http.Headers;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Auth;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HelpDesk.IntegrationTests.Infrastructure;

/// <summary>
/// Spins up the real ASP.NET Core HTTP pipeline backed by an isolated EF Core InMemory database
/// and seeded test accounts for fast, self-contained integration and regression testing.
/// </summary>
public sealed class HelpDeskWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"HelpDeskIntegration_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Issuer", "HelpDesk.IntegrationTests");
        builder.UseSetting("Jwt:Audience", "HelpDesk.IntegrationTests");
        builder.UseSetting("Jwt:SecretKey", "IntegrationTestsOnly_SecretKey_32CharactersMinimum");
        builder.UseSetting("Jwt:AccessTokenExpirationMinutes", "60");
        builder.UseSetting("RateLimiting:LoginPermitLimit", "100");
        builder.UseSetting("RateLimiting:LoginWindowSeconds", "60");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<HelpDeskDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<HelpDeskDbContext>>();
            services.RemoveAll<HelpDeskDbContext>();

            services.AddDbContext<HelpDeskDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<ITicketNumberGenerator>();
            services.AddSingleton<ITicketNumberGenerator, InMemoryTicketNumberGenerator>();
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        db.Database.EnsureCreated();
        DatabaseSeeder.SeedDevelopmentUsersAsync(host.Services).GetAwaiter().GetResult();

        return host;
    }

    public async Task<string> LoginAsync(string email, string password)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });
        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"Login failed with {(int)response.StatusCode} ({response.StatusCode}): {responseBody}");
        }

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        if (payload?.Data?.AccessToken is null)
        {
            throw new InvalidOperationException($"Login succeeded for '{email}' but no access token was returned.");
        }

        return payload.Data.AccessToken;
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
    {
        var token = await LoginAsync(email, password);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private sealed class InMemoryTicketNumberGenerator : ITicketNumberGenerator
    {
        private int _sequence;

        public Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
        {
            var next = Interlocked.Increment(ref _sequence);
            return Task.FromResult($"HD-{utcNow:yyyyMMdd}-{next:D4}");
        }
    }
}
