using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Payani.Booking.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Abstractions;

/// <summary>BookingDb as the application layer sees it.</summary>
public interface IBookingDbContext
{
    DbSet<TripInventory> TripInventory { get; }

    DbSet<BookingEntity> Bookings { get; }

    DbSet<BookingPassenger> Passengers { get; }

    DbSet<BookedSeat> BookedSeats { get; }

    DbSet<Ticket> Tickets { get; }

    DbSet<PromoCode> PromoCodes { get; }

    DbSet<PromoRedemption> PromoRedemptions { get; }

    DbSet<BookingSettings> Settings { get; }

    DbSet<Review> Reviews { get; }

    DbSet<HireRequest> HireRequests { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
