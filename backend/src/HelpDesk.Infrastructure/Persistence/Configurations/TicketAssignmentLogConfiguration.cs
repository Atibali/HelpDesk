using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class TicketAssignmentLogConfiguration : IEntityTypeConfiguration<TicketAssignmentLog>
{
    public void Configure(EntityTypeBuilder<TicketAssignmentLog> builder)
    {
        builder.ToTable("TicketAssignmentLogs");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.EventType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(l => l.Reason)
            .HasMaxLength(500);

        builder.Property(l => l.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(l => new { l.TicketId, l.CreatedAtUtc });
        builder.HasIndex(l => l.CreatedAtUtc);

        builder.HasOne(l => l.Ticket)
            .WithMany(t => t.AssignmentLogs)
            .HasForeignKey(l => l.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.AssignedToUser)
            .WithMany()
            .HasForeignKey(l => l.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.PreviousAssignedToUser)
            .WithMany()
            .HasForeignKey(l => l.PreviousAssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
