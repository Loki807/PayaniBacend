using Payani.Booking.Api.Endpoints;
using Payani.Booking.Application;
using Payani.Booking.Infrastructure;
using Payani.Booking.Infrastructure.Jobs;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-booking");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Booking API", "Seat maps, 10-minute seat holds, bookings with QR e-tickets, cancellations and refunds, and the admin booking desk.");

builder.AddBookingInfrastructure();
builder.Services.AddBookingApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapBookingEndpoints();
app.MapBookingAdminEndpoints();
app.MapFleetBookingEndpoints();
app.MapHireEndpoints();

await app.MigrateDatabaseAsync<BookingDbContext>();
app.UseBookingJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
