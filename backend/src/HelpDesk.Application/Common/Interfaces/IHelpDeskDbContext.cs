using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Common.Interfaces;

/// <summary>
/// Application-level abstraction for the Help Desk database context.
/// </summary>
public interface IHelpDeskDbContext
{
    DbSet<Role> Roles { get; }
    DbSet<Department> Departments { get; }
    DbSet<User> Users { get; }
    DbSet<SupportProfile> SupportProfiles { get; }
    DbSet<SupportMemberSkill> SupportMemberSkills { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<TicketAttachment> TicketAttachments { get; }
    DbSet<TicketComment> TicketComments { get; }
    DbSet<TicketAssignmentLog> TicketAssignmentLogs { get; }
    DbSet<TicketAuditLog> TicketAuditLogs { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<T> ExecuteInSerializableTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);
}
