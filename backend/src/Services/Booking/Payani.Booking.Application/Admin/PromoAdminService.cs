using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.Application.Admin;

public sealed record PromoCodeFilter(string? Search, bool? IsActive);

public sealed record PromoCodeResponse(
    Guid Id,
    string Code,
    string Description,
    DiscountType DiscountType,
    decimal Value,
    decimal? MaxDiscount,
    decimal? MinOrderAmount,
    DateTime ValidFrom,
    DateTime ValidTo,
    int? UsageLimit,
    int PerUserLimit,
    int UsedCount,
    TripType? TripType,
    Guid? RouteId,
    bool IsActive,
    decimal TotalDiscount);

public sealed record CreatePromoCodeRequest(
    string Code,
    string Description,
    DiscountType DiscountType,
    decimal Value,
    DateTime ValidFrom,
    DateTime ValidTo,
    decimal? MaxDiscount,
    decimal? MinOrderAmount,
    int? UsageLimit,
    int PerUserLimit,
    TripType? TripType,
    Guid? RouteId);

public sealed record UpdatePromoCodeRequest(string Description, DateTime ValidTo, decimal? MaxDiscount, int? UsageLimit, int PerUserLimit);

/// <summary>A booking that used a promo code, for the admin panel.</summary>
public sealed record PromoRedemptionResponse(Guid BookingId, string? BookingReference, Guid UserId, decimal DiscountAmount, DateTime RedeemedAt);

/// <summary>Promo codes for the admin panel: list with what they cost, create, change, switch on and off.</summary>
public sealed class PromoAdminService(
    IBookingDbContext db,
    IValidator<CreatePromoCodeRequest> createValidator,
    IValidator<UpdatePromoCodeRequest> updateValidator)
{
    public async Task<PagedResult<PromoCodeResponse>> ListAsync(PromoCodeFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.PromoCodes.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(promo => promo.Code.Contains(term) || promo.Description.Contains(filter.Search.Trim()));
        }

        if (filter.IsActive is { } active)
        {
            query = query.Where(promo => promo.IsActive == active);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(promo => promo.ValidTo).ThenBy(promo => promo.Code)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);
        var ids = items.Select(promo => promo.Id).ToList();
        var discounts = await db.PromoRedemptions.AsNoTracking()
            .Where(redemption => ids.Contains(redemption.PromoCodeId))
            .GroupBy(redemption => redemption.PromoCodeId)
            .Select(group => new { group.Key, Total = group.Sum(redemption => redemption.DiscountAmount) })
            .ToDictionaryAsync(row => row.Key, row => row.Total, cancellationToken);
        return new PagedResult<PromoCodeResponse>(
            items.Select(promo => ToResponse(promo, discounts.GetValueOrDefault(promo.Id))).ToList(),
            page.Page,
            page.PageSize,
            total);
    }

    public async Task<Result<IReadOnlyList<PromoRedemptionResponse>>> RedemptionsAsync(Guid promoId, CancellationToken cancellationToken)
    {
        if (!await db.PromoCodes.AnyAsync(promo => promo.Id == promoId, cancellationToken))
        {
            return BookingErrors.PromoNotFound;
        }

        var rows = await db.PromoRedemptions.AsNoTracking()
            .Where(redemption => redemption.PromoCodeId == promoId)
            .OrderByDescending(redemption => redemption.RedeemedAt)
            .Take(200)
            .Select(redemption => new PromoRedemptionResponse(
                redemption.BookingId,
                db.Bookings.Where(booking => booking.Id == redemption.BookingId).Select(booking => booking.Reference).FirstOrDefault(),
                redemption.UserId,
                redemption.DiscountAmount,
                redemption.RedeemedAt))
            .ToListAsync(cancellationToken);
        return rows;
    }

    public async Task<Result<PromoCodeResponse>> CreateAsync(CreatePromoCodeRequest request, CancellationToken cancellationToken)
    {
        if (await createValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.PromoCodes.AnyAsync(promo => promo.Code == code, cancellationToken))
        {
            return BookingErrors.PromoCodeTaken;
        }

        var promo = new PromoCode(
            code,
            request.Description.Trim(),
            request.DiscountType,
            request.Value,
            request.ValidFrom,
            request.ValidTo,
            request.MaxDiscount,
            request.MinOrderAmount,
            request.UsageLimit,
            request.PerUserLimit,
            request.TripType,
            request.RouteId);
        db.PromoCodes.Add(promo);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(promo, 0m);
    }

    public async Task<Result<PromoCodeResponse>> UpdateAsync(Guid promoId, UpdatePromoCodeRequest request, CancellationToken cancellationToken)
    {
        if (await updateValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var promo = await db.PromoCodes.FirstOrDefaultAsync(item => item.Id == promoId, cancellationToken);
        if (promo is null)
        {
            return BookingErrors.PromoNotFound;
        }

        promo.Update(request.Description.Trim(), request.ValidTo, request.MaxDiscount, request.UsageLimit, request.PerUserLimit);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(promo, await TotalDiscountAsync(promoId, cancellationToken));
    }

    public async Task<Result<PromoCodeResponse>> SetActiveAsync(Guid promoId, bool active, CancellationToken cancellationToken)
    {
        var promo = await db.PromoCodes.FirstOrDefaultAsync(item => item.Id == promoId, cancellationToken);
        if (promo is null)
        {
            return BookingErrors.PromoNotFound;
        }

        if (active)
        {
            promo.Activate();
        }
        else
        {
            promo.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(promo, await TotalDiscountAsync(promoId, cancellationToken));
    }

    private Task<decimal> TotalDiscountAsync(Guid promoId, CancellationToken cancellationToken) =>
        db.PromoRedemptions.Where(redemption => redemption.PromoCodeId == promoId).SumAsync(redemption => redemption.DiscountAmount, cancellationToken);

    private static PromoCodeResponse ToResponse(PromoCode promo, decimal totalDiscount) => new(
        promo.Id,
        promo.Code,
        promo.Description,
        promo.DiscountType,
        promo.Value,
        promo.MaxDiscount,
        promo.MinOrderAmount,
        promo.ValidFrom,
        promo.ValidTo,
        promo.UsageLimit,
        promo.PerUserLimit,
        promo.UsedCount,
        promo.TripType,
        promo.RouteId,
        promo.IsActive,
        totalDiscount);
}

internal sealed class CreatePromoCodeValidator : AbstractValidator<CreatePromoCodeRequest>
{
    public CreatePromoCodeValidator()
    {
        RuleFor(request => request.Code).NotEmpty().MaximumLength(30).Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Use letters, numbers, - and _ only.");
        RuleFor(request => request.Description).NotEmpty().MaximumLength(200);
        RuleFor(request => request.DiscountType).IsInEnum();
        RuleFor(request => request.Value).GreaterThan(0);
        RuleFor(request => request.Value).LessThanOrEqualTo(100).When(request => request.DiscountType == DiscountType.Percent)
            .WithMessage("A percentage cannot be more than 100.");
        RuleFor(request => request.ValidTo).GreaterThan(request => request.ValidFrom).WithMessage("The end must be after the start.");
        RuleFor(request => request.MaxDiscount).GreaterThan(0).When(request => request.MaxDiscount is not null);
        RuleFor(request => request.MinOrderAmount).GreaterThanOrEqualTo(0).When(request => request.MinOrderAmount is not null);
        RuleFor(request => request.UsageLimit).GreaterThan(0).When(request => request.UsageLimit is not null);
        RuleFor(request => request.PerUserLimit).InclusiveBetween(1, 100);
        RuleFor(request => request.TripType).IsInEnum().When(request => request.TripType is not null);
    }
}

internal sealed class UpdatePromoCodeValidator : AbstractValidator<UpdatePromoCodeRequest>
{
    public UpdatePromoCodeValidator()
    {
        RuleFor(request => request.Description).NotEmpty().MaximumLength(200);
        RuleFor(request => request.MaxDiscount).GreaterThan(0).When(request => request.MaxDiscount is not null);
        RuleFor(request => request.UsageLimit).GreaterThan(0).When(request => request.UsageLimit is not null);
        RuleFor(request => request.PerUserLimit).InclusiveBetween(1, 100);
    }
}
