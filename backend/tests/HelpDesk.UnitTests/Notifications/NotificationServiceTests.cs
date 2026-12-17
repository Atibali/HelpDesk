using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Features.Notifications;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.UnitTests.Notifications;

public sealed class NotificationServiceTests
{
    private sealed class FixedTicketNumberGenerator : ITicketNumberGenerator
    {
        public Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
            => Task.FromResult($"TKT-{utcNow.Year}-09001");
    }

    private static HelpDeskDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"NotifTests_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(options);

        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" }
        );
        db.Departments.Add(new Department
        {
            Id = 2,
            Code = "ENG",
            Name = "Engineering",
            ReportingHeadId = 3,
            IsActive = true
        });
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.DefaultSupportCapacity, SettingValue = "3" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AutoAssignmentEnabled, SettingValue = "true" }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "EMP1", FullName = "Jamie Emp", Email = "emp@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User
            {
                Id = 2, EmployeeCode = "SUP1", FullName = "Alex Support", Email = "sup@helpdesk.local", PasswordHash = "x",
                RoleId = (int)UserRole.SupportTeam, DepartmentId = 2, IsActive = true,
                SupportProfile = new SupportProfile
                {
                    UserId = 2, IsAvailable = true, IsEligibleForAutoAssign = true, MaxActiveTickets = 3,
                    Skills = Enum.GetValues<TicketCategory>().Select(c => new SupportMemberSkill { Category = c }).ToList()
                }
            },
            new User { Id = 3, EmployeeCode = "HED1", FullName = "Morgan Head", Email = "head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true }
        );

        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task TicketLifecycleEvents_GenerateNotificationsAndHideInternalNotesFromCreator()
    {
        await using var db = CreateDb();
        var assignmentService = new TicketAssignmentService(db);
        var ticketService = new TicketService(db, new FixedTicketNumberGenerator(), assignmentService);
        var notifService = new NotificationService(db);

        var emp = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var sup = new CurrentUserContext(2, nameof(UserRole.SupportTeam), 2);
        var head = new CurrentUserContext(3, nameof(UserRole.ReportingHead), 2);

        var created = await ticketService.CreateTicketAsync(
            new CreateTicketRequest("Printer jam", "Office printer jams on duplex pages.", TicketCategory.Hardware, TicketPriority.High),
            emp);
        Assert.True(created.Succeeded);
        var ticketId = created.Data!.Id;

        // Head receives TicketCreated and approves -> triggers TicketReviewed for employee and TicketAssigned for Support
        var headNotifsBeforeApprove = await notifService.GetMyNotificationsAsync(3);
        Assert.Contains(headNotifsBeforeApprove.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketCreated));

        var approved = await ticketService.ReviewTicketAsync(ticketId, new ReviewTicketRequest { Decision = ReviewStatus.Approved, Remarks = "Approved." }, head);
        Assert.True(approved.Succeeded);

        var empAfterReview = await notifService.GetMyNotificationsAsync(1);
        Assert.Contains(empAfterReview.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketReviewed));

        var updateRequest = new UpdateTicketRequest
        {
            Title = "Printer jam",
            Description = "Office printer jams on duplex pages.",
            Category = TicketCategory.Software,
            Priority = TicketPriority.High
        };
        var updated = await ticketService.UpdateTicketAsync(ticketId, updateRequest, sup);
        Assert.True(updated.Succeeded);

        var unchanged = await ticketService.UpdateTicketAsync(ticketId, updateRequest, sup);
        Assert.True(unchanged.Succeeded);

        // Support receives assignment, and the creator receives the update.
        var supNotifs = await notifService.GetMyNotificationsAsync(2);
        Assert.Contains(supNotifs.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketAssigned));
        Assert.DoesNotContain(supNotifs.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketUpdated));

        var empNotifs = await notifService.GetMyNotificationsAsync(1);
        var updateNotification = Assert.Single(
            empNotifs.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketUpdated));
        Assert.Contains("category", updateNotification.Message);
        Assert.DoesNotContain(empNotifs.Data.Items, n => n.EventType == nameof(NotificationEventType.StatusChanged));

        // Internal note from Support must NOT notify Employee creator
        await ticketService.AddCommentAsync(ticketId, new AddCommentRequest { CommentText = "Internal hardware note", IsInternalNote = true }, sup);
        var empAfterInternal = await notifService.GetMyNotificationsAsync(1);
        Assert.DoesNotContain(empAfterInternal.Data!.Items, n => n.EventType == nameof(NotificationEventType.CommentAdded));

        // Resolve notifies Employee & Reporting Head
        await ticketService.ResolveTicketAsync(ticketId, new ResolveTicketRequest { ResolutionNotes = "Replaced paper rollers." }, sup);
        var headAfterResolve = await notifService.GetMyNotificationsAsync(3);
        Assert.Contains(headAfterResolve.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketResolved));

        // Close notifies Employee & Assigned Support
        var closed = await ticketService.CloseTicketAsync(ticketId, new CloseTicketRequest { Remarks = "Confirmed fixed." }, head);
        Assert.True(closed.Succeeded);
        var empAfterClose = await notifService.GetMyNotificationsAsync(1);
        Assert.Contains(empAfterClose.Data!.Items, n => n.EventType == nameof(NotificationEventType.TicketClosed));
    }

    [Fact]
    public async Task MarkAsReadAndMarkAllAsRead_EnforceOwnershipAndUpdateUnreadCount()
    {
        await using var db = CreateDb();
        db.Notifications.AddRange(
            new Notification { Id = 1, RecipientUserId = 1, EventType = NotificationEventType.TicketAssigned, Title = "N1", Message = "Msg 1", IsRead = false },
            new Notification { Id = 2, RecipientUserId = 1, EventType = NotificationEventType.StatusChanged, Title = "N2", Message = "Msg 2", IsRead = false }
        );
        await db.SaveChangesAsync();

        var sut = new NotificationService(db);

        var forbidden = await sut.MarkAsReadAsync(1, userId: 2);
        Assert.False(forbidden.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, forbidden.ErrorType);

        var markOne = await sut.MarkAsReadAsync(1, userId: 1);
        Assert.True(markOne.Succeeded);
        Assert.Equal(1, markOne.Data!.UnreadCount);

        var markAll = await sut.MarkAllAsReadAsync(userId: 1);
        Assert.True(markAll.Succeeded);
        Assert.Equal(0, markAll.Data!.UnreadCount);
    }

    [Fact]
    public async Task GetMyNotificationsAsync_ReturnsFilteredPagedResultsAndClampsOutOfRangePages()
    {
        await using var db = CreateDb();
        var createdAt = DateTime.UtcNow.AddDays(-1);
        db.Notifications.AddRange(Enumerable.Range(1, 25).Select(id => new Notification
        {
            Id = id,
            RecipientUserId = 1,
            EventType = NotificationEventType.StatusChanged,
            Title = $"Notification {id}",
            Message = $"Message {id}",
            IsRead = id % 2 == 0,
            CreatedAtUtc = createdAt.AddMinutes(id)
        }));
        await db.SaveChangesAsync();
        var sut = new NotificationService(db);

        var page = await sut.GetMyNotificationsAsync(1, take: 10, page: 2);

        Assert.True(page.Succeeded);
        Assert.Equal(25, page.Data!.TotalCount);
        Assert.Equal(3, page.Data.TotalPages);
        Assert.Equal(2, page.Data.Page);
        Assert.Equal(10, page.Data.Items.Count);
        Assert.Equal(15, page.Data.Items[0].Id);
        Assert.True(page.Data.HasPreviousPage);
        Assert.True(page.Data.HasNextPage);

        var unread = await sut.GetMyNotificationsAsync(1, unreadOnly: true, take: 10);
        Assert.Equal(13, unread.Data!.TotalCount);
        Assert.All(unread.Data.Items, item => Assert.False(item.IsRead));

        var pastEnd = await sut.GetMyNotificationsAsync(1, take: 10, page: 99);
        Assert.Equal(3, pastEnd.Data!.Page);
        Assert.False(pastEnd.Data.HasNextPage);
    }
}
