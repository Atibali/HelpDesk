using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Notifications;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.ReportingHead;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.ReportingHead;

public sealed class ReportingHeadServiceTests
{
    private sealed class SequenceStubGenerator(int start = 2001) : ITicketNumberGenerator
    {
        private int _next = start;
        public Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
            => Task.FromResult($"TKT-{utcNow.Year}-{_next++:D5}");
    }

    private sealed class SpyAssignmentService(ITicketAssignmentService inner) : ITicketAssignmentService
    {
        public int TryAssignCallCount { get; private set; }

        public Task<bool> TryAssignTicketAsync(
            Ticket ticket,
            int? previousAssignedUserId = null,
            bool isReassignment = false,
            CancellationToken cancellationToken = default)
        {
            TryAssignCallCount++;
            return inner.TryAssignTicketAsync(ticket, previousAssignedUserId, isReassignment, cancellationToken);
        }

        public Task<ServiceResult<QueueProcessResultDto>> ProcessWaitingQueueAsync(CancellationToken cancellationToken = default)
            => inner.ProcessWaitingQueueAsync(cancellationToken);

        public Task<ServiceResult<AssignmentQueueOverviewDto>> GetQueueOverviewAsync(
            int queuedPage = 1,
            int queuedPageSize = 10,
            int recentLogsPage = 1,
            int recentLogsPageSize = 10,
            CancellationToken cancellationToken = default,
            bool includeRecentLogs = true)
            => inner.GetQueueOverviewAsync(queuedPage, queuedPageSize, recentLogsPage, recentLogsPageSize, cancellationToken, includeRecentLogs);
    }

    private sealed class FailingNotificationService : INotificationService
    {
        public Task<ServiceResult<NotificationSummaryDto>> GetMyNotificationsAsync(int userId, bool unreadOnly = false, int take = 30, int page = 1, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<ServiceResult<NotificationSummaryDto>> MarkAsReadAsync(int notificationId, int userId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<ServiceResult<NotificationSummaryDto>> MarkAllAsReadAsync(int userId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task SendTicketNotificationsAsync(
            int ticketId,
            IEnumerable<int?> recipientIds,
            int excludeUserId,
            NotificationEventType eventType,
            string title,
            string message,
            DateTime whenUtc,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Simulated notification delivery failure.");
        }
    }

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
            new Department { Id = 1, Code = "IT", Name = "Information Technology", IsActive = true, ReportingHeadId = 7 },
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 3 }
        );
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = "3" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E-ENG", FullName = "Eng Emp", Email = "e.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "E-IT", FullName = "IT Emp", Email = "e.it@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 1, IsActive = true },
            new User { Id = 3, EmployeeCode = "H-ENG", FullName = "Eng Head", Email = "h.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 4, EmployeeCode = "ADM", FullName = "Admin", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User
            {
                Id = 5, EmployeeCode = "SUP", FullName = "Alex Support", Email = "sup@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 5, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 3,
                    Skills = Enum.GetValues<TicketCategory>().Select(c => new SupportMemberSkill { Category = c }).ToList()
                }
            },
            new User { Id = 6, EmployeeCode = "H-UNASSIGNED", FullName = "Other Eng Head", Email = "h2.eng@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 7, EmployeeCode = "H-IT", FullName = "IT Head", Email = "h.it@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 1, IsActive = true }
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
    public async Task GetDashboardAsync_ReportingHead_ShowsPendingApprovalsAndScopesByDepartmentReportingHeadId()
    {
        await using var db = CreateDb();
        var sut = new ReportingHeadService(db);
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);
        var unassignedEngHead = new CurrentUserContext(6, nameof(UserRole.ReportingHead), 2);
        var admin = new CurrentUserContext(4, nameof(UserRole.Admin), 1);

        var dashboard = await sut.GetDashboardAsync(engHead);
        Assert.True(dashboard.Succeeded);
        Assert.Equal("ENG", dashboard.Data!.Summary.DepartmentCode);
        Assert.Equal(1, dashboard.Data.Summary.TotalTickets);
        Assert.Equal(1, dashboard.Data.Summary.PendingReviewCount);
        Assert.Single(dashboard.Data.Tickets);
        Assert.Equal("TKT-2026-01010", dashboard.Data.Tickets[0].TicketNumber);
        Assert.True(dashboard.Data.Tickets[0].CanReview);

        // Admin can view department approval details, but CanReview must be false
        var adminView = await sut.GetDashboardAsync(admin, departmentId: 2);
        Assert.True(adminView.Succeeded);
        Assert.False(adminView.Data!.Tickets[0].CanReview);

        // Cross-department access blocked
        var crossDept = await sut.GetDashboardAsync(engHead, departmentId: 1);
        Assert.False(crossDept.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, crossDept.ErrorType);

        // User with ReportingHead role in same User.DepartmentId but NOT Department.ReportingHeadId is blocked
        var notAssignedHead = await sut.GetDashboardAsync(unassignedEngHead);
        Assert.False(notAssignedHead.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, notAssignedHead.ErrorType);
    }

    [Fact]
    public async Task ApproveTicket_RecordsApprovalTriggersAssignmentOnceAndBlocksDuplicates()
    {
        await using var db = CreateDb();
        var spyAssign = new SpyAssignmentService(new TicketAssignmentService(db));
        var ticketService = new TicketService(db, new SequenceStubGenerator(), spyAssign);
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);

        var approved = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved for Q4 tooling budget." },
            engHead);

        Assert.True(approved.Succeeded);
        Assert.Equal("Approved", approved.Data!.ReviewStatus);
        Assert.Equal(3, approved.Data.ReviewedByUserId);
        Assert.Equal("Eng Head", approved.Data.ReviewedByName);
        Assert.NotNull(approved.Data.ReviewedAtUtc);
        Assert.Equal("Approved for Q4 tooling budget.", approved.Data.ReviewRemarks);
        Assert.False(approved.Data.AvailableActions.CanReview);

        // Assignment triggered after approval
        Assert.Equal(1, spyAssign.TryAssignCallCount);
        Assert.Equal("Assigned", approved.Data.Status);
        Assert.Equal(5, approved.Data.AssignedToUserId);
        Assert.Equal("Alex Support", approved.Data.AssignedToName);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.TicketId == 10 && a.ActionType == AuditActionType.Reviewed));
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientUserId == 1 && n.TicketId == 10 && n.EventType == NotificationEventType.TicketReviewed));

        // Duplicate approval or post-approval rejection must fail with Conflict and never re-trigger assignment
        var dupApprove = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Duplicate approve" },
            engHead);
        Assert.False(dupApprove.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, dupApprove.ErrorType);

        var postApproveReject = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "Trying to reject after approval" },
            engHead);
        Assert.False(postApproveReject.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, postApproveReject.ErrorType);
        Assert.Equal(1, spyAssign.TryAssignCallCount);
    }

    [Fact]
    public async Task RejectTicket_ClosesTicketStoresReasonNotifiesEmployeePreventsAssignmentAndAllowsNewRequest()
    {
        await using var db = CreateDb();
        var spyAssign = new SpyAssignmentService(new TicketAssignmentService(db));
        var ticketService = new TicketService(db, new SequenceStubGenerator(), spyAssign);
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var rejected = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "Superseded by team license pool." },
            engHead);

        Assert.True(rejected.Succeeded);
        Assert.Equal("Rejected", rejected.Data!.ReviewStatus);
        Assert.Equal("Closed", rejected.Data.Status);
        Assert.Equal("Eng Head", rejected.Data.ClosedByName);
        Assert.NotNull(rejected.Data.ClosedAtUtc);
        Assert.Equal("Eng Head", rejected.Data.ReviewedByName);
        Assert.Null(rejected.Data.AssignedToUserId);
        Assert.False(rejected.Data.IsQueuedForAssignment);
        Assert.Equal("Superseded by team license pool.", rejected.Data.ReviewRemarks);
        Assert.False(rejected.Data.AvailableActions.CanReopen);
        Assert.False(rejected.Data.AvailableActions.CanClose);
        Assert.False(rejected.Data.AvailableActions.CanComment);
        Assert.False(rejected.Data.AvailableActions.CanUpdateDetails);
        Assert.Equal(0, spyAssign.TryAssignCallCount);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.TicketId == 10 && a.ActionType == AuditActionType.Reviewed));
        Assert.True(await db.TicketAuditLogs.AnyAsync(a =>
            a.TicketId == 10 &&
            a.ActionType == AuditActionType.Closed &&
            a.OldValue == nameof(TicketStatus.Open) &&
            a.NewValue == nameof(TicketStatus.Closed)));
        Assert.True(await db.Notifications.AnyAsync(n =>
            n.RecipientUserId == 1 &&
            n.TicketId == 10 &&
            n.EventType == NotificationEventType.TicketReviewed &&
            n.Message.Contains("Superseded by team license pool.")));

        var listResult = await ticketService.GetTicketsAsync(new TicketFilterQuery(), employee);
        Assert.True(listResult.Succeeded);
        var listed = Assert.Single(listResult.Data!.Items);
        Assert.Equal("Closed", listed.Status);
        Assert.Equal("Rejected", listed.ReviewStatus);
        Assert.Equal("Eng Head", listed.ReviewedByName);

        var reopenBlocked = await ticketService.ReopenTicketAsync(
            10,
            new ReopenTicketRequest { Reason = "Trying to reopen rejected ticket." },
            employee);
        Assert.False(reopenBlocked.Succeeded);

        // Duplicate rejection blocked
        var dupReject = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "Second rejection attempt." },
            engHead);
        Assert.False(dupReject.Succeeded);
        Assert.Equal(ServiceErrorType.Conflict, dupReject.ErrorType);

        // Employee can submit a fresh ticket after rejection
        var newTicket = await ticketService.CreateTicketAsync(
            new CreateTicketRequest(
                "Request standard IDE license",
                "Submitting updated request using approved standard IDE.",
                TicketCategory.Software,
                TicketPriority.Medium),
            employee);

        Assert.True(newTicket.Succeeded);
        Assert.Equal("Pending", newTicket.Data!.ReviewStatus);
        Assert.Equal("Open", newTicket.Data.Status);
    }

    [Fact]
    public async Task ReviewTicketAsync_AuthorizationAndValidationGuards_Enforced()
    {
        await using var db = CreateDb();
        var ticketService = new TicketService(db, new SequenceStubGenerator());
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);
        var unassignedEngHead = new CurrentUserContext(6, nameof(UserRole.ReportingHead), 2);
        var employee = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var support = new CurrentUserContext(5, nameof(UserRole.SupportTeam), 1);
        var admin = new CurrentUserContext(4, nameof(UserRole.Admin), 1);

        // Cross-department Reporting Head denied
        var crossDept = await ticketService.ReviewTicketAsync(
            11,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved },
            engHead);
        Assert.False(crossDept.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, crossDept.ErrorType);

        // ReportingHead in same User.DepartmentId without Department.ReportingHeadId denied
        var nonAssignedHead = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved },
            unassignedEngHead);
        Assert.False(nonAssignedHead.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, nonAssignedHead.ErrorType);

        // Employee, SupportTeam, and Admin all denied
        Assert.Equal(ServiceErrorType.Forbidden, (await ticketService.ReviewTicketAsync(10, new ReviewTicketRequest { Decision = ReviewStatus.Approved }, employee)).ErrorType);
        Assert.Equal(ServiceErrorType.Forbidden, (await ticketService.ReviewTicketAsync(10, new ReviewTicketRequest { Decision = ReviewStatus.Approved }, support)).ErrorType);
        Assert.Equal(ServiceErrorType.Forbidden, (await ticketService.ReviewTicketAsync(10, new ReviewTicketRequest { Decision = ReviewStatus.Approved }, admin)).ErrorType);

        // Rejection without valid reason fails validation
        var emptyReject = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "   " },
            engHead);
        Assert.False(emptyReject.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, emptyReject.ErrorType);

        var shortReject = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Rejected, Remarks = "No" },
            engHead);
        Assert.False(shortReject.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, shortReject.ErrorType);
    }

    [Fact]
    public async Task ApproveTicket_WhenNotificationFails_ApprovalAndAssignmentStillPersist()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var ticketService = new TicketService(
            db,
            new SequenceStubGenerator(),
            assignmentService,
            new FailingNotificationService());
        var engHead = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);

        var result = await ticketService.ReviewTicketAsync(
            10,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved despite notification error." },
            engHead);

        Assert.True(result.Succeeded);
        Assert.Equal("Approved", result.Data!.ReviewStatus);
        Assert.Equal(5, result.Data.AssignedToUserId);

        var persisted = await db.Tickets.AsNoTracking().FirstAsync(t => t.Id == 10);
        Assert.Equal(ReviewStatus.Approved, persisted.ReviewStatus);
        Assert.Equal(3, persisted.ReviewedByUserId);
        Assert.Equal(5, persisted.AssignedToUserId);
        Assert.True(await db.TicketAuditLogs.AnyAsync(a => a.TicketId == 10 && a.ActionType == AuditActionType.Reviewed));
    }
}
