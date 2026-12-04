using HelpDesk.Application.Common.Models;

namespace HelpDesk.Application.Features.Tickets;

public interface ITicketService
{
    Task<ServiceResult<CreateTicketResponse>> CreateTicketAsync(
        CreateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResult<TicketListItemDto>>> GetTicketsAsync(
        TicketFilterQuery filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> GetTicketByIdAsync(
        int ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);
}
