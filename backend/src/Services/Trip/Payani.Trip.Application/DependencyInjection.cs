using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Trip.Application.Admin;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Owners;
using Payani.Trip.Application.Scheduling;

namespace Payani.Trip.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTripApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CatalogService>(includeInternalTypes: true);
        services.AddScoped<CatalogService>();
        services.AddScoped<SegmentQuoteService>();
        services.AddScoped<TripListing>();
        services.AddScoped<TripCommands>();
        services.AddScoped<OwnerTripService>();
        services.AddScoped<Fleet.FleetTripService>();
        services.AddScoped<NetworkAdminService>();
        services.AddScoped<OperationsAdminService>();
        services.AddScoped<CommercialAdminService>();
        services.AddScoped<TripGenerator>();
        services.AddScoped<TripGenerationService>();
        return services;
    }
}
