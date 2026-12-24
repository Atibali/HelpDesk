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
    private readonly string _databaseName;
    private readonly string? _sqlConnection;
    private readonly string? _dataProtectionCertificatePath;
    private readonly string? _dataProtectionCertificatePassword;
    private readonly string? _dataProtectionKeyRingPath;
    private readonly string _environmentName;
    private static readonly string SharedDataProtectionPath = Path.Combine(Path.GetTempPath(), "HelpDeskIntegration-DataProtection");
    internal static readonly string SharedSqlDataProtectionPath = Path.Combine(Path.GetTempPath(), "HelpDeskIntegration-Sql-DataProtection");

    public HelpDeskWebApplicationFactory() : this($"HelpDeskIntegration_{Guid.NewGuid():N}") { }
    internal HelpDeskWebApplicationFactory(string databaseName, string? sqlConnection = null, string? dataProtectionCertificatePath = null, string? dataProtectionCertificatePassword = null, string environmentName = "Testing", string? dataProtectionKeyRingPath = null)
    {
        _databaseName = databaseName;
        _sqlConnection = sqlConnection;
        _dataProtectionCertificatePath = dataProtectionCertificatePath;
        _dataProtectionCertificatePassword = dataProtectionCertificatePassword;
        _environmentName = environmentName;
        _dataProtectionKeyRingPath = dataProtectionKeyRingPath;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseEnvironment(_environmentName);
        if (_environmentName == "Development") builder.UseSetting("Testing:SkipDevelopmentSeed", "true");
        builder.UseSetting("DataProtection:KeyRingPath", _dataProtectionKeyRingPath ?? (_sqlConnection is null ? SharedDataProtectionPath : SharedSqlDataProtectionPath));
        if (_sqlConnection is not null) builder.UseSetting("ConnectionStrings:DefaultConnection", _sqlConnection);
        if (_dataProtectionCertificatePath is not null)
        {
            builder.UseSetting("DataProtection:CertificatePath", _dataProtectionCertificatePath);
            builder.UseSetting("DataProtection:CertificatePassword", _dataProtectionCertificatePassword);
        }
        builder.UseSetting("Auth:IdleTimeoutMinutes", "30");
        builder.UseSetting("Auth:AbsoluteLifetimeHours", "8");
        builder.UseSetting("RateLimiting:LoginPermitLimit", "100");
        builder.UseSetting("RateLimiting:LoginWindowSeconds", "60");
        builder.UseSetting("RateLimiting:ApiPermitLimit", "10000");
        builder.UseSetting("RateLimiting:WritePermitLimit", "1000");
        builder.UseSetting("RateLimiting:UploadPermitLimit", "1000");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<HelpDeskDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<HelpDeskDbContext>>();
            services.RemoveAll<HelpDeskDbContext>();

            services.AddDbContext<HelpDeskDbContext>(options =>
            {
                if (_sqlConnection is null) options.UseInMemoryDatabase(_databaseName);
                else options.UseSqlServer(_sqlConnection, sql =>
                {
                    sql.MigrationsAssembly(typeof(HelpDeskDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                });
            });

            services.RemoveAll<ITicketNumberGenerator>();
            services.AddSingleton<ITicketNumberGenerator, InMemoryTicketNumberGenerator>();
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        if (_sqlConnection is null) db.Database.EnsureCreated();
        else db.Database.Migrate();
        DatabaseSeeder.SeedDevelopmentUsersAsync(host.Services).GetAwaiter().GetResult();

        return host;
    }

    public async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        var token = await GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new LoginRequest { Email = email, Password = password }) };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = CreateSecureClient();
        using var response = await LoginAsync(client, email, password);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Login failed: {(int)response.StatusCode}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await GetCsrfTokenAsync(client));
        return client;
    }

    public HttpClient CreateSecureClient() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        var result = await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf");
        return result?.Token ?? throw new InvalidOperationException("CSRF endpoint returned no request token.");
    }

    private sealed record CsrfResponse(string Token);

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
