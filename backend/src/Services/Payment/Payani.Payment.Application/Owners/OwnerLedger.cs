using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Common;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Owners;

/// <summary>An operator's own earnings: ledger lines and the running balance.</summary>
public sealed class OwnerEarningsService(IPaymentDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<OwnerBalanceResponse>> BalanceAsync(CancellationToken cancellationToken) =>
        currentUser.OwnerId is { } ownerId ? await OwnerLedger.BalanceAsync(db, ownerId, cancellationToken) : PaymentErrors.NotOwner;

    public async Task<Result<PagedResult<LedgerEntryResponse>>> LedgerAsync(PageRequest page, CancellationToken cancellationToken) =>
        currentUser.OwnerId is { } ownerId ? await OwnerLedger.EntriesAsync(db, ownerId, page, cancellationToken) : PaymentErrors.NotOwner;
}

internal static class OwnerLedger
{
    public static async Task<PagedResult<LedgerEntryResponse>> EntriesAsync(IPaymentDbContext db, Guid ownerId, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Ledger.AsNoTracking().Where(entry => entry.OwnerId == ownerId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(entry => entry.OccurredAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<LedgerEntryResponse>(
            items.Select(entry => new LedgerEntryResponse(entry.Id, entry.OwnerId, entry.EntryType, entry.Amount, entry.Currency, entry.Description, entry.OccurredAt, entry.BookingId, entry.TripId, entry.PayoutId)).ToList(),
            page.Page,
            page.PageSize,
            total);
    }

    public static async Task<OwnerBalanceResponse> BalanceAsync(IPaymentDbContext db, Guid ownerId, CancellationToken cancellationToken)
    {
        var sums = await db.Ledger.AsNoTracking()
            .Where(entry => entry.OwnerId == ownerId)
            .GroupBy(entry => entry.EntryType)
            .Select(group => new { Type = group.Key, Amount = group.Sum(entry => entry.Amount) })
            .ToListAsync(cancellationToken);
        decimal Sum(LedgerEntryType type) => sums.Where(row => row.Type == type).Sum(row => row.Amount);
        return new OwnerBalanceResponse(
            ownerId,
            Sum(LedgerEntryType.Fare),
            Sum(LedgerEntryType.Commission),
            Sum(LedgerEntryType.Refund),
            Sum(LedgerEntryType.CashCollected),
            Sum(LedgerEntryType.Adjustment),
            Sum(LedgerEntryType.Payout),
            sums.Sum(row => row.Amount),
            Money.Lkr);
    }
}
