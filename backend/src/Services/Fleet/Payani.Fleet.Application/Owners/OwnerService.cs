using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Owners;

public sealed record RegisterOwnerRequest(
    OwnerType OwnerType,
    string BusinessName,
    string ContactName,
    string PhoneNumber,
    string NicNumber,
    string? Email,
    string? BusinessRegistrationNumber,
    string Address,
    string City);

public sealed record UpdateOwnerRequest(string BusinessName, string ContactName, string? Email, string? BusinessRegistrationNumber, string Address, string City);

public sealed record BankAccountRequest(string BankName, string BranchName, string AccountName, string AccountNumber);

/// <summary>The signed-in user's own owner account: sign-up, details and bank account.</summary>
public sealed class OwnerService(
    IFleetDbContext db,
    ICurrentUser currentUser,
    OwnerContext ownerContext,
    TimeProvider time,
    IValidator<RegisterOwnerRequest> registerValidator,
    IValidator<UpdateOwnerRequest> updateValidator,
    IValidator<BankAccountRequest> bankValidator,
    IIntegrationEventPublisher events)
{
    public async Task<Result<OwnerResponse>> RegisterAsync(RegisterOwnerRequest request, CancellationToken cancellationToken)
    {
        if (await registerValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var userId = currentUser.RequireUserId();
        if (await db.Owners.AnyAsync(owner => owner.UserId == userId, cancellationToken))
        {
            return FleetErrors.AlreadyOwner;
        }

        var owner = Owner.Register(userId, request.OwnerType, request.BusinessName, request.ContactName,
            PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber), request.NicNumber, request.Address, request.City);
        owner.UpdateDetails(request.BusinessName, request.ContactName, request.Email, request.BusinessRegistrationNumber, request.Address, request.City);
        db.Owners.Add(owner);
        await db.SaveChangesAsync(cancellationToken);
        return owner.ToResponse(DocumentRules.RequiredForOwner(owner.OwnerType));
    }

    public async Task<Result<OwnerResponse>> GetMineAsync(CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: true, cancellationToken);
        return owner.IsFailure ? owner.Error : await ToResponseAsync(owner.Value, cancellationToken);
    }

    public async Task<Result<OwnerResponse>> UpdateMineAsync(UpdateOwnerRequest request, CancellationToken cancellationToken)
    {
        if (await updateValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: false, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        owner.Value.UpdateDetails(request.BusinessName, request.ContactName, request.Email, request.BusinessRegistrationNumber, request.Address, request.City);
        await PublishPayeeAsync(owner.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(owner.Value, cancellationToken);
    }

    public async Task<Result<OwnerResponse>> SetBankAccountAsync(BankAccountRequest request, CancellationToken cancellationToken)
    {
        if (await bankValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: false, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        owner.Value.SetBankAccount(new BankAccount(request.BankName.Trim(), request.BranchName.Trim(), request.AccountName.Trim(), request.AccountNumber.Trim()));
        await PublishPayeeAsync(owner.Value, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(owner.Value, cancellationToken);
    }

    /// <summary>Payment Service keeps the payee details only for approved owners; others are sent at approval.</summary>
    private Task PublishPayeeAsync(Owner owner, CancellationToken cancellationToken) =>
        owner.IsApproved ? events.PublishAsync(owner.ToPayeeUpdated(), cancellationToken) : Task.CompletedTask;

    private async Task<OwnerResponse> ToResponseAsync(Owner owner, CancellationToken cancellationToken)
    {
        var documents = await db.Documents.AsNoTracking()
            .Where(document => document.Subject == DocumentSubject.Owner && document.SubjectId == owner.Id)
            .ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(BuildingBlocks.Domain.SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        return owner.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForOwner(owner.OwnerType), documents, today));
    }
}

internal sealed class RegisterOwnerValidator : AbstractValidator<RegisterOwnerRequest>
{
    public RegisterOwnerValidator()
    {
        RuleFor(request => request.OwnerType).IsInEnum();
        RuleFor(request => request.BusinessName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.ContactName).NotEmpty().MaximumLength(150);
        RuleFor(request => PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber ?? string.Empty)).E164Phone().OverridePropertyName(nameof(RegisterOwnerRequest.PhoneNumber));
        RuleFor(request => request.NicNumber).SriLankaNic();
        RuleFor(request => request.Email).EmailAddress().MaximumLength(256).When(request => !string.IsNullOrWhiteSpace(request.Email));
        RuleFor(request => request.BusinessRegistrationNumber).NotEmpty().MaximumLength(40)
            .When(request => request.OwnerType == OwnerType.Company)
            .WithMessage("Companies need their business registration number.");
        RuleFor(request => request.Address).NotEmpty().MaximumLength(300);
        RuleFor(request => request.City).NotEmpty().MaximumLength(100);
    }
}

internal sealed class UpdateOwnerValidator : AbstractValidator<UpdateOwnerRequest>
{
    public UpdateOwnerValidator()
    {
        RuleFor(request => request.BusinessName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.ContactName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.Email).EmailAddress().MaximumLength(256).When(request => !string.IsNullOrWhiteSpace(request.Email));
        RuleFor(request => request.BusinessRegistrationNumber).MaximumLength(40);
        RuleFor(request => request.Address).NotEmpty().MaximumLength(300);
        RuleFor(request => request.City).NotEmpty().MaximumLength(100);
    }
}

internal sealed class BankAccountValidator : AbstractValidator<BankAccountRequest>
{
    public BankAccountValidator()
    {
        RuleFor(request => request.BankName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.BranchName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.AccountName).NotEmpty().MaximumLength(150);
        RuleFor(request => request.AccountNumber).NotEmpty().Matches(@"^\d{6,20}$").WithMessage("Account number must be 6 to 20 digits.");
    }
}
