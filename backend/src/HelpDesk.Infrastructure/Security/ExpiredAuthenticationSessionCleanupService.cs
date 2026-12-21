using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HelpDesk.Infrastructure.Security;

public sealed class ExpiredAuthenticationSessionCleanupService(IServiceScopeFactory scopes, ILogger<ExpiredAuthenticationSessionCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
                var now = DateTime.UtcNow;
                if (db.Database.IsRelational())
                    await db.AuthenticationSessions.Where(x => x.IdleExpiresAtUtc <= now || x.AbsoluteExpiresAtUtc <= now).ExecuteDeleteAsync(stoppingToken);
                else
                {
                    var expired = await db.AuthenticationSessions.Where(x => x.IdleExpiresAtUtc <= now || x.AbsoluteExpiresAtUtc <= now).ToListAsync(stoppingToken);
                    db.AuthenticationSessions.RemoveRange(expired);
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception exception) { logger.LogError(exception, "Expired authentication session cleanup failed."); }
        }
    }
}
