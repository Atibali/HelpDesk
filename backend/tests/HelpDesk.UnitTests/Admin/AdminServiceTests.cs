using HelpDesk.Application.Features.Admin;
using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Admin;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Admin;

public sealed class AdminServiceTests
{
    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"AdminTests_{Guid.NewGuid()}")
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
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 3 }
        );
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = "3" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" },
            new SystemSetting { Id = 3, SettingKey = SystemSettingKeys.MaxAttachmentSizeBytes, SettingValue = "10485760" },
            new SystemSetting { Id = 4, SettingKey = SystemSettingKeys.AllowedAttachmentExtensions, SettingValue = ".pdf,.png" },
            new SystemSetting { Id = 5, SettingKey = SystemSettingKeys.TicketNumberPrefix, SettingValue = "TKT" }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "ADM", FullName = "Admin", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true },
            new User { Id = 2, EmployeeCode = "EMP", FullName = "Emp", Email = "emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 3, EmployeeCode = "HED", FullName = "Eng Head", Email = "head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User
            {
                Id = 4, EmployeeCode = "SUP", FullName = "Support 1", Email = "sup@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 4, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 3,
                    Skills = Enum.GetValues<TicketCategory>().Select(c => new SupportMemberSkill { Category = c }).ToList()
                }
            }
        );
        db.Tickets.AddRange(
            new Ticket
            {
                Id = 10, TicketNumber = "TKT-1", Title = "VPN issue", Description = "1234567890",
                Category = TicketCategory.Network, Priority = TicketPriority.Critical, Status = TicketStatus.Resolved,
                ReviewStatus = ReviewStatus.Approved, DepartmentId = 2, CreatedByUserId = 2, AssignedToUserId = 4
            },
            new Ticket
            {
                Id = 11, TicketNumber = "TKT-2", Title = "Waiting ticket", Description = "1234567890",
                Category = TicketCategory.Software, Priority = TicketPriority.High, Status = TicketStatus.Open,
                ReviewStatus = ReviewStatus.Approved, IsQueuedForAssignment = true, DepartmentId = 2, CreatedByUserId = 2
            },
            new Ticket
            {
                Id = 12, TicketNumber = "TKT-3", Title = "Pending approval IT", Description = "1234567890",
                Category = TicketCategory.Hardware, Priority = TicketPriority.Medium, Status = TicketStatus.Open,
                ReviewStatus = ReviewStatus.Pending, DepartmentId = 1, CreatedByUserId = 2
            }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task GetDashboardAsync_AggregatesTicketUserDepartmentCapacityAndConfig()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var supportService = new SupportEligibilityService(db, assignmentService);
        var sut = new AdminService(db, supportService, assignmentService);

        var result = await sut.GetDashboardAsync();

        Assert.True(result.Succeeded);
        var data = result.Data!;
        Assert.Equal(3, data.Tickets.TotalTickets);
        Assert.Equal(1, data.Tickets.ResolvedCount);
        Assert.Equal(1, data.Tickets.PendingReviewCount);
        Assert.Equal(1, data.Tickets.UnassignedHeadPendingCount);
        Assert.Equal(1, data.Tickets.QueuedCount);
        Assert.Equal(1, data.Tickets.HighActiveCount);

        Assert.Equal(4, data.Users.ActiveUsers);
        Assert.Equal(2, data.Users.ActiveDepartments);
        Assert.Equal(1, data.Capacity.EligibleNowCount);
        Assert.Equal("TKT", data.Settings.TicketNumberPrefix);

        var eng = data.Departments.Single(d => d.DepartmentCode == "ENG");
        Assert.Equal("Eng Head", eng.ReportingHeadName);
        Assert.True(eng.HasActiveReportingHead);
        Assert.Equal(2, eng.TotalTickets);

        var it = data.Departments.Single(d => d.DepartmentCode == "IT");
        Assert.False(it.HasActiveReportingHead);
        Assert.Equal(1, it.PendingReviewTickets);
    }

    [Fact]
    public async Task UpdateSystemConfigAsync_NormalizesAndPersistsSettings_AndValidatesBadInput()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var supportService = new SupportEligibilityService(db, assignmentService);
        var sut = new AdminService(db, supportService, assignmentService);

        var updated = await sut.UpdateSystemConfigAsync(
            new UpdateSystemConfigRequest
            {
                DefaultSupportCapacity = 5,
                AutoAssignmentEnabled = false,
                MaxAttachmentSizeBytes = 20 * 1024 * 1024,
                AllowedAttachmentExtensions = "pdf, .PNG , txt",
                TicketNumberPrefix = "hd-it"
            },
            adminUserId: 1);

        Assert.True(updated.Succeeded);
        Assert.Equal(5, updated.Data!.DefaultSupportCapacity);
        Assert.False(updated.Data.AutoAssignmentEnabled);
        Assert.Equal(".pdf,.png,.txt", updated.Data.AllowedAttachmentExtensions);
        Assert.Equal("HD-IT", updated.Data.TicketNumberPrefix);

        var invalidExt = await sut.UpdateSystemConfigAsync(
            new UpdateSystemConfigRequest
            {
                DefaultSupportCapacity = 3,
                AutoAssignmentEnabled = true,
                MaxAttachmentSizeBytes = 5 * 1024 * 1024,
                AllowedAttachmentExtensions = "bad ext!",
                TicketNumberPrefix = "TKT"
            },
            adminUserId: 1);

        Assert.False(invalidExt.Succeeded);
    }
}
