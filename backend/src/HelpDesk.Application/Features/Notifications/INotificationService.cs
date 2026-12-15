using HelpDesk.Application.Common.Models;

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
}
