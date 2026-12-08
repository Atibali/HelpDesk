namespace HelpDesk.Application.Features.Tickets;

public interface ITicketNumberGenerator
{
    Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default);
}
