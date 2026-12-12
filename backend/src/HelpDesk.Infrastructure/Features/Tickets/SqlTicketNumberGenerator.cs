using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class SqlTicketNumberGenerator(HelpDeskDbContext sqlDbContext) : ITicketNumberGenerator
{
    public async Task<string> NextTicketNumberAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var prefix = await sqlDbContext.SystemSettings
            .AsNoTracking()
            .Where(s => s.SettingKey == SystemSettingKeys.TicketNumberPrefix)
            .Select(s => s.SettingValue)
            .FirstOrDefaultAsync(cancellationToken);

        prefix = string.IsNullOrWhiteSpace(prefix) ? "TKT" : prefix.Trim().ToUpperInvariant();

        var sequenceValues = await sqlDbContext.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.TicketNumberSeq AS [Value]")
            .ToListAsync(cancellationToken);

        return $"{prefix}-{utcNow.Year}-{sequenceValues.Single():D5}";
    }
}
