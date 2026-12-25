using System.Net;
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
    public async Task DevelopmentHttpLocalhost_UsesStrictHttpOnlyNonSecureCookiesAndCsrf()
    {
        using var developmentFactory = new HelpDeskWebApplicationFactory($"HelpDeskDevelopmentCookie_{Guid.NewGuid():N}", environmentName: "Development");
        using var client = developmentFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost:4200") });

        using var csrfResponse = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        var csrfCookie = csrfResponse.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("HelpDesk.Antiforgery=", StringComparison.Ordinal));
        Assert.Contains("httponly", csrfCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", csrfCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secure", csrfCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", csrfCookie, StringComparison.OrdinalIgnoreCase);
        var login = await developmentFactory.LoginAsync(client, "employee1@helpdesk.local", "Password123!");
        Assert.True(login.StatusCode == HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        var sessionCookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("HelpDesk.Session=", StringComparison.Ordinal));
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secure", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        using var missingCsrf = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Content = JsonContent.Create(new { }) };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(missingCsrf)).StatusCode);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsUserAndOpaqueSecureCookie()
    {
        using var client = _factory.CreateSecureClient();
        var response = await _factory.LoginAsync(client, "employee1@helpdesk.local", "Password123!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);
        Assert.Equal("employee1@helpdesk.local", body.Data.User.Email);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-HelpDesk.Session="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        using var client = _factory.CreateSecureClient();
        var response = await _factory.LoginAsync(client, "employee1@helpdesk.local", "WrongPassword!");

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
        using var client = _factory.CreateSecureClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithMalformedSessionCookie_ReturnsUnauthorized()
    {
        using var client = _factory.CreateSecureClient();
        client.DefaultRequestHeaders.Add("Cookie", "__Host-HelpDesk.Session=malformed-session");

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
        using var client = limitedFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var payload = new LoginRequest { Email = "employee1@helpdesk.local", Password = "WrongPassword!" };
        var csrf = await HelpDeskWebApplicationFactory.GetCsrfTokenAsync(client);
        async Task<HttpResponseMessage> Attempt() { using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(payload) }; request.Headers.Add("X-CSRF-TOKEN", csrf); return await client.SendAsync(request); }
        var first = await Attempt();
        var second = await Attempt();
        var third = await Attempt();

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    public async Task SessionEndpoint_Returns200NullWhenAnonymous_AndUserWhenAuthenticated()
    {
        using var anonClient = _factory.CreateSecureClient();
        var anonResponse = await anonClient.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, anonResponse.StatusCode);
        var anonBody = await anonResponse.Content.ReadFromJsonAsync<ApiResponse<UserProfileDto?>>();
        Assert.NotNull(anonBody);
        Assert.True(anonBody.Success);
        Assert.Null(anonBody.Data);

        using var authClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");
        var authResponse = await authClient.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, authResponse.StatusCode);
        var authBody = await authResponse.Content.ReadFromJsonAsync<ApiResponse<UserProfileDto?>>();
        Assert.NotNull(authBody?.Data);
        Assert.Equal("employee1@helpdesk.local", authBody.Data.Email);
    }

    [Theory]
    [InlineData("employee1@helpdesk.local")]
    [InlineData("support1@helpdesk.local")]
    [InlineData("head.eng@helpdesk.local")]
    [InlineData("admin@helpdesk.local")]
    public async Task ChangePassword_AllRolesCanChangeOwnPasswordAndLoginWithNewPassword(string email)
    {
        using var isolatedFactory = new HelpDeskWebApplicationFactory($"HelpDeskChangePwd_{Guid.NewGuid():N}");
        using var client = await isolatedFactory.CreateAuthenticatedClientAsync(email, "Password123!");

        var newPassword = "Updated!Password2026";
        var changeResponse = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest
        {
            CurrentPassword = "Password123!",
            NewPassword = newPassword,
            ConfirmNewPassword = newPassword
        });

        Assert.Equal(HttpStatusCode.OK, changeResponse.StatusCode);
        var body = await changeResponse.Content.ReadFromJsonAsync<ApiResponse<object?>>();
        Assert.NotNull(body);
        Assert.True(body.Success);

        using var verifyClient = isolatedFactory.CreateSecureClient();
        var oldLogin = await isolatedFactory.LoginAsync(verifyClient, email, "Password123!");
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await isolatedFactory.LoginAsync(verifyClient, email, newPassword);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_ReturnsBadRequest()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");

        var response = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest
        {
            CurrentPassword = "WrongPassword1!",
            NewPassword = "Updated!Password2026",
            ConfirmNewPassword = "Updated!Password2026"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(body);
        Assert.False(body.Success);
    }

    [Fact]
    public async Task ChangePassword_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var client = _factory.CreateSecureClient();
        var csrf = await HelpDeskWebApplicationFactory.GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/change-password")
        {
            Content = JsonContent.Create(new ChangePasswordRequest
            {
                CurrentPassword = "Password123!",
                NewPassword = "Updated!Password2026",
                ConfirmNewPassword = "Updated!Password2026"
            })
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
