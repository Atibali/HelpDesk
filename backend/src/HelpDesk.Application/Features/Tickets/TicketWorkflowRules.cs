using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Tickets;

public static class TicketWorkflowRules
{
    private static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> AllowedTransitions =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            [TicketStatus.Open] = [TicketStatus.Assigned, TicketStatus.InProgress, TicketStatus.Closed],
            [TicketStatus.Assigned] = [TicketStatus.InProgress, TicketStatus.Resolved],
            [TicketStatus.InProgress] = [TicketStatus.Resolved, TicketStatus.Assigned],
            [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.Reopened],
            [TicketStatus.Reopened] = [TicketStatus.Assigned, TicketStatus.InProgress, TicketStatus.Resolved],
            [TicketStatus.Closed] = [TicketStatus.Reopened]
        };

    public static bool CanTransition(TicketStatus from, TicketStatus to)
    {
        return from != to &&
               AllowedTransitions.TryGetValue(from, out var next) &&
               next.Contains(to);
    }
}
