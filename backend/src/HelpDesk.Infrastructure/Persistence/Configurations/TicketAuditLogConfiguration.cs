using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class TicketAuditLogConfiguration : IEntityTypeConfiguration<TicketAuditLog>
{
    public void Configure(EntityTypeBuilder<TicketAuditLog> builder)
    {
        builder.ToTable("TicketAuditLogs");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.TicketNumber)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(a => a.ActorName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(a => a.ActorRole)
            .HasMaxLength(30);

        builder.Property(a => a.ActionType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(40);

        builder.Property(a => a.FieldName)
            .HasMaxLength(100);

        builder.Property(a => a.OldValue)
            .HasMaxLength(1000);

        builder.Property(a => a.NewValue)
            .HasMaxLength(1000);

        builder.Property(a => a.Notes)
            .HasMaxLength(2000);

        builder.Property(a => a.IsRestricted)
            .HasDefaultValue(false);

        builder.Property(a => a.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(a => new { a.TicketId, a.CreatedAtUtc });
        builder.HasIndex(a => a.TicketNumber);
        builder.HasIndex(a => a.ActionType);

        builder.HasOne(a => a.Ticket)
            .WithMany(t => t.AuditLogs)
            .HasForeignKey(a => a.TicketId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ActorUser)
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
