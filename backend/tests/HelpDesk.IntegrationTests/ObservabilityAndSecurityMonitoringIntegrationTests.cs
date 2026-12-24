using System.Net;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Admin;
using HelpDesk.Application.Features.System;
using HelpDesk.IntegrationTests.Infrastructure;

namespace HelpDesk.IntegrationTests;

public sealed class ObservabilityAndSecurityMonitoringIntegrationTests : IClassFixture<HelpDeskWebApplicationFactory>
{
    private readonly HelpDeskWebApplicationFactory _factory;

    public ObservabilityAndSecurityMonitoringIntegrationTests(HelpDeskWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthEndpoints_ReturnStructuredHealthAndProbes()
    {
        using var client = _factory.CreateSecureClient();

        var healthResponse = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        var healthBody = await healthResponse.Content.ReadFromJsonAsync<ApiResponse<SystemHealthResponse>>();
        Assert.NotNull(healthBody?.Data);
        Assert.Equal("Healthy", healthBody.Data.Status);
        Assert.Equal("Connected", healthBody.Data.DatabaseStatus);
        Assert.NotNull(healthBody.Data.Checks);
        Assert.Contains(healthBody.Data.Checks, c => c.Name == "database" && c.Status == "Healthy");
        Assert.Contains(healthBody.Data.Checks, c => c.Name == "attachment_storage" && c.Status == "Healthy");
        Assert.Contains(healthBody.Data.Checks, c => c.Name == "memory" && c.Status == "Healthy");

        var liveResponse = await client.GetAsync("/api/health/live");
        Assert.Equal(HttpStatusCode.OK, liveResponse.StatusCode);

        var readyResponse = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);
    }

    [Fact]
    public async Task CorrelationId_IsEchoedOrSanitizedOnResponses()
    {
        using var client = _factory.CreateSecureClient();

        using var validRequest = new HttpRequestMessage(HttpMethod.Get, "/api/health/live");
        validRequest.Headers.Add("X-Correlation-ID", "trace-abc-123");
        using var validResponse = await client.SendAsync(validRequest);
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);
        Assert.Equal("trace-abc-123", validResponse.Headers.GetValues("X-Correlation-ID").Single());

        using var unsafeRequest = new HttpRequestMessage(HttpMethod.Get, "/api/health/live");
        unsafeRequest.Headers.Add("X-Correlation-ID", "bad value with spaces!@#");
        using var unsafeResponse = await client.SendAsync(unsafeRequest);
        Assert.Equal(HttpStatusCode.OK, unsafeResponse.StatusCode);
        var generated = unsafeResponse.Headers.GetValues("X-Correlation-ID").Single();
        Assert.NotEqual("bad value with spaces!@#", generated);
        Assert.Equal(32, generated.Length);
    }

    [Fact]
    public async Task GeneralApiRateLimit_Returns429WithJsonBody_WhileHealthIsExempt()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:ApiPermitLimit", "2");
            builder.UseSetting("RateLimiting:ApiWindowSeconds", "60");
        });
        using var client = limitedFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/csrf")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/csrf")).StatusCode);

        var rejected = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        var body = await rejected.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(body);
        Assert.False(body.Success);

        // Health probes are exempt from API rate limiting.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
    }

    [Fact]
    public async Task SecurityEventsEndpoint_IsAdminOnly_AndRecordsSecurityTelemetry()
    {
        using var unauthClient = _factory.CreateSecureClient();
        await _factory.LoginAsync(unauthClient, "employee1@helpdesk.local", "WrongPassword!");
        Assert.Equal(HttpStatusCode.Unauthorized, (await unauthClient.GetAsync("/api/tickets")).StatusCode);

        using var employeeClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");
        Assert.Equal(HttpStatusCode.Forbidden, (await employeeClient.GetAsync("/api/admin/security-events")).StatusCode);

        using var adminClient = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");
        var response = await adminClient.GetAsync("/api/admin/security-events?maxEvents=25");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<SecurityMonitoringSummaryDto>>();
        Assert.NotNull(body?.Data);
        Assert.True(body.Data.TotalFailedLogins >= 1);
        Assert.True(body.Data.TotalUnauthorizedAttempts >= 1);
        Assert.True(body.Data.TotalForbiddenAttempts >= 1);
        Assert.True(body.Data.TotalSuccessfulLogins >= 2);
        Assert.NotEmpty(body.Data.RecentEvents);
    }
}
