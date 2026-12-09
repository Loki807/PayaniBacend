using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Fleet.Api.Endpoints;
using Payani.Fleet.Application;
using Payani.Fleet.Infrastructure;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-fleet");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Fleet API", "Owner sign-up, vehicles, drivers, documents and the admin approval process.");

builder.AddFleetInfrastructure();
builder.Services.AddFleetApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapOwnerEndpoints();
app.MapFleetAdminEndpoints();

await app.MigrateDatabaseAsync<FleetDbContext>();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
