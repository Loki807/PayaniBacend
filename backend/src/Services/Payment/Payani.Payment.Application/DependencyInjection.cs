using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Charges;
using Payani.Payment.Application.Checkout;
using Payani.Payment.Application.Notifications;
using Payani.Payment.Application.Owners;
using Payani.Payment.Application.Refunds;

namespace Payani.Payment.Application;

public static class DependencyInjection
{
    /// <summary>Registers the payment use cases. The host binds <see cref="Common.PayHereOptions"/>.</summary>
    public static IServiceCollection AddPaymentApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CheckoutService>(includeInternalTypes: true);
        services.AddScoped<CheckoutService>();
        services.AddScoped<PayHereNotificationService>();
        services.AddScoped<ChargeLifecycle>();
        services.AddScoped<RefundProcessor>();
        services.AddScoped<PaymentAdminService>();
        services.AddScoped<OwnerEarningsService>();
        services.AddScoped<Payouts.PayoutService>();
        services.AddScoped<Payouts.PayeeDirectory>();
        return services;
    }
}
