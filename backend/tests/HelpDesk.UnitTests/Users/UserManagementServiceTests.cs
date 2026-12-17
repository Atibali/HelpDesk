using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Users;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using HelpDesk.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Users;

public sealed class UserManagementServiceTests
{
    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"UsersTest_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);
        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );
        db.Departments.AddRange(
            new Department { Id = 1, Code = "IT", Name = "Information Technology", IsActive = true },
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true }
        );
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task CreateUserAsync_SupportTeam_CreatesUserAndSupportProfile()
    {
        await using var db = CreateDb();
        var sut = new UserManagementService(db, new PasswordHasherService());

        var result = await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "emp-100",
            FullName = "Sam Support",
            Email = "Sam.Support@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.SupportTeam,
            DepartmentId = 1,
            MaxActiveTickets = 5,
            SkillCategories = [TicketCategory.Hardware, TicketCategory.Network],
            CanHandleCrossDepartment = false
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal("EMP-100", result.Data.EmployeeCode);
        Assert.Equal("sam.support@helpdesk.local", result.Data.Email);
        Assert.Equal(5, result.Data.SupportMaxActiveTickets);
        Assert.True(result.Data.SupportIsAvailable);
        Assert.Equal(["Hardware", "Network"], result.Data.SupportSkillCategories);
        Assert.False(result.Data.SupportCanHandleCrossDepartment);
    }

    [Fact]
    public async Task CreateUserAsync_DuplicateEmail_ReturnsConflict()
    {
        await using var db = CreateDb();
        var sut = new UserManagementService(db, new PasswordHasherService());

        await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "EMP-101",
            FullName = "First User",
            Email = "dup@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.Employee,
            DepartmentId = 2
        });

        var second = await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "EMP-102",
            FullName = "Second User",
            Email = "DUP@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.Employee,
            DepartmentId = 2
        });

        Assert.False(second.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, second.ErrorType);
    }

    [Fact]
    public async Task GetUsersAsync_ReportingHead_OnlySeesOwnDepartment()
    {
        await using var db = CreateDb();
        var sut = new UserManagementService(db, new PasswordHasherService());

        var itUser = await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "EMP-201",
            FullName = "IT Member",
            Email = "it.member@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.SupportTeam,
            DepartmentId = 1
        });
        await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "EMP-202",
            FullName = "Eng Member",
            Email = "eng.member@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.Employee,
            DepartmentId = 2
        });

        var headContext = new CurrentUserContext(99, nameof(UserRole.ReportingHead), DepartmentId: 2);
        var listResult = await sut.GetUsersAsync(new UserFilterQuery(), headContext);

        Assert.True(listResult.Succeeded);
        Assert.Single(listResult.Data!.Items);
        Assert.Equal("eng.member@helpdesk.local", listResult.Data!.Items[0].Email);

        var forbiddenGet = await sut.GetUserByIdAsync(itUser.Data!.Id, headContext);
        Assert.False(forbiddenGet.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, forbiddenGet.ErrorType);
    }

    [Fact]
    public async Task UpdateUserStatusAsync_SelfDeactivation_Fails()
    {
        await using var db = CreateDb();
        var sut = new UserManagementService(db, new PasswordHasherService());

        var admin = await sut.CreateUserAsync(new CreateUserRequest
        {
            EmployeeCode = "EMP-001",
            FullName = "Admin User",
            Email = "admin@helpdesk.local",
            Password = "Password123!",
            RoleId = (int)UserRole.Admin,
            DepartmentId = 1
        });

        var actor = new CurrentUserContext(admin.Data!.Id, nameof(UserRole.Admin), 1);
        var result = await sut.UpdateUserStatusAsync(admin.Data.Id, false, actor);

        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, result.ErrorType);
    }
}
