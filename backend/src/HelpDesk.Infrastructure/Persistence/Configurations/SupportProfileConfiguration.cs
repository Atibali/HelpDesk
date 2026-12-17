using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class SupportProfileConfiguration : IEntityTypeConfiguration<SupportProfile>
{
    public void Configure(EntityTypeBuilder<SupportProfile> builder)
    {
        builder.ToTable("SupportProfiles", table =>
        {
            table.HasCheckConstraint("CK_SupportProfiles_MaxActiveTickets", "[MaxActiveTickets] >= 1");
        });

        builder.HasKey(sp => sp.Id);

        builder.Property(sp => sp.IsAvailable)
            .HasDefaultValue(true);

        builder.Property(sp => sp.IsEligibleForAutoAssign)
            .HasDefaultValue(true);

        builder.Property(sp => sp.CanHandleCrossDepartment)
            .HasDefaultValue(true);

        builder.Property(sp => sp.MaxActiveTickets)
            .HasDefaultValue(3);

        builder.Property(sp => sp.SpecialtyCategory)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(sp => sp.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(sp => sp.UserId).IsUnique();
        builder.HasIndex(sp => new { sp.IsAvailable, sp.IsEligibleForAutoAssign });

        builder.HasOne(sp => sp.User)
            .WithOne(u => u.SupportProfile)
            .HasForeignKey<SupportProfile>(sp => sp.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
