using System.Net;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Admin;
using HelpDesk.Application.Features.Departments;
using HelpDesk.Application.Features.ReportingHead;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Enums;
using HelpDesk.IntegrationTests.Infrastructure;

namespace HelpDesk.IntegrationTests;

public sealed class CachingIntegrationTests : IClassFixture<HelpDeskWebApplicationFactory>
{
    private readonly HelpDeskWebApplicationFactory _factory;

    public CachingIntegrationTests(HelpDeskWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task AdminDashboard_CanBeReadRepeatedlyAndConcurrentRequestsSucceed()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");

        var first = await client.GetFromJsonAsync<ApiResponse<AdminDashboardDto>>("/api/admin/dashboard");
        var second = await client.GetFromJsonAsync<ApiResponse<AdminDashboardDto>>("/api/admin/dashboard");
        var simultaneous = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => client.GetAsync("/api/admin/dashboard")));

        Assert.NotNull(first?.Data);
        Assert.NotNull(second?.Data);
        Assert.Equal(first.Data.Tickets.TotalTickets, second.Data.Tickets.TotalTickets);
        Assert.All(simultaneous, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
    }

    [Fact]
    public async Task TicketUpdate_InvalidatesDashboardStatistics()
    {
        using var employee = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");
        using var admin = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");

        var created = await employee.PostAsJsonAsync("/api/tickets", new CreateTicketRequest(
            "Cache invalidation ticket", "This ticket checks dashboard cache invalidation.",
            TicketCategory.Software, TicketPriority.Low));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await created.Content.ReadFromJsonAsync<ApiResponse<TicketDetailDto>>();
        Assert.NotNull(ticket?.Data);

        var before = await admin.GetFromJsonAsync<ApiResponse<AdminDashboardDto>>("/api/admin/dashboard");
        Assert.NotNull(before?.Data);

        var update = await admin.PutAsJsonAsync($"/api/tickets/{ticket.Data.Id}", new UpdateTicketRequest
        {
            Title = ticket.Data.Title,
            Description = "Updated description for dashboard cache verification.",
            Category = TicketCategory.Software,
            Priority = TicketPriority.Critical
        });
        Assert.True(update.IsSuccessStatusCode, await update.Content.ReadAsStringAsync());

        var after = await admin.GetFromJsonAsync<ApiResponse<AdminDashboardDto>>("/api/admin/dashboard");
        Assert.NotNull(after?.Data);
        Assert.Equal(before.Data.Tickets.CriticalActiveCount + 1, after.Data.Tickets.CriticalActiveCount);
    }

    [Fact]
    public async Task ReportingHead_CannotReadAnotherDepartmentsDashboard()
    {
        using var head = await _factory.CreateAuthenticatedClientAsync("head.eng@helpdesk.local", "Password123!");
        using var admin = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");

        var departmentResponse = await admin.GetAsync("/api/departments");
        departmentResponse.EnsureSuccessStatusCode();
        var departments = await departmentResponse.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<DepartmentDto>>>();
        Assert.NotNull(departments?.Data);
        var otherDepartment = departments.Data.First(d => d.Code != "ENG");

        var own = await head.GetFromJsonAsync<ApiResponse<ReportingHeadDashboardDto>>("/api/reporting-head/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await head.GetAsync($"/api/reporting-head/dashboard?departmentId={otherDepartment.Id}")).StatusCode);
        Assert.Equal("ENG", own?.Data?.Summary.DepartmentCode);
    }
}
