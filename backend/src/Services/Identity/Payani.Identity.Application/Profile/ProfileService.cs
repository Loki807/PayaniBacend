using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Common;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Profile;

/// <summary>The signed-in user's own profile and saved passengers.</summary>
public sealed class ProfileService(
    IIdentityDbContext db,
    ICurrentUser currentUser,
    IValidator<UpdateProfileRequest> profileValidator,
    IValidator<SavedPassengerRequest> passengerValidator)
{
    public async Task<Result<ProfileResponse>> GetAsync(CancellationToken cancellationToken)
    {
        var user = await LoadAsync(includePassengers: false, cancellationToken);
        return user is null ? IdentityErrors.UserNotFound : ToResponse(user);
    }

    public async Task<Result<ProfileResponse>> UpdateAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        if (await profileValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var user = await LoadAsync(includePassengers: false, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.UpdateProfile(request.FullName, request.Email, request.LanguageCode);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    public async Task<Result<IReadOnlyList<SavedPassengerResponse>>> ListPassengersAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var passengers = await db.SavedPassengers.AsNoTracking()
            .Where(passenger => passenger.UserId == userId)
            .OrderByDescending(passenger => passenger.IsDefault).ThenBy(passenger => passenger.FullName)
            .Select(passenger => new SavedPassengerResponse(passenger.Id, passenger.FullName, passenger.PhoneNumber, passenger.Gender, passenger.IdentityNumber, passenger.IsDefault))
            .ToListAsync(cancellationToken);
        return passengers;
    }

    public async Task<Result<SavedPassengerResponse>> AddPassengerAsync(SavedPassengerRequest request, CancellationToken cancellationToken)
    {
        if (await passengerValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var user = await LoadAsync(includePassengers: true, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var passenger = user.AddPassenger(ToDetails(request), request.IsDefault);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(passenger);
    }

    public async Task<Result<SavedPassengerResponse>> UpdatePassengerAsync(Guid passengerId, SavedPassengerRequest request, CancellationToken cancellationToken)
    {
        if (await passengerValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var user = await LoadAsync(includePassengers: true, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.SavedPassengers.All(passenger => passenger.Id != passengerId))
        {
            return IdentityErrors.PassengerNotFound;
        }

        var updated = user.UpdatePassenger(passengerId, ToDetails(request), request.IsDefault);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(updated);
    }

    public async Task<Result> RemovePassengerAsync(Guid passengerId, CancellationToken cancellationToken)
    {
        var user = await LoadAsync(includePassengers: true, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.SavedPassengers.All(passenger => passenger.Id != passengerId))
        {
            return IdentityErrors.PassengerNotFound;
        }

        var removed = user.RemovePassenger(passengerId);
        db.SavedPassengers.Remove(removed);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    internal static ProfileResponse ToResponse(User user) =>
        new(user.Id, user.PhoneNumber, user.FullName, user.Email, user.LanguageCode, user.RoleNames, user.OwnerId, user.DriverId, user.CreatedAt, user.LastLoginAt);

    private static SavedPassengerResponse ToResponse(SavedPassenger passenger) =>
        new(passenger.Id, passenger.FullName, passenger.PhoneNumber, passenger.Gender, passenger.IdentityNumber, passenger.IsDefault);

    private static PassengerDetails ToDetails(SavedPassengerRequest request) =>
        new(request.FullName, PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber), request.Gender, request.IdentityNumber);

    private async Task<User?> LoadAsync(bool includePassengers, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        IQueryable<User> query = db.Users.Include(user => user.Roles);
        if (includePassengers)
        {
            query = query.Include(user => user.SavedPassengers);
        }

        return await query.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);
    }
}
