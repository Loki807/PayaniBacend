using System.Globalization;
using System.Text;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Common;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Payouts;

/// <summary>
/// Weekly settlement. A week runs Monday to Sunday, Sri Lanka time. A payout takes every open ledger line of the
/// owner up to the end of the week, but a booking's lines only once its trip has departed, so owners are paid for
/// trips they have run. When the total is zero or less (cash the owner holds is larger than what Payani owes) no
/// payout is made and the lines carry over to the next week.
/// </summary>
public sealed class PayoutService(
    IPaymentDbContext db,
    ICurrentUser currentUser,
    IIntegrationEventPublisher events,
    IValidator<PayoutActionRequest> actionValidator,
    IValidator<MarkPayoutPaidRequest> paidValidator,
    TimeProvider time)
{
    /// <summary>Monday of the week before the one that contains <paramref name="utcNow"/> (Sri Lanka time).</summary>
    public static DateOnly LastWeekStart(DateTime utcNow)
    {
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(utcNow));
        return WeekStart(today).AddDays(-7);
    }

    /// <summary>The Monday on or before <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Creates draft payouts for the week starting <paramref name="weekStart"/> (default: last week).</summary>
    public async Task<Result<PayoutRunResponse>> GenerateAsync(DateOnly? weekStart, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var start = weekStart ?? LastWeekStart(now);
        if (start.DayOfWeek != DayOfWeek.Monday)
        {
            return PaymentErrors.PayoutWeekStart;
        }

        var end = start.AddDays(6);
        var endUtc = SriLankaTime.ToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (endUtc > now)
        {
            return PaymentErrors.PayoutWeekNotOver;
        }

        var due = DueEntries(endUtc);
        var ownerIds = await due.Select(entry => entry.OwnerId).Distinct().ToListAsync(cancellationToken);
        var alreadyPaid = await db.Payouts.AsNoTracking()
            .Where(payout => payout.PeriodStart == start && ownerIds.Contains(payout.OwnerId)
                && (payout.Status == PayoutStatus.Draft || payout.Status == PayoutStatus.Approved || payout.Status == PayoutStatus.Paid))
            .Select(payout => payout.OwnerId)
            .ToListAsync(cancellationToken);

        var created = new List<Payout>();
        var carriedOver = 0;
        foreach (var ownerId in ownerIds.Except(alreadyPaid))
        {
            var entries = await due.Where(entry => entry.OwnerId == ownerId).ToListAsync(cancellationToken);
            var payout = Payout.FromEntries(ownerId, start, end, entries);
            if (payout.NetAmount <= 0)
            {
                carriedOver++;
                continue;
            }

            foreach (var entry in entries)
            {
                entry.AssignToPayout(payout.Id);
            }

            db.Payouts.Add(payout);
            created.Add(payout);
        }

        await db.SaveChangesAsync(cancellationToken);
        return new PayoutRunResponse(start, end, created.Count, alreadyPaid.Count, carriedOver, created.Sum(payout => payout.NetAmount));
    }

    public async Task<PagedResult<PayoutListItem>> ListAsync(PayoutFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Payouts.AsNoTracking();
        if (filter.Status is { } status)
        {
            query = query.Where(payout => payout.Status == status);
        }

        if (filter.PeriodStart is { } periodStart)
        {
            query = query.Where(payout => payout.PeriodStart == periodStart);
        }

        if (filter.OwnerId is { } ownerId)
        {
            query = query.Where(payout => payout.OwnerId == ownerId);
        }

        var total = await query.CountAsync(cancellationToken);
        var payouts = await query.OrderByDescending(payout => payout.PeriodStart).ThenByDescending(payout => payout.NetAmount)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);
        var payees = await PayeesAsync(payouts.Select(payout => payout.OwnerId), cancellationToken);
        return new PagedResult<PayoutListItem>(
            payouts.Select(payout => ToListItem(payout, payees.GetValueOrDefault(payout.OwnerId))).ToList(),
            page.Page,
            page.PageSize,
            total);
    }

    public async Task<Result<PayoutDetail>> GetAsync(Guid payoutId, CancellationToken cancellationToken)
    {
        var payout = await db.Payouts.AsNoTracking().FirstOrDefaultAsync(item => item.Id == payoutId, cancellationToken);
        return payout is null ? PaymentErrors.PayoutNotFound : await ToDetailAsync(payout, cancellationToken);
    }

    public Task<Result<PayoutDetail>> ApproveAsync(Guid payoutId, CancellationToken cancellationToken) =>
        ChangeAsync(payoutId, async payout =>
        {
            var payee = await db.Payees.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == payout.OwnerId, cancellationToken);
            if (payee is not { HasBankAccount: true })
            {
                return PaymentErrors.PayeeBankMissing;
            }

            payout.Approve(currentUser.RequireUserId(), time.GetUtcNow().UtcDateTime);
            return Result.Success();
        }, cancellationToken);

    public async Task<Result<PayoutDetail>> MarkPaidAsync(Guid payoutId, MarkPayoutPaidRequest request, CancellationToken cancellationToken)
    {
        if (await paidValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await ChangeAsync(payoutId, async payout =>
        {
            var now = time.GetUtcNow().UtcDateTime;
            payout.MarkPaid(request.BankReference.Trim(), now);
            db.Ledger.Add(payout.ToLedgerEntry(now));
            await events.PublishAsync(
                new PayoutPaid(payout.Id, payout.OwnerId, payout.PeriodStart, payout.PeriodEnd, payout.NetAmount, payout.Currency, payout.BankReference!),
                cancellationToken);
            return Result.Success();
        }, cancellationToken);
    }

    public async Task<Result<PayoutDetail>> MarkFailedAsync(Guid payoutId, PayoutActionRequest request, CancellationToken cancellationToken)
    {
        if (await actionValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await ChangeAsync(payoutId, async payout =>
        {
            payout.MarkFailed(request.Notes.Trim());
            await ReleaseEntriesAsync(payout.Id, cancellationToken);
            return Result.Success();
        }, cancellationToken);
    }

    public async Task<Result<PayoutDetail>> CancelAsync(Guid payoutId, PayoutActionRequest request, CancellationToken cancellationToken)
    {
        if (await actionValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await ChangeAsync(payoutId, async payout =>
        {
            payout.Cancel(request.Notes.Trim());
            await ReleaseEntriesAsync(payout.Id, cancellationToken);
            return Result.Success();
        }, cancellationToken);
    }

    /// <summary>
    /// The weekly settlement report Finance takes to the bank: one row per payout of the week with the owner's account.
    /// Cancelled and failed payouts are left out.
    /// </summary>
    public async Task<Result<SettlementReport>> SettlementReportAsync(DateOnly weekStart, CancellationToken cancellationToken)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            return PaymentErrors.PayoutWeekStart;
        }

        var payouts = await db.Payouts.AsNoTracking()
            .Where(payout => payout.PeriodStart == weekStart
                && (payout.Status == PayoutStatus.Draft || payout.Status == PayoutStatus.Approved || payout.Status == PayoutStatus.Paid))
            .OrderBy(payout => payout.OwnerId)
            .ToListAsync(cancellationToken);
        var payees = await PayeesAsync(payouts.Select(payout => payout.OwnerId), cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Week start,Week end,Owner,Phone,Bank,Branch,Account name,Account number,Fares,Commission,Refunds,Cash collected,Net to pay,Currency,Status,Bank reference");
        foreach (var payout in payouts.OrderBy(payout => payees.GetValueOrDefault(payout.OwnerId)?.BusinessName ?? string.Empty, StringComparer.OrdinalIgnoreCase))
        {
            var payee = payees.GetValueOrDefault(payout.OwnerId);
            csv.AppendJoin(',', new[]
            {
                payout.PeriodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                payout.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Csv(payee?.BusinessName ?? payout.OwnerId.ToString()),
                Csv(payee?.PhoneNumber),
                Csv(payee?.BankName),
                Csv(payee?.BranchName),
                Csv(payee?.AccountName),
                Csv(payee?.AccountNumber is { } number ? "'" + number : null),
                Amount(payout.FareAmount),
                Amount(payout.CommissionAmount),
                Amount(payout.RefundAmount),
                Amount(payout.CashCollectedAmount),
                Amount(payout.NetAmount),
                payout.Currency,
                payout.Status.ToString(),
                Csv(payout.BankReference),
            });
            csv.AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return new SettlementReport($"payani-payouts-{weekStart:yyyy-MM-dd}.csv", bytes);
    }

    /// <summary>The signed-in owner's payouts, newest first.</summary>
    public async Task<Result<PagedResult<PayoutListItem>>> MineAsync(PageRequest page, CancellationToken cancellationToken)
    {
        if (currentUser.OwnerId is not { } ownerId)
        {
            return PaymentErrors.NotOwner;
        }

        return await ListAsync(new PayoutFilter(null, null, ownerId), page, cancellationToken);
    }

    public async Task<Result<PayoutDetail>> MineAsync(Guid payoutId, CancellationToken cancellationToken)
    {
        if (currentUser.OwnerId is not { } ownerId)
        {
            return PaymentErrors.NotOwner;
        }

        var payout = await db.Payouts.AsNoTracking().FirstOrDefaultAsync(item => item.Id == payoutId && item.OwnerId == ownerId, cancellationToken);
        return payout is null ? PaymentErrors.PayoutNotFound : await ToDetailAsync(payout, cancellationToken);
    }

    /// <summary>
    /// The owner's earnings between two Sri Lanka dates (inclusive): totals by type from the ledger, and what is
    /// still open (not yet in a payout).
    /// </summary>
    public async Task<Result<EarningsSummary>> EarningsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (currentUser.OwnerId is not { } ownerId)
        {
            return PaymentErrors.NotOwner;
        }

        if (to < from || to.DayNumber - from.DayNumber > 366)
        {
            return PaymentErrors.EarningsRange;
        }

        var fromUtc = SriLankaTime.ToUtc(from.ToDateTime(TimeOnly.MinValue));
        var toUtc = SriLankaTime.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var sums = await db.Ledger.AsNoTracking()
            .Where(entry => entry.OwnerId == ownerId && entry.OccurredAt >= fromUtc && entry.OccurredAt < toUtc)
            .GroupBy(entry => entry.EntryType)
            .Select(group => new { Type = group.Key, Amount = group.Sum(entry => entry.Amount), Count = group.Count() })
            .ToListAsync(cancellationToken);
        decimal Sum(LedgerEntryType type) => sums.Where(row => row.Type == type).Sum(row => row.Amount);
        var bookings = sums.Where(row => row.Type == LedgerEntryType.Fare).Sum(row => row.Count);
        var open = await db.Ledger.AsNoTracking()
            .Where(entry => entry.OwnerId == ownerId && entry.PayoutId == null)
            .SumAsync(entry => entry.Amount, cancellationToken);
        return new EarningsSummary(
            from,
            to,
            bookings,
            Sum(LedgerEntryType.Fare) + Sum(LedgerEntryType.Adjustment),
            -Sum(LedgerEntryType.Commission),
            -Sum(LedgerEntryType.Refund),
            -Sum(LedgerEntryType.CashCollected),
            -Sum(LedgerEntryType.Payout),
            sums.Where(row => row.Type != LedgerEntryType.Payout).Sum(row => row.Amount),
            open,
            Money.Lkr);
    }

    private IQueryable<OwnerLedgerEntry> DueEntries(DateTime endUtc) =>
        db.Ledger.Where(entry => entry.PayoutId == null
            && entry.EntryType != LedgerEntryType.Payout
            && entry.OccurredAt < endUtc
            && (entry.BookingId == null || db.Charges.Any(charge => charge.Id == entry.BookingId && charge.DepartureUtc < endUtc)));

    private async Task<Result<PayoutDetail>> ChangeAsync(Guid payoutId, Func<Payout, Task<Result>> change, CancellationToken cancellationToken)
    {
        var payout = await db.Payouts.FirstOrDefaultAsync(item => item.Id == payoutId, cancellationToken);
        if (payout is null)
        {
            return PaymentErrors.PayoutNotFound;
        }

        var result = await change(payout);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await ToDetailAsync(payout, cancellationToken);
    }

    private async Task ReleaseEntriesAsync(Guid payoutId, CancellationToken cancellationToken)
    {
        var entries = await db.Ledger.Where(entry => entry.PayoutId == payoutId && entry.EntryType != LedgerEntryType.Payout).ToListAsync(cancellationToken);
        foreach (var entry in entries)
        {
            entry.ReleaseFromPayout();
        }
    }

    private async Task<PayoutDetail> ToDetailAsync(Payout payout, CancellationToken cancellationToken)
    {
        var payee = await db.Payees.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == payout.OwnerId, cancellationToken);
        var entries = await db.Ledger.AsNoTracking()
            .Where(entry => entry.PayoutId == payout.Id)
            .OrderBy(entry => entry.OccurredAt)
            .Select(entry => new LedgerEntryResponse(entry.Id, entry.OwnerId, entry.EntryType, entry.Amount, entry.Currency, entry.Description, entry.OccurredAt, entry.BookingId, entry.TripId, entry.PayoutId))
            .ToListAsync(cancellationToken);
        return new PayoutDetail(
            ToListItem(payout, payee),
            payee is null ? null : new PayeeResponse(payee.BusinessName, payee.PhoneNumber, payee.BankName, payee.BranchName, payee.AccountName, payee.AccountNumber),
            payout.ApprovedAt,
            payout.Notes,
            entries);
    }

    private async Task<Dictionary<Guid, OwnerPayee>> PayeesAsync(IEnumerable<Guid> ownerIds, CancellationToken cancellationToken)
    {
        var ids = ownerIds.Distinct().ToList();
        return await db.Payees.AsNoTracking().Where(payee => ids.Contains(payee.OwnerId)).ToDictionaryAsync(payee => payee.OwnerId, cancellationToken);
    }

    private static PayoutListItem ToListItem(Payout payout, OwnerPayee? payee) => new(
        payout.Id,
        payout.OwnerId,
        payee?.BusinessName,
        payee?.HasBankAccount ?? false,
        payout.PeriodStart,
        payout.PeriodEnd,
        payout.FareAmount,
        payout.CommissionAmount,
        payout.RefundAmount,
        payout.CashCollectedAmount,
        payout.NetAmount,
        payout.Currency,
        payout.Status,
        payout.PaidAt,
        payout.BankReference);

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Quotes a CSV field when needed, and stops spreadsheet formula injection.</summary>
    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}

public sealed record PayoutFilter(PayoutStatus? Status, DateOnly? PeriodStart, Guid? OwnerId);

public sealed record GeneratePayoutsRequest(DateOnly? WeekStart);

public sealed record PayoutRunResponse(DateOnly PeriodStart, DateOnly PeriodEnd, int Created, int AlreadyMade, int CarriedOver, decimal TotalNet);

public sealed record PayoutListItem(
    Guid Id,
    Guid OwnerId,
    string? OwnerName,
    bool HasBankAccount,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal Fares,
    decimal Commission,
    decimal Refunds,
    decimal CashCollected,
    decimal NetAmount,
    string Currency,
    PayoutStatus Status,
    DateTime? PaidAt,
    string? BankReference);

public sealed record PayeeResponse(string BusinessName, string PhoneNumber, string? BankName, string? BranchName, string? AccountName, string? AccountNumber);

public sealed record PayoutDetail(PayoutListItem Payout, PayeeResponse? Payee, DateTime? ApprovedAt, string? Notes, IReadOnlyList<LedgerEntryResponse> Entries);

public sealed record MarkPayoutPaidRequest(string BankReference);

public sealed record PayoutActionRequest(string Notes);

public sealed record SettlementReport(string FileName, byte[] Content);

public sealed record EarningsSummary(
    DateOnly From,
    DateOnly To,
    int Bookings,
    decimal Fares,
    decimal Commission,
    decimal Refunds,
    decimal CashCollected,
    decimal PaidOut,
    decimal Earned,
    decimal OpenBalance,
    string Currency);

internal sealed class MarkPayoutPaidValidator : AbstractValidator<MarkPayoutPaidRequest>
{
    public MarkPayoutPaidValidator() => RuleFor(request => request.BankReference).NotEmpty().MaximumLength(60);
}

internal sealed class PayoutActionValidator : AbstractValidator<PayoutActionRequest>
{
    public PayoutActionValidator() => RuleFor(request => request.Notes).NotEmpty().MaximumLength(500);
}
