using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class SupportMemberSkillConfiguration : IEntityTypeConfiguration<SupportMemberSkill>
{
    public void Configure(EntityTypeBuilder<SupportMemberSkill> builder)
    {
        builder.ToTable("SupportMemberSkills");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(s => s.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(s => new { s.SupportProfileId, s.Category })
            .IsUnique();

        builder.HasOne(s => s.SupportProfile)
            .WithMany(sp => sp.Skills)
            .HasForeignKey(s => s.SupportProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
