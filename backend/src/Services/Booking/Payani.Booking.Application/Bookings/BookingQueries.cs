using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;

namespace Payani.Booking.Application.Bookings;

public enum MyBookingsScope
{
    Upcoming = 1,
    Past = 2,
    All = 3,
}

/// <summary>"My bookings" and the e-ticket view for the signed-in customer.</summary>
public sealed class BookingQueries(IBookingDbContext db, TimeProvider time)
{
    public async Task<PagedResult<BookingListItem>> MineAsync(Guid userId, MyBookingsScope scope, PageRequest page, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var query = db.Bookings.AsNoTracking().Where(booking => booking.PayerUserId == userId);
        query = scope switch
        {
            MyBookingsScope.Upcoming => query.Where(booking => booking.DepartureUtc >= now && (booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.Confirmed)),
            MyBookingsScope.Past => query.Where(booking => booking.DepartureUtc < now || (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)),
            _ => query,
        };

        var total = await query.CountAsync(cancellationToken);
        var ordered = scope == MyBookingsScope.Upcoming ? query.OrderBy(booking => booking.DepartureUtc) : query.OrderByDescending(booking => booking.DepartureUtc);
        var items = await ordered.Include(booking => booking.Passengers).AsSplitQuery().Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<BookingListItem>(items.Select(BookingMapper.ToListItem).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<BookingResponse>> GetMineAsync(Guid bookingId, Guid userId, CancellationToken cancellationToken)
    {
        var booking = await db.Bookings.AsNoTracking()
            .Include(item => item.Passengers)
            .Include(item => item.Seats)
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.Id == bookingId && item.PayerUserId == userId, cancellationToken);
        if (booking is null)
        {
            return BookingErrors.BookingNotFound;
        }

        var tickets = await db.Tickets.AsNoTracking().Where(ticket => ticket.BookingId == booking.Id).ToListAsync(cancellationToken);
        var review = await db.Reviews.AsNoTracking().FirstOrDefaultAsync(item => item.BookingId == booking.Id, cancellationToken);
        return BookingMapper.ToResponse(booking, tickets, review, time.GetUtcNow().UtcDateTime);
    }

    /// <summary>True when the user has a confirmed or completed booking on the trip (or hire job).</summary>
    public Task<bool> IsTravellingAsync(Guid userId, Guid tripId, CancellationToken cancellationToken) =>
        db.Bookings.AsNoTracking().AnyAsync(
            booking => booking.TripId == tripId && booking.PayerUserId == userId
                && (booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed),
            cancellationToken);
}
