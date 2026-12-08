using FluentValidation;
using FluentValidation.Results;
using Payani.BuildingBlocks.Application.Results;

namespace Payani.BuildingBlocks.Application.Validation;

public static class ValidationExtensions
{
    /// <summary>Validates <paramref name="instance"/> and returns a validation error, or <c>null</c> when it is valid.</summary>
    public static async Task<Error?> ValidateToErrorAsync<T>(
        this IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = await validator.ValidateAsync(instance, cancellationToken);
        return result.IsValid ? null : result.ToError();
    }

    public static Error ToError(this ValidationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var details = result.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());
        return Error.Validation(details);
    }
}
