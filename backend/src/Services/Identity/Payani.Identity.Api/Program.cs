using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Identity.Api.Endpoints;
using Payani.Identity.Api.Services;
using Payani.Identity.Application;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Infrastructure;
using Payani.Identity.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.OpenApi;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("payani-identity");
builder.AddPayaniAuthentication();
builder.AddPayaniSwagger("Payani Identity API", "Phone OTP sign-in, JWT and refresh tokens, profile, saved passengers, admin users and audit log.");

builder.AddIdentityInfrastructure();
builder.Services.AddIdentityApplication();
builder.Services.AddScoped<ITokenFactory, JwtTokenFactory>();
builder.Services.AddScoped<IClientContext, HttpClientContext>();

var app = builder.Build();

app.UsePayaniDefaults();
app.UsePayaniSwagger();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapAuthEndpoints();
app.MapProfileEndpoints();
app.MapAdminEndpoints();

await app.MigrateDatabaseAsync<IdentityDbContext>();
await app.RunAsync();

/// <summary>Entry point marker for integration tests.</summary>
public partial class Program;
