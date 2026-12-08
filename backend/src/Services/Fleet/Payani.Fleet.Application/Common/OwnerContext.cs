using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Common;

/// <summary>
/// Finds the owner account of the signed-in user. Owners are found by user id, not by the owner_id claim, because
/// an owner who is still waiting for approval has no Owner role yet but must manage their application.
/// </summary>
public sealed class OwnerContext(IFleetDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<Owner>> RequireOwnerAsync(bool allowSuspended, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var owner = await db.Owners.SingleOrDefaultAsync(existing => existing.UserId == userId, cancellationToken);
        if (owner is null)
        {
            return FleetErrors.NotAnOwner;
        }

        if (!allowSuspended && owner.Status == ReviewStatus.Suspended)
        {
            return FleetErrors.OwnerSuspended;
        }

        return owner;
    }
}
