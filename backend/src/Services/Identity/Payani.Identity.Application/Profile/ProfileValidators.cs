using FluentValidation;
using Payani.BuildingBlocks.Application.Validation;

namespace Payani.Identity.Application.Profile;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.FullName).MaximumLength(100);
        RuleFor(request => request.Email).EmailAddress().MaximumLength(200).When(request => !string.IsNullOrWhiteSpace(request.Email));
        RuleFor(request => request.LanguageCode).Must(code => code is "en" or "ta" or "si").WithMessage("Language must be en, ta or si.");
    }
}

public sealed class SavedPassengerRequestValidator : AbstractValidator<SavedPassengerRequest>
{
    public SavedPassengerRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(100);
        RuleFor(request => PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber ?? string.Empty))
            .E164Phone()
            .OverridePropertyName(nameof(SavedPassengerRequest.PhoneNumber));
        RuleFor(request => request.Gender).IsInEnum();
        RuleFor(request => request.IdentityNumber).MaximumLength(20);
    }
}
