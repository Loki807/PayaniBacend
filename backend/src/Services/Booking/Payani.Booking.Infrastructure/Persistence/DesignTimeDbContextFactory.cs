using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Booking.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<BookingDbContext>
{
    protected override string ConnectionName => "bookingdb";

    protected override string DatabaseName => "BookingDb";

    protected override BookingDbContext Create(DbContextOptions<BookingDbContext> options) => new(options);
}
