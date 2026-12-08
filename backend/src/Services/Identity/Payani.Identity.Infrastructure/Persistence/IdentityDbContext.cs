using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Domain.Audit;
using Payani.Identity.Domain.Otp;
using Payani.Identity.Domain.Tokens;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Infrastructure.Persistence;

/// <summary>IdentityDb: users, roles, saved passengers, OTP challenges, refresh tokens and the admin audit log.</summary>
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : PayaniDbContext(options), IIdentityDbContext
{
    public const string SchemaName = "identity";

    public DbSet<User> Users => Set<User>();

    public DbSet<SavedPassenger> SavedPassengers => Set<SavedPassenger>();

    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
        IdentitySeed.Apply(modelBuilder);
    }
}
