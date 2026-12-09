using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.Booking.Application.Saga;
using Payani.BuildingBlocks.Infrastructure.Jobs;

namespace Payani.Booking.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class BookingJobOptions : JobOptions
{
    /// <summary>How often unpaid bookings whose hold ran out are expired (default every minute).</summary>
    public string ExpireBookingsCron { get; set; } = "* * * * *";
}

public static class BookingJobs
{
    public const string ExpireBookingsJobId = "expire-unpaid-bookings";

    public static WebApplication UseBookingJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<BookingJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<BookingSaga>(
            ExpireBookingsJobId,
            saga => saga.ExpireOverdueAsync(CancellationToken.None),
            options.ExpireBookingsCron);

        return app.UsePayaniHangfireDashboard(options);
    }
}
