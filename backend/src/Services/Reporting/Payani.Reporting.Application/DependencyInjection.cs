using Microsoft.Extensions.DependencyInjection;
using Payani.Reporting.Application.Events;
using Payani.Reporting.Application.Reports;

namespace Payani.Reporting.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddReportingApplication(this IServiceCollection services)
    {
        services.AddScoped<DailySalesBuilder>();
        services.AddScoped<ReportingEventHandler>();
        services.AddScoped<ReportQueries>();
        return services;
    }
}
