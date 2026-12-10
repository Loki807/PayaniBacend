using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Hire;

/// <summary>
/// Private van hire and airport transfers: the customer asks, owners answer with a price (or the customer takes a
/// fixed airport price), the customer accepts one quote and pays, and the owner's driver does the job. An accepted
/// hire gets a <see cref="TripInventory"/> row whose id is the quote id, so starting, ending, the passenger list and
/// live tracking work as for a scheduled trip.
/// </summary>
public sealed class HireService(
    IBookingDbContext db,
    ICurrentUser currentUser,
    ITripCatalog catalog,
    BookingCommands commands,
    BookingLifecycle lifecycle,
    IIntegrationEventPublisher events,
    IValidator<CreateHireRequest> createValidator,
    IValidator<SendQuoteRequest> quoteValidator,
    IValidator<AcceptQuoteRequest> acceptValidator,
    TimeProvider time)
{
    /// <summary>The customer has this long to pay a card hire before the booking lapses.</summary>
    public static readonly TimeSpan PayWithin = TimeSpan.FromMinutes(30);

    /// <summary>A hire can be started from this long before pickup.</summary>
    public static readonly TimeSpan StartWindowBefore = TimeSpan.FromHours(2);

    // ---------------- Customer ----------------

    public async Task<Result<HireRequestResponse>> CreateAsync(Guid userId, string languageCode, CreateHireRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request = request with
        {
            ContactPhone = PayaniRules.NormalizeSriLankaPhone(request.ContactPhone ?? string.Empty),
            ContactName = request.ContactName?.Trim() ?? string.Empty,
            PickupAddress = request.PickupAddress?.Trim() ?? string.Empty,
            DropAddress = request.DropAddress?.Trim() ?? string.Empty,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            PickupAtUtc = DateTime.SpecifyKind(request.PickupAtUtc, DateTimeKind.Utc),
        };
        if (await createValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        TransferRateInfo? rate = null;
        if (request.TransferRateId is { } rateId)
        {
            var rates = await catalog.TransferRatesAsync(request.AirportStopId!.Value, request.PassengerCount, languageCode, cancellationToken);
            if (rates.IsFailure)
            {
                return rates.Error;
            }

            rate = rates.Value.FirstOrDefault(candidate => candidate.Id == rateId);
            if (rate is null)
            {
                return BookingErrors.TransferRateUnavailable;
            }
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hire = new HireRequest(
            userId,
            request.TripType,
            request.TripType == TripType.AirportTransfer ? request.Direction : TransferDirection.None,
            request.PickupAddress,
            request.PickupLatitude,
            request.PickupLongitude,
            request.DropAddress,
            request.TripType == TripType.AirportTransfer ? request.AirportStopId : null,
            request.FlightNumber,
            request.PickupAtUtc,
            request.PassengerCount,
            request.LuggageCount,
            rate?.VehicleType ?? request.VehicleType,
            rate?.HasAirConditioning ?? request.NeedsAirConditioning,
            request.ContactName,
            request.ContactPhone,
            request.Notes,
            now);
        if (rate is not null)
        {
            hire.AddQuote(rate.OwnerId, rate.OperatorName, null, rate.Destination, rate.Price, null, hire.ExpiresAt, isFixedPrice: true);
        }

        db.HireRequests.Add(hire);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(hire);
    }

    public async Task<PagedResult<HireRequestResponse>> MineAsync(Guid userId, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var query = db.HireRequests.AsNoTracking().Where(request => request.CustomerUserId == userId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.Include(request => request.Quotes)
            .OrderByDescending(request => request.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<HireRequestResponse>(rows.Select(ToResponse).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<HireRequestResponse>> GetMineAsync(Guid userId, Guid requestId, CancellationToken cancellationToken)
    {
        var hire = await db.HireRequests.AsNoTracking().Include(request => request.Quotes)
            .FirstOrDefaultAsync(request => request.Id == requestId && request.CustomerUserId == userId, cancellationToken);
        return hire is null ? BookingErrors.HireNotFound : ToResponse(hire);
    }

    public async Task<Result<HireRequestResponse>> CancelAsync(Guid userId, Guid requestId, CancellationToken cancellationToken)
    {
        var hire = await LoadMineAsync(userId, requestId, cancellationToken);
        if (hire is null)
        {
            return BookingErrors.HireNotFound;
        }

        hire.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(hire);
    }

    /// <summary>Accepts one quote and creates the booking; card bookings then go to PayHere like any other booking.</summary>
    public async Task<Result<BookingResponse>> AcceptAsync(Guid userId, string languageCode, Guid requestId, Guid quoteId, AcceptQuoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await acceptValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var hire = await LoadMineAsync(userId, requestId, cancellationToken);
        if (hire is null)
        {
            return BookingErrors.HireNotFound;
        }

        var quote = hire.Quotes.FirstOrDefault(candidate => candidate.Id == quoteId);
        if (quote is null)
        {
            return BookingErrors.QuoteNotFound;
        }

        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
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

            if (quote.Price > settings.CashLimitPerBooking)
            {
                return BookingErrors.CashLimit;
            }
        }

        var rules = await catalog.RefundRulesAsync(hire.TripType, cancellationToken);
        if (rules.IsFailure)
        {
            return rules.Error;
        }

        var now = time.GetUtcNow().UtcDateTime;
        hire.Accept(quoteId, now);
        var payBy = now + PayWithin;
        var booking = BookingEntity.CreateForHire(
            hire,
            quote,
            request.PaymentMethod,
            new BookingContact(hire.ContactName, hire.ContactPhone, null, hire.ContactPhone != currentUser.PhoneNumber, languageCode),
            [new PassengerSeat(hire.ContactName, hire.ContactPhone, PassengerGender.Unspecified, null)],
            payBy,
            rules.Value);
        hire.AttachBooking(booking.Id);

        // The job's own inventory row: one "seat" for the whole vehicle.
        var job = new TripInventory(booking.TripId, quote.OwnerId, hire.Id, hire.TripType, Shorten(hire.PickupAddress), Shorten(hire.DropAddress), hire.PickupAtUtc, 1, quote.Price, quote.Currency);
        job.ReserveSeats(1);
        db.TripInventory.Add(job);
        db.Bookings.Add(booking);
        await events.PublishAsync(
            new BookingCreated(
                booking.Id,
                booking.Reference,
                booking.TripId,
                booking.OwnerId,
                booking.PayerUserId,
                [],
                booking.TotalAmount,
                booking.BookingFee,
                booking.Currency,
                booking.PaymentMethod,
                payBy,
                booking.TripType,
                booking.DepartureUtc,
                booking.SeatSubtotal,
                booking.DiscountAmount,
                booking.ContactName,
                booking.ContactPhone,
                booking.ContactEmail,
                booking.LanguageCode),
            cancellationToken);
        if (booking.PaymentMethod == PaymentMethod.CashToDriver)
        {
            await lifecycle.ConfirmAsync(booking, paid: false, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await commands.ResponseAsync(booking, cancellationToken);
    }

    // ---------------- Owner ----------------

    /// <summary>Requests still taking quotes, soonest pickup first.</summary>
    public async Task<IReadOnlyList<OpenHireRequest>> OpenRequestsAsync(CancellationToken cancellationToken)
    {
        var ownerId = RequireOwnerId();
        var now = time.GetUtcNow().UtcDateTime;
        var rows = await db.HireRequests.AsNoTracking().Include(request => request.Quotes)
            .Where(request => (request.Status == HireRequestStatus.Open || request.Status == HireRequestStatus.Quoted) && request.ExpiresAt > now)
            .OrderBy(request => request.PickupAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows.Select(request =>
            {
                var mine = request.Quotes.Where(quote => quote.OwnerId == ownerId).OrderByDescending(quote => quote.CreatedAt).FirstOrDefault();
                return new OpenHireRequest(
                    request.Id,
                    request.TripType,
                    request.Direction,
                    request.AirportStopId,
                    request.PickupAddress,
                    request.DropAddress,
                    request.FlightNumber,
                    request.PickupAtUtc,
                    request.PassengerCount,
                    request.LuggageCount,
                    request.VehicleType,
                    request.NeedsAirConditioning,
                    request.Notes,
                    request.ExpiresAt,
                    request.Quotes.Count(quote => quote.Status == QuoteStatus.Offered),
                    mine is null ? null : ToResponse(mine));
            })
            .ToList();
    }

    public async Task<Result<HireQuoteResponse>> SendQuoteAsync(Guid requestId, SendQuoteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await quoteValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var hire = await db.HireRequests.Include(item => item.Quotes).FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken);
        if (hire is null)
        {
            return BookingErrors.HireNotFound;
        }

        var fleet = await catalog.OwnerFleetAsync(cancellationToken);
        if (fleet.IsFailure)
        {
            return fleet.Error;
        }

        if (!fleet.Value.IsActive)
        {
            return BookingErrors.OwnerNotApproved;
        }

        var vehicle = fleet.Value.Vehicles.FirstOrDefault(candidate => candidate.VehicleId == request.VehicleId && candidate.IsActive);
        if (vehicle is null)
        {
            return BookingErrors.HireVehicleUnknown;
        }

        if (vehicle.SeatCount < hire.PassengerCount)
        {
            return BookingErrors.HireVehicleTooSmall;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var validUntil = now.AddHours(request.ValidHours);
        if (validUntil > hire.ExpiresAt)
        {
            validUntil = hire.ExpiresAt;
        }

        var description = $"{vehicle.RegistrationNumber} · {vehicle.SeatCount} seats{(vehicle.HasAirConditioning ? " · A/C" : string.Empty)}";
        var quote = hire.AddQuote(fleet.Value.OwnerId, fleet.Value.BusinessName, vehicle.VehicleId, description, request.Price, string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(), validUntil, isFixedPrice: false);
        await events.PublishAsync(
            new HireQuoteReceived(hire.Id, quote.Id, hire.CustomerUserId, quote.OperatorName, quote.Price, quote.Currency, quote.ValidUntil),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(quote);
    }

    public async Task<Result<HireQuoteResponse>> WithdrawQuoteAsync(Guid quoteId, CancellationToken cancellationToken)
    {
        var ownerId = RequireOwnerId();
        var hireId = await db.HireRequests.AsNoTracking()
            .Where(request => request.Quotes.Any(quote => quote.Id == quoteId && quote.OwnerId == ownerId))
            .Select(request => (Guid?)request.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (hireId is null)
        {
            return BookingErrors.QuoteNotFound;
        }

        var hire = await db.HireRequests.Include(request => request.Quotes).FirstAsync(request => request.Id == hireId, cancellationToken);
        hire.WithdrawQuote(quoteId);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(hire.Quotes.Single(quote => quote.Id == quoteId));
    }

    // ---------------- Owner and drivers: the jobs ----------------

    /// <summary>Accepted hires from 12 hours ago onwards, soonest first.</summary>
    public async Task<IReadOnlyList<HireJob>> JobsAsync(CancellationToken cancellationToken)
    {
        var ownerId = RequireOwnerId();
        var from = time.GetUtcNow().UtcDateTime.AddHours(-12);
        var bookings = await db.Bookings.AsNoTracking()
            .Where(booking => booking.OwnerId == ownerId && booking.HireRequestId != null && booking.DepartureUtc >= from
                && (booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed))
            .OrderBy(booking => booking.DepartureUtc)
            .Take(100)
            .ToListAsync(cancellationToken);
        return await ToJobsAsync(bookings, cancellationToken);
    }

    public async Task<Result<HireJob>> StartJobAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var (booking, job) = await LoadJobAsync(bookingId, cancellationToken);
        if (booking is null || job is null)
        {
            return BookingErrors.HireJobNotFound;
        }

        if (booking.Status != BookingStatus.Confirmed || job.Status != InventoryStatus.Open)
        {
            return BookingErrors.HireJobCannotStart;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (now < booking.DepartureUtc - StartWindowBefore)
        {
            return BookingErrors.HireJobTooEarly;
        }

        var vehicleId = await db.HireRequests.AsNoTracking()
            .Where(request => request.Id == booking.HireRequestId)
            .SelectMany(request => request.Quotes)
            .Where(quote => quote.Id == booking.TripId)
            .Select(quote => quote.VehicleId)
            .FirstOrDefaultAsync(cancellationToken);
        job.MarkDeparted();
        await events.PublishAsync(new TripStarted(booking.TripId, booking.OwnerId, vehicleId, currentUser.DriverId, booking.TripType, now), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (await ToJobsAsync([booking], cancellationToken))[0];
    }

    public async Task<Result<HireJob>> CompleteJobAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var (booking, job) = await LoadJobAsync(bookingId, cancellationToken);
        if (booking is null || job is null)
        {
            return BookingErrors.HireJobNotFound;
        }

        if (booking.Status != BookingStatus.Confirmed || job.Status != InventoryStatus.Departed)
        {
            return BookingErrors.HireJobNotRunning;
        }

        var now = time.GetUtcNow().UtcDateTime;
        job.MarkCompleted();
        booking.Complete();
        await events.PublishAsync(new TripCompleted(booking.TripId, booking.OwnerId, currentUser.DriverId, booking.TripType, now), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (await ToJobsAsync([booking], cancellationToken))[0];
    }

    /// <summary>Hangfire: requests nobody accepted before their deadline are closed.</summary>
    public async Task<int> ExpireOverdueAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var overdue = await db.HireRequests.Include(request => request.Quotes)
            .Where(request => (request.Status == HireRequestStatus.Open || request.Status == HireRequestStatus.Quoted) && request.ExpiresAt <= now)
            .Take(200)
            .ToListAsync(cancellationToken);
        foreach (var request in overdue)
        {
            request.Expire();
        }

        if (overdue.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return overdue.Count;
    }

    private Guid RequireOwnerId() => currentUser.OwnerId ?? throw new InvalidOperationException("The Owner and Fleet policies guarantee an owner_id claim.");

    private Task<HireRequest?> LoadMineAsync(Guid userId, Guid requestId, CancellationToken cancellationToken) =>
        db.HireRequests.Include(request => request.Quotes).FirstOrDefaultAsync(request => request.Id == requestId && request.CustomerUserId == userId, cancellationToken);

    private async Task<(BookingEntity? Booking, TripInventory? Job)> LoadJobAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var ownerId = RequireOwnerId();
        var booking = await db.Bookings.FirstOrDefaultAsync(item => item.Id == bookingId && item.OwnerId == ownerId && item.HireRequestId != null, cancellationToken);
        if (booking is null)
        {
            return (null, null);
        }

        var job = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == booking.TripId, cancellationToken);
        return (booking, job);
    }

    private async Task<IReadOnlyList<HireJob>> ToJobsAsync(IReadOnlyList<BookingEntity> bookings, CancellationToken cancellationToken)
    {
        var requestIds = bookings.Select(booking => booking.HireRequestId!.Value).ToList();
        var tripIds = bookings.Select(booking => booking.TripId).ToList();
        var requests = await db.HireRequests.AsNoTracking().Include(request => request.Quotes)
            .Where(request => requestIds.Contains(request.Id))
            .ToDictionaryAsync(request => request.Id, cancellationToken);
        var jobs = await db.TripInventory.AsNoTracking()
            .Where(item => tripIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Status, cancellationToken);
        return bookings.Select(booking =>
            {
                var request = requests[booking.HireRequestId!.Value];
                var quote = request.Quotes.FirstOrDefault(item => item.Id == booking.TripId);
                return new HireJob(
                    booking.Id,
                    booking.TripId,
                    booking.Reference,
                    booking.TripType,
                    request.Direction,
                    request.PickupAddress,
                    request.DropAddress,
                    request.FlightNumber,
                    request.PickupAtUtc,
                    request.PassengerCount,
                    request.LuggageCount,
                    quote?.VehicleDescription,
                    request.ContactName,
                    request.ContactPhone,
                    request.Notes,
                    booking.Status,
                    jobs.GetValueOrDefault(booking.TripId, InventoryStatus.Open),
                    booking.PaymentMethod,
                    booking.PaymentState,
                    booking.TotalAmount,
                    booking.PaymentState == PaymentState.CashDue ? booking.TotalAmount : 0m,
                    booking.Currency);
            })
            .ToList();
    }

    private static string Shorten(string text) => text.Length <= 60 ? text : string.Concat(text.AsSpan(0, 59), "…");

    internal static HireQuoteResponse ToResponse(HireQuote quote) =>
        new(quote.Id, quote.OwnerId, quote.OperatorName, quote.VehicleId, quote.VehicleDescription, quote.Price, quote.Currency, quote.Message, quote.ValidUntil, quote.IsFixedPrice, quote.Status);

    internal static HireRequestResponse ToResponse(HireRequest request) => new(
        request.Id,
        request.TripType,
        request.Direction,
        request.AirportStopId,
        request.PickupAddress,
        request.DropAddress,
        request.FlightNumber,
        request.PickupAtUtc,
        request.PassengerCount,
        request.LuggageCount,
        request.VehicleType,
        request.NeedsAirConditioning,
        request.ContactName,
        request.ContactPhone,
        request.Notes,
        request.Status,
        request.ExpiresAt,
        request.BookingId,
        request.CreatedAt,
        request.Quotes.OrderBy(quote => quote.Price).Select(ToResponse).ToList());
}
