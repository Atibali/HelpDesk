using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Auth;
using HelpDesk.IntegrationTests.Infrastructure;

namespace HelpDesk.IntegrationTests;

public sealed class AuthAndSecurityIntegrationTests : IClassFixture<HelpDeskWebApplicationFactory>
{
    private readonly HelpDeskWebApplicationFactory _factory;

    public AuthAndSecurityIntegrationTests(HelpDeskWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsJwtAndUserProfile()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = "employee1@helpdesk.local", Password = "Password123!" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);
        Assert.False(string.IsNullOrWhiteSpace(body.Data.AccessToken));
        Assert.Equal("employee1@helpdesk.local", body.Data.User.Email);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = "employee1@helpdesk.local", Password = "WrongPassword!" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/tickets")]
    [InlineData("/api/departments")]
    [InlineData("/api/users")]
    [InlineData("/api/admin/dashboard")]
    [InlineData("/api/reporting-head/dashboard")]
    [InlineData("/api/support/dashboard")]
    public async Task ProtectedEndpoints_WithoutToken_ReturnUnauthorized(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithMalformedBearerToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.valid.jwt");

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RoleBoundaries_EmployeeCannotAccessPrivilegedDashboards()
    {
        using var employeeClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");

        var adminDash = await employeeClient.GetAsync("/api/admin/dashboard");
        var headDash = await employeeClient.GetAsync("/api/reporting-head/dashboard");
        var supportDash = await employeeClient.GetAsync("/api/support/dashboard");
        var usersList = await employeeClient.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, adminDash.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, headDash.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, supportDash.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, usersList.StatusCode);
    }

    [Fact]
    public async Task RoleBoundaries_PrivilegedRolesCanAccessOwnDashboards()
    {
        using var adminClient = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");
        using var headClient = await _factory.CreateAuthenticatedClientAsync("head.eng@helpdesk.local", "Password123!");
        using var supportClient = await _factory.CreateAuthenticatedClientAsync("support1@helpdesk.local", "Password123!");

        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await headClient.GetAsync("/api/reporting-head/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await supportClient.GetAsync("/api/support/dashboard")).StatusCode);
    }

    [Fact]
    public async Task ApiResponses_IncludeSecurityAndCacheControlHeaders()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("camera=(), microphone=(), geolocation=()", response.Headers.GetValues("Permissions-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Login_ExceedingRateLimit_ReturnsTooManyRequests()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:LoginPermitLimit", "2");
            builder.UseSetting("RateLimiting:LoginWindowSeconds", "60");
        });
        using var client = limitedFactory.CreateClient();

        var payload = new LoginRequest { Email = "employee1@helpdesk.local", Password = "WrongPassword!" };
        var first = await client.PostAsJsonAsync("/api/auth/login", payload);
        var second = await client.PostAsJsonAsync("/api/auth/login", payload);
        var third = await client.PostAsJsonAsync("/api/auth/login", payload);

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }
}
