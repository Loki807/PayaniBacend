using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Trips;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Bookings;

/// <summary>
/// Creates bookings from seat holds and cancels them. A card booking stays Pending until Payment Service reports the
/// payment; a cash booking (when cash is allowed) is confirmed at once and paid to the driver.
/// </summary>
public sealed class BookingCommands(
    IBookingDbContext db,
    ISeatHoldStore holds,
    ITripCatalog catalog,
    BookingLifecycle lifecycle,
    IIntegrationEventPublisher events,
    IValidator<CreateBookingRequest> createValidator,
    IValidator<CancelBookingRequest> cancelValidator,
    TimeProvider time)
{
    public async Task<Result<BookingResponse>> CreateAsync(Guid userId, string languageCode, CreateBookingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request = Normalize(request);
        if (await createValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hold = await holds.GetAsync(request.HoldId, cancellationToken);
        if (hold is null || hold.UserId != userId || hold.ExpiresAtUtc <= now)
        {
            return BookingErrors.HoldNotFound;
        }

        if (request.Passengers.Count != hold.SeatNumbers.Count)
        {
            return BookingErrors.PassengerCountMismatch;
        }

        var quoteResult = await catalog.QuoteAsync(hold.TripId, hold.FromStopId, hold.ToStopId, languageCode, cancellationToken);
        if (quoteResult.IsFailure)
        {
            return quoteResult.Error;
        }

        var quote = quoteResult.Value;
        if (!quote.IsBookable)
        {
            return BookingErrors.TripNotBookable;
        }

        var seated = AssignSeats(request.Passengers, hold.SeatNumbers);
        if (seated is null)
        {
            return BookingErrors.SeatNotInHold;
        }

        var ladiesOnly = quote.Seats.Where(seat => seat.LadiesOnly).Select(seat => seat.SeatNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (seated.Any(passenger => ladiesOnly.Contains(passenger.SeatNumber!) && passenger.Gender != PassengerGender.Female))
        {
            return BookingErrors.LadiesOnlySeat;
        }

        var pickup = PointName(quote.From, request.PickupPointId);
        if (request.PickupPointId is not null && pickup is null)
        {
            return BookingErrors.PickupPointUnknown;
        }

        var drop = PointName(quote.To, request.DropPointId);
        if (request.DropPointId is not null && drop is null)
        {
            return BookingErrors.DropPointUnknown;
        }

        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var total = (quote.Fare + quote.BookingFeePerSeat) * seated.Count;
        if (request.PaymentMethod == PaymentMethod.PayHere && settings is { PayHereEnabled: false })
        {
            return BookingErrors.PaymentMethodOff;
        }

        if (request.PaymentMethod == PaymentMethod.CashToDriver)
        {
            if (settings is not { CashEnabled: true })
            {
                return BookingErrors.PaymentMethodOff;
            }

            if (total > settings.CashLimitPerBooking)
            {
                return BookingErrors.CashLimit;
            }
        }

        var booking = BookingEntity.CreatePending(
            quote.TripId,
            quote.OwnerId,
            userId,
            quote.TripType,
            quote.DepartureUtc,
            request.PaymentMethod,
            new BookingContact(request.Contact.Name, request.Contact.Phone, request.Contact.Email, request.Contact.IsForSomeoneElse, languageCode),
            seated,
            quote.Fare,
            quote.BookingFeePerSeat,
            hold.HoldId,
            hold.ExpiresAtUtc,
            request.PickupPointId,
            request.DropPointId,
            new BookingJourney(
                quote.RouteId,
                quote.From.StopId,
                quote.To.StopId,
                quote.From.Name,
                quote.To.Name,
                quote.RouteName,
                quote.OperatorName,
                pickup,
                drop,
                quote.ArrivalUtc,
                quote.RefundRules.Select(rule => new RefundRule(rule.MinHoursBeforeDeparture, rule.RefundPercent)).ToList()));

        if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            var promoError = await ApplyPromoAsync(booking, userId, request.PromoCode, quote, now, cancellationToken);
            if (promoError is not null)
            {
                return promoError;
            }
        }

        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == quote.TripId, cancellationToken);
        if (inventory is null || inventory.Status != InventoryStatus.Open)
        {
            return BookingErrors.TripNotBookable;
        }

        if (inventory.AvailableSeats < seated.Count)
        {
            return BookingErrors.NotEnoughSeats;
        }

        inventory.ReserveSeats(seated.Count);
        db.Bookings.Add(booking);
        await events.PublishAsync(
            new BookingCreated(
                booking.Id,
                booking.Reference,
                booking.TripId,
                booking.OwnerId,
                booking.PayerUserId,
                booking.Seats.Select(seat => seat.SeatNumber).ToList(),
                booking.TotalAmount,
                booking.BookingFee,
                booking.Currency,
                booking.PaymentMethod,
                hold.ExpiresAtUtc,
                booking.TripType,
                booking.DepartureUtc,
                booking.SeatSubtotal,
                booking.DiscountAmount,
                booking.ContactName,
                booking.ContactPhone,
                booking.ContactEmail,
                booking.LanguageCode),
            cancellationToken);

        // Cash is paid to the driver, and a fully discounted booking has nothing to pay: both are confirmed now.
        var confirmNow = booking.PaymentMethod == PaymentMethod.CashToDriver || booking.TotalAmount == 0m;
        if (confirmNow)
        {
            await lifecycle.ConfirmAsync(booking, paid: booking.PaymentMethod != PaymentMethod.CashToDriver, now, cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BookingErrors.Busy;
        }
        catch (DbUpdateException)
        {
            // UX_BookedSeats_Trip_Seat_Active: another booking got one of these seats first.
            return BookingErrors.SeatsTaken;
        }

        if (confirmNow)
        {
            await holds.ReleaseAsync(hold.HoldId, cancellationToken);
        }

        return await ResponseAsync(booking, cancellationToken);
    }

    /// <summary>What the customer would get back if they cancelled now.</summary>
    public async Task<Result<CancellationQuote>> QuoteCancellationAsync(Guid bookingId, Guid userId, CancellationToken cancellationToken)
    {
        var booking = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(item => item.Id == bookingId && item.PayerUserId == userId, cancellationToken);
        if (booking is null)
        {
            return BookingErrors.BookingNotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var problem = CancelProblem(booking, now);
        return new CancellationQuote(booking.Id, problem is null, problem is null ? booking.RefundDue(now) : 0m, booking.PaymentState == PaymentState.Paid ? booking.TotalAmount : 0m, booking.Currency, problem?.Message);
    }

    /// <summary>The customer cancels their own booking; the refund follows the terms agreed when booking.</summary>
    public async Task<Result<BookingResponse>> CancelByCustomerAsync(Guid bookingId, Guid userId, CancelBookingRequest request, CancellationToken cancellationToken)
    {
        if (await cancelValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var booking = await LoadAsync(bookingId, cancellationToken);
        if (booking is null || booking.PayerUserId != userId)
        {
            return BookingErrors.BookingNotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (CancelProblem(booking, now) is { } problem)
        {
            return problem;
        }

        await lifecycle.CancelAsync(booking, userId, request.Reason.Trim(), booking.RefundDue(now), now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await holds.ReleaseAsync(booking.HoldId ?? Guid.Empty, cancellationToken);
        return await ResponseAsync(booking, cancellationToken);
    }

    internal async Task<BookingEntity?> LoadAsync(Guid bookingId, CancellationToken cancellationToken) =>
        await db.Bookings.Include(item => item.Passengers).Include(item => item.Seats).FirstOrDefaultAsync(item => item.Id == bookingId, cancellationToken);

    internal async Task<BookingResponse> ResponseAsync(BookingEntity booking, CancellationToken cancellationToken)
    {
        var tickets = await db.Tickets.AsNoTracking().Where(ticket => ticket.BookingId == booking.Id).ToListAsync(cancellationToken);
        var review = await db.Reviews.AsNoTracking().FirstOrDefaultAsync(item => item.BookingId == booking.Id, cancellationToken);
        return BookingMapper.ToResponse(booking, tickets, review, time.GetUtcNow().UtcDateTime);
    }

    internal static Error? CancelProblem(BookingEntity booking, DateTime now)
    {
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            return BookingErrors.NotCancellable;
        }

        return booking.DepartureUtc <= now ? BookingErrors.Departed : null;
    }

    private async Task<Error?> ApplyPromoAsync(BookingEntity booking, Guid userId, string code, TripSegmentQuote quote, DateTime now, CancellationToken cancellationToken)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var promo = await db.PromoCodes.FirstOrDefaultAsync(item => item.Code == normalized, cancellationToken);
        if (promo is null)
        {
            return BookingErrors.PromoInvalid;
        }

        var used = await db.PromoRedemptions.CountAsync(item => item.PromoCodeId == promo.Id && item.UserId == userId, cancellationToken);
        if (used >= promo.PerUserLimit)
        {
            return BookingErrors.PromoUsed;
        }

        var discount = promo.DiscountFor(booking.SeatSubtotal, quote.TripType, quote.RouteId, now);
        if (discount <= 0)
        {
            return BookingErrors.PromoInvalid;
        }

        booking.ApplyDiscount(promo.Code, discount);
        promo.RecordUse();
        db.PromoRedemptions.Add(new PromoRedemption(promo.Id, booking.Id, userId, discount, now));
        return null;
    }

    /// <summary>Passengers who name a seat get it; the others take the remaining held seats in order.</summary>
    private static List<PassengerSeat>? AssignSeats(IReadOnlyList<PassengerRequest> passengers, IReadOnlyList<string> heldSeats)
    {
        var free = new List<string>(heldSeats);
        var named = passengers.Where(passenger => !string.IsNullOrWhiteSpace(passenger.SeatNumber)).Select(passenger => passenger.SeatNumber!.Trim().ToUpperInvariant()).ToList();
        if (named.Count != named.Distinct().Count() || named.Any(seat => !free.Contains(seat, StringComparer.OrdinalIgnoreCase)))
        {
            return null;
        }

        free.RemoveAll(seat => named.Contains(seat, StringComparer.OrdinalIgnoreCase));
        var queue = new Queue<string>(free);
        return passengers
            .Select(passenger => new PassengerSeat(
                passenger.FullName,
                passenger.PhoneNumber,
                passenger.Gender,
                string.IsNullOrWhiteSpace(passenger.SeatNumber) ? queue.Dequeue() : passenger.SeatNumber.Trim().ToUpperInvariant(),
                string.IsNullOrWhiteSpace(passenger.IdentityNumber) ? null : passenger.IdentityNumber.Trim()))
            .ToList();
    }

    private static string? PointName(QuoteStop stop, Guid? pointId) =>
        pointId is { } id ? stop.Points.FirstOrDefault(point => point.Id == id)?.Name : null;

    private static CreateBookingRequest Normalize(CreateBookingRequest request) =>
        request with
        {
            Passengers = request.Passengers?.Select(passenger => passenger with { PhoneNumber = PayaniRules.NormalizeSriLankaPhone(passenger.PhoneNumber ?? string.Empty), FullName = passenger.FullName?.Trim() ?? string.Empty }).ToList() ?? [],
            Contact = request.Contact is null ? null! : request.Contact with { Phone = PayaniRules.NormalizeSriLankaPhone(request.Contact.Phone ?? string.Empty), Name = request.Contact.Name?.Trim() ?? string.Empty, Email = string.IsNullOrWhiteSpace(request.Contact.Email) ? null : request.Contact.Email.Trim() },
        };
}
