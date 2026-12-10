using Microsoft.AspNetCore.Authentication.JwtBearer;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;
using Payani.Tracking.Api.Endpoints;
using Payani.Tracking.Api.Hubs;
using Payani.Tracking.Application;
using Payani.Tracking.Infrastructure;
using Payani.Tracking.Infrastructure.Jobs;
using Payani.Tracking.Infrastructure.Persistence;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-tracking");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Tracking API", "Live trip tracking: GPS from the driver app, the vehicle's position for passengers, and the SignalR hub /hubs/tracking.");

builder.AddTrackingInfrastructure();
builder.Services.AddTrackingApplication();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<TripAccess>();
builder.Services.AddScoped<ILiveTripNotifier, SignalRTripNotifier>();

// SignalR clients cannot send an Authorization header on WebSocket upgrades: read the token from the query string.
builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
{
    var previous = options.Events?.OnMessageReceived;
    options.Events ??= new JwtBearerEvents();
    options.Events.OnMessageReceived = async context =>
    {
        if (previous is not null)
        {
            await previous(context);
        }

        var token = context.Request.Query["access_token"].ToString();
        if (string.IsNullOrEmpty(context.Token) && !string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
        {
            context.Token = token;
        }
    };
});

// Redis backplane: a position recorded by one instance reaches watchers connected to any other.
var redis = builder.Configuration.GetConnectionString("redis")
    ?? throw new InvalidOperationException("Connection string 'redis' is missing. Set ConnectionStrings__redis, for example localhost:6379.");
builder.Services.AddSignalR()
    .AddStackExchangeRedis(redis, options => options.Configuration.ChannelPrefix = RedisChannel.Literal("payani:tracking"));

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapTrackingEndpoints();
app.MapHub<TrackingHub>("/hubs/tracking");

await app.MigrateDatabaseAsync<TrackingDbContext>();
app.UseTrackingJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
