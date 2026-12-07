using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Entities;

namespace HelpDesk.Application.Features.Support;

public interface ITicketAssignmentService
{
    Task<bool> TryAssignTicketAsync(
        Ticket ticket,
        int? previousAssignedUserId = null,
        bool isReassignment = false,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<QueueProcessResultDto>> ProcessWaitingQueueAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AssignmentQueueOverviewDto>> GetQueueOverviewAsync(
        CancellationToken cancellationToken = default);
}
