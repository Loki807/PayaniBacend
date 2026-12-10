using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Bookings;

/// <summary>Stars (1-5) and an optional comment, given once per booking after the trip.</summary>
public sealed record ReviewRequest(int Rating, string? Comment);

public sealed record ReviewResponse(int Rating, string? Comment, string? OwnerReply, DateTime CreatedAt);

internal sealed class ReviewRequestValidator : AbstractValidator<ReviewRequest>
{
    public ReviewRequestValidator()
    {
        RuleFor(request => request.Rating).InclusiveBetween(1, 5);
        RuleFor(request => request.Comment).MaximumLength(1000);
    }
}

/// <summary>The customer rates a trip they have travelled on.</summary>
public sealed class ReviewService(IBookingDbContext db, TimeProvider time, IValidator<ReviewRequest> validator)
{
    public async Task<Result<ReviewResponse>> AddAsync(Guid bookingId, Guid userId, ReviewRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(item => item.Id == bookingId && item.PayerUserId == userId, cancellationToken);
        if (booking is null)
        {
            return BookingErrors.BookingNotFound;
        }

        if (await db.Reviews.AnyAsync(review => review.BookingId == bookingId, cancellationToken))
        {
            return BookingErrors.AlreadyReviewed;
        }

        if (!CanReview(booking, hasReview: false, time.GetUtcNow().UtcDateTime))
        {
            return BookingErrors.NotReviewable;
        }

        var review = new Review(booking.Id, booking.TripId, booking.OwnerId, userId, request.Rating, request.Comment);
        db.Reviews.Add(review);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // UX on Reviews.BookingId: the same review was sent twice at once.
            return BookingErrors.AlreadyReviewed;
        }

        return ToResponse(review);
    }

    /// <summary>A booking can be rated once the trip has arrived (or departed, when no arrival time is known).</summary>
    internal static bool CanReview(BookingEntity booking, bool hasReview, DateTime now) =>
        !hasReview
        && booking.Status is BookingStatus.Confirmed or BookingStatus.Completed
        && now >= (booking.ArrivalUtc ?? booking.DepartureUtc);

    internal static ReviewResponse ToResponse(Review review) => new(review.Rating, review.Comment, review.OwnerReply, review.CreatedAt);
}
