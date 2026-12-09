using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Admin;

/// <summary>Admin pricing: seasonal pricing rules, the booking fee and cancellation (refund) policies.</summary>
public sealed class CommercialAdminService(
    ITripDbContext db,
    IValidator<CreatePricingRuleRequest> pricingValidator,
    IValidator<CreateBookingFeeRequest> feeValidator,
    IValidator<CreateCancellationPolicyRequest> policyValidator)
{
    // ---------------- Pricing rules ----------------

    public async Task<IReadOnlyList<PricingRuleResponse>> ListPricingRulesAsync(bool? isActive, CancellationToken cancellationToken)
    {
        var query = db.PricingRules.AsNoTracking();
        if (isActive is { } active)
        {
            query = query.Where(rule => rule.IsActive == active);
        }

        var rules = await query.OrderByDescending(rule => rule.IsActive).ThenByDescending(rule => rule.Priority).ThenBy(rule => rule.ValidFrom).ToListAsync(cancellationToken);
        return await ToResponsesAsync(rules, cancellationToken);
    }

    /// <summary>Applies to trips generated after it is saved; existing trips keep their price.</summary>
    public async Task<Result<PricingRuleResponse>> CreatePricingRuleAsync(CreatePricingRuleRequest request, CancellationToken cancellationToken)
    {
        if (await pricingValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (request.RouteId is { } routeId && !await db.Routes.AnyAsync(route => route.Id == routeId, cancellationToken))
        {
            return TripErrors.RouteNotFound;
        }

        var rule = new PricingRule(Guid.NewGuid(), request.Name, request.AdjustmentType, request.Value, request.ValidFrom, request.ValidTo, request.Priority, request.RouteId, request.TripType, request.Days);
        db.PricingRules.Add(rule);
        await db.SaveChangesAsync(cancellationToken);
        return (await ToResponsesAsync([rule], cancellationToken))[0];
    }

    public async Task<Result<PricingRuleResponse>> DeactivatePricingRuleAsync(Guid ruleId, CancellationToken cancellationToken)
    {
        var rule = await db.PricingRules.FirstOrDefaultAsync(item => item.Id == ruleId, cancellationToken);
        if (rule is null)
        {
            return TripErrors.PricingRuleNotFound;
        }

        rule.Deactivate();
        await db.SaveChangesAsync(cancellationToken);
        return (await ToResponsesAsync([rule], cancellationToken))[0];
    }

    // ---------------- Booking fee ----------------

    public async Task<IReadOnlyList<BookingFeeResponse>> ListBookingFeesAsync(CancellationToken cancellationToken) =>
        await db.BookingFeeRules.AsNoTracking()
            .OrderBy(rule => rule.TripType).ThenByDescending(rule => rule.EffectiveFrom)
            .Select(rule => new BookingFeeResponse(rule.Id, rule.TripType, rule.FeePerSeat, rule.EffectiveFrom))
            .ToListAsync(cancellationToken);

    /// <summary>A new fee from a date; earlier fees stay for earlier dates.</summary>
    public async Task<Result<BookingFeeResponse>> CreateBookingFeeAsync(CreateBookingFeeRequest request, CancellationToken cancellationToken)
    {
        if (await feeValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (await db.BookingFeeRules.AnyAsync(rule => rule.TripType == request.TripType && rule.EffectiveFrom == request.EffectiveFrom, cancellationToken))
        {
            return TripErrors.BookingFeeExists;
        }

        var rule = new BookingFeeRule(Guid.NewGuid(), request.TripType, request.FeePerSeat, request.EffectiveFrom);
        db.BookingFeeRules.Add(rule);
        await db.SaveChangesAsync(cancellationToken);
        return new BookingFeeResponse(rule.Id, rule.TripType, rule.FeePerSeat, rule.EffectiveFrom);
    }

    // ---------------- Cancellation policies ----------------

    public async Task<IReadOnlyList<CancellationPolicyResponse>> ListPoliciesAsync(CancellationToken cancellationToken)
    {
        var policies = await db.CancellationPolicies.AsNoTracking().Include(policy => policy.Rules).OrderByDescending(policy => policy.IsDefault).ThenBy(policy => policy.Name).ToListAsync(cancellationToken);
        return policies.Select(CatalogService.ToResponse).ToList();
    }

    public async Task<Result<CancellationPolicyResponse>> CreatePolicyAsync(CreateCancellationPolicyRequest request, CancellationToken cancellationToken)
    {
        if (await policyValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var policy = new CancellationPolicy(Guid.NewGuid(), request.Name.Trim(), request.TripType, isDefault: false);
        foreach (var rule in request.Rules)
        {
            policy.AddRule(rule.MinHoursBeforeDeparture, rule.RefundPercent);
        }

        db.CancellationPolicies.Add(policy);
        if (request.IsDefault)
        {
            await ClearDefaultAsync(request.TripType, cancellationToken);
            policy.MakeDefault(true);
        }

        await db.SaveChangesAsync(cancellationToken);
        return CatalogService.ToResponse(policy);
    }

    /// <summary>Makes this the default for its trip type (or for all types when it has none).</summary>
    public async Task<Result<CancellationPolicyResponse>> MakeDefaultPolicyAsync(Guid policyId, CancellationToken cancellationToken)
    {
        var policy = await db.CancellationPolicies.Include(item => item.Rules).FirstOrDefaultAsync(item => item.Id == policyId, cancellationToken);
        if (policy is null)
        {
            return TripErrors.PolicyNotFound;
        }

        await ClearDefaultAsync(policy.TripType, cancellationToken);
        policy.MakeDefault(true);
        await db.SaveChangesAsync(cancellationToken);
        return CatalogService.ToResponse(policy);
    }

    private async Task ClearDefaultAsync(BuildingBlocks.Contracts.Common.TripType? tripType, CancellationToken cancellationToken)
    {
        var defaults = await db.CancellationPolicies.Where(item => item.IsDefault && item.TripType == tripType).ToListAsync(cancellationToken);
        foreach (var existing in defaults)
        {
            existing.MakeDefault(false);
        }
    }

    private async Task<IReadOnlyList<PricingRuleResponse>> ToResponsesAsync(IReadOnlyList<PricingRule> rules, CancellationToken cancellationToken)
    {
        var routeIds = rules.Where(rule => rule.RouteId != null).Select(rule => rule.RouteId!.Value).Distinct().ToList();
        var routes = await db.Routes.AsNoTracking().Where(route => routeIds.Contains(route.Id)).ToDictionaryAsync(route => route.Id, route => route.Name, cancellationToken);
        return rules.Select(rule => new PricingRuleResponse(
                rule.Id,
                rule.Name,
                rule.RouteId,
                rule.RouteId is { } routeId ? routes.GetValueOrDefault(routeId) : null,
                rule.TripType,
                rule.Days,
                rule.ValidFrom,
                rule.ValidTo,
                rule.AdjustmentType,
                rule.Value,
                rule.Priority,
                rule.IsActive))
            .ToList();
    }
}
