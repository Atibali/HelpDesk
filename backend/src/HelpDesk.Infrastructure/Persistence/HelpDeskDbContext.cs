using System.Data;
using System.Reflection;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for the IT Help Desk Ticketing System.
/// </summary>
public sealed class HelpDeskDbContext(DbContextOptions<HelpDeskDbContext> options)
    : DbContext(options), IHelpDeskDbContext
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<SupportProfile> SupportProfiles => Set<SupportProfile>();
    public DbSet<SupportMemberSkill> SupportMemberSkills => Set<SupportMemberSkill>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketAssignmentLog> TicketAssignmentLogs => Set<TicketAssignmentLog>();
    public DbSet<TicketAuditLog> TicketAuditLogs => Set<TicketAuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AuthenticationSession> AuthenticationSessions => Set<AuthenticationSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        // Atomic sequence for generating unique human-readable ticket numbers (e.g., TKT-2026-01001).
        modelBuilder.HasSequence<int>("TicketNumberSeq", "dbo")
            .StartsAt(1001)
            .IncrementsBy(1);
    }

    public async Task<T> ExecuteInSerializableTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational() || Database.CurrentTransaction is not null)
        {
            return await action(cancellationToken);
        }

        var strategy = Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            var result = await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }
}
