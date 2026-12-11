using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Audience;

/// <summary>Keeps the campaign audience (phone numbers with their roles and language) from Identity and Fleet events.</summary>
public sealed class AudienceDirectory(INotificationDbContext db, TimeProvider time)
{
    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task OnUserRegisteredAsync(UserRegistered message, CancellationToken cancellationToken)
    {
        if (!string.Equals(message.Role, PayaniRoles.Customer, StringComparison.Ordinal))
        {
            return;
        }

        var member = await FindOrAddAsync(message.PhoneNumber, cancellationToken);
        member.MarkCustomer(message.UserId, LanguageCodes.FromCode(message.LanguageCode), UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnOwnerApprovedAsync(OwnerApproved message, CancellationToken cancellationToken)
    {
        var member = await FindOrAddAsync(message.PhoneNumber, cancellationToken);
        member.MarkOwner(message.UserId, message.OwnerId, UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnDriverApprovedAsync(DriverApproved message, CancellationToken cancellationToken)
    {
        var member = await FindOrAddAsync(message.PhoneNumber, cancellationToken);
        member.MarkDriver(UtcNow);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A customer's latest booking language is the best guess for their campaign language.</summary>
    public async Task UseBookingLanguageAsync(Guid userId, Language language, CancellationToken cancellationToken)
    {
        var member = await db.AudienceMembers.FirstOrDefaultAsync(item => item.UserId == userId && item.IsCustomer, cancellationToken);
        if (member is not null && member.Language != language)
        {
            member.UseLanguage(language, UtcNow);
        }
    }

    private async Task<AudienceMember> FindOrAddAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        var member = db.AudienceMembers.Local.FirstOrDefault(item => item.PhoneNumber == phoneNumber)
            ?? await db.AudienceMembers.FirstOrDefaultAsync(item => item.PhoneNumber == phoneNumber, cancellationToken);
        if (member is null)
        {
            member = new AudienceMember(phoneNumber, UtcNow);
            db.AudienceMembers.Add(member);
        }

        return member;
    }
}
