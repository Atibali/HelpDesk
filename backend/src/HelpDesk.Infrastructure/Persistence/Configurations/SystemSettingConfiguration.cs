using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    private static readonly DateTime SeedTimestamp = new(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.SettingKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(s => s.SettingValue)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(s => s.Description)
            .HasMaxLength(500);

        builder.Property(s => s.UpdatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(s => s.SettingKey).IsUnique();

        builder.HasOne(s => s.UpdatedByUser)
            .WithMany()
            .HasForeignKey(s => s.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(
            new SystemSetting
            {
                Id = 1,
                SettingKey = SystemSettingKeys.DefaultSupportCapacity,
                SettingValue = "3",
                Description = "Default maximum concurrent active tickets assigned to each support member.",
                UpdatedAtUtc = SeedTimestamp
            },
            new SystemSetting
            {
                Id = 2,
                SettingKey = SystemSettingKeys.AutoAssignmentEnabled,
                SettingValue = "true",
                Description = "Enables automatic ticket assignment based on availability, capacity, and priority.",
                UpdatedAtUtc = SeedTimestamp
            },
            new SystemSetting
            {
                Id = 3,
                SettingKey = SystemSettingKeys.MaxAttachmentSizeBytes,
                SettingValue = "10485760",
                Description = "Maximum allowed attachment file size in bytes (10 MB).",
                UpdatedAtUtc = SeedTimestamp
            },
            new SystemSetting
            {
                Id = 4,
                SettingKey = SystemSettingKeys.AllowedAttachmentExtensions,
                SettingValue = ".pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx",
                Description = "Comma-separated list of permitted attachment file extensions.",
                UpdatedAtUtc = SeedTimestamp
            },
            new SystemSetting
            {
                Id = 5,
                SettingKey = SystemSettingKeys.TicketNumberPrefix,
                SettingValue = "TKT",
                Description = "Prefix used when generating human-readable ticket numbers.",
                UpdatedAtUtc = SeedTimestamp
            }
        );
    }
}
