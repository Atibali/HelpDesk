using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Support;

public sealed class SupportEligibilityServiceTests
{
    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"SupportElig_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" }
        );
        db.Departments.Add(new Department { Id = 1, Code = "IT", Name = "IT", IsActive = true });
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = "2" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );

        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E1", FullName = "Emp", Email = "e1@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 1, IsActive = true },
            new User
            {
                Id = 10, EmployeeCode = "S1", FullName = "Support A", Email = "s1@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 10, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 2,
                    Skills = [new SupportMemberSkill { Category = TicketCategory.Hardware }]
                }
            },
            new User
            {
                Id = 11, EmployeeCode = "S2", FullName = "Support B", Email = "s2@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 11, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 2, SpecialtyCategory = TicketCategory.Network,
                    Skills = [new SupportMemberSkill { Category = TicketCategory.Network }]
                }
            },
            new User
            {
                Id = 12, EmployeeCode = "S3", FullName = "Support C (Off)", Email = "s3@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 12, IsAvailable = false, IsEligibleForAutoAssign = true, MaxActiveTickets = 3,
                    Skills = [new SupportMemberSkill { Category = TicketCategory.Network }]
                }
            }
        );

        // Support A has 2 active tickets (at capacity) + 1 Resolved (does NOT count toward active workload).
        db.Tickets.AddRange(
            new Ticket { Id = 1, TicketNumber = "TKT-1", Title = "A1", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, Status = TicketStatus.Assigned, DepartmentId = 1, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 2, TicketNumber = "TKT-2", Title = "A2", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, Status = TicketStatus.InProgress, DepartmentId = 1, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 3, TicketNumber = "TKT-3", Title = "A3", Description = "1234567890", Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, Status = TicketStatus.Resolved, DepartmentId = 1, CreatedByUserId = 1, AssignedToUserId = 10 },
            new Ticket { Id = 4, TicketNumber = "TKT-4", Title = "B1", Description = "1234567890", Category = TicketCategory.Network, Priority = TicketPriority.High, Status = TicketStatus.Reopened, DepartmentId = 1, CreatedByUserId = 1, AssignedToUserId = 11 }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task GetOverviewAndEligibleCandidates_EvaluatesWorkloadCapacityAndAvailability()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var overview = await sut.GetOverviewAsync();
        Assert.True(overview.Succeeded);
        Assert.Equal(3, overview.Data!.Summary.TotalMembers);
        Assert.Equal(1, overview.Data.Summary.EligibleNowCount);
        Assert.Equal(1, overview.Data.Summary.AtCapacityCount);

        var supportA = overview.Data.Members.Single(m => m.UserId == 10);
        Assert.Equal(2, supportA.ActiveTicketCount);
        Assert.Equal(0, supportA.RemainingCapacity);
        Assert.False(supportA.IsCurrentlyEligible);
        Assert.Equal("At capacity", supportA.EligibilityReason);

        var candidates = await sut.GetEligibleCandidatesAsync(TicketCategory.Network);
        Assert.Single(candidates);
        Assert.Equal(11, candidates[0].UserId);
        Assert.Equal(1, candidates[0].RemainingCapacity);
    }

    [Fact]
    public async Task UpdateMyAvailabilityAsync_TogglesAvailabilityAndUpdatesEligibility()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var off = await sut.UpdateMyAvailabilityAsync(11, isAvailable: false);
        Assert.True(off.Succeeded);
        Assert.False(off.Data!.IsCurrentlyEligible);
        Assert.Equal("Marked unavailable", off.Data.EligibilityReason);

        var on = await sut.UpdateMyAvailabilityAsync(11, isAvailable: true);
        Assert.True(on.Succeeded);
        Assert.True(on.Data!.IsCurrentlyEligible);

        var nonSupport = await sut.UpdateMyAvailabilityAsync(1, isAvailable: true);
        Assert.False(nonSupport.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, nonSupport.ErrorType);
    }

    [Fact]
    public async Task UpdateCapacitySettingsAsync_DisablingAutoAssignClearsEligibleCandidates()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var updated = await sut.UpdateCapacitySettingsAsync(
            new UpdateSupportSettingsRequest { DefaultSupportCapacity = 4, AutoAssignmentEnabled = false },
            adminUserId: 1);

        Assert.True(updated.Succeeded);
        Assert.Equal(4, updated.Data!.DefaultSupportCapacity);
        Assert.False(updated.Data.AutoAssignmentEnabled);

        var candidates = await sut.GetEligibleCandidatesAsync();
        Assert.Empty(candidates);
    }

    [Fact]
    public async Task GetMyDashboardAsync_ReturnsWorkloadStatsAssignedTicketsAndPermittedActions()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var result = await sut.GetMyDashboardAsync(10);

        Assert.True(result.Succeeded);
        var dashboard = result.Data!;
        Assert.Equal("Support A", dashboard.Profile.FullName);
        Assert.Equal(2, dashboard.Workload.ActiveCount);
        Assert.Equal(1, dashboard.Workload.AssignedCount);
        Assert.Equal(1, dashboard.Workload.InProgressCount);
        Assert.Equal(1, dashboard.Workload.ResolvedCount);
        Assert.Equal(100, dashboard.Workload.UtilizationPercent);

        Assert.Equal(3, dashboard.AssignedTickets.TotalCount);
        Assert.Equal(3, dashboard.AssignedTickets.Items.Count);
        var assigned = dashboard.AssignedTickets.Items.Single(t => t.Id == 1);
        Assert.True(assigned.CanStartWork);
        Assert.True(assigned.CanResolve);
        Assert.False(assigned.CanClose);

        var inProgress = dashboard.AssignedTickets.Items.Single(t => t.Id == 2);
        Assert.False(inProgress.CanStartWork);
        Assert.True(inProgress.CanResolve);
        Assert.False(inProgress.CanClose);

        var resolved = dashboard.AssignedTickets.Items.Single(t => t.Id == 3);
        Assert.False(resolved.CanStartWork);
        Assert.False(resolved.CanResolve);
        Assert.False(resolved.CanClose);
        Assert.Equal("TKT-3", dashboard.AssignedTickets.Items.Last().TicketNumber);
    }

    [Fact]
    public async Task GetMyDashboardAsync_PaginatesAndFiltersAssignedTicketsWithoutChangingWorkloadTotals()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var result = await sut.GetMyDashboardAsync(
            10,
            page: 1,
            pageSize: 1,
            status: TicketStatus.Assigned,
            search: "a1");

        Assert.True(result.Succeeded);
        var dashboard = result.Data!;
        Assert.Equal(1, dashboard.AssignedTickets.TotalCount);
        Assert.Equal(1, dashboard.AssignedTickets.TotalPages);
        Assert.Equal("TKT-1", Assert.Single(dashboard.AssignedTickets.Items).TicketNumber);
        Assert.Equal(2, dashboard.Workload.ActiveCount);
        Assert.Equal(1, dashboard.Workload.AssignedCount);
    }

    [Fact]
    public async Task GetMyDashboardAsync_WhenNotSupportTeam_ReturnsNotFound()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var result = await sut.GetMyDashboardAsync(1);
        Assert.False(result.Succeeded);
        Assert.Equal(ServiceErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task UpdateMemberConfigAsync_UpdatesMultipleSkillsAndCrossDepartmentPermission()
    {
        await using var db = CreateDb();
        var sut = new SupportEligibilityService(db);

        var updated = await sut.UpdateMemberConfigAsync(10, new UpdateSupportMemberConfigRequest
        {
            IsAvailable = true,
            IsEligibleForAutoAssign = true,
            MaxActiveTickets = 4,
            SkillCategories = [TicketCategory.Hardware, TicketCategory.Software],
            CanHandleCrossDepartment = false
        });

        Assert.True(updated.Succeeded);
        Assert.Equal(4, updated.Data!.MaxActiveTickets);
        Assert.False(updated.Data.CanHandleCrossDepartment);
        Assert.Equal(["Hardware", "Software"], updated.Data.SkillCategories);
        Assert.True(updated.Data.IsCurrentlyEligible);

        var hardwareCandidates = await sut.GetEligibleCandidatesAsync(TicketCategory.Hardware, departmentId: 1);
        Assert.Single(hardwareCandidates);
        Assert.Equal(10, hardwareCandidates[0].UserId);

        // Cross-department query for Hardware from Dept 2 excludes User 10 because CanHandleCrossDepartment is false
        var crossDeptHardware = await sut.GetEligibleCandidatesAsync(TicketCategory.Hardware, departmentId: 2);
        Assert.Empty(crossDeptHardware);
    }
}
