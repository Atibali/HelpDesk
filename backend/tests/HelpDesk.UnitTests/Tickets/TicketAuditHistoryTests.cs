using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Tickets;

public sealed class TicketAuditHistoryTests
{
    private static HelpDeskDbContext CreateSeededDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"AuditHistoryTest_{Guid.NewGuid()}")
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
            new User { Id = 3, EmployeeCode = "S1", FullName = "Sam Support", Email = "sam@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 2, IsActive = true },
            new User { Id = 4, EmployeeCode = "H1", FullName = "Hannah Head", Email = "hannah@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 5, EmployeeCode = "A1", FullName = "Admin User", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User { Id = 6, EmployeeCode = "S2", FullName = "Other Support", Email = "s2@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 2, IsActive = true }
        );

        db.SupportProfiles.Add(new SupportProfile
        {
            UserId = 3,
            MaxActiveTickets = 5,
            IsAvailable = true,
            IsEligibleForAutoAssign = true,
            Skills = new List<SupportMemberSkill>
            {
                new() { Category = TicketCategory.Software },
                new() { Category = TicketCategory.Network }
            }
        });

        db.SaveChanges();
        return db;
    }

    private sealed class FixedTicketNumberGenerator : ITicketNumberGenerator
    {
        public Task<string> NextTicketNumberAsync(DateTime createdAtUtc, CancellationToken cancellationToken = default)
            => Task.FromResult("TKT-2026-09001");
    }

    private static TicketService CreateService(HelpDeskDbContext db)
    {
        var assignmentService = new TicketAssignmentService(db);
        return new TicketService(db, new FixedTicketNumberGenerator(), assignmentService);
    }

    private static CurrentUserContext UserCtx(int id, UserRole role, int? deptId = null) =>
        new(id, role.ToString(), deptId);

    [Fact]
    public async Task FullLifecycle_CapturesChronologicalAuditEvents_AndFiltersRestrictedForEmployee()
    {
        await using var db = CreateSeededDb();
        var service = CreateService(db);

        var alice = UserCtx(1, UserRole.Employee, 2);
        var head = UserCtx(4, UserRole.ReportingHead, 2);
        var support = UserCtx(3, UserRole.SupportTeam, 2);
        var admin = UserCtx(5, UserRole.Admin, 1);

        // 1. Create
        var createRes = await service.CreateTicketAsync(new CreateTicketRequest(
            "IDE build fails on VPN",
            "Docker build fails when connected to corporate VPN.",
            TicketCategory.Software,
            TicketPriority.Medium), alice);
        Assert.True(createRes.Succeeded);
        var ticketId = createRes.Data!.Id;

        // 2. Approve (triggers auto-assignment to Sam Support)
        var reviewRes = await service.ReviewTicketAsync(ticketId, new ReviewTicketRequest
        {
            Decision = ReviewStatus.Approved,
            Remarks = "Approved for engineering support."
        }, head);
        Assert.True(reviewRes.Succeeded);
        Assert.Equal(3, reviewRes.Data!.AssignedToUserId);

        // 3. Priority change by Admin
        var updateRes = await service.UpdateTicketAsync(ticketId, new UpdateTicketRequest
        {
            Title = "IDE build fails on VPN",
            Description = "Docker build fails when connected to corporate VPN.",
            Category = TicketCategory.Software,
            Priority = TicketPriority.High
        }, admin);
        Assert.True(updateRes.Succeeded);

        // 4. Status change to InProgress by assigned support
        var statusRes = await service.ChangeStatusAsync(ticketId, new ChangeTicketStatusRequest
        {
            TargetStatus = TicketStatus.InProgress,
            Note = "Investigating DNS resolution."
        }, support);
        Assert.True(statusRes.Succeeded);

        // 5. Public comment + Internal note
        var pubComment = await service.AddCommentAsync(ticketId, new AddCommentRequest
        {
            CommentText = "Please share your VPN client version.",
            IsInternalNote = false
        }, support);
        Assert.True(pubComment.Succeeded);

        var internalComment = await service.AddCommentAsync(ticketId, new AddCommentRequest
        {
            CommentText = "Internal: firewall rule 42 looks misconfigured.",
            IsInternalNote = true
        }, support);
        Assert.True(internalComment.Succeeded);

        // 6. Resolve
        var resolveRes = await service.ResolveTicketAsync(ticketId, new ResolveTicketRequest
        {
            ResolutionNotes = "Updated split-tunnel DNS configuration."
        }, support);
        Assert.True(resolveRes.Succeeded);

        // 7. Close by Admin
        var closeRes = await service.CloseTicketAsync(ticketId, new CloseTicketRequest
        {
            Remarks = "Confirmed resolved."
        }, admin);
        Assert.True(closeRes.Succeeded);

        // 8. Reopen by creator
        var reopenRes = await service.ReopenTicketAsync(ticketId, new ReopenTicketRequest
        {
            Reason = "Issue still occurs after reconnect."
        }, alice);
        Assert.True(reopenRes.Succeeded);

        // Admin sees all events including restricted internal note audit entry
        var adminHistory = await service.GetTicketHistoryAsync(
            ticketId,
            new TicketAuditLogFilterQuery { Page = 1, PageSize = 50 },
            admin);
        Assert.True(adminHistory.Succeeded);
        var adminItems = adminHistory.Data!.Items;
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Created));
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Reviewed) && i.NewValue == nameof(ReviewStatus.Approved));
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Assigned) && i.NewValue == "Sam Support");
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.PriorityChanged) && i.OldValue == "Medium" && i.NewValue == "High");
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.StatusChanged) && i.OldValue == "Assigned" && i.NewValue == "InProgress");
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.CommentAdded) && i.IsRestricted);
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Resolved));
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Reopened));
        Assert.Contains(adminItems, i => i.ActionType == nameof(AuditActionType.Closed));

        // Verify chronological ordering
        for (var idx = 1; idx < adminItems.Count; idx++)
        {
            Assert.True(adminItems[idx].CreatedAtUtc >= adminItems[idx - 1].CreatedAtUtc);
        }

        // Employee sees non-restricted events only
        var empHistory = await service.GetTicketHistoryAsync(
            ticketId,
            new TicketAuditLogFilterQuery { Page = 1, PageSize = 50 },
            alice);
        Assert.True(empHistory.Succeeded);
        Assert.DoesNotContain(empHistory.Data!.Items, i => i.IsRestricted);
        Assert.Equal(adminItems.Count(i => !i.IsRestricted), empHistory.Data.TotalCount);
    }

    [Fact]
    public async Task GetTicketHistory_SupportsPaginationAndFiltering()
    {
        await using var db = CreateSeededDb();
        var service = CreateService(db);
        var admin = UserCtx(5, UserRole.Admin, 1);

        var baseTime = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
        db.Tickets.Add(new Ticket
        {
            Id = 200,
            TicketNumber = "TKT-2026-02000",
            Title = "Test pagination ticket",
            Description = "Testing pagination and filtering on audit logs.",
            Category = TicketCategory.Network,
            Priority = TicketPriority.Medium,
            Status = TicketStatus.Open,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1,
            AssignedToUserId = 3,
            CreatedAtUtc = baseTime
        });

        db.TicketAuditLogs.AddRange(
            new TicketAuditLog { TicketId = 200, TicketNumber = "TKT-2026-02000", ActorUserId = 1, ActorName = "Alice Eng", ActorRole = "Employee", ActionType = AuditActionType.Created, Notes = "Created", CreatedAtUtc = baseTime },
            new TicketAuditLog { TicketId = 200, TicketNumber = "TKT-2026-02000", ActorUserId = 4, ActorName = "Hannah Head", ActorRole = "ReportingHead", ActionType = AuditActionType.Reviewed, FieldName = "ReviewStatus", OldValue = "Pending", NewValue = "Approved", Notes = "Looks good", CreatedAtUtc = baseTime.AddMinutes(5) },
            new TicketAuditLog { TicketId = 200, TicketNumber = "TKT-2026-02000", ActorUserId = null, ActorName = "System (Auto-Assignment)", ActorRole = "System", ActionType = AuditActionType.Assigned, FieldName = "AssignedToUserId", NewValue = "Sam Support", Notes = "Auto-assigned", CreatedAtUtc = baseTime.AddMinutes(6) },
            new TicketAuditLog { TicketId = 200, TicketNumber = "TKT-2026-02000", ActorUserId = 3, ActorName = "Sam Support", ActorRole = "SupportTeam", ActionType = AuditActionType.StatusChanged, FieldName = "Status", OldValue = "Assigned", NewValue = "InProgress", Notes = "Starting work", CreatedAtUtc = baseTime.AddMinutes(10) },
            new TicketAuditLog { TicketId = 200, TicketNumber = "TKT-2026-02000", ActorUserId = 3, ActorName = "Sam Support", ActorRole = "SupportTeam", ActionType = AuditActionType.Resolved, FieldName = "Status", OldValue = "InProgress", NewValue = "Resolved", Notes = "Fixed DNS", CreatedAtUtc = baseTime.AddMinutes(20) }
        );
        await db.SaveChangesAsync();

        // Pagination
        var page1 = await service.GetTicketHistoryAsync(200, new TicketAuditLogFilterQuery { Page = 1, PageSize = 2 }, admin);
        Assert.True(page1.Succeeded);
        Assert.Equal(5, page1.Data!.TotalCount);
        Assert.Equal(3, page1.Data.TotalPages);
        Assert.Equal(2, page1.Data.Items.Count);
        Assert.True(page1.Data.HasNextPage);
        Assert.False(page1.Data.HasPreviousPage);
        Assert.Equal("Created", page1.Data.Items[0].ActionType);

        // Desc sort
        var descPage1 = await service.GetTicketHistoryAsync(200, new TicketAuditLogFilterQuery { Page = 1, PageSize = 2, SortDir = "desc" }, admin);
        Assert.True(descPage1.Succeeded);
        Assert.Equal("Resolved", descPage1.Data!.Items[0].ActionType);

        // ActionType filter
        var statusOnly = await service.GetTicketHistoryAsync(200, new TicketAuditLogFilterQuery { ActionType = AuditActionType.StatusChanged }, admin);
        Assert.True(statusOnly.Succeeded);
        Assert.Single(statusOnly.Data!.Items);
        Assert.Equal("InProgress", statusOnly.Data.Items[0].NewValue);

        // Search filter
        var searchDns = await service.GetTicketHistoryAsync(200, new TicketAuditLogFilterQuery { Search = "dns" }, admin);
        Assert.True(searchDns.Succeeded);
        Assert.Single(searchDns.Data!.Items);
        Assert.Equal("Resolved", searchDns.Data.Items[0].ActionType);

        // Date range filter
        var range = await service.GetTicketHistoryAsync(200, new TicketAuditLogFilterQuery
        {
            FromUtc = baseTime.AddMinutes(5),
            ToUtc = baseTime.AddMinutes(10)
        }, admin);
        Assert.True(range.Succeeded);
        Assert.Equal(3, range.Data!.TotalCount);
    }

    [Fact]
    public async Task GetTicketHistory_EnforcesRoleBasedTicketAccess()
    {
        await using var db = CreateSeededDb();
        var service = CreateService(db);

        db.Tickets.Add(new Ticket
        {
            Id = 300,
            TicketNumber = "TKT-2026-03000",
            Title = "Scoped ticket",
            Description = "Testing role-based access to ticket history.",
            Category = TicketCategory.Hardware,
            Priority = TicketPriority.Low,
            Status = TicketStatus.Assigned,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1,
            AssignedToUserId = 3,
            CreatedAtUtc = DateTime.UtcNow
        });
        db.TicketAuditLogs.Add(new TicketAuditLog
        {
            TicketId = 300,
            TicketNumber = "TKT-2026-03000",
            ActorUserId = 3,
            ActorName = "Sam Support",
            ActorRole = "SupportTeam",
            ActionType = AuditActionType.CommentAdded,
            Notes = "Internal note added.",
            IsRestricted = true,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        // Other employee -> Forbidden
        var otherEmp = await service.GetTicketHistoryAsync(300, new TicketAuditLogFilterQuery(), UserCtx(2, UserRole.Employee, 3));
        Assert.False(otherEmp.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, otherEmp.ErrorType);

        // Unassigned support -> Forbidden
        var otherSup = await service.GetTicketHistoryAsync(300, new TicketAuditLogFilterQuery(), UserCtx(6, UserRole.SupportTeam, 2));
        Assert.False(otherSup.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, otherSup.ErrorType);

        // Assigned support -> Allowed, sees restricted
        var assignedSup = await service.GetTicketHistoryAsync(300, new TicketAuditLogFilterQuery(), UserCtx(3, UserRole.SupportTeam, 2));
        Assert.True(assignedSup.Succeeded);
        Assert.Single(assignedSup.Data!.Items);

        // Department Reporting Head -> Allowed, sees restricted
        var head = await service.GetTicketHistoryAsync(300, new TicketAuditLogFilterQuery(), UserCtx(4, UserRole.ReportingHead, 2));
        Assert.True(head.Succeeded);
        Assert.Single(head.Data!.Items);

        // Missing ticket -> NotFound
        var missing = await service.GetTicketHistoryAsync(9999, new TicketAuditLogFilterQuery(), UserCtx(5, UserRole.Admin, 1));
        Assert.False(missing.Succeeded);
        Assert.Equal(ServiceErrorType.NotFound, missing.ErrorType);
    }
}
