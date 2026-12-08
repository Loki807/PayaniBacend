using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.Identity.Domain.Audit;
using Payani.Identity.Domain.Otp;
using Payani.Identity.Domain.Tokens;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Infrastructure.Persistence.Configurations;

internal sealed class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> builder)
    {
        builder.ToTable("OtpChallenges");
        builder.HasKey(otp => otp.Id);
        builder.Property(otp => otp.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(otp => otp.CodeHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
        builder.Property(otp => otp.Salt).HasMaxLength(32).IsUnicode(false).IsFixedLength().IsRequired();
        builder.Property(otp => otp.RequestIp).HasMaxLength(45).IsUnicode(false);
        builder.Ignore(otp => otp.RemainingAttempts);
        builder.HasIndex(otp => new { otp.PhoneNumber, otp.CreatedAt });
        builder.HasIndex(otp => otp.ExpiresAt);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.FamilyId);
        builder.HasIndex(token => new { token.UserId, token.RevokedAt });
        builder.HasIndex(token => token.ExpiresAt);
        builder.Property(token => token.CreatedByIp).HasMaxLength(45).IsUnicode(false);
        builder.Property(token => token.DeviceName).HasMaxLength(100);
        builder.Property(token => token.RevokedReason).HasMaxLength(50).IsUnicode(false);
        builder.Ignore(token => token.IsRevoked);
        builder.HasOne<User>().WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("AuditLog");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.ActorPhone).HasMaxLength(16).IsUnicode(false);
        builder.Property(entry => entry.Service).HasMaxLength(30).IsUnicode(false).IsRequired();
        builder.Property(entry => entry.Action).HasMaxLength(60).IsUnicode(false).IsRequired();
        builder.Property(entry => entry.EntityType).HasMaxLength(60).IsUnicode(false).IsRequired();
        builder.Property(entry => entry.EntityId).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(entry => entry.Details).HasMaxLength(4000);
        builder.Property(entry => entry.IpAddress).HasMaxLength(45).IsUnicode(false);
        builder.HasIndex(entry => entry.OccurredAt);
        builder.HasIndex(entry => new { entry.EntityType, entry.EntityId });
        builder.HasIndex(entry => entry.ActorUserId);
    }
}
