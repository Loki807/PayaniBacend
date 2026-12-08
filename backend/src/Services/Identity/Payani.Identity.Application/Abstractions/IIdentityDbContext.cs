using Microsoft.EntityFrameworkCore;
using Payani.Identity.Domain.Audit;
using Payani.Identity.Domain.Otp;
using Payani.Identity.Domain.Tokens;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Abstractions;

public interface IIdentityDbContext
{
    DbSet<User> Users { get; }

    DbSet<SavedPassenger> SavedPassengers { get; }

    DbSet<OtpChallenge> OtpChallenges { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<AuditLogEntry> AuditLog { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
