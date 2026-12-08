using HelpDesk.Application.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class SqlTicketNumberGenerator(HelpDeskDbContext sqlDbContext) : ITicketNumberGenerator
{
    public async Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var sequenceValues = await sqlDbContext.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.TicketNumberSeq AS [Value]")
            .ToListAsync(cancellationToken);

        return $"TKT-{utcNow.Year}-{sequenceValues.Single():D5}";
    }
}
