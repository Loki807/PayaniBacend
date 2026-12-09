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
using Payani.BuildingBlocks.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Admin;

/// <summary>Bookings for the admin panel: search, detail, cancel with refund, cash collected, daily summary.</summary>
public sealed class BookingAdminService(
    IBookingDbContext db,
    BookingCommands commands,
    BookingLifecycle lifecycle,
    ISeatHoldStore holds,
    IIntegrationEventPublisher events,
    IValidator<AdminCancelRequest> cancelValidator,
    TimeProvider time)
{
    public async Task<PagedResult<AdminBookingListItem>> ListAsync(AdminBookingFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Bookings.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            var phone = PayaniRules.NormalizeSriLankaPhone(term);
            query = query.Where(booking =>
                booking.Reference == term.ToUpper() ||
                booking.ContactPhone == phone ||
                booking.ContactName.Contains(term) ||
                (booking.ContactEmail != null && booking.ContactEmail == term));
        }

        if (filter.Status is { } status)
        {
            query = query.Where(booking => booking.Status == status);
        }

        if (filter.PaymentState is { } paymentState)
        {
            query = query.Where(booking => booking.PaymentState == paymentState);
        }

        if (filter.PaymentMethod is { } method)
        {
            query = query.Where(booking => booking.PaymentMethod == method);
        }

        if (filter.TripType is { } tripType)
        {
            query = query.Where(booking => booking.TripType == tripType);
        }

        if (filter.TripId is { } tripId)
        {
            query = query.Where(booking => booking.TripId == tripId);
        }

        if (filter.DepartureFrom is { } from)
        {
            var fromUtc = SriLankaTime.ToUtc(from.ToDateTime(TimeOnly.MinValue));
            query = query.Where(booking => booking.DepartureUtc >= fromUtc);
        }

        if (filter.DepartureTo is { } to)
        {
            var toUtc = SriLankaTime.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(booking => booking.DepartureUtc < toUtc);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(booking => booking.CreatedAt)
            .Include(booking => booking.Seats)
            .AsSplitQuery()
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminBookingListItem>(items.Select(ToAdminItem).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<BookingResponse>> GetAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var booking = await commands.LoadAsync(bookingId, cancellationToken);
        return booking is null ? BookingErrors.BookingNotFound : await commands.ResponseAsync(booking, cancellationToken);
    }

    public async Task<Result<BookingResponse>> CancelAsync(Guid bookingId, Guid adminId, AdminCancelRequest request, CancellationToken cancellationToken)
    {
        if (await cancelValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var booking = await commands.LoadAsync(bookingId, cancellationToken);
        if (booking is null)
        {
            return BookingErrors.BookingNotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            return BookingErrors.NotCancellable;
        }

        var refund = request.FullRefund ? booking.FullRefundDue() : booking.RefundDue(now);
        var holdId = booking.HoldId;
        await lifecycle.CancelAsync(booking, adminId, request.Reason.Trim(), refund, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (holdId is { } id)
        {
            await holds.ReleaseAsync(id, cancellationToken);
        }

        return await commands.ResponseAsync(booking, cancellationToken);
    }

    /// <summary>The driver handed over the cash, or the office received it.</summary>
    public async Task<Result<BookingResponse>> MarkCashCollectedAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var booking = await commands.LoadAsync(bookingId, cancellationToken);
        if (booking is null)
        {
            return BookingErrors.BookingNotFound;
        }

        if (booking.PaymentMethod != PaymentMethod.CashToDriver || booking.PaymentState != PaymentState.CashDue)
        {
            return BookingErrors.NotCashDue;
        }

        booking.MarkCashCollected();
        await events.PublishAsync(new BookingCashCollected(booking.Id, booking.OwnerId, booking.TotalAmount, booking.Currency, time.GetUtcNow().UtcDateTime), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await commands.ResponseAsync(booking, cancellationToken);
    }

    public async Task<BookingSettingsResponse> SettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        return settings is null
            ? new BookingSettingsResponse(false, false, 0m, DateTime.MinValue)
            : new BookingSettingsResponse(settings.CashEnabled, settings.PayHereEnabled, settings.CashLimitPerBooking, settings.UpdatedAt);
    }

    public async Task<BookingAdminSummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var todayStart = SriLankaTime.ToUtc(SriLankaTime.ToLocal(now).Date);
        var pending = await db.Bookings.CountAsync(booking => booking.Status == BookingStatus.Pending, cancellationToken);
        var confirmedToday = db.Bookings.Where(booking => booking.ConfirmedAt >= todayStart && (booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed));
        var confirmed = await confirmedToday.CountAsync(cancellationToken);
        var revenue = await confirmedToday.SumAsync(booking => (decimal?)booking.TotalAmount, cancellationToken) ?? 0m;
        var seats = await db.BookedSeats.CountAsync(seat => seat.IsActive && confirmedToday.Any(booking => booking.Id == seat.BookingId), cancellationToken);
        var cancelled = await db.Bookings.CountAsync(booking => booking.Status == BookingStatus.Cancelled && booking.CancelledAt >= todayStart, cancellationToken);
        var expired = await db.Bookings.CountAsync(booking => booking.Status == BookingStatus.Expired && booking.HoldExpiresAt >= todayStart, cancellationToken);
        return new BookingAdminSummary(pending, confirmed, cancelled, expired, revenue, seats, Money.Lkr);
    }

    private static AdminBookingListItem ToAdminItem(BookingEntity booking) =>
        new(
            booking.Id,
            booking.Reference,
            booking.TripId,
            booking.Status,
            booking.PaymentState,
            booking.PaymentMethod,
            booking.TripType,
            booking.RouteName,
            booking.OperatorName,
            booking.FromStopName,
            booking.ToStopName,
            booking.DepartureUtc,
            SriLankaTime.ToLocalOffset(booking.DepartureUtc),
            booking.ContactName,
            booking.ContactPhone,
            booking.Seats.Select(seat => seat.SeatNumber).Order().ToList(),
            booking.TotalAmount,
            booking.RefundAmount,
            booking.Currency,
            booking.CreatedAt);
}
