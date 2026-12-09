using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Identity.Domain.Users;
using Payani.Identity.Infrastructure.Persistence;

namespace Payani.Identity.Infrastructure.Messaging;

/// <summary>
/// When Fleet approves a driver, give the user with that phone number the Driver role and driver id, creating the
/// user if the driver has never signed in. The driver can then sign in to the driver app with their phone.
/// </summary>
public sealed class DriverApprovedConsumer(IdentityDbContext db, TimeProvider time, ILogger<DriverApprovedConsumer> logger)
    : IConsumer<DriverApproved>
{
    public async Task Consume(ConsumeContext<DriverApproved> context)
    {
        var message = context.Message;
        var now = time.GetUtcNow().UtcDateTime;
        var user = await db.Users.Include(existing => existing.Roles)
            .SingleOrDefaultAsync(existing => existing.PhoneNumber == message.PhoneNumber, context.CancellationToken);
        if (user is null)
        {
            user = User.Register(message.PhoneNumber, "ta", now, message.FullName);
            db.Users.Add(user);
        }

        user.LinkDriver(message.DriverId, message.OwnerId, now);
        await db.SaveChangesAsync(context.CancellationToken);
        logger.LogInformation("User {UserId} is now driver {DriverId} of owner {OwnerId}", user.Id, message.DriverId, message.OwnerId);
    }
}
