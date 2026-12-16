using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Notifications;

public interface INotificationService
{
    Task<ServiceResult<NotificationSummaryDto>> GetMyNotificationsAsync(
        int userId,
        bool unreadOnly = false,
        int take = 30,
        int page = 1,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<NotificationSummaryDto>> MarkAsReadAsync(
        int notificationId,
        int userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<NotificationSummaryDto>> MarkAllAsReadAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task SendTicketNotificationsAsync(
        int ticketId,
        IEnumerable<int?> recipientIds,
        int excludeUserId,
        NotificationEventType eventType,
        string title,
        string message,
        DateTime whenUtc,
        CancellationToken cancellationToken = default);
}
