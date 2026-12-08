using FluentValidation;
using Payani.BuildingBlocks.Application.Validation;

namespace Payani.Identity.Application.Auth;

public sealed class RequestOtpRequestValidator : AbstractValidator<RequestOtpRequest>
{
    public RequestOtpRequestValidator()
    {
        RuleFor(request => PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber ?? string.Empty))
            .E164Phone()
            .OverridePropertyName(nameof(RequestOtpRequest.PhoneNumber));
        RuleFor(request => request.LanguageCode).Must(BeLanguage!).When(request => request.LanguageCode is not null)
            .WithMessage("Language must be en, ta or si.");
    }

    internal static bool BeLanguage(string code) => code is "en" or "ta" or "si";
}

public sealed class VerifyOtpRequestValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpRequestValidator()
    {
        RuleFor(request => request.ChallengeId).NotEmpty();
        RuleFor(request => request.Code).NotEmpty().Matches("^[0-9]{4,8}$").WithMessage("Enter the numeric code from the SMS.");
        RuleFor(request => request.FullName).MaximumLength(100);
        RuleFor(request => request.DeviceName).MaximumLength(100);
        RuleFor(request => request.LanguageCode).Must(RequestOtpRequestValidator.BeLanguage!).When(request => request.LanguageCode is not null)
            .WithMessage("Language must be en, ta or si.");
    }
}

public sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() => RuleFor(request => request.RefreshToken).NotEmpty().MaximumLength(200);
}

public sealed class LogoutRequestValidator : AbstractValidator<LogoutRequest>
{
    public LogoutRequestValidator() => RuleFor(request => request.RefreshToken).NotEmpty().MaximumLength(200);
}
