using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Payouts;

/// <summary>Keeps the copy of each owner's payee details that weekly payouts use.</summary>
public sealed class PayeeDirectory(IPaymentDbContext db, TimeProvider time)
{
    public async Task OnOwnerPayeeUpdatedAsync(OwnerPayeeUpdated message, CancellationToken cancellationToken)
    {
        var payee = await db.Payees.FirstOrDefaultAsync(item => item.OwnerId == message.OwnerId, cancellationToken);
        if (payee is null)
        {
            payee = new OwnerPayee(message.OwnerId);
            db.Payees.Add(payee);
        }

        payee.Update(
            message.BusinessName,
            message.PhoneNumber,
            message.BankName,
            message.BranchName,
            message.AccountName,
            message.AccountNumber,
            time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
    }
}
