using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Payment.Api.Endpoints;
using Payani.Payment.Application;
using Payani.Payment.Infrastructure;
using Payani.Payment.Infrastructure.Jobs;
using Payani.Payment.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-payment");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Payment API", "PayHere checkout and notifications, refunds, commission, payment settings and operator ledgers.");

builder.AddPaymentInfrastructure();
builder.Services.AddPaymentApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapPaymentEndpoints();
app.MapPaymentAdminEndpoints();
app.MapSimulatorEndpoints();

await app.MigrateDatabaseAsync<PaymentDbContext>();
app.UsePaymentJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
