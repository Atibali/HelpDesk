using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Departments;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Departments;

public sealed class DepartmentServiceTests
{
    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"DeptsTest_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);
        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "EMP-1", FullName = "Head One", Email = "head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, IsActive = true },
            new User { Id = 2, EmployeeCode = "EMP-2", FullName = "Emp Two", Email = "emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, IsActive = true }
        );
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task CreateDepartmentAsync_WithReportingHead_Succeeds()
    {
        await using var db = CreateDb();
        var sut = new DepartmentService(db);

        var result = await sut.CreateDepartmentAsync(new CreateDepartmentRequest
        {
            Code = "sec",
            Name = "Security",
            Description = "InfoSec team",
            ReportingHeadId = 1
        });

        Assert.True(result.Succeeded);
        Assert.Equal("SEC", result.Data!.Code);
        Assert.Equal("Head One", result.Data.ReportingHeadName);
    }

    [Fact]
    public async Task CreateDepartmentAsync_WithNonReportingHeadUser_FailsValidation()
    {
        await using var db = CreateDb();
        var sut = new DepartmentService(db);

        var result = await sut.CreateDepartmentAsync(new CreateDepartmentRequest
        {
            Code = "QA",
            Name = "Quality Assurance",
            ReportingHeadId = 2
        });

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
    }
}
