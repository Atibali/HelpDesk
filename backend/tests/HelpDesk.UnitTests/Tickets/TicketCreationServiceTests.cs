using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Tickets;

public sealed class TicketCreationServiceTests
{
    private sealed class SequenceStubGenerator(int start = 1001) : ITicketNumberGenerator
    {
        private int _next = start;

        public Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
            => Task.FromResult($"TKT-{utcNow.Year}-{_next++:D5}");
    }

    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"CreateTicket_{Guid.NewGuid()}")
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
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 20 },
            new Department { Id = 3, Code = "OLD", Name = "Archived Dept", IsActive = false },
            new Department { Id = 4, Code = "HR", Name = "Human Resources", IsActive = true, ReportingHeadId = null },
            new Department { Id = 5, Code = "FIN", Name = "Finance", IsActive = true, ReportingHeadId = 21 }
        );
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = "3" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "EMP-1", FullName = "Jamie Employee", Email = "emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "EMP-2", FullName = "Archived Emp", Email = "old@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 3, IsActive = true },
            new User { Id = 3, EmployeeCode = "EMP-3", FullName = "HR Employee", Email = "hr@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 4, IsActive = true },
            new User { Id = 4, EmployeeCode = "EMP-4", FullName = "Finance Employee", Email = "fin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 5, IsActive = true },
            new User { Id = 20, EmployeeCode = "HD-1", FullName = "Eng Head", Email = "head.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 21, EmployeeCode = "HD-2", FullName = "Inactive Fin Head", Email = "head.fin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 5, IsActive = false },
            new User { Id = 30, EmployeeCode = "ADM-1", FullName = "Admin User", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User
            {
                Id = 10, EmployeeCode = "SUP-1", FullName = "Alex Support", Email = "sup@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile { UserId = 10, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 3 }
            }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task CreateTicketAsync_ValidEmployeeRequest_CreatesTicketAndAuditLog()
    {
        await using var db = CreateDb();
        var sut = new TicketService(db, new SequenceStubGenerator(1001));
        var actor = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var result = await sut.CreateTicketAsync(
            new CreateTicketRequest(
                "  Laptop battery draining quickly  ",
                "Battery drops from 100% to 15% within 20 minutes of unplugging.",
                TicketCategory.Hardware,
                TicketPriority.High),
            actor);

        Assert.True(result.Succeeded);
        Assert.Equal($"TKT-{DateTime.UtcNow.Year}-01001", result.Data!.TicketNumber);
        Assert.Equal("Laptop battery draining quickly", result.Data.Title);
        Assert.Equal("Open", result.Data.Status);
        Assert.Equal("Unassigned", result.Data.AssignmentState);

        var saved = await db.Tickets.SingleAsync();
        Assert.Equal(2, saved.DepartmentId);
        Assert.Equal(1, saved.CreatedByUserId);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.TicketId == saved.Id && a.ActionType == AuditActionType.Created));
    }

    [Fact]
    public async Task CreateTicketAsync_EvenWithEligibleSupport_RemainsPendingApprovalAndUnassigned()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var sut = new TicketService(db, new SequenceStubGenerator(1002), assignmentService);
        var actor = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var result = await sut.CreateTicketAsync(
            new CreateTicketRequest(
                "VPN tunnel fails on startup",
                "Getting timeout error 809 when connecting from home network.",
                TicketCategory.Network,
                TicketPriority.Critical),
            actor);

        Assert.True(result.Succeeded);
        Assert.Equal("Open", result.Data!.Status);
        Assert.Equal("Pending", result.Data.ReviewStatus);
        Assert.Equal("Unassigned", result.Data.AssignmentState);
        Assert.Null(result.Data.AssignedToName);
        Assert.False(result.Data.RequiresReportingHeadResolution);

        var saved = await db.Tickets.SingleAsync();
        Assert.Equal(ReviewStatus.Pending, saved.ReviewStatus);
        Assert.Null(saved.AssignedToUserId);
        Assert.False(saved.IsQueuedForAssignment);
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientUserId == 20 && n.TicketId == saved.Id));
    }

    [Fact]
    public async Task CreateTicketAsync_WithoutOrWithInactiveReportingHead_RemainsPendingAndNotifiesAdmin()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var sut = new TicketService(db, new SequenceStubGenerator(1003), assignmentService);

        var noHeadRes = await sut.CreateTicketAsync(
            new CreateTicketRequest(
                "Need new workstation monitor",
                "Requesting a 27-inch monitor for HR onboarding desk.",
                TicketCategory.Hardware,
                TicketPriority.Medium),
            new CurrentUserContext(3, nameof(UserRole.Employee), 4));

        Assert.True(noHeadRes.Succeeded);
        Assert.Equal("Pending", noHeadRes.Data!.ReviewStatus);
        Assert.Equal("Unassigned", noHeadRes.Data.AssignmentState);
        Assert.True(noHeadRes.Data.RequiresReportingHeadResolution);
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientUserId == 30 && n.TicketId == noHeadRes.Data.Id));

        var inactiveHeadRes = await sut.CreateTicketAsync(
            new CreateTicketRequest(
                "Need ERP reporting license",
                "Require read-write license for monthly close exports.",
                TicketCategory.Software,
                TicketPriority.High),
            new CurrentUserContext(4, nameof(UserRole.Employee), 5));

        Assert.True(inactiveHeadRes.Succeeded);
        Assert.Equal("Pending", inactiveHeadRes.Data!.ReviewStatus);
        Assert.Equal("Unassigned", inactiveHeadRes.Data.AssignmentState);
        Assert.True(inactiveHeadRes.Data.RequiresReportingHeadResolution);
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientUserId == 30 && n.TicketId == inactiveHeadRes.Data.Id));
    }

    [Fact]
    public async Task CreateTicketAsync_NonEmployeeValidationAndInactiveDepartment_Fail()
    {
        await using var db = CreateDb();
        var sut = new TicketService(db, new SequenceStubGenerator());

        var nonEmployee = await sut.CreateTicketAsync(
            new CreateTicketRequest("Valid Title", "Valid description text.", TicketCategory.Software, TicketPriority.Low),
            new CurrentUserContext(10, nameof(UserRole.SupportTeam), 1));
        Assert.False(nonEmployee.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, nonEmployee.ErrorType);

        var shortTitle = await sut.CreateTicketAsync(
            new CreateTicketRequest("Hi", "Valid description text.", TicketCategory.Software, TicketPriority.Low),
            new CurrentUserContext(1, nameof(UserRole.Employee), 2));
        Assert.False(shortTitle.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, shortTitle.ErrorType);

        var inactiveDept = await sut.CreateTicketAsync(
            new CreateTicketRequest("Need access", "Need access to finance share.", TicketCategory.Access, TicketPriority.Medium),
            new CurrentUserContext(2, nameof(UserRole.Employee), 3));
        Assert.False(inactiveDept.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, inactiveDept.ErrorType);
    }
}
