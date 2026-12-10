using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Payani.Tracking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTrackingApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<TrackingService>(includeInternalTypes: true);
        services.AddScoped<TrackingService>();
        return services;
    }
}
