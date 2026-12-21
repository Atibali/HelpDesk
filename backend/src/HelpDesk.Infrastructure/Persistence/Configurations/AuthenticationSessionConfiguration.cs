using HelpDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpDesk.Infrastructure.Persistence.Configurations;

public sealed class AuthenticationSessionConfiguration : IEntityTypeConfiguration<AuthenticationSession>
{
    public void Configure(EntityTypeBuilder<AuthenticationSession> builder)
    {
        builder.ToTable("AuthenticationSessions");
        builder.HasKey(x => x.SessionKeyHash);
        builder.Property(x => x.SessionKeyHash).HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.ProtectedTicket).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.IdleExpiresAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.AbsoluteExpiresAtUtc).HasColumnType("datetime2");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.IdleExpiresAtUtc);
        builder.HasIndex(x => x.AbsoluteExpiresAtUtc);
    }
}
