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

    Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(
        int ticketId,
        UpdateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> ChangeStatusAsync(
        int ticketId,
        ChangeTicketStatusRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> ResolveTicketAsync(
        int ticketId,
        ResolveTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> ReopenTicketAsync(
        int ticketId,
        ReopenTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> CloseTicketAsync(
        int ticketId,
        CloseTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketDetailDto>> ReviewTicketAsync(
        int ticketId,
        ReviewTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<TicketCommentDto>> AddCommentAsync(
        int ticketId,
        AddCommentRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResult<TicketAuditLogItemDto>>> GetTicketHistoryAsync(
        int ticketId,
        TicketAuditLogFilterQuery filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default);
}
