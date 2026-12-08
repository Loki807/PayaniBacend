using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Identity.Application.Admin;
using Payani.Identity.Application.Auth;
using Payani.Identity.Application.Profile;

namespace Payani.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<AuthService>(includeInternalTypes: true);
        services.AddScoped<AuthService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<AdminUserService>();
        return services;
    }
}
