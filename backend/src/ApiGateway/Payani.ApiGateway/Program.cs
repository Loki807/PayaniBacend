using Microsoft.AspNetCore.HttpOverrides;
using Payani.ApiGateway;
using Payani.ApiGateway.Middleware;
using Payani.ApiGateway.RateLimiting;
using Payani.ServiceDefaults;
using Payani.ServiceDefaults.Http;
using Payani.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(GatewayInfo.ServiceName);
builder.AddPayaniAuthentication();
builder.AddPayaniCors();
builder.AddGatewayRateLimiting();
builder.Services.AddGatewayHubTokenSupport();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.UseForwardedHeaders();
app.UsePayaniDefaults();
app.UseMiddleware<CorrelationIdMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(CorsExtensions.PolicyName);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapGatewayEndpoints();
app.MapReverseProxy();

await app.RunAsync();

/// <summary>Entry point marker used by integration tests (WebApplicationFactory).</summary>
public partial class Program;
