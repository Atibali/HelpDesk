using System.Security.Cryptography;
using System.Text;
using System.Data;
using HelpDesk.Domain.Entities;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HelpDesk.Infrastructure.Security;

/// <summary>SQL Server backed ticket store. The cookie contains only a random key; SQL stores its hash and a protected ticket.</summary>
public sealed class SqlAuthenticationTicketStore(
    IServiceScopeFactory scopeFactory,
    IDataProtectionProvider dataProtectionProvider,
    IConfiguration configuration) : ITicketStore
{
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("HelpDesk.AuthenticationTicket.v1");
    private readonly TimeSpan _absoluteLifetime = TimeSpan.FromHours(Math.Clamp(configuration.GetValue<int?>("Auth:AbsoluteLifetimeHours") ?? 8, 1, 168));

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var now = DateTime.UtcNow;
        var sessionId = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var absoluteExpiry = now.Add(_absoluteLifetime);
        ticket.Properties.IssuedUtc ??= new DateTimeOffset(now, TimeSpan.Zero);
        ticket.Properties.ExpiresUtc = Min(ticket.Properties.ExpiresUtc ?? new DateTimeOffset(now.AddMinutes(30), TimeSpan.Zero), absoluteExpiry);
        var session = new AuthenticationSession
        {
            SessionKeyHash = Hash(sessionId),
            ProtectedTicket = _protector.Protect(TicketSerializer.Default.Serialize(ticket)),
            CreatedAtUtc = now,
            IdleExpiresAtUtc = ticket.Properties.ExpiresUtc.Value.UtcDateTime,
            AbsoluteExpiresAtUtc = absoluteExpiry
        };
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        db.AuthenticationSessions.Add(session);
        await db.SaveChangesAsync();
        return sessionId;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var hash = Hash(key);
        var now = DateTime.UtcNow;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        if (db.Database.IsRelational())
        {
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var current = await db.AuthenticationSessions.AsNoTracking().SingleOrDefaultAsync(x => x.SessionKeyHash == hash);
                if (current is null || current.IdleExpiresAtUtc <= now || current.AbsoluteExpiresAtUtc <= now) return;

                ticket.Properties.IssuedUtc ??= new DateTimeOffset(current.CreatedAtUtc, TimeSpan.Zero);
                var desiredIdleExpiry = ticket.Properties.ExpiresUtc ?? new DateTimeOffset(now.AddMinutes(30), TimeSpan.Zero);
                ticket.Properties.ExpiresUtc = Min(desiredIdleExpiry, current.AbsoluteExpiresAtUtc);
                var newIdleExpiry = ticket.Properties.ExpiresUtc.Value.UtcDateTime;
                var encrypted = _protector.Protect(TicketSerializer.Default.Serialize(ticket));

                // Conditional update prevents concurrent renewals from extending an already expired session.
                await db.AuthenticationSessions
                    .Where(x => x.SessionKeyHash == hash && x.IdleExpiresAtUtc > now && x.AbsoluteExpiresAtUtc > now)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.ProtectedTicket, encrypted)
                        .SetProperty(x => x.IdleExpiresAtUtc, newIdleExpiry));
                await transaction.CommitAsync();
            });
        }
        else
        {
            var current = await db.AuthenticationSessions.AsNoTracking().SingleOrDefaultAsync(x => x.SessionKeyHash == hash);
            if (current is null || current.IdleExpiresAtUtc <= now || current.AbsoluteExpiresAtUtc <= now) return;

            ticket.Properties.IssuedUtc ??= new DateTimeOffset(current.CreatedAtUtc, TimeSpan.Zero);
            var desiredIdleExpiry = ticket.Properties.ExpiresUtc ?? new DateTimeOffset(now.AddMinutes(30), TimeSpan.Zero);
            ticket.Properties.ExpiresUtc = Min(desiredIdleExpiry, current.AbsoluteExpiresAtUtc);
            var encrypted = _protector.Protect(TicketSerializer.Default.Serialize(ticket));
            current.ProtectedTicket = encrypted;
            current.IdleExpiresAtUtc = ticket.Properties.ExpiresUtc.Value.UtcDateTime;
            db.AuthenticationSessions.Update(current);
            await db.SaveChangesAsync();
        }
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var hash = Hash(key);
        var now = DateTime.UtcNow;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        var session = await db.AuthenticationSessions.AsNoTracking().SingleOrDefaultAsync(x => x.SessionKeyHash == hash);
        if (session is null) return null;
        if (session.IdleExpiresAtUtc <= now || session.AbsoluteExpiresAtUtc <= now)
        {
            await DeleteAsync(db, hash);
            return null;
        }

        try { return TicketSerializer.Default.Deserialize(_protector.Unprotect(session.ProtectedTicket)); }
        catch (CryptographicException)
        {
            await DeleteAsync(db, hash);
            return null;
        }
    }

    public async Task RemoveAsync(string key)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        await DeleteAsync(db, Hash(key));
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    private static async Task DeleteAsync(HelpDeskDbContext db, string hash)
    {
        if (db.Database.IsRelational()) await db.AuthenticationSessions.Where(x => x.SessionKeyHash == hash).ExecuteDeleteAsync();
        else
        {
            var session = await db.AuthenticationSessions.FindAsync(hash);
            if (session is not null) { db.AuthenticationSessions.Remove(session); await db.SaveChangesAsync(); }
        }
    }
    private static DateTimeOffset Min(DateTimeOffset left, DateTimeOffset right) => left <= right ? left : right;
}
