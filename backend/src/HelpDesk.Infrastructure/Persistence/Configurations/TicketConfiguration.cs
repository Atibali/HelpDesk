using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets", table =>
        {
            table.HasCheckConstraint("CK_Tickets_PriorityRange", "[Priority] BETWEEN 1 AND 4");
            table.HasCheckConstraint("CK_Tickets_ReopenCount", "[ReopenCount] >= 0");
        });

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TicketNumber)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(t => t.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(t => t.Priority)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(t => t.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(TicketStatus.Open);

        builder.Property(t => t.IsQueuedForAssignment)
            .HasDefaultValue(false);

        builder.Property(t => t.ResolutionNotes)
            .HasMaxLength(2000);

        builder.Property(t => t.ReopenCount)
            .HasDefaultValue(0);

        builder.Property(t => t.ReviewStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(ReviewStatus.Pending);

        builder.Property(t => t.ReviewRemarks)
            .HasMaxLength(1000);

        builder.Property(t => t.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(t => t.RowVersion)
            .IsRowVersion();

        builder.HasIndex(t => t.TicketNumber).IsUnique();
        builder.HasIndex(t => new { t.Status, t.Priority, t.CreatedAtUtc });
        builder.HasIndex(t => new { t.IsQueuedForAssignment, t.Priority, t.QueuedAtUtc });
        builder.HasIndex(t => new { t.IsQueuedForAssignment, t.AssignedToUserId, t.ReviewStatus, t.Status });
        builder.HasIndex(t => new { t.AssignedToUserId, t.Status, t.Priority });
        builder.HasIndex(t => new { t.DepartmentId, t.Status });
        builder.HasIndex(t => new { t.DepartmentId, t.ReviewStatus, t.Status });
        builder.HasIndex(t => new { t.CreatedByUserId, t.Status, t.CreatedAtUtc });

        builder.HasOne(t => t.Department)
            .WithMany(d => d.Tickets)
            .HasForeignKey(t => t.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.CreatedByUser)
            .WithMany(u => u.CreatedTickets)
            .HasForeignKey(t => t.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.AssignedToUser)
            .WithMany(u => u.AssignedTickets)
            .HasForeignKey(t => t.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.ResolvedByUser)
            .WithMany()
            .HasForeignKey(t => t.ResolvedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.ClosedByUser)
            .WithMany()
            .HasForeignKey(t => t.ClosedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.ReviewedByUser)
            .WithMany()
            .HasForeignKey(t => t.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
