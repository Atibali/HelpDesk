using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Notifications;

public sealed class NotificationService(IHelpDeskDbContext dbContext) : INotificationService
{
    public async Task<ServiceResult<NotificationSummaryDto>> GetMyNotificationsAsync(
        int userId,
        bool unreadOnly = false,
        int take = 30,
        CancellationToken cancellationToken = default)
    {
        var summary = await BuildSummaryAsync(userId, unreadOnly, take, cancellationToken);
        return ServiceResult<NotificationSummaryDto>.Ok(summary);
    }

    public async Task<ServiceResult<NotificationSummaryDto>> MarkAsReadAsync(
        int notificationId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var item = await dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

        if (item is null)
            return ServiceResult<NotificationSummaryDto>.Fail("Notification not found.", ServiceErrorType.NotFound);

        if (item.RecipientUserId != userId)
            return ServiceResult<NotificationSummaryDto>.Fail("You cannot modify another user's notification.", ServiceErrorType.Forbidden);

        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var summary = await BuildSummaryAsync(userId, unreadOnly: false, take: 30, cancellationToken);
        return ServiceResult<NotificationSummaryDto>.Ok(summary, "Notification marked as read.");
    }

    public async Task<ServiceResult<NotificationSummaryDto>> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var unread = await dbContext.Notifications
            .Where(n => n.RecipientUserId == userId && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            var now = DateTime.UtcNow;
            foreach (var item in unread)
            {
                item.IsRead = true;
                item.ReadAtUtc = now;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var summary = await BuildSummaryAsync(userId, unreadOnly: false, take: 30, cancellationToken);
        return ServiceResult<NotificationSummaryDto>.Ok(summary, "All notifications marked as read.");
    }

    private async Task<NotificationSummaryDto> BuildSummaryAsync(
        int userId,
        bool unreadOnly,
        int take,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(take, 1, 100);

        var unreadCount = await dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.RecipientUserId == userId && !n.IsRead, cancellationToken);

        var query = dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientUserId == userId);

        if (unreadOnly)
            query = query.Where(n => !n.IsRead);

        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .ThenByDescending(n => n.Id)
            .Take(limit)
            .Select(n => new NotificationDto(
                n.Id,
                n.TicketId,
                n.Ticket != null ? n.Ticket.TicketNumber : null,
                n.EventType.ToString(),
                n.Title,
                n.Message,
                n.IsRead,
                n.ReadAtUtc,
                n.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new NotificationSummaryDto(unreadCount, items);
    }
}
