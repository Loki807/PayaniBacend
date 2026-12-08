using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Payani.BuildingBlocks.Contracts.Security;

namespace Payani.ServiceDefaults.Security;

public static class AuthenticationExtensions
{
    /// <summary>
    /// JWT bearer authentication plus the shared role policies. Used by the gateway (first check) and by every
    /// service (defence in depth: services never trust the network).
    /// </summary>
    public static IHostApplicationBuilder AddPayaniAuthentication(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddOptions<JwtOptions>()
            .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= JwtOptions.MinimumKeyBytes,
                $"Jwt:SigningKey must be at least {JwtOptions.MinimumKeyBytes} bytes. Set it with user-secrets or the Jwt__SigningKey environment variable.")
            .ValidateOnStart();

        builder.Services.AddSingleton<IJwtTokenIssuer, JwtTokenIssuer>();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, IHostEnvironment>((bearer, jwtOptions, environment) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.RequireHttpsMetadata = !environment.IsDevelopment();
                bearer.TokenValidationParameters = CreateValidationParameters(jwt);
            });

        builder.Services.AddAuthorizationBuilder()
            .AddPayaniPolicies();

        return builder;
    }

    public static TokenValidationParameters CreateValidationParameters(JwtOptions jwt)
    {
        ArgumentNullException.ThrowIfNull(jwt);
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(jwt.ClockSkewSeconds),
            NameClaimType = PayaniClaimTypes.Subject,
            RoleClaimType = PayaniClaimTypes.Role,
        };
    }

    public static AuthorizationBuilder AddPayaniPolicies(this AuthorizationBuilder authorization)
    {
        ArgumentNullException.ThrowIfNull(authorization);

        return authorization
            .AddPolicy(PayaniPolicies.Authenticated, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(PayaniPolicies.Customer, policy => policy.RequireRole(PayaniRoles.Customer))
            .AddPolicy(PayaniPolicies.Owner, policy => policy.RequireRole(PayaniRoles.Owner).RequireClaim(PayaniClaimTypes.OwnerId))
            .AddPolicy(PayaniPolicies.Driver, policy => policy.RequireRole(PayaniRoles.Driver).RequireClaim(PayaniClaimTypes.DriverId))
            .AddPolicy(PayaniPolicies.Fleet, policy => policy.RequireRole(PayaniRoles.Owner, PayaniRoles.Driver).RequireClaim(PayaniClaimTypes.OwnerId))
            .AddPolicy(PayaniPolicies.Admin, policy => policy.RequireRole([.. PayaniRoles.AdminRoles]))
            .AddPolicy(PayaniPolicies.SuperAdmin, policy => policy.RequireRole(PayaniRoles.SuperAdmin))
            .AddPolicy(PayaniPolicies.Operations, policy => policy.RequireRole(PayaniRoles.SuperAdmin, PayaniRoles.Operations))
            .AddPolicy(PayaniPolicies.Finance, policy => policy.RequireRole(PayaniRoles.SuperAdmin, PayaniRoles.Finance))
            .AddPolicy(PayaniPolicies.Support, policy => policy.RequireRole(PayaniRoles.SuperAdmin, PayaniRoles.Operations, PayaniRoles.Support));
    }
}
