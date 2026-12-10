using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Reporting.Api.Endpoints;
using Payani.Reporting.Application;
using Payani.Reporting.Infrastructure;
using Payani.Reporting.Infrastructure.Jobs;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-reporting");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Reporting API", "Admin reports built from booking and payment events: sales, Payani's revenue, top routes and operators, cancellations, and a CSV export.");

builder.AddReportingInfrastructure();
builder.Services.AddReportingApplication();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapReportingAdminEndpoints();

await app.MigrateDatabaseAsync<ReportingDbContext>();
app.UseReportingJobs();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
