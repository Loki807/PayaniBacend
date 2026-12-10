using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Application.Bookings;

/// <summary>Which payment methods the app should offer right now, as the admin set them.</summary>
public sealed record PaymentOptionsResponse(bool CardEnabled, bool CashEnabled, decimal CashLimitPerBooking, string Currency);

public sealed class PaymentOptionsQuery(IBookingDbContext db)
{
    public async Task<PaymentOptionsResponse> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        // Same defaults as BookingCommands: card is on until switched off; cash needs the admin to turn it on.
        return settings is null
            ? new PaymentOptionsResponse(true, false, 0m, Money.Lkr)
            : new PaymentOptionsResponse(settings.PayHereEnabled, settings.CashEnabled, settings.CashLimitPerBooking, Money.Lkr);
    }
}
