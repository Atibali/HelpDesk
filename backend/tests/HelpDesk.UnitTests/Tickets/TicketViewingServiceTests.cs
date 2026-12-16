using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Tickets;

public sealed class TicketViewingServiceTests
{
    private static HelpDeskDbContext CreateSeededDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"TicketViewTest_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );

        db.Departments.AddRange(
            new Department { Id = 1, Code = "IT", Name = "IT", IsActive = true },
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 4 },
            new Department { Id = 3, Code = "HR", Name = "Human Resources", IsActive = true }
        );

        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E1", FullName = "Alice Eng", Email = "alice@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "E2", FullName = "Bob HR", Email = "bob@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 3, IsActive = true },
            new User { Id = 3, EmployeeCode = "S1", FullName = "Sam Support", Email = "sam@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true },
            new User { Id = 4, EmployeeCode = "H1", FullName = "Hannah Head", Email = "hannah@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 5, EmployeeCode = "A1", FullName = "Admin User", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true }
        );

        var baseTime = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

        db.Tickets.AddRange(
            new Ticket
            {
                Id = 101,
                TicketNumber = "TKT-2026-01001",
                Title = "VPN connection drops",
                Description = "Corporate VPN drops every 10 minutes.",
                Category = TicketCategory.Network,
                Priority = TicketPriority.High,
                Status = TicketStatus.Assigned,
                ReviewStatus = ReviewStatus.Approved,
                DepartmentId = 2,
                CreatedByUserId = 1,
                AssignedToUserId = 3,
                CreatedAtUtc = baseTime
            },
            new Ticket
            {
                Id = 102,
                TicketNumber = "TKT-2026-01002",
                Title = "Monitor flickering",
                Description = "Secondary Dell monitor flickers on HDMI.",
                Category = TicketCategory.Hardware,
                Priority = TicketPriority.Low,
                Status = TicketStatus.Open,
                ReviewStatus = ReviewStatus.Pending,
                DepartmentId = 2,
                CreatedByUserId = 1,
                CreatedAtUtc = baseTime.AddHours(1)
            },
            new Ticket
            {
                Id = 103,
                TicketNumber = "TKT-2026-01003",
                Title = "Payroll portal access error",
                Description = "Unable to open payroll reporting view.",
                Category = TicketCategory.Access,
                Priority = TicketPriority.Critical,
                Status = TicketStatus.InProgress,
                ReviewStatus = ReviewStatus.Approved,
                DepartmentId = 3,
                CreatedByUserId = 2,
                AssignedToUserId = 3,
                CreatedAtUtc = baseTime.AddHours(2)
            }
        );

        db.TicketComments.AddRange(
            new TicketComment { Id = 1, TicketId = 101, AuthorUserId = 3, CommentText = "Checking VPN gateway logs.", IsInternalNote = false, CreatedAtUtc = baseTime.AddMinutes(10) },
            new TicketComment { Id = 2, TicketId = 101, AuthorUserId = 3, CommentText = "Internal: suspect firewall timeout.", IsInternalNote = true, CreatedAtUtc = baseTime.AddMinutes(15) }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task GetTicketsAsync_EnforcesRoleVisibilityScopes()
    {
        await using var db = CreateSeededDb();
        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));

        var alice = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var sam = new CurrentUserContext(3, nameof(UserRole.SupportTeam), 1);
        var hannah = new CurrentUserContext(4, nameof(UserRole.ReportingHead), 2);
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 1);

        var aliceRes = await sut.GetTicketsAsync(new TicketFilterQuery(), alice);
        Assert.Equal(2, aliceRes.Data!.TotalCount);
        Assert.All(aliceRes.Data.Items, t => Assert.Equal(1, t.CreatedByUserId));

        var samRes = await sut.GetTicketsAsync(new TicketFilterQuery(), sam);
        Assert.Equal(2, samRes.Data!.TotalCount);
        Assert.All(samRes.Data.Items, t => Assert.Equal(3, t.AssignedToUserId));

        var hannahRes = await sut.GetTicketsAsync(new TicketFilterQuery(), hannah);
        Assert.Equal(2, hannahRes.Data!.TotalCount);
        Assert.All(hannahRes.Data.Items, t => Assert.Equal(2, t.DepartmentId));

        var adminRes = await sut.GetTicketsAsync(new TicketFilterQuery(), admin);
        Assert.Equal(3, adminRes.Data!.TotalCount);
    }

    [Fact]
    public async Task GetTicketsAsync_SupportsSearchFiltersSortingAndPagination()
    {
        await using var db = CreateSeededDb();
        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 1);

        var searchRes = await sut.GetTicketsAsync(new TicketFilterQuery { Search = "payroll" }, admin);
        Assert.Single(searchRes.Data!.Items);
        Assert.Equal("TKT-2026-01003", searchRes.Data.Items[0].TicketNumber);

        var prioritySorted = await sut.GetTicketsAsync(new TicketFilterQuery
        {
            SortBy = "priority",
            SortDir = "desc",
            Page = 1,
            PageSize = 2
        }, admin);

        Assert.Equal(3, prioritySorted.Data!.TotalCount);
        Assert.Equal(2, prioritySorted.Data.TotalPages);
        Assert.True(prioritySorted.Data.HasNextPage);
        Assert.Equal(2, prioritySorted.Data.Items.Count);
        Assert.Equal("Critical", prioritySorted.Data.Items[0].Priority);
        Assert.Equal("High", prioritySorted.Data.Items[1].Priority);
    }

    [Fact]
    public async Task GetTicketByIdAsync_RespectsScopeAndHidesInternalCommentsFromEmployee()
    {
        await using var db = CreateSeededDb();
        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));

        var alice = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var bob = new CurrentUserContext(2, nameof(UserRole.Employee), 3);
        var sam = new CurrentUserContext(3, nameof(UserRole.SupportTeam), 1);

        var forbidden = await sut.GetTicketByIdAsync(101, bob);
        Assert.False(forbidden.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, forbidden.ErrorType);

        var missing = await sut.GetTicketByIdAsync(999, alice);
        Assert.False(missing.Succeeded);
        Assert.Equal(ServiceErrorType.NotFound, missing.ErrorType);

        var aliceDetail = await sut.GetTicketByIdAsync(101, alice);
        Assert.True(aliceDetail.Succeeded);
        Assert.Single(aliceDetail.Data!.Comments);
        Assert.False(aliceDetail.Data.Comments[0].IsInternalNote);
        Assert.True(aliceDetail.Data.CanUploadAttachments);

        var samDetail = await sut.GetTicketByIdAsync(101, sam);
        Assert.True(samDetail.Succeeded);
        Assert.Equal(2, samDetail.Data!.Comments.Count);
    }
}
