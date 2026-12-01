using HelpDesk.Application.Common.Models;

namespace HelpDesk.Application.Features.Tickets;

public interface ITicketService
{
    Task<ServiceResult<CreateTicketResponse>> CreateTicketAsync(
        CreateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken CancellationToken = default);
}