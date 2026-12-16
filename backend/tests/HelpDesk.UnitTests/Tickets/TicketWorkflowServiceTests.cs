using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Tickets;

public sealed class TicketWorkflowServiceTests
{
    private static HelpDeskDbContext CreateDb(TicketStatus initialStatus = TicketStatus.Open, int? assignedTo = 3)
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"WorkflowTest_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );
        db.Departments.Add(new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 6 });
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E1", FullName = "Alice", Email = "alice@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 3, EmployeeCode = "S1", FullName = "Sam Support", Email = "sam@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 2, IsActive = true },
            new User { Id = 4, EmployeeCode = "S2", FullName = "Other Support", Email = "s2@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 2, IsActive = true },
            new User { Id = 5, EmployeeCode = "A1", FullName = "Admin", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 2, IsActive = true },
            new User { Id = 6, EmployeeCode = "H1", FullName = "Eng Head", Email = "head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true }
        );
        db.Tickets.Add(new Ticket
        {
            Id = 50,
            TicketNumber = "TKT-2026-01050",
            Title = "Outlook keeps crashing",
            Description = "Outlook closes immediately when opening attachments.",
            Category = TicketCategory.Software,
            Priority = TicketPriority.Medium,
            Status = initialStatus,
            ReviewStatus = ReviewStatus.Pending,
            DepartmentId = 2,
            CreatedByUserId = 1,
            AssignedToUserId = assignedTo
        });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task FullLifecycle_ApprovedTicket_OpenToInProgressResolvedClosedReopened_Works()
    {
        await using var db = CreateDb(TicketStatus.Open, assignedTo: null);
        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var support = new CurrentUserContext(3, nameof(UserRole.SupportTeam), 2);
        var head = new CurrentUserContext(6, nameof(UserRole.ReportingHead), 2);
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 2);

        // Support/Admin cannot start work before Reporting Head approves
        var unapprovedStart = await sut.ChangeStatusAsync(50, new ChangeTicketStatusRequest { TargetStatus = TicketStatus.InProgress }, admin);
        Assert.False(unapprovedStart.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, unapprovedStart.ErrorType);

        // Reporting Head approves intake request
        var approve = await sut.ReviewTicketAsync(50, new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved for support." }, head);
        Assert.True(approve.Succeeded);
        Assert.Equal("Approved", approve.Data!.ReviewStatus);

        // Simulate assigned support member starting and resolving work
        var ticketEntity = await db.Tickets.FindAsync(50);
        ticketEntity!.AssignedToUserId = 3;
        ticketEntity.Status = TicketStatus.Assigned;
        await db.SaveChangesAsync();

        var start = await sut.ChangeStatusAsync(50, new ChangeTicketStatusRequest { TargetStatus = TicketStatus.InProgress }, support);
        Assert.True(start.Succeeded);
        Assert.Equal("InProgress", start.Data!.Status);

        var resolve = await sut.ResolveTicketAsync(50, new ResolveTicketRequest { ResolutionNotes = "Repaired Office profile and cleared cache." }, support);
        Assert.True(resolve.Succeeded);
        Assert.Equal("Resolved", resolve.Data!.Status);
        Assert.Equal("Approved", resolve.Data.ReviewStatus);
        Assert.False(resolve.Data.AvailableActions.CanClose); // Support cannot close tickets
        Assert.False(resolve.Data.AvailableActions.CanReopen);

        var empViewAfterResolve = await sut.GetTicketByIdAsync(50, employee);
        Assert.True(empViewAfterResolve.Data!.AvailableActions.CanClose);

        // Resolved tickets cannot be manually reopened directly (must be closed first)
        var resolvedReopen = await sut.ReopenTicketAsync(50, new ReopenTicketRequest { Reason = "Trying direct reopen before close." }, head);
        Assert.False(resolvedReopen.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, resolvedReopen.ErrorType);

        // Support team cannot close tickets
        var supportClose = await sut.CloseTicketAsync(50, new CloseTicketRequest(), support);
        Assert.False(supportClose.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, supportClose.ErrorType);

        var close = await sut.CloseTicketAsync(50, new CloseTicketRequest { Remarks = "Verified working." }, employee);
        Assert.True(close.Succeeded);
        Assert.Equal("Closed", close.Data!.Status);

        var reopen = await sut.ReopenTicketAsync(50, new ReopenTicketRequest { Reason = "Issue returned after reboot." }, employee);
        Assert.True(reopen.Succeeded);
        Assert.Equal("Reopened", reopen.Data!.Status);
        Assert.Equal("Approved", reopen.Data.ReviewStatus);
        Assert.Equal(1, reopen.Data.ReopenCount);
        Assert.Contains(reopen.Data.Comments, c => c.CommentText.Contains("Issue returned"));
    }

    [Fact]
    public async Task AdminResolvedAndClosedUnassignedTicket_ReturnsResolverWithoutChangingAssignment()
    {
        await using var db = CreateDb(TicketStatus.InProgress, assignedTo: null);
        var ticket = await db.Tickets.FindAsync(50);
        ticket!.ReviewStatus = ReviewStatus.Approved;
        await db.SaveChangesAsync();

        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 2);

        var resolved = await sut.ResolveTicketAsync(
            50,
            new ResolveTicketRequest { ResolutionNotes = "Resolved manually by the administrator." },
            admin);
        Assert.True(resolved.Succeeded);

        var closed = await sut.CloseTicketAsync(
            50,
            new CloseTicketRequest { Remarks = "Closed by admin." },
            admin);
        Assert.True(closed.Succeeded);
        Assert.Equal("Closed", closed.Data!.Status);
        Assert.Null(closed.Data.AssignedToUserId);
        Assert.Equal("Admin", closed.Data.ResolvedByName);

        var result = await sut.GetTicketsAsync(new TicketFilterQuery(), admin);
        Assert.True(result.Succeeded);
        var listedTicket = Assert.Single(result.Data!.Items);
        Assert.Equal("Unassigned", listedTicket.AssignmentState);
        Assert.Equal("Admin", listedTicket.ResolvedByName);
    }

    [Fact]
    public async Task AdminResolvesAssignedTicket_TicketListIncludesAssigneeAndResolver()
    {
        await using var db = CreateDb(TicketStatus.InProgress, assignedTo: 3);
        var ticket = await db.Tickets.FindAsync(50);
        ticket!.ReviewStatus = ReviewStatus.Approved;
        await db.SaveChangesAsync();

        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 2);

        var resolved = await sut.ResolveTicketAsync(
            50,
            new ResolveTicketRequest { ResolutionNotes = "Resolved manually by the administrator." },
            admin);
        Assert.True(resolved.Succeeded);

        var closed = await sut.CloseTicketAsync(
            50,
            new CloseTicketRequest { Remarks = "Closed by admin." },
            admin);
        Assert.True(closed.Succeeded);

        var result = await sut.GetTicketsAsync(new TicketFilterQuery(), admin);
        Assert.True(result.Succeeded);
        var listedTicket = Assert.Single(result.Data!.Items);
        Assert.Equal("Sam Support", listedTicket.AssignedToName);
        Assert.Equal("Admin", listedTicket.ResolvedByName);
    }

    [Fact]
    public async Task InvalidTransitions_AreRejected()
    {
        await using var db = CreateDb(TicketStatus.Open, assignedTo: 3);
        var ticket = await db.Tickets.FindAsync(50);
        ticket!.ReviewStatus = ReviewStatus.Approved;
        await db.SaveChangesAsync();

        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var support = new CurrentUserContext(3, nameof(UserRole.SupportTeam), 2);
        var admin = new CurrentUserContext(5, nameof(UserRole.Admin), 2);

        // Open -> Resolved directly is invalid
        var openToResolved = await sut.ResolveTicketAsync(50, new ResolveTicketRequest { ResolutionNotes = "Skipping in progress." }, support);
        Assert.False(openToResolved.Succeeded);

        // Move Open -> InProgress -> Resolved, then try Resolved -> InProgress (invalid, must reopen)
        await sut.ChangeStatusAsync(50, new ChangeTicketStatusRequest { TargetStatus = TicketStatus.InProgress }, support);
        await sut.ResolveTicketAsync(50, new ResolveTicketRequest { ResolutionNotes = "Fixed." }, support);

        var resolvedToInProgress = await sut.ChangeStatusAsync(50, new ChangeTicketStatusRequest { TargetStatus = TicketStatus.InProgress }, admin);
        Assert.False(resolvedToInProgress.Succeeded);
    }

    [Fact]
    public async Task Permissions_EmployeeCannotResolve_UnassignedSupportDenied()
    {
        await using var db = CreateDb(TicketStatus.InProgress, assignedTo: 3);
        var ticket = await db.Tickets.FindAsync(50);
        ticket!.ReviewStatus = ReviewStatus.Approved;
        await db.SaveChangesAsync();

        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var otherSupport = new CurrentUserContext(4, nameof(UserRole.SupportTeam), 2);

        var empResolve = await sut.ResolveTicketAsync(50, new ResolveTicketRequest { ResolutionNotes = "Trying to self-resolve." }, employee);
        Assert.False(empResolve.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, empResolve.ErrorType);

        var otherStart = await sut.ChangeStatusAsync(50, new ChangeTicketStatusRequest { TargetStatus = TicketStatus.Assigned }, otherSupport);
        Assert.False(otherStart.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, otherStart.ErrorType);
    }

    [Fact]
    public async Task UpdateTicketAndAddComment_RecordsAuditLogs()
    {
        await using var db = CreateDb(TicketStatus.Open, assignedTo: 3);
        var sut = new TicketService(db, new SqlTicketNumberGenerator(db));
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var updated = await sut.UpdateTicketAsync(50, new UpdateTicketRequest
        {
            Title = "Outlook crashes on PDF preview",
            Description = "Updated details: crashes whenever opening PDF attachments.",
            Category = TicketCategory.Software,
            Priority = TicketPriority.High
        }, employee);

        Assert.True(updated.Succeeded);
        Assert.Equal("High", updated.Data!.Priority);

        var comment = await sut.AddCommentAsync(50, new AddCommentRequest
        {
            CommentText = "Attached crash dump.",
            IsInternalNote = true // Employees cannot create internal notes; forced to false
        }, employee);

        Assert.True(comment.Succeeded);
        Assert.False(comment.Data!.IsInternalNote);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.ActionType == AuditActionType.PriorityChanged));
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.ActionType == AuditActionType.CommentAdded));
    }
}
