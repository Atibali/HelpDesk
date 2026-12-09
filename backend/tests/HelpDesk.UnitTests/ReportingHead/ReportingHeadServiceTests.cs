using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.ReportingHead;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.ReportingHead;

public sealed class ReportingHeadServiceTests
{
    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"ReportingHead_{Guid.NewGuid()}")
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
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E-ENG", FullName = "Eng Emp", Email = "e.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "E-IT", FullName = "IT Emp", Email = "e.it@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 1, IsActive = true },
            new User { Id = 3, EmployeeCode = "H-ENG", FullName = "Eng Head", Email = "h.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 4, EmployeeCode = "ADM", FullName = "Admin", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User { Id = 5, EmployeeCode = "SUP", FullName = "Support", Email = "sup@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true }
        );
        db.Tickets.AddRange(
            new Ticket
            {
                Id = 10,
                TicketNumber = "TKT-2026-01010",
                Title = "Need Docker Desktop license",
                Description = "Engineering workstation requires Docker Desktop Pro license.",
                Category = TicketCategory.Software,
                Priority = TicketPriority.Medium,
                Status = TicketStatus.Open,
                ReviewStatus = ReviewStatus.Pending,
                DepartmentId = 2,
                CreatedByUserId = 1
            },
            new Ticket
            {
                Id = 11,
                TicketNumber = "TKT-2026-01011",
                Title = "Replace IT monitor",
                Description = "IT office display flickers intermittently.",
                Category = TicketCategory.Hardware,
                Priority = TicketPriority.Low,
                Status = TicketStatus.Open,
                ReviewStatus = ReviewStatus.Pending,
                DepartmentId = 1,
                CreatedByUserId = 2
            }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task GetDashboardAsync_ReportingHead_ScopesToOwnDepartmentAndBlocksOtherDepartment()
    {
        await using var db = CreateDb();
        var sut = new ReportingHeadService(db);
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);

        var dashboard = await sut.GetDashboardAsync(engHead);
        Assert.True(dashboard.Succeeded);
        Assert.Equal("ENG", dashboard.Data!.Summary.DepartmentCode);
        Assert.Equal(1, dashboard.Data.Summary.TotalTickets);
        Assert.Equal(0, dashboard.Data.Summary.PendingReviewCount);
        Assert.Single(dashboard.Data.Tickets);
        Assert.Equal("TKT-2026-01010", dashboard.Data.Tickets[0].TicketNumber);
        Assert.False(dashboard.Data.Tickets[0].CanReview);

        var ticket = await db.Tickets.FindAsync(10);
        ticket!.Status = TicketStatus.Resolved;
        await db.SaveChangesAsync();

        var resolvedDashboard = await sut.GetDashboardAsync(engHead);
        Assert.Equal(1, resolvedDashboard.Data!.Summary.PendingReviewCount);
        Assert.True(resolvedDashboard.Data.Tickets[0].CanReview);

        var crossDept = await sut.GetDashboardAsync(engHead, departmentId: 1);
        Assert.False(crossDept.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, crossDept.ErrorType);
    }

    [Fact]
    public async Task ReviewTicketAsync_UnresolvedRejectedAndResolvedApproveReject_Works()
    {
        await using var db = CreateDb();
        var ticketService = new TicketService(db, new SqlTicketNumberGenerator(db));
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);

        // Cannot review before Support resolves the ticket
        var unresolved = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved },
            engHead);
        Assert.False(unresolved.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, unresolved.ErrorType);

        var ticket = await db.Tickets.FindAsync(10);
        ticket!.Status = TicketStatus.Resolved;
        await db.SaveChangesAsync();

        var approved = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved for Q4 tooling budget." },
            engHead);

        Assert.True(approved.Succeeded);
        Assert.Equal("Approved", approved.Data!.ReviewStatus);
        Assert.Equal("Eng Head", approved.Data.ReviewedByName);
        Assert.Equal("Approved for Q4 tooling budget.", approved.Data.ReviewRemarks);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.TicketId == 10 && a.ActionType == AuditActionType.Reviewed));

        var rejected = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "Superseded by team license pool." },
            engHead);

        Assert.True(rejected.Succeeded);
        Assert.Equal("Rejected", rejected.Data!.ReviewStatus);
        Assert.Equal("Reopened", rejected.Data.Status);
    }

    [Fact]
    public async Task ReviewTicketAsync_CrossDepartmentOrShortRejectRemarks_Fails()
    {
        await using var db = CreateDb();
        var ticketService = new TicketService(db, new SqlTicketNumberGenerator(db));
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var crossDept = await ticketService.ReviewTicketAsync(
            11,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved },
            engHead);
        Assert.False(crossDept.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, crossDept.ErrorType);

        var empAttempt = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved },
            employee);
        Assert.False(empAttempt.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, empAttempt.ErrorType);

        var shortReject = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "No" },
            engHead);
        Assert.False(shortReject.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, shortReject.ErrorType);
    }

    [Fact]
    public async Task RejectingResolvedTicket_ReopensTicketResetsReviewOnReResolveAndAllowsApproveAndClose()
    {
        await using var db = CreateDb();
        var ticket = await db.Tickets.FindAsync(10);
        ticket!.AssignedToUserId = 5;
        ticket.Status = TicketStatus.InProgress;
        await db.SaveChangesAsync();

        var ticketService = new TicketService(db, new SqlTicketNumberGenerator(db));
        var support = new CurrentUserContext(5, nameof(UserRole.SupportTeam), 1);
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);
        var admin = new CurrentUserContext(4, nameof(UserRole.Admin), 1);

        var resolved = await ticketService.ResolveTicketAsync(
            10,
            new ResolveTicketRequest { ResolutionNotes = "Installed community edition first." },
            support);
        Assert.True(resolved.Succeeded);
        Assert.Equal("Resolved", resolved.Data!.Status);

        // Reporting Head rejects the Resolved ticket -> must transition back to Reopened (not remain Resolved)
        var rejected = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "Need Docker Desktop Pro license, not CE." },
            engHead);
        Assert.True(rejected.Succeeded);
        Assert.Equal("Rejected", rejected.Data!.ReviewStatus);
        Assert.Equal("Reopened", rejected.Data.Status);
        Assert.Equal(1, rejected.Data.ReopenCount);
        Assert.False(rejected.Data.AvailableActions.CanClose);

        // Neither Support nor Admin can close a rejected/reopened ticket
        var adminCloseRejected = await ticketService.CloseTicketAsync(10, new CloseTicketRequest(), admin);
        Assert.False(adminCloseRejected.Succeeded);

        // Support fixes and re-resolves -> ReviewStatus resets to Pending for re-approval
        var reResolved = await ticketService.ResolveTicketAsync(
            10,
            new ResolveTicketRequest { ResolutionNotes = "Applied Docker Desktop Pro license key." },
            support);
        Assert.True(reResolved.Succeeded);
        Assert.Equal("Resolved", reResolved.Data!.Status);
        Assert.Equal("Pending", reResolved.Data.ReviewStatus);

        // Reporting Head approves and closes in one action
        var approvedAndClosed = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Verified Pro license active.", CloseTicket = true },
            engHead);
        Assert.True(approvedAndClosed.Succeeded);
        Assert.Equal("Approved", approvedAndClosed.Data!.ReviewStatus);
        Assert.Equal("Closed", approvedAndClosed.Data.Status);

        // Employee reopens closed ticket -> Support resolves again -> ReviewStatus must be Pending (not stale Approved)
        var reopenedAfterClose = await ticketService.ReopenTicketAsync(
            10,
            new ReopenTicketRequest { Reason = "License expired after restart." },
            new CurrentUserContext(1, nameof(UserRole.Employee), 2));
        Assert.True(reopenedAfterClose.Succeeded);
        Assert.Equal("Pending", reopenedAfterClose.Data!.ReviewStatus);

        var reResolvedAfterClose = await ticketService.ResolveTicketAsync(
            10,
            new ResolveTicketRequest { ResolutionNotes = "Re-activated annual license key." },
            support);
        Assert.True(reResolvedAfterClose.Succeeded);
        Assert.Equal("Resolved", reResolvedAfterClose.Data!.Status);
        Assert.Equal("Pending", reResolvedAfterClose.Data.ReviewStatus);

        var dashboardAfterReResolve = await new ReportingHeadService(db).GetDashboardAsync(engHead);
        Assert.Equal(1, dashboardAfterReResolve.Data!.Summary.PendingReviewCount);
    }
}
