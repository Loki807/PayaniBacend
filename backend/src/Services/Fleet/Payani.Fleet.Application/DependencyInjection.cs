using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Fleet.Application.Admin;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Application.Documents;
using Payani.Fleet.Application.Drivers;
using Payani.Fleet.Application.Owners;
using Payani.Fleet.Application.Vehicles;

namespace Payani.Fleet.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddFleetApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<OwnerService>(includeInternalTypes: true);
        services.AddScoped<OwnerContext>();
        services.AddScoped<OwnerService>();
        services.AddScoped<VehicleService>();
        services.AddScoped<DriverService>();
        services.AddScoped<DocumentService>();
        services.AddScoped<FleetAdminService>();
        return services;
    }
}
