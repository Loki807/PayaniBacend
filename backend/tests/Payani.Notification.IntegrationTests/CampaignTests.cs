using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Notification.Application.Campaigns;
using Payani.Notification.Application.Devices;
using Payani.Notification.Domain;
using Payani.ServiceDefaults.Security;

namespace Payani.Notification.IntegrationTests;

public sealed class CampaignTests(NotificationApiFactory api)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_route_campaign_reaches_its_customers_by_sms_and_push_in_their_language()
    {
        var routeId = Guid.NewGuid();
        var known = NotificationApiFactory.Customer();
        var unknown = NotificationApiFactory.Customer();
        await api.PublishAsync(new UserRegistered(known.UserId, known.PhoneNumber, "Known", "Customer", "ta"));
        await api.WaitUntilAsync(db => db.AudienceMembers.AnyAsync(member => member.UserId == known.UserId, Cancel));
        var knownBooking = Confirmed(known.UserId, routeId, "ta");
        var unknownBooking = Confirmed(unknown.UserId, routeId, "en");
        var otherRoute = Confirmed(NotificationApiFactory.Customer().UserId, Guid.NewGuid(), "en");
        foreach (var booking in new[] { knownBooking, unknownBooking, otherRoute })
        {
            await api.PublishAsync(booking);
            await api.WaitUntilAsync(db => db.BookingContacts.AnyAsync(contact => contact.Id == booking.BookingId, Cancel));
        }

        var token = await RegisterDeviceAsync(known, "si");
        var admin = api.ClientFor(NotificationApiFactory.Admin());

        var smsCount = await admin.PostAsJsonAsync("/api/notification/admin/campaigns/audience-count", new AudienceCountRequest(NotificationChannel.Sms, CampaignAudience.CustomersOfRoute, routeId), Cancel);
        (await smsCount.Content.ReadFromJsonAsync<AudienceCountResponse>(Cancel)).ShouldNotBeNull().Recipients.ShouldBe(2);

        var sms = await CreateAsync(admin, NotificationChannel.Sms, routeId, new CampaignText(string.Empty, string.Empty, string.Empty), new CampaignText("20% off Jaffna trips this weekend", "இந்த வார இறுதியில் யாழ்ப்பாணப் பயணங்களுக்கு 20% தள்ளுபடி", string.Empty));
        (await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{sms.Id}/send", UriKind.Relative), null, Cancel)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await api.InScopeAsync<CampaignSender, bool>(async sender =>
        {
            await sender.SendDueAsync(Cancel);
            return true;
        });

        // The registered customer gets Tamil at their own number; the other one English at the booking's contact number.
        api.Sms.SentTo(known.PhoneNumber).ShouldHaveSingleItem().Text.ShouldStartWith("இந்த வார");
        // (The booking confirmation SMS went to that number too.)
        api.Sms.SentTo(unknownBooking.PassengerPhone).Where(item => item.Text.Contains("20%", StringComparison.Ordinal)).ShouldHaveSingleItem().Text.ShouldBe("20% off Jaffna trips this weekend");
        api.Sms.SentTo(otherRoute.PassengerPhone).ShouldNotContain(item => item.Text.Contains("20%", StringComparison.Ordinal));
        var sent = await admin.GetFromJsonAsync<CampaignResponse>($"/api/notification/admin/campaigns/{sms.Id}", Cancel);
        sent.ShouldNotBeNull().Status.ShouldBe(CampaignStatus.Sent);
        sent.RecipientCount.ShouldBe(2);
        sent.SentCount.ShouldBe(2);

        // Push: one install on the route. Sinhala was left empty, so the Sinhala phone gets English.
        var push = await CreateAsync(admin, NotificationChannel.Push, routeId, new CampaignText("Weekend offer", "வார இறுதிச் சலுகை", string.Empty), new CampaignText("20% off this weekend.", "இந்த வார இறுதியில் 20% தள்ளுபடி.", string.Empty));
        await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{push.Id}/send", UriKind.Relative), null, Cancel);
        await api.InScopeAsync<CampaignSender, bool>(async sender =>
        {
            await sender.SendDueAsync(Cancel);
            return true;
        });
        var message = api.Push.SentTo(token).Single(item => item.Data.GetValueOrDefault("type") == "campaign");
        message.Title.ShouldBe("Weekend offer");
        message.Data["campaignId"].ShouldBe(push.Id.ToString());
    }

    [Fact]
    public async Task Campaigns_are_checked_and_only_drafts_or_scheduled_ones_change()
    {
        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var tooLong = await admin.PostAsJsonAsync("/api/notification/admin/campaigns", Request(NotificationChannel.Sms, Guid.NewGuid(), new CampaignText(string.Empty, string.Empty, string.Empty), new CampaignText("Hello", new string('த', 135), string.Empty)), Cancel);
        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var noRoute = await admin.PostAsJsonAsync("/api/notification/admin/campaigns", new CampaignRequest("No route", NotificationChannel.Sms, CampaignAudience.CustomersOfRoute, null, Empty, new CampaignText("Hi", string.Empty, string.Empty)), Cancel);
        noRoute.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var email = await admin.PostAsJsonAsync("/api/notification/admin/campaigns", new CampaignRequest("Mail", NotificationChannel.Email, CampaignAudience.AllCustomers, null, Empty, new CampaignText("Hi", string.Empty, string.Empty)), Cancel);
        email.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var draft = await CreateAsync(admin, NotificationChannel.Sms, Guid.NewGuid(), Empty, new CampaignText("New route to Trincomalee", string.Empty, string.Empty));
        var past = await admin.PostAsJsonAsync($"/api/notification/admin/campaigns/{draft.Id}/schedule", new ScheduleCampaignRequest(DateTime.UtcNow.AddHours(-1)), Cancel);
        past.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var scheduled = await admin.PostAsJsonAsync($"/api/notification/admin/campaigns/{draft.Id}/schedule", new ScheduleCampaignRequest(DateTime.UtcNow.AddDays(2)), Cancel);
        (await scheduled.Content.ReadFromJsonAsync<CampaignResponse>(Cancel)).ShouldNotBeNull().Status.ShouldBe(CampaignStatus.Scheduled);
        var back = await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{draft.Id}/unschedule", UriKind.Relative), null, Cancel);
        (await back.Content.ReadFromJsonAsync<CampaignResponse>(Cancel)).ShouldNotBeNull().Status.ShouldBe(CampaignStatus.Draft);

        var otherChannel = await admin.PutAsJsonAsync($"/api/notification/admin/campaigns/{draft.Id}", Request(NotificationChannel.Push, Guid.NewGuid(), new CampaignText("T", string.Empty, string.Empty), new CampaignText("B", string.Empty, string.Empty)), Cancel);
        otherChannel.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{draft.Id}/cancel", UriKind.Relative), null, Cancel)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var sendCancelled = await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{draft.Id}/send", UriKind.Relative), null, Cancel);
        sendCancelled.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var customer = await api.ClientFor(NotificationApiFactory.Customer()).GetAsync(new Uri("/api/notification/admin/campaigns", UriKind.Relative), Cancel);
        customer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_empty_audience_ends_the_campaign_at_once()
    {
        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var campaign = await CreateAsync(admin, NotificationChannel.Push, Guid.NewGuid(), new CampaignText("Nobody", string.Empty, string.Empty), new CampaignText("No one rides this route yet.", string.Empty, string.Empty));
        await admin.PostAsync(new Uri($"/api/notification/admin/campaigns/{campaign.Id}/send", UriKind.Relative), null, Cancel);
        await api.InScopeAsync<CampaignSender, bool>(async sender =>
        {
            await sender.SendAsync(campaign.Id, Cancel);
            return true;
        });

        var done = await admin.GetFromJsonAsync<CampaignResponse>($"/api/notification/admin/campaigns/{campaign.Id}", Cancel);
        done.ShouldNotBeNull().Status.ShouldBe(CampaignStatus.Sent);
        done.RecipientCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_paid_payout_is_sent_to_the_owner_by_sms()
    {
        var ownerId = Guid.NewGuid();
        var phone = NotificationApiFactory.RandomPhone();
        await api.PublishAsync(new OwnerApproved(ownerId, Guid.NewGuid(), "Vanni Travels", phone, Guid.NewGuid()));
        await api.WaitUntilAsync(db => db.AudienceMembers.AnyAsync(member => member.OwnerId == ownerId, Cancel));

        await api.PublishAsync(new PayoutPaid(Guid.NewGuid(), ownerId, new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 6), 48250m, "LKR", "BOC-778812"));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == phone && message.TemplateKey == TemplateKeys.PayoutPaid, Cancel));

        var text = api.Sms.SentTo(phone).ShouldHaveSingleItem().Text;
        text.ShouldContain("LKR 48,250.00");
        text.ShouldContain("30/11/2026");
        text.ShouldContain("BOC-778812");
    }

    private static readonly CampaignText Empty = new(string.Empty, string.Empty, string.Empty);

    private static CampaignRequest Request(NotificationChannel channel, Guid routeId, CampaignText title, CampaignText body) =>
        new("Weekend offer " + Guid.NewGuid().ToString("N")[..6], channel, CampaignAudience.CustomersOfRoute, routeId, title, body);

    private async Task<CampaignResponse> CreateAsync(HttpClient admin, NotificationChannel channel, Guid routeId, CampaignText title, CampaignText body)
    {
        var response = await admin.PostAsJsonAsync("/api/notification/admin/campaigns", Request(channel, routeId, title, body), Cancel);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var campaign = await response.Content.ReadFromJsonAsync<CampaignResponse>(Cancel);
        return campaign.ShouldNotBeNull();
    }

    private async Task<string> RegisterDeviceAsync(TokenSubject user, string language)
    {
        var token = NotificationApiFactory.RandomPushToken();
        var response = await api.ClientFor(user).PostAsJsonAsync("/api/notification/devices", new RegisterDeviceRequest(token, DevicePlatform.Android, "customer", language), Cancel);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return token;
    }

    private static BookingConfirmed Confirmed(Guid payerUserId, Guid routeId, string language) =>
        new(
            Guid.NewGuid(),
            "PY" + Random.Shared.Next(100000, 999999),
            Guid.NewGuid(),
            Guid.NewGuid(),
            payerUserId,
            "Kavitha Raj",
            NotificationApiFactory.RandomPhone(),
            ["B4"],
            DateTime.UtcNow.AddDays(3),
            2500m,
            "LKR",
            language,
            PaymentMethod.PayHere,
            "Jaffna",
            "Colombo Fort",
            ["CCCC3333"],
            null,
            new BookingFigures(TripType.Bus, routeId, "Jaffna → Colombo", "Yarl Express", 1, 2400m, 100m, 0m));
}
