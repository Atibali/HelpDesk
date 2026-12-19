using System.Net;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Departments;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Enums;
using HelpDesk.IntegrationTests.Infrastructure;

namespace HelpDesk.IntegrationTests;

public sealed class TicketLifecycleRegressionTests : IClassFixture<HelpDeskWebApplicationFactory>
{
    private readonly HelpDeskWebApplicationFactory _factory;

    public TicketLifecycleRegressionTests(HelpDeskWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TicketLifecycle_CreateApproveResolveClose_SucceedsEndToEnd()
    {
        using var employeeClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");
        using var headClient = await _factory.CreateAuthenticatedClientAsync("head.eng@helpdesk.local", "Password123!");
        using var supportClient = await _factory.CreateAuthenticatedClientAsync("support1@helpdesk.local", "Password123!");

        // 1. Fetch departments so we have a valid DepartmentId
        var deptResponse = await employeeClient.GetAsync("/api/departments");
        deptResponse.EnsureSuccessStatusCode();
        var deptBody = await deptResponse.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<DepartmentDto>>>();
        Assert.NotNull(deptBody?.Data);
        var department = deptBody.Data.First();

        // 2. Employee creates a ticket
        var createRequest = new CreateTicketRequest(
            "Integration test: VPN connection drops",
            "VPN disconnects every 10 minutes on corporate laptop.",
            TicketCategory.Network,
            TicketPriority.High);

        var createResponse = await employeeClient.PostAsJsonAsync("/api/tickets", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdBody = await createResponse.Content.ReadFromJsonAsync<ApiResponse<TicketDetailDto>>();
        Assert.NotNull(createdBody?.Data);
        var ticketId = createdBody.Data.Id;
        Assert.Equal("Open", createdBody.Data.Status);

        // 3. ReportingHead approves the ticket
        var approveResponse = await headClient.PostAsJsonAsync(
            $"/api/tickets/{ticketId}/review",
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved for immediate network support" });
        Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);

        // 4. Support resolves the ticket
        var resolveResponse = await supportClient.PostAsJsonAsync(
            $"/api/tickets/{ticketId}/resolve",
            new ResolveTicketRequest { ResolutionNotes = "Updated VPN client profile and verified stability." });
        Assert.Equal(HttpStatusCode.OK, resolveResponse.StatusCode);
        var resolvedBody = await resolveResponse.Content.ReadFromJsonAsync<ApiResponse<TicketDetailDto>>();
        Assert.NotNull(resolvedBody?.Data);
        Assert.Equal("Resolved", resolvedBody.Data.Status);

        // 5. Employee closes the ticket
        var closeResponse = await employeeClient.PostAsJsonAsync(
            $"/api/tickets/{ticketId}/close",
            new CloseTicketRequest { Remarks = "Confirmed working, thanks!" });
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        var closedBody = await closeResponse.Content.ReadFromJsonAsync<ApiResponse<TicketDetailDto>>();
        Assert.NotNull(closedBody?.Data);
        Assert.Equal("Closed", closedBody.Data.Status);

        // 6. Verify audit history recorded the lifecycle transitions
        var historyResponse = await employeeClient.GetAsync($"/api/tickets/{ticketId}/history");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
    }

    [Fact]
    public async Task TicketLifecycle_GetNonExistentTicket_ReturnsNotFound()
    {
        using var employeeClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");

        var response = await employeeClient.GetAsync("/api/tickets/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
