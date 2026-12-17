using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Support;

public sealed class TicketAssignmentServiceTests
{
    private static HelpDeskDbContext CreateDb(int supportCapacity = 1)
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"AutoAssign_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );
        db.Departments.Add(new Department { Id = 1, Code = "IT", Name = "IT", IsActive = true });
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = supportCapacity.ToString() },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );

        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E1", FullName = "Emp One", Email = "e1@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 1, IsActive = true },
            new User { Id = 99, EmployeeCode = "ADM", FullName = "Admin User", Email = "adm@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User
            {
                Id = 10, EmployeeCode = "S1", FullName = "Support One", Email = "s1@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 10, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = supportCapacity,
                    Skills = Enum.GetValues<TicketCategory>().Select(c => new SupportMemberSkill { Category = c }).ToList()
                }
            },
            new User
            {
                Id = 11, EmployeeCode = "S2", FullName = "Support Two", Email = "s2@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 11, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = supportCapacity,
                    Skills = Enum.GetValues<TicketCategory>().Select(c => new SupportMemberSkill { Category = c }).ToList()
                }
            }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task TryAssignAndQueue_BalancesWorkloadAndQueuesWhenAtCapacity()
    {
        await using var db = CreateDb(supportCapacity: 1);
        var assignmentService = new TicketAssignmentService(db);

        var t1 = new Ticket { TicketNumber = "TKT-1", Title = "First", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1 };
        var t2 = new Ticket { TicketNumber = "TKT-2", Title = "Second", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.Medium, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1 };
        var t3 = new Ticket { TicketNumber = "TKT-3", Title = "Third", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.High, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1 };

        db.Tickets.AddRange(t1, t2, t3);

        Assert.True(await assignmentService.TryAssignTicketAsync(t1));
        await db.SaveChangesAsync();

        Assert.True(await assignmentService.TryAssignTicketAsync(t2));
        await db.SaveChangesAsync();

        // Both support members have capacity 1 and are now busy -> t3 must queue
        Assert.False(await assignmentService.TryAssignTicketAsync(t3));
        await db.SaveChangesAsync();

        Assert.NotEqual(t1.AssignedToUserId, t2.AssignedToUserId);
        Assert.Equal(TicketStatus.Assigned, t1.Status);
        Assert.Equal(TicketStatus.Assigned, t2.Status);
        Assert.True(t3.IsQueuedForAssignment);
        Assert.Null(t3.AssignedToUserId);
        Assert.Equal(TicketStatus.Open, t3.Status);
    }

    [Fact]
    public async Task ProcessWaitingQueue_AssignsHigherPriorityBeforeOlderLowPriority()
    {
        await using var db = CreateDb(supportCapacity: 1);
        var assignmentService = new TicketAssignmentService(db);
        var eligibilityService = new SupportEligibilityService(db, assignmentService);

        // Both support members start unavailable so tickets queue
        await eligibilityService.UpdateMyAvailabilityAsync(10, false);
        await eligibilityService.UpdateMyAvailabilityAsync(11, false);

        var baseTime = new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
        var lowOld = new Ticket { TicketNumber = "TKT-LOW", Title = "Low old", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime, CreatedAtUtc = baseTime };
        var criticalNew = new Ticket { TicketNumber = "TKT-CRIT", Title = "Critical new", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.Critical, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime.AddMinutes(5), CreatedAtUtc = baseTime.AddMinutes(5) };

        db.Tickets.AddRange(lowOld, criticalNew);
        await db.SaveChangesAsync();

        // One support member becomes available -> Critical ticket must be assigned first!
        await eligibilityService.UpdateMyAvailabilityAsync(10, true);

        Assert.Equal(10, criticalNew.AssignedToUserId);
        Assert.False(criticalNew.IsQueuedForAssignment);
        Assert.Equal(TicketStatus.Assigned, criticalNew.Status);

        Assert.Null(lowOld.AssignedToUserId);
        Assert.True(lowOld.IsQueuedForAssignment);
    }

    [Fact]
    public async Task ResolveAndReopen_FreesCapacityAndReassignsWhenOriginalMemberUnavailable()
    {
        await using var db = CreateDb(supportCapacity: 1);
        var assignmentService = new TicketAssignmentService(db);
        var eligibilityService = new SupportEligibilityService(db, assignmentService);
        var ticketService = new TicketService(db, new SqlTicketNumberGenerator(db), assignmentService);

        // Make Support 11 unavailable so only Support 10 (cap 1) can take tickets
        await eligibilityService.UpdateMyAvailabilityAsync(11, false);

        var active = new Ticket { TicketNumber = "TKT-ACT", Title = "Active", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1, AssignedToUserId = 10 };
        var queued = new Ticket { TicketNumber = "TKT-Q", Title = "Queued", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = DateTime.UtcNow };
        db.Tickets.AddRange(active, queued);
        await db.SaveChangesAsync();

        // Support 10 resolves active ticket -> queued ticket automatically gets assigned to Support 10
        var resolved = await ticketService.ResolveTicketAsync(
            active.Id,
            new ResolveTicketRequest { ResolutionNotes = "Fixed hardware issue." },
            new CurrentUserContext(10, nameof(UserRole.SupportTeam), 1));

        Assert.True(resolved.Succeeded);
        Assert.Equal(10, queued.AssignedToUserId);
        Assert.Equal(TicketStatus.Assigned, queued.Status);
        Assert.False(queued.IsQueuedForAssignment);

        // Close active ticket, then Support 10 goes unavailable, Support 11 comes available, and closed ticket is reopened -> reassigns to Support 11
        var closed = await ticketService.CloseTicketAsync(
            active.Id,
            new CloseTicketRequest { Remarks = "Verified fix." },
            new CurrentUserContext(99, nameof(UserRole.Admin), 1));
        Assert.True(closed.Succeeded);

        await eligibilityService.UpdateMyAvailabilityAsync(10, false);
        await eligibilityService.UpdateMyAvailabilityAsync(11, true);

        var reopened = await ticketService.ReopenTicketAsync(
            active.Id,
            new ReopenTicketRequest { Reason = "Issue came back." },
            new CurrentUserContext(1, nameof(UserRole.Employee), 1));

        Assert.True(reopened.Succeeded);
        Assert.Equal(11, reopened.Data!.AssignedToUserId);
        Assert.Equal("Reopened", reopened.Data.Status);
        Assert.Contains(reopened.Data.AssignmentLogs, l => l.EventType == "Reassigned");
    }

    [Fact]
    public async Task TryAssignAndQueue_IgnoresPendingAndRejectedTickets()
    {
        await using var db = CreateDb(supportCapacity: 2);
        var assignmentService = new TicketAssignmentService(db);

        var pending = new Ticket { TicketNumber = "TKT-P", Title = "Pending", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Pending, IsQueuedForAssignment = true, DepartmentId = 1, CreatedByUserId = 1 };
        var rejected = new Ticket { TicketNumber = "TKT-R", Title = "Rejected", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Rejected, IsQueuedForAssignment = true, DepartmentId = 1, CreatedByUserId = 1 };
        db.Tickets.AddRange(pending, rejected);
        await db.SaveChangesAsync();

        Assert.False(await assignmentService.TryAssignTicketAsync(pending));
        Assert.False(await assignmentService.TryAssignTicketAsync(rejected));

        var queueResult = await assignmentService.ProcessWaitingQueueAsync();
        Assert.True(queueResult.Succeeded);
        Assert.Equal(0, queueResult.Data!.ProcessedCount);
        Assert.Equal(0, queueResult.Data.AssignedCount);
        Assert.Null(pending.AssignedToUserId);
        Assert.Null(rejected.AssignedToUserId);
    }
}
