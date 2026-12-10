using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;
using Payani.Trip.Api.Endpoints;
using Payani.Trip.Application;
using Payani.Trip.Infrastructure;
using Payani.Trip.Infrastructure.Jobs;
using Payani.Trip.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-trip");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Trip API", "Stops, routes, trip search, owner schedules and trips, and the admin catalogue and pricing.");

builder.AddTripInfrastructure();
builder.Services.AddTripApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapCatalogEndpoints();
app.MapOwnerTripEndpoints();
app.MapFleetTripEndpoints();
app.MapTripAdminEndpoints();

await app.MigrateDatabaseAsync<TripDbContext>();
app.UseTripJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
