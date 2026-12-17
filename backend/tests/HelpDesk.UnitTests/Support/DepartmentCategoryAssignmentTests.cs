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

public sealed class DepartmentCategoryAssignmentTests
{
    private sealed class SequenceStubGenerator(int start = 3001) : ITicketNumberGenerator
    {
        private int _next = start;

        public Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
            => Task.FromResult($"TKT-{utcNow.Year}-{_next++:D5}");
    }

    private static HelpDeskDbContext CreateDb(string? dbName = null, int defaultCapacity = 3)
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase(dbName ?? $"DeptCatAssign_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);
        if (db.Roles.Any())
        {
            return db;
        }

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );

        db.Departments.AddRange(
            new Department { Id = 1, Code = "IT", Name = "Information Technology", IsActive = true },
            new Department { Id = 2, Code = "FIN", Name = "Finance", IsActive = true, ReportingHeadId = 100 },
            new Department { Id = 3, Code = "OPS", Name = "Operations", IsActive = true }
        );

        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = defaultCapacity.ToString() },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );

        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E-FIN", FullName = "Finance Employee", Email = "fin.emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "E-IT", FullName = "IT Employee", Email = "it.emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 1, IsActive = true },
            new User { Id = 3, EmployeeCode = "E-OPS", FullName = "Ops Employee", Email = "ops.emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 3, IsActive = true },
            new User { Id = 100, EmployeeCode = "H-FIN", FullName = "Finance Head", Email = "fin.head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true }
        );

        db.SaveChanges();
        return db;
    }

    private static User AddSupportMember(
        HelpDeskDbContext db,
        int id,
        string name,
        int departmentId,
        TicketCategory[] skills,
        int capacity = 3,
        bool isAvailable = true,
        bool isEligibleForAutoAssign = true,
        bool canHandleCrossDepartment = true,
        DateTime? lastAssignedAtUtc = null)
    {
        var user = new User
        {
            Id = id,
            EmployeeCode = $"SUP-{id}",
            FullName = name,
            Email = $"sup{id}@helpdesk.local",
            PasswordHash = "x",
            RoleId = (int)UserRole.SupportTeam,
            DepartmentId = departmentId,
            IsActive = true,
            SupportProfile = new SupportProfile
            {
                UserId = id,
                IsAvailable = isAvailable,
                IsEligibleForAutoAssign = isEligibleForAutoAssign,
                CanHandleCrossDepartment = canHandleCrossDepartment,
                MaxActiveTickets = capacity,
                SpecialtyCategory = skills.Length > 0 ? skills[0] : null,
                LastAssignedAtUtc = lastAssignedAtUtc,
                Skills = skills.Select(s => new SupportMemberSkill { Category = s }).ToList()
            }
        };

        db.Users.Add(user);
        return user;
    }

    [Fact]
    public async Task PrimaryDepartmentPreferredOverLowerWorkloadCrossDepartment()
    {
        await using var db = CreateDb();
        // Finance member has 2/3 workload (still below capacity), IT member has 0/3 workload.
        AddSupportMember(db, 10, "Fin Hardware", departmentId: 2, [TicketCategory.Hardware], capacity: 3);
        AddSupportMember(db, 11, "IT Hardware", departmentId: 1, [TicketCategory.Hardware], capacity: 3);

        db.Tickets.AddRange(
            new Ticket { Id = 1, TicketNumber = "TKT-A", Title = "Existing 1", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.Assigned, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 2, TicketNumber = "TKT-B", Title = "Existing 2", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 }
        );
        await db.SaveChangesAsync();

        var sut = new TicketAssignmentService(db);
        var ticket = new Ticket
        {
            TicketNumber = "TKT-NEW",
            Title = "Finance Printer Issue",
            Description = "1234567890",
            Category = TicketCategory.Hardware,
            Priority = TicketPriority.Medium,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1
        };
        db.Tickets.Add(ticket);

        var assigned = await sut.TryAssignTicketAsync(ticket);
        await db.SaveChangesAsync();

        Assert.True(assigned);
        Assert.Equal(10, ticket.AssignedToUserId);
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
    }

    [Fact]
    public async Task CrossDepartmentFallback_FinanceHardwareScenario_AssignsToPriyaFromIT()
    {
        await using var db = CreateDb();
        // Exact scenario from specification:
        // Rahul | Finance | Hardware | 3/3 | Available
        // Amit  | Finance | Software | 1/3 | Available
        // Priya | IT      | Hardware | 1/3 | Available
        // Jay   | Ops     | Hardware | 2/3 | Unavailable
        AddSupportMember(db, 10, "Rahul", departmentId: 2, [TicketCategory.Hardware], capacity: 3, isAvailable: true);
        AddSupportMember(db, 11, "Amit", departmentId: 2, [TicketCategory.Software], capacity: 3, isAvailable: true);
        AddSupportMember(db, 12, "Priya", departmentId: 1, [TicketCategory.Hardware], capacity: 3, isAvailable: true);
        AddSupportMember(db, 13, "Jay", departmentId: 3, [TicketCategory.Hardware], capacity: 3, isAvailable: false);

        // Give Rahul 3 active tickets (Assigned, InProgress, Reopened), Amit 1, Priya 1, Jay 2.
        db.Tickets.AddRange(
            new Ticket { Id = 1, TicketNumber = "R-1", Title = "R1", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.Assigned, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 2, TicketNumber = "R-2", Title = "R2", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 3, TicketNumber = "R-3", Title = "R3", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.Reopened, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 4, TicketNumber = "A-1", Title = "A1", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.Low, Status = TicketStatus.Assigned, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 11 },
            new Ticket { Id = 5, TicketNumber = "P-1", Title = "P1", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 1, CreatedByUserId = 2, AssignedToUserId = 12 },
            new Ticket { Id = 6, TicketNumber = "J-1", Title = "J1", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.Assigned, ReviewStatus = ReviewStatus.Approved, DepartmentId = 3, CreatedByUserId = 3, AssignedToUserId = 13 },
            new Ticket { Id = 7, TicketNumber = "J-2", Title = "J2", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 3, CreatedByUserId = 3, AssignedToUserId = 13 }
        );
        await db.SaveChangesAsync();

        var sut = new TicketAssignmentService(db);
        var ticket = new Ticket
        {
            TicketNumber = "TKT-FIN-HW",
            Title = "Docking station broken",
            Description = "Finance workstation docking station has no display output.",
            Category = TicketCategory.Hardware,
            Priority = TicketPriority.High,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1
        };
        db.Tickets.Add(ticket);

        var assigned = await sut.TryAssignTicketAsync(ticket);
        await db.SaveChangesAsync();

        Assert.True(assigned);
        Assert.Equal(12, ticket.AssignedToUserId); // Priya from IT
        Assert.NotNull(ticket.AssignedAtUtc);
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
        Assert.Contains(db.TicketAssignmentLogs, l => l.TicketId == ticket.Id && l.Reason != null && l.Reason.Contains("cross-department fallback"));
    }

    [Fact]
    public async Task CrossDepartmentPermissionAndAuthorization_EnforcedForAssignmentAndTicketAccess()
    {
        await using var db = CreateDb();
        // IT member WITHOUT cross-department permission, Ops member WITH cross-department permission.
        AddSupportMember(db, 10, "IT Restricted", departmentId: 1, [TicketCategory.Network], capacity: 3, canHandleCrossDepartment: false);
        AddSupportMember(db, 11, "Ops CrossDept", departmentId: 3, [TicketCategory.Network], capacity: 3, canHandleCrossDepartment: true);
        await db.SaveChangesAsync();

        var assignmentService = new TicketAssignmentService(db);
        var ticketService = new TicketService(db, new SequenceStubGenerator(), assignmentService);

        var finTicket = new Ticket
        {
            TicketNumber = "TKT-NET-1",
            Title = "Finance VLAN outage",
            Description = "Finance floor switches unreachable.",
            Category = TicketCategory.Network,
            Priority = TicketPriority.Critical,
            Status = TicketStatus.Open,
            ReviewStatus = ReviewStatus.Pending,
            DepartmentId = 2,
            CreatedByUserId = 1
        };
        db.Tickets.Add(finTicket);
        await db.SaveChangesAsync();

        // Approve as Finance Reporting Head -> skips IT Restricted (no cross-dept permission) and assigns Ops CrossDept
        var finHead = new CurrentUserContext(100, nameof(UserRole.ReportingHead), 2);
        var approved = await ticketService.ReviewTicketAsync(
            finTicket.Id,
            new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Urgent network outage." },
            finHead);

        Assert.True(approved.Succeeded);
        Assert.Equal(11, approved.Data!.AssignedToUserId);
        Assert.True(approved.Data.IsCrossDepartmentAssigned);
        Assert.Equal("Operations", approved.Data.AssignedToDepartmentName);

        // Assigned cross-department support member CAN view & work the ticket; unassigned IT member is Forbidden
        var opsSupport = new CurrentUserContext(11, nameof(UserRole.SupportTeam), 3);
        var itSupport = new CurrentUserContext(10, nameof(UserRole.SupportTeam), 1);

        var allowedStart = await ticketService.ChangeStatusAsync(
            finTicket.Id,
            new ChangeTicketStatusRequest { TargetStatus = TicketStatus.InProgress },
            opsSupport);
        Assert.True(allowedStart.Succeeded);

        var forbiddenView = await ticketService.GetTicketByIdAsync(finTicket.Id, itSupport);
        Assert.False(forbiddenView.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, forbiddenView.ErrorType);
    }

    [Fact]
    public async Task SameAndCrossDepartmentBalancing_UsesLowestWorkloadThenOldestLastAssignment()
    {
        await using var db = CreateDb();
        var t0 = new DateTime(2026, 12, 17, 8, 0, 0, DateTimeKind.Utc);
        AddSupportMember(db, 10, "Fin S1", departmentId: 2, [TicketCategory.Software], capacity: 3, lastAssignedAtUtc: t0.AddMinutes(10));
        AddSupportMember(db, 11, "Fin S2", departmentId: 2, [TicketCategory.Software], capacity: 3, lastAssignedAtUtc: t0);
        await db.SaveChangesAsync();

        var sut = new TicketAssignmentService(db);

        var t1 = new Ticket { TicketNumber = "T-1", Title = "SW 1", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.Medium, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1 };
        var t2 = new Ticket { TicketNumber = "T-2", Title = "SW 2", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.Medium, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1 };
        var t3 = new Ticket { TicketNumber = "T-3", Title = "SW 3", Description = "1234567890", Category = TicketCategory.Software, Priority = TicketPriority.Medium, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1 };
        db.Tickets.AddRange(t1, t2, t3);

        await sut.TryAssignTicketAsync(t1);
        await db.SaveChangesAsync();
        await sut.TryAssignTicketAsync(t2);
        await db.SaveChangesAsync();
        await sut.TryAssignTicketAsync(t3);
        await db.SaveChangesAsync();

        // Both start at 0 workload; S2 has older LastAssignedAtUtc -> t1 goes to S2, t2 goes to S1 (0 < 1), t3 goes to S2 (older among 1/3)
        Assert.Equal(11, t1.AssignedToUserId);
        Assert.Equal(10, t2.AssignedToUserId);
        Assert.Equal(11, t3.AssignedToUserId);
    }

    [Fact]
    public async Task MemberWithoutSkillOrAllUnavailableOrNoEligibleAnywhere_QueuesTicket()
    {
        await using var db = CreateDb();
        // Member 10 only has Access skill; Member 11 has Hardware skill but is unavailable; Member 12 has no skills.
        AddSupportMember(db, 10, "Access Only", departmentId: 2, [TicketCategory.Access], capacity: 3, isAvailable: true);
        AddSupportMember(db, 11, "HW Off", departmentId: 2, [TicketCategory.Hardware], capacity: 3, isAvailable: false);
        AddSupportMember(db, 12, "No Skills", departmentId: 1, [], capacity: 3, isAvailable: true);
        await db.SaveChangesAsync();

        var sut = new TicketAssignmentService(db);
        var hwTicket = new Ticket { TicketNumber = "T-HW", Title = "Hardware", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.High, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1 };
        db.Tickets.Add(hwTicket);

        var assigned = await sut.TryAssignTicketAsync(hwTicket);
        await db.SaveChangesAsync();

        Assert.False(assigned);
        Assert.Null(hwTicket.AssignedToUserId);
        Assert.True(hwTicket.IsQueuedForAssignment);
        Assert.Equal(TicketStatus.Open, hwTicket.Status);
    }

    [Fact]
    public async Task PriorityQueue_ProcessesCriticalToLowAndOlderFirst_SkippingBlockedItemsWithoutStoppingQueue()
    {
        await using var db = CreateDb();
        // Only a Network specialist (cap 2) is available; Hardware member is at capacity (1/1).
        AddSupportMember(db, 10, "HW Busy", departmentId: 2, [TicketCategory.Hardware], capacity: 1);
        AddSupportMember(db, 11, "Net Free", departmentId: 1, [TicketCategory.Network], capacity: 2);

        var baseTime = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
        db.Tickets.AddRange(
            new Ticket { Id = 1, TicketNumber = "BUSY-1", Title = "Busy", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Low, Status = TicketStatus.Assigned, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 2, TicketNumber = "Q-HW-CRIT", Title = "HW Crit", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Critical, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime, CreatedAtUtc = baseTime },
            new Ticket { Id = 3, TicketNumber = "Q-NET-LOW", Title = "Net Low", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.Low, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime.AddMinutes(1), CreatedAtUtc = baseTime.AddMinutes(1) },
            new Ticket { Id = 4, TicketNumber = "Q-NET-HIGH-NEW", Title = "Net High New", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime.AddMinutes(5), CreatedAtUtc = baseTime.AddMinutes(5) },
            new Ticket { Id = 5, TicketNumber = "Q-NET-HIGH-OLD", Title = "Net High Old", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = baseTime.AddMinutes(2), CreatedAtUtc = baseTime.AddMinutes(2) }
        );
        await db.SaveChangesAsync();

        var sut = new TicketAssignmentService(db);
        var result = await sut.ProcessWaitingQueueAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(4, result.Data!.ProcessedCount);
        Assert.Equal(2, result.Data.AssignedCount);
        Assert.Equal(2, result.Data.RemainingQueuedCount);

        // Critical Hardware ticket remains queued (HW specialist at cap), while High Network tickets are assigned in FIFO order (older first), leaving Low Network queued.
        Assert.True((await db.Tickets.FindAsync(2))!.IsQueuedForAssignment);
        Assert.Equal(11, (await db.Tickets.FindAsync(5))!.AssignedToUserId);
        Assert.Equal(11, (await db.Tickets.FindAsync(4))!.AssignedToUserId);
        Assert.True((await db.Tickets.FindAsync(3))!.IsQueuedForAssignment);
    }

    [Fact]
    public async Task ResolvedAndClosedDoNotCountTowardsCapacity_ResolvingTriggersQueue()
    {
        await using var db = CreateDb();
        AddSupportMember(db, 10, "Fin Access", departmentId: 2, [TicketCategory.Access], capacity: 2);
        db.Tickets.AddRange(
            new Ticket { Id = 1, TicketNumber = "T-RES", Title = "Resolved", Description = "1234567890", Category = TicketCategory.Access, Priority = TicketPriority.Low, Status = TicketStatus.Resolved, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 2, TicketNumber = "T-CLS", Title = "Closed", Description = "1234567890", Category = TicketCategory.Access, Priority = TicketPriority.Low, Status = TicketStatus.Closed, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 3, TicketNumber = "T-ACT1", Title = "Active 1", Description = "1234567890", Category = TicketCategory.Access, Priority = TicketPriority.Medium, Status = TicketStatus.InProgress, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 4, TicketNumber = "T-ACT2", Title = "Active 2", Description = "1234567890", Category = TicketCategory.Access, Priority = TicketPriority.Medium, Status = TicketStatus.Reopened, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 5, TicketNumber = "T-Q", Title = "Queued", Description = "1234567890", Category = TicketCategory.Access, Priority = TicketPriority.High, Status = TicketStatus.Open, ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 1, IsQueuedForAssignment = true, QueuedAtUtc = DateTime.UtcNow }
        );
        await db.SaveChangesAsync();

        var assignmentService = new TicketAssignmentService(db);
        var ticketService = new TicketService(db, new SequenceStubGenerator(), assignmentService);

        // Currently 2/2 active (Resolved and Closed ignored) -> queue cannot assign T-Q yet.
        var before = await assignmentService.ProcessWaitingQueueAsync();
        Assert.Equal(0, before.Data!.AssignedCount);

        // Resolving T-ACT1 frees 1 slot and automatically assigns T-Q.
        var resolved = await ticketService.ResolveTicketAsync(
            3,
            new ResolveTicketRequest { ResolutionNotes = "Access granted and verified." },
            new CurrentUserContext(10, nameof(UserRole.SupportTeam), 2));

        Assert.True(resolved.Succeeded);
        var queuedTicket = await db.Tickets.FindAsync(5);
        Assert.Equal(10, queuedTicket!.AssignedToUserId);
        Assert.False(queuedTicket.IsQueuedForAssignment);
        Assert.Equal(TicketStatus.Assigned, queuedTicket.Status);
    }

    [Fact]
    public async Task BecomingUnavailableDoesNotReassignExistingTickets()
    {
        await using var db = CreateDb();
        AddSupportMember(db, 10, "Fin Support 1", departmentId: 2, [TicketCategory.Software], capacity: 3);
        AddSupportMember(db, 11, "Fin Support 2", departmentId: 2, [TicketCategory.Software], capacity: 3);
        db.Tickets.Add(new Ticket
        {
            Id = 1,
            TicketNumber = "T-EXIST",
            Title = "Existing Assigned",
            Description = "1234567890",
            Category = TicketCategory.Software,
            Priority = TicketPriority.Medium,
            Status = TicketStatus.InProgress,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1,
            AssignedToUserId = 10
        });
        await db.SaveChangesAsync();

        var assignmentService = new TicketAssignmentService(db);
        var eligibilityService = new SupportEligibilityService(db, assignmentService);

        var res = await eligibilityService.UpdateMyAvailabilityAsync(10, isAvailable: false);
        Assert.True(res.Succeeded);

        var existing = await db.Tickets.AsNoTracking().FirstAsync(t => t.Id == 1);
        Assert.Equal(10, existing.AssignedToUserId);
        Assert.Equal(TicketStatus.InProgress, existing.Status);
    }

    [Fact]
    public async Task ConcurrentQueueProcessingAndDuplicateTryAssign_PreventOverAssignmentAndDuplicates()
    {
        var dbName = $"ConcurrentAssign_{Guid.NewGuid()}";
        await using (var seedDb = CreateDb(dbName))
        {
            AddSupportMember(seedDb, 10, "Cap2 Support", departmentId: 2, [TicketCategory.Hardware], capacity: 2);
            for (var i = 1; i <= 5; i++)
            {
                seedDb.Tickets.Add(new Ticket
                {
                    Id = i,
                    TicketNumber = $"T-CONC-{i}",
                    Title = $"Concurrent {i}",
                    Description = "1234567890",
                    Category = TicketCategory.Hardware,
                    Priority = TicketPriority.High,
                    Status = TicketStatus.Open,
                    ReviewStatus = ReviewStatus.Approved,
                    DepartmentId = 2,
                    CreatedByUserId = 1,
                    IsQueuedForAssignment = true,
                    QueuedAtUtc = DateTime.UtcNow.AddSeconds(i)
                });
            }
            await seedDb.SaveChangesAsync();
        }

        // Run concurrent ProcessWaitingQueueAsync across separate DbContexts sharing the same InMemory DB
        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var ctx = CreateDb(dbName);
            var svc = new TicketAssignmentService(ctx);
            await svc.ProcessWaitingQueueAsync();
        }));

        await using var verifyDb = CreateDb(dbName);
        var assignedTickets = await verifyDb.Tickets.Where(t => t.AssignedToUserId == 10).ToListAsync();
        Assert.Equal(2, assignedTickets.Count); // Never exceeds capacity 2

        var queuedRemaining = await verifyDb.Tickets.CountAsync(t => t.IsQueuedForAssignment && t.AssignedToUserId == null);
        Assert.Equal(3, queuedRemaining);

        // TryAssignTicketAsync on already-assigned ticket without isReassignment must not duplicate-assign
        var firstAssigned = assignedTickets[0];
        var assignSvc = new TicketAssignmentService(verifyDb);
        var dupResult = await assignSvc.TryAssignTicketAsync(firstAssigned, isReassignment: false);
        Assert.False(dupResult);
        Assert.Equal(1, await verifyDb.TicketAssignmentLogs.CountAsync(l => l.TicketId == firstAssigned.Id && l.EventType == AssignmentEventType.AutoAssigned));
    }
}
