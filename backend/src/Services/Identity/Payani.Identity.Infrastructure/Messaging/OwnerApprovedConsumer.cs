using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Identity.Infrastructure.Persistence;

namespace Payani.Identity.Infrastructure.Messaging;

/// <summary>When Fleet approves an owner, give their user the Owner role and owner id (used in the JWT).</summary>
public sealed class OwnerApprovedConsumer(IdentityDbContext db, TimeProvider time, ILogger<OwnerApprovedConsumer> logger)
    : IConsumer<OwnerApproved>
{
    public async Task Consume(ConsumeContext<OwnerApproved> context)
    {
        var message = context.Message;
        var user = await db.Users.Include(existing => existing.Roles)
            .SingleOrDefaultAsync(existing => existing.Id == message.UserId, context.CancellationToken);
        if (user is null)
        {
            logger.LogWarning("OwnerApproved for unknown user {UserId}; owner {OwnerId}", message.UserId, message.OwnerId);
            return;
        }

        user.LinkOwner(message.OwnerId, time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(context.CancellationToken);
        logger.LogInformation("User {UserId} is now owner {OwnerId}", user.Id, message.OwnerId);
    }
}
