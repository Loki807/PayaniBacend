using FluentValidation;

namespace Payani.Trip.Application.Common;

/// <summary>Stop names in the three languages Payani supports.</summary>
public sealed record NameRequest(string En, string Ta, string Si);

public sealed record ReasonRequest(string Reason);

internal sealed class NameRequestValidator : AbstractValidator<NameRequest>
{
    public NameRequestValidator()
    {
        RuleFor(name => name.En).NotEmpty().MaximumLength(120);
        RuleFor(name => name.Ta).NotEmpty().MaximumLength(120);
        RuleFor(name => name.Si).NotEmpty().MaximumLength(120);
    }
}

internal sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(5).MaximumLength(300);
    }
}
