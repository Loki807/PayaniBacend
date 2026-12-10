using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Booking.Application.Admin;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Holds;
using Payani.Booking.Application.Saga;

namespace Payani.Booking.Application;

public static class DependencyInjection
{
    /// <summary>Registers the booking use cases. The host binds <see cref="Common.BookingOptions"/> from configuration.</summary>
    public static IServiceCollection AddBookingApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<BookingCommands>(includeInternalTypes: true);
        services.AddScoped<SeatHoldService>();
        services.AddScoped<BookingLifecycle>();
        services.AddScoped<BookingCommands>();
        services.AddScoped<BookingQueries>();
        services.AddScoped<ReviewService>();
        services.AddScoped<PaymentOptionsQuery>();
        services.AddScoped<BookingAdminService>();
        services.AddScoped<PromoAdminService>();
        services.AddScoped<BookingSaga>();
        services.AddScoped<Fleet.FleetBookingService>();
        services.AddScoped<Hire.HireService>();
        return services;
    }
}
