using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    private static readonly DateTime SeedTimestamp = new(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Code)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(d => d.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(d => d.Description)
            .HasMaxLength(500);

        builder.Property(d => d.IsActive)
            .HasDefaultValue(true);

        builder.Property(d => d.CreatedAtUtc)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(d => d.Code).IsUnique();
        builder.HasIndex(d => d.Name).IsUnique();

        builder.HasOne(d => d.ReportingHead)
            .WithMany()
            .HasForeignKey(d => d.ReportingHeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(
            new Department { Id = 1, Code = "IT", Name = "Information Technology", Description = "IT infrastructure, support operations, and enterprise systems.", IsActive = true, CreatedAtUtc = SeedTimestamp },
            new Department { Id = 2, Code = "ENG", Name = "Engineering", Description = "Software engineering and product development teams.", IsActive = true, CreatedAtUtc = SeedTimestamp },
            new Department { Id = 3, Code = "HR", Name = "Human Resources", Description = "People operations, onboarding, and employee services.", IsActive = true, CreatedAtUtc = SeedTimestamp },
            new Department { Id = 4, Code = "FIN", Name = "Finance", Description = "Accounting, payroll, and corporate finance.", IsActive = true, CreatedAtUtc = SeedTimestamp },
            new Department { Id = 5, Code = "OPS", Name = "Operations", Description = "Business operations, facilities, and logistics.", IsActive = true, CreatedAtUtc = SeedTimestamp }
        );
    }
}
