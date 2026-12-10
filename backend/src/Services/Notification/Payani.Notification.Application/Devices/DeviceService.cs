using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Devices;

/// <summary>An Expo push token from the customer or driver app, sent after sign-in and whenever the language changes.</summary>
public sealed record RegisterDeviceRequest(string Token, DevicePlatform Platform, string AppName, string? LanguageCode);

internal sealed class RegisterDeviceRequestValidator : AbstractValidator<RegisterDeviceRequest>
{
    public RegisterDeviceRequestValidator()
    {
        RuleFor(request => request.Token)
            .NotEmpty()
            .MaximumLength(200)
            .Matches(@"^Expo(nent)?PushToken\[[A-Za-z0-9_\-]+\]$")
            .WithMessage("Send the Expo push token, for example ExponentPushToken[xxxx].");
        RuleFor(request => request.Platform).IsInEnum();
        RuleFor(request => request.AppName)
            .Must(app => app is NotificationDispatcher.CustomerApp or NotificationDispatcher.DriverApp)
            .WithMessage("AppName is \"customer\" or \"driver\".");
        RuleFor(request => request.LanguageCode)
            .Must(code => code is null or LanguageCodes.English or LanguageCodes.Tamil or LanguageCodes.Sinhala)
            .WithMessage("LanguageCode is en, ta or si.");
    }
}

/// <summary>Keeps the push tokens of signed-in apps. A token moves to whoever signed in on that device last.</summary>
public sealed class DeviceService(INotificationDbContext db, IValidator<RegisterDeviceRequest> validator, TimeProvider time)
{
    public async Task<Result> RegisterAsync(Guid userId, string requestLanguage, RegisterDeviceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request = request with { Token = request.Token?.Trim() ?? string.Empty, AppName = request.AppName?.Trim().ToLowerInvariant() ?? string.Empty };
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var language = LanguageCodes.FromCode(request.LanguageCode ?? requestLanguage);
        var device = await db.DeviceTokens.FirstOrDefaultAsync(item => item.Token == request.Token, cancellationToken);
        if (device is null)
        {
            db.DeviceTokens.Add(new DeviceToken(userId, request.Token, request.Platform, request.AppName, language, now));
        }
        else
        {
            device.Refresh(userId, request.Platform, request.AppName, language, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same device registered twice at the same moment: the other request stored the token.
        }

        return Result.Success();
    }

    /// <summary>Called on sign-out: the device stops getting this user's messages. Unknown tokens are ignored.</summary>
    public async Task UnregisterAsync(Guid userId, string token, CancellationToken cancellationToken)
    {
        var device = await db.DeviceTokens.FirstOrDefaultAsync(item => item.Token == token && item.UserId == userId, cancellationToken);
        if (device is null)
        {
            return;
        }

        device.Deactivate();
        await db.SaveChangesAsync(cancellationToken);
    }
}
