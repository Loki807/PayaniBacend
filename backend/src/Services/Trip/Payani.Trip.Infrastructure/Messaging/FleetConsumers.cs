using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Trip.Domain;
using Payani.Trip.Infrastructure.Persistence;

namespace Payani.Trip.Infrastructure.Messaging;

/// <summary>
/// Keeps Trip Service's copies of approved operators, vehicles and drivers up to date from Fleet Service events.
/// Every handler is an upsert, so a redelivered message changes nothing.
/// </summary>
public sealed partial class OwnerApprovedConsumer(TripDbContext db, TimeProvider time, ILogger<OwnerApprovedConsumer> logger) : IConsumer<OwnerApproved>
{
    public async Task Consume(ConsumeContext<OwnerApproved> context)
    {
        var message = context.Message;
        var now = time.GetUtcNow().UtcDateTime;
        var existing = await db.Operators.FindAsync([message.OwnerId], context.CancellationToken);
        if (existing is null)
        {
            db.Operators.Add(new Operator(message.OwnerId, message.BusinessName, now));
        }
        else
        {
            existing.Approve(message.BusinessName, now);
        }

        await db.SaveChangesAsync(context.CancellationToken);
        LogApproved(logger, message.OwnerId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Operator {OwnerId} can now sell trips")]
    private static partial void LogApproved(ILogger logger, Guid ownerId);
}

public sealed partial class OwnerSuspendedConsumer(TripDbContext db, TimeProvider time, ILogger<OwnerSuspendedConsumer> logger) : IConsumer<OwnerSuspended>
{
    public async Task Consume(ConsumeContext<OwnerSuspended> context)
    {
        var message = context.Message;
        var existing = await db.Operators.FindAsync([message.OwnerId], context.CancellationToken);
        if (existing is null)
        {
            return;
        }

        existing.Suspend(time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(context.CancellationToken);
        LogSuspended(logger, message.OwnerId, message.Reason);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Operator {OwnerId} suspended: {Reason}. Their trips are hidden from search")]
    private static partial void LogSuspended(ILogger logger, Guid ownerId, string reason);
}

public sealed class VehicleApprovedConsumer(TripDbContext db, TimeProvider time) : IConsumer<VehicleApproved>
{
    public async Task Consume(ConsumeContext<VehicleApproved> context)
    {
        var message = context.Message;
        var now = time.GetUtcNow().UtcDateTime;
        var existing = await db.FleetVehicles.FindAsync([message.VehicleId], context.CancellationToken);
        if (existing is null)
        {
            db.FleetVehicles.Add(new FleetVehicle(message.VehicleId, message.OwnerId, message.RegistrationNumber, message.VehicleType, message.SeatCount, message.HasAirConditioning, now));
        }
        else
        {
            existing.Approve(message.RegistrationNumber, message.VehicleType, message.SeatCount, message.HasAirConditioning, now);
        }

        await db.SaveChangesAsync(context.CancellationToken);
    }
}

/// <summary>A suspended vehicle gets no new trips; its schedules stay so they restart when it is approved again.</summary>
public sealed class VehicleSuspendedConsumer(TripDbContext db, TimeProvider time) : IConsumer<VehicleSuspended>
{
    public async Task Consume(ConsumeContext<VehicleSuspended> context)
    {
        var existing = await db.FleetVehicles.FindAsync([context.Message.VehicleId], context.CancellationToken);
        if (existing is null)
        {
            return;
        }

        existing.Suspend(time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(context.CancellationToken);
    }
}

public sealed class DriverApprovedConsumer(TripDbContext db, TimeProvider time) : IConsumer<DriverApproved>
{
    public async Task Consume(ConsumeContext<DriverApproved> context)
    {
        var message = context.Message;
        var now = time.GetUtcNow().UtcDateTime;
        var existing = await db.FleetDrivers.FindAsync([message.DriverId], context.CancellationToken);
        if (existing is null)
        {
            db.FleetDrivers.Add(new FleetDriver(message.DriverId, message.OwnerId, message.FullName, message.PhoneNumber, now));
        }
        else
        {
            existing.Update(message.FullName, message.PhoneNumber, now);
        }

        await db.SaveChangesAsync(context.CancellationToken);
    }
}
