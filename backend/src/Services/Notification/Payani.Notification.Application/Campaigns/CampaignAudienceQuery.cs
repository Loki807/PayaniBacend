using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Campaigns;

/// <summary>One person a campaign SMS goes to.</summary>
public sealed record SmsRecipient(Guid? UserId, string PhoneNumber, Language Language);

/// <summary>Who a campaign reaches: phone numbers for SMS, app installs for push.</summary>
public sealed class CampaignAudienceQuery(INotificationDbContext db)
{
    public async Task<IReadOnlyList<SmsRecipient>> SmsRecipientsAsync(CampaignAudience audience, Guid? routeId, CancellationToken cancellationToken)
    {
        var members = db.AudienceMembers.AsNoTracking();
        switch (audience)
        {
            case CampaignAudience.AllCustomers:
                return await members.Where(member => member.IsCustomer)
                    .OrderBy(member => member.PhoneNumber)
                    .Select(member => new SmsRecipient(member.UserId, member.PhoneNumber, member.Language))
                    .ToListAsync(cancellationToken);
            case CampaignAudience.AllOwners:
                return await members.Where(member => member.IsOwner)
                    .OrderBy(member => member.PhoneNumber)
                    .Select(member => new SmsRecipient(member.UserId, member.PhoneNumber, member.Language))
                    .ToListAsync(cancellationToken);
            case CampaignAudience.AllDrivers:
                return await members.Where(member => member.IsDriver)
                    .OrderBy(member => member.PhoneNumber)
                    .Select(member => new SmsRecipient(member.UserId, member.PhoneNumber, member.Language))
                    .ToListAsync(cancellationToken);
            case CampaignAudience.CustomersOfRoute when routeId is { } route:
                // The payer's own number when we know it, otherwise the contact number of their latest booking.
                var contacts = await db.BookingContacts.AsNoTracking()
                    .Where(contact => contact.RouteId == route && !contact.IsCancelled)
                    .OrderByDescending(contact => contact.ConfirmedAt)
                    .Select(contact => new { contact.PayerUserId, contact.ContactPhone, contact.Language })
                    .ToListAsync(cancellationToken);
                var payers = contacts.Select(contact => contact.PayerUserId).Distinct().ToList();
                var known = await members.Where(member => member.UserId != null && payers.Contains(member.UserId.Value))
                    .ToDictionaryAsync(member => member.UserId!.Value, cancellationToken);
                return contacts
                    .GroupBy(contact => contact.PayerUserId)
                    .Select(group =>
                    {
                        var latest = group.First();
                        return known.TryGetValue(group.Key, out var member)
                            ? new SmsRecipient(group.Key, member.PhoneNumber, member.Language)
                            : new SmsRecipient(group.Key, latest.ContactPhone, latest.Language);
                    })
                    .DistinctBy(recipient => recipient.PhoneNumber)
                    .ToList();
            default:
                return [];
        }
    }

    /// <summary>Active app installs. Owners and drivers both use the driver app; owners are told apart by the audience list.</summary>
    public async Task<IReadOnlyList<DeviceToken>> PushRecipientsAsync(CampaignAudience audience, Guid? routeId, CancellationToken cancellationToken)
    {
        var devices = db.DeviceTokens.Where(device => device.IsActive);
        var ownerUsers = db.AudienceMembers.Where(member => member.IsOwner && member.UserId != null).Select(member => member.UserId!.Value);
        IQueryable<DeviceToken> query = audience switch
        {
            CampaignAudience.AllCustomers => devices.Where(device => device.AppName == NotificationDispatcher.CustomerApp),
            CampaignAudience.AllOwners => devices.Where(device => device.AppName == NotificationDispatcher.DriverApp && ownerUsers.Contains(device.UserId)),
            CampaignAudience.AllDrivers => devices.Where(device => device.AppName == NotificationDispatcher.DriverApp && !ownerUsers.Contains(device.UserId)),
            CampaignAudience.CustomersOfRoute when routeId is { } route => devices.Where(device =>
                device.AppName == NotificationDispatcher.CustomerApp
                && db.BookingContacts.Any(contact => contact.RouteId == route && !contact.IsCancelled && contact.PayerUserId == device.UserId)),
            _ => devices.Where(_ => false),
        };
        return await query.OrderBy(device => device.UserId).ToListAsync(cancellationToken);
    }

    public async Task<int> CountAsync(NotificationChannel channel, CampaignAudience audience, Guid? routeId, CancellationToken cancellationToken) =>
        channel == NotificationChannel.Push
            ? (await PushRecipientsAsync(audience, routeId, cancellationToken)).Count
            : (await SmsRecipientsAsync(audience, routeId, cancellationToken)).Count;
}
