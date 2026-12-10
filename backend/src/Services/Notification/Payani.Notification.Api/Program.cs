using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Notification.Api.Endpoints;
using Payani.Notification.Application;
using Payani.Notification.Infrastructure;
using Payani.Notification.Infrastructure.Jobs;
using Payani.Notification.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-notification");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Notification API", "SMS (Text.lk), push (Expo) and e-mail in Tamil, English and Sinhala: device registration for the apps, and templates and the message log for admins.");

builder.AddNotificationInfrastructure();
builder.Services.AddNotificationApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapDeviceEndpoints();
app.MapNotificationAdminEndpoints();

await app.MigrateDatabaseAsync<NotificationDbContext>();
app.UseNotificationJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
