using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Notification.Application.Admin;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Application.Devices;
using Payani.Notification.Application.Events;
using Payani.Notification.Application.Jobs;

namespace Payani.Notification.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<DeviceService>(includeInternalTypes: true);
        services.AddScoped<NotificationDispatcher>();
        services.AddScoped<NotificationEventHandler>();
        services.AddScoped<NotificationJobsService>();
        services.AddScoped<DeviceService>();
        services.AddScoped<NotificationAdminService>();
        services.AddScoped<Audience.AudienceDirectory>();
        services.AddScoped<Campaigns.CampaignAudienceQuery>();
        services.AddScoped<Campaigns.CampaignSender>();
        services.AddScoped<Campaigns.CampaignService>();
        return services;
    }
}
