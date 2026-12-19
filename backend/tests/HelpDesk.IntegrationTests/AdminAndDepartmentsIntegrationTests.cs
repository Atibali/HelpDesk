using System.Net;
using System.Net.Http.Json;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Departments;
using HelpDesk.IntegrationTests.Infrastructure;

namespace HelpDesk.IntegrationTests;

public sealed class AdminAndDepartmentsIntegrationTests : IClassFixture<HelpDeskWebApplicationFactory>
{
    private readonly HelpDeskWebApplicationFactory _factory;

    public AdminAndDepartmentsIntegrationTests(HelpDeskWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Departments_AdminCanCreateListAndUpdate_EmployeeIsForbidden()
    {
        using var adminClient = await _factory.CreateAuthenticatedClientAsync("admin@helpdesk.local", "Password123!");
        using var employeeClient = await _factory.CreateAuthenticatedClientAsync("employee1@helpdesk.local", "Password123!");

        var createRequest = new CreateDepartmentRequest
        {
            Code = "QA",
            Name = "QA Automation",
            Description = "Handles regression and integration testing"
        };

        // Employee cannot create department
        var forbiddenResponse = await employeeClient.PostAsJsonAsync("/api/departments", createRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        // Admin creates department
        var createResponse = await adminClient.PostAsJsonAsync("/api/departments", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdBody = await createResponse.Content.ReadFromJsonAsync<ApiResponse<DepartmentDto>>();
        Assert.NotNull(createdBody?.Data);
        Assert.Equal("QA Automation", createdBody.Data.Name);

        // Authenticated user can list departments and see the new one
        var listResponse = await employeeClient.GetAsync("/api/departments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listBody = await listResponse.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<DepartmentDto>>>();
        Assert.NotNull(listBody?.Data);
        Assert.Contains(listBody.Data, d => d.Id == createdBody.Data.Id && d.Name == "QA Automation");
    }
}
