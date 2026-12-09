using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;
using Payani.Payment.Application.Owners;
using Payani.Payment.Domain;
using PaymentEntity = Payani.Payment.Domain.Payment;

namespace Payani.Payment.Application.Admin;

/// <summary>Finance desk: payment methods, commission rates, payments, refunds and operator ledgers.</summary>
public sealed class PaymentAdminService(
    IPaymentDbContext db,
    IIntegrationEventPublisher events,
    ICurrentUser currentUser,
    IOptions<PayHereOptions> payHere,
    IValidator<UpdatePaymentSettingsRequest> settingsValidator,
    IValidator<CreateCommissionRateRequest> commissionValidator,
    TimeProvider time)
{
    // ---------------- Settings ----------------

    public async Task<PaymentSettingsResponse> SettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await db.Settings.AsNoTracking().FirstAsync(cancellationToken);
        return ToResponse(settings);
    }

    /// <summary>Turns cash-to-driver and PayHere on or off. Booking Service gets the change as an event.</summary>
    public async Task<Result<PaymentSettingsResponse>> UpdateSettingsAsync(UpdatePaymentSettingsRequest request, CancellationToken cancellationToken)
    {
        if (await settingsValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var settings = await db.Settings.FirstAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        settings.Update(request.CashEnabled, request.PayHereEnabled, decimal.Round(request.CashLimitPerBooking, 2), currentUser.UserId?.ToString() ?? "admin", now);
        await events.PublishAsync(new PaymentSettingsChanged(settings.CashEnabled, settings.PayHereEnabled, settings.CashLimitPerBooking) { OccurredAtUtc = now }, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(settings);
    }

    // ---------------- Commission ----------------

    public async Task<IReadOnlyList<CommissionRateResponse>> CommissionRatesAsync(CancellationToken cancellationToken)
    {
        var today = SriLankaToday();
        var rates = await db.CommissionRates.AsNoTracking().OrderBy(rate => rate.OwnerId).ThenBy(rate => rate.TripType).ThenByDescending(rate => rate.EffectiveFrom).ToListAsync(cancellationToken);
        return rates.Select(rate => ToResponse(rate, today)).ToList();
    }

    /// <summary>
    /// Adds a rate. The most specific rate wins (operator and trip type, then operator, then trip type, then the
    /// platform default); among equals the latest start date wins.
    /// </summary>
    public async Task<Result<CommissionRateResponse>> CreateCommissionRateAsync(CreateCommissionRateRequest request, CancellationToken cancellationToken)
    {
        if (await commissionValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var rate = new CommissionRate(request.Percent, request.EffectiveFrom, request.TripType, request.OwnerId, string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim());
        db.CommissionRates.Add(rate);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(rate, SriLankaToday());
    }

    public async Task<Result<CommissionRateResponse>> EndCommissionRateAsync(Guid rateId, EndCommissionRateRequest request, CancellationToken cancellationToken)
    {
        var rate = await db.CommissionRates.FirstOrDefaultAsync(item => item.Id == rateId, cancellationToken);
        if (rate is null)
        {
            return PaymentErrors.CommissionNotFound;
        }

        if (request.LastDay < rate.EffectiveFrom)
        {
            return Error.BusinessRule("commission.end_before_start", "The last day is before the rate starts.");
        }

        rate.End(request.LastDay);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(rate, SriLankaToday());
    }

    // ---------------- Payments and refunds ----------------

    public async Task<PagedResult<PaymentListItem>> PaymentsAsync(string? search, PaymentStatus? status, DateOnly? from, DateOnly? to, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Payments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(payment => payment.BookingReference == term || payment.OrderId == term || payment.ProviderPaymentId == term);
        }

        if (status is { } wanted)
        {
            query = query.Where(payment => payment.Status == wanted);
        }

        if (from is { } fromDay)
        {
            var fromUtc = SriLankaTime.ToUtc(fromDay.ToDateTime(TimeOnly.MinValue));
            query = query.Where(payment => payment.CreatedAt >= fromUtc);
        }

        if (to is { } toDay)
        {
            var toUtc = SriLankaTime.ToUtc(toDay.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(payment => payment.CreatedAt < toUtc);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(payment => payment.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PaymentListItem>(items.Select(ToItem).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<PaymentDetail>> PaymentAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking().FirstOrDefaultAsync(item => item.Id == paymentId, cancellationToken);
        if (payment is null)
        {
            return PaymentErrors.PaymentNotFound;
        }

        var refunds = await db.Refunds.AsNoTracking().Where(refund => refund.PaymentId == paymentId).OrderBy(refund => refund.CreatedAt).ToListAsync(cancellationToken);
        var notifications = await db.Notifications.AsNoTracking().Where(item => item.OrderId == payment.OrderId).OrderBy(item => item.ReceivedAt).ToListAsync(cancellationToken);
        return new PaymentDetail(
            ToItem(payment),
            refunds.Select(refund => ToItem(refund, payment.BookingReference)).ToList(),
            notifications.Select(item => new NotificationItem(item.Id, item.ProviderPaymentId, item.StatusCode, item.Amount, item.SignatureValid, item.ReceivedAt, item.ProcessedAt, item.ProcessingError)).ToList());
    }

    public async Task<PagedResult<RefundListItem>> RefundsAsync(RefundStatus? status, PageRequest page, CancellationToken cancellationToken)
    {
        var query = from refund in db.Refunds.AsNoTracking()
                    join payment in db.Payments.AsNoTracking() on refund.PaymentId equals payment.Id
                    select new { refund, payment.BookingReference };
        if (status is { } wanted)
        {
            query = query.Where(row => row.refund.Status == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.refund.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<RefundListItem>(rows.Select(row => ToItem(row.refund, row.BookingReference)).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<PaymentAdminSummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var todayStart = SriLankaTime.ToUtc(SriLankaTime.ToLocal(now).Date);
        var succeeded = db.Payments.Where(payment => payment.CompletedAt >= todayStart && (payment.Status == PaymentStatus.Succeeded || payment.Status == PaymentStatus.PartiallyRefunded || payment.Status == PaymentStatus.Refunded));
        var collected = await succeeded.SumAsync(payment => (decimal?)payment.Amount, cancellationToken) ?? 0m;
        var count = await succeeded.CountAsync(cancellationToken);
        var failed = await db.Payments.CountAsync(payment => payment.CompletedAt >= todayStart && (payment.Status == PaymentStatus.Failed || payment.Status == PaymentStatus.Cancelled), cancellationToken);
        var refunded = await db.Refunds.Where(refund => refund.Status == RefundStatus.Succeeded && refund.ProcessedAt >= todayStart).SumAsync(refund => (decimal?)refund.Amount, cancellationToken) ?? 0m;
        var waiting = await db.Refunds.CountAsync(refund => refund.Status == RefundStatus.Requested || refund.Status == RefundStatus.Processing, cancellationToken);
        var refundsFailed = await db.Refunds.CountAsync(refund => refund.Status == RefundStatus.Failed, cancellationToken);
        var commission = -(await db.Ledger.Where(entry => entry.EntryType == LedgerEntryType.Commission && entry.OccurredAt >= todayStart).SumAsync(entry => (decimal?)entry.Amount, cancellationToken) ?? 0m);
        return new PaymentAdminSummary(collected, count, failed, refunded, waiting, refundsFailed, commission, Money.Lkr);
    }

    // ---------------- Ledger ----------------

    public Task<PagedResult<LedgerEntryResponse>> LedgerAsync(Guid ownerId, PageRequest page, CancellationToken cancellationToken) =>
        OwnerLedger.EntriesAsync(db, ownerId, page, cancellationToken);

    public Task<OwnerBalanceResponse> BalanceAsync(Guid ownerId, CancellationToken cancellationToken) =>
        OwnerLedger.BalanceAsync(db, ownerId, cancellationToken);

    private DateOnly SriLankaToday() => DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));

    private PaymentSettingsResponse ToResponse(PaymentSettings settings) =>
        new(settings.CashEnabled, settings.PayHereEnabled, settings.CashLimitPerBooking, settings.UpdatedAt, settings.UpdatedBy, payHere.Value.Mode.ToString());

    private static CommissionRateResponse ToResponse(CommissionRate rate, DateOnly today) =>
        new(rate.Id, rate.Percent, rate.TripType, rate.OwnerId, rate.EffectiveFrom, rate.EffectiveTo, rate.Notes, rate.EffectiveFrom <= today && (rate.EffectiveTo is null || rate.EffectiveTo >= today));

    private static PaymentListItem ToItem(PaymentEntity payment) =>
        new(payment.Id, payment.BookingId, payment.BookingReference, payment.OrderId, payment.Method, payment.Provider, payment.Amount, payment.RefundedAmount, payment.Currency, payment.Status, payment.ProviderPaymentId, payment.ProviderMethod, payment.CardMasked, payment.StatusMessage, payment.CreatedAt, payment.CompletedAt);

    private static RefundListItem ToItem(Refund refund, string reference) =>
        new(refund.Id, refund.PaymentId, refund.BookingId, reference, refund.Amount, refund.Currency, refund.Reason, refund.Status, refund.Attempts, refund.ProviderRefundId, refund.FailureReason, refund.CreatedAt, refund.ProcessedAt);
}
