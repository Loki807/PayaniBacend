using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Notification.Application.Admin;
using Payani.Notification.Application.Devices;
using Payani.Notification.Application.Jobs;
using Payani.Notification.Domain;
using Payani.Notification.Infrastructure.Persistence;

namespace Payani.Notification.IntegrationTests;

public sealed class NotificationFlowTests(NotificationApiFactory api)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_code_goes_by_sms_in_the_users_language_and_the_log_masks_it()
    {
        var phone = NotificationApiFactory.RandomPhone();

        await api.PublishAsync(new OtpRequested(phone, "482913", "ta", 5));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == phone, Cancel));

        var sms = api.Sms.SentTo(phone).ShouldHaveSingleItem();
        sms.Text.ShouldStartWith("482913 உங்கள் Payani");
        sms.Text.ShouldContain("5 நிமிடங்களில்");
        var logged = await LoggedAsync(phone);
        logged.Body.ShouldNotContain("482913");
        logged.Body.ShouldContain("******");
        logged.Status.ShouldBe(MessageStatus.Sent);
        logged.Language.ShouldBe(Language.Tamil);
    }

    [Fact]
    public async Task Confirmed_booking_sends_sms_push_and_email_with_the_ticket_link()
    {
        var payer = NotificationApiFactory.Customer();
        var token = await RegisterDeviceAsync(payer, "si");
        var booking = Confirmed(payer.UserId, email: "family@example.com", language: "en");

        await api.PublishAsync(booking);
        await api.WaitUntilAsync(db => db.BookingContacts.AnyAsync(contact => contact.Id == booking.BookingId, Cancel));

        var sms = api.Sms.SentTo(booking.PassengerPhone).ShouldHaveSingleItem();
        sms.Text.ShouldContain(booking.BookingReference);
        sms.Text.ShouldContain("Jaffna to Colombo Fort");
        sms.Text.ShouldContain("A1, A2");
        sms.Text.ShouldContain($"{NotificationApiFactory.WebBaseUrl}/t/AAAA1111.BBBB2222");
        sms.Text.ShouldContain("12/12/2026 8:30 PM");

        // The push follows the device's language (Sinhala), not the booking's.
        var push = api.Push.SentTo(token).ShouldHaveSingleItem();
        push.Title.ShouldBe("වෙන්කිරීම තහවුරුයි");
        push.Data["type"].ShouldBe("booking");
        push.Data["bookingId"].ShouldBe(booking.BookingId.ToString());

        var mail = api.Email.SentTo("family@example.com").ShouldHaveSingleItem();
        mail.Subject.ShouldBe($"Your Payani booking {booking.BookingReference} is confirmed");
        mail.TextBody.ShouldContain("Total: LKR 5,250.00");
    }

    [Fact]
    public async Task Cancelling_a_confirmed_booking_tells_the_passenger_the_refund()
    {
        var payer = NotificationApiFactory.Customer();
        var booking = Confirmed(payer.UserId, language: "en");
        await api.PublishAsync(booking);
        await api.WaitUntilAsync(db => db.BookingContacts.AnyAsync(contact => contact.Id == booking.BookingId, Cancel));

        await api.PublishAsync(new BookingCancelled(booking.BookingId, booking.BookingReference, booking.TripId, payer.UserId, ["A1", "A2"], "Customer cancelled", 4800m, "LKR"));
        await api.WaitUntilAsync(db => db.BookingContacts.AnyAsync(contact => contact.Id == booking.BookingId && contact.IsCancelled, Cancel));

        var cancelled = api.Sms.SentTo(booking.PassengerPhone).Last();
        cancelled.Text.ShouldContain("is cancelled");
        cancelled.Text.ShouldContain("LKR 4,800.00");
    }

    [Fact]
    public async Task An_unpaid_booking_that_lapses_sends_nothing()
    {
        var bookingId = Guid.NewGuid();
        var marker = NotificationApiFactory.RandomPhone();

        await api.PublishAsync(new BookingCancelled(bookingId, "PY-LAPSED", Guid.NewGuid(), Guid.NewGuid(), ["B1"], "Hold expired", 0m, "LKR"));
        // A later event on the same queue proves the cancellation was handled before we look.
        await api.PublishAsync(new OtpRequested(marker, "111222", "en", 5));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == marker, Cancel));

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        (await db.Messages.AnyAsync(message => message.CorrelationId == "PY-LAPSED", Cancel)).ShouldBeFalse();
    }

    [Fact]
    public async Task Trip_start_pushes_once_to_each_customer_on_the_trip()
    {
        var payer = NotificationApiFactory.Customer();
        var token = await RegisterDeviceAsync(payer, "en");
        var tripId = Guid.NewGuid();
        var first = Confirmed(payer.UserId, tripId: tripId);
        var second = Confirmed(payer.UserId, tripId: tripId);
        await api.PublishAsync(first);
        await api.PublishAsync(second);
        await api.WaitUntilAsync(db => db.BookingContacts.CountAsync(contact => contact.TripId == tripId, Cancel).ContinueWith(count => count.Result == 2, TaskScheduler.Default));

        await api.PublishAsync(new TripStarted(tripId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, DateTime.UtcNow));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == token && message.TemplateKey == TemplateKeys.TripStarted, Cancel));

        var started = api.Push.SentTo(token).Where(push => push.Data["type"] == "trip-started").ShouldHaveSingleItem();
        started.Title.ShouldBe("Your trip has started");
        started.Data["tripId"].ShouldBe(tripId.ToString());
    }

    [Fact]
    public async Task A_new_hire_quote_pushes_to_the_customer()
    {
        var customer = NotificationApiFactory.Customer();
        var token = await RegisterDeviceAsync(customer, "ta");
        var requestId = Guid.NewGuid();

        await api.PublishAsync(new HireQuoteReceived(requestId, Guid.NewGuid(), customer.UserId, "Jaffna Express Vans", 18500m, "LKR", DateTime.UtcNow.AddHours(4)));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == token, Cancel));

        var push = api.Push.SentTo(token).ShouldHaveSingleItem();
        push.Title.ShouldBe("புதிய விலைக்குறிப்பு");
        push.Body.ShouldContain("Jaffna Express Vans");
        push.Body.ShouldContain("LKR 18,500.00");
        push.Data["requestId"].ShouldBe(requestId.ToString());
    }

    [Fact]
    public async Task Signing_out_or_uninstalling_stops_pushes_to_that_device()
    {
        var customer = NotificationApiFactory.Customer();
        var kept = await RegisterDeviceAsync(customer, "en");
        var signedOut = await RegisterDeviceAsync(customer, "en");
        var uninstalled = await RegisterDeviceAsync(customer, "en");
        api.Push.Uninstall(uninstalled);

        var client = api.ClientFor(customer);
        (await client.DeleteAsync(new Uri($"/api/notification/devices/{Uri.EscapeDataString(signedOut)}", UriKind.Relative), Cancel)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await api.PublishAsync(new HireQuoteReceived(Guid.NewGuid(), Guid.NewGuid(), customer.UserId, "Owner", 9000m, "LKR", DateTime.UtcNow.AddHours(4)));
        await api.WaitUntilAsync(db => db.DeviceTokens.AnyAsync(device => device.Token == uninstalled && !device.IsActive, Cancel));

        api.Push.SentTo(kept).Count.ShouldBe(1);
        api.Push.SentTo(signedOut).ShouldBeEmpty();
        api.Push.SentTo(uninstalled).ShouldBeEmpty();
    }

    [Fact]
    public async Task Device_registration_checks_the_token()
    {
        var client = api.ClientFor(NotificationApiFactory.Customer());

        var bad = await client.PostAsJsonAsync("/api/notification/devices", new RegisterDeviceRequest("not-a-token", DevicePlatform.Android, "customer", "en"), Cancel);
        var wrongApp = await client.PostAsJsonAsync("/api/notification/devices", new RegisterDeviceRequest(NotificationApiFactory.RandomPushToken(), DevicePlatform.Android, "web", "en"), Cancel);
        var anonymous = await api.CreateClient().PostAsJsonAsync("/api/notification/devices", new RegisterDeviceRequest(NotificationApiFactory.RandomPushToken(), DevicePlatform.Ios, "customer", "en"), Cancel);

        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        wrongApp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reminders_go_out_inside_the_window_once()
    {
        var payer = NotificationApiFactory.Customer();
        var token = await RegisterDeviceAsync(payer, "en");
        var now = DateTime.UtcNow;
        var due = Contact(payer.UserId, departure: now.AddMinutes(90), confirmed: now.AddDays(-2));
        var bookedLate = Contact(payer.UserId, departure: now.AddMinutes(60), confirmed: now.AddMinutes(-5));
        var later = Contact(payer.UserId, departure: now.AddHours(5), confirmed: now.AddDays(-1));
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            db.BookingContacts.AddRange(due, bookedLate, later);
            await db.SaveChangesAsync(Cancel);
        }

        await api.InScopeAsync<NotificationJobsService, int>(jobs => jobs.SendDueRemindersAsync(Cancel));
        await api.InScopeAsync<NotificationJobsService, int>(jobs => jobs.SendDueRemindersAsync(Cancel));

        api.Sms.SentTo(due.ContactPhone).ShouldHaveSingleItem().Text.ShouldContain("Reminder: Payani " + due.Reference);
        api.Sms.SentTo(bookedLate.ContactPhone).ShouldBeEmpty();
        api.Sms.SentTo(later.ContactPhone).ShouldBeEmpty();
        api.Push.SentTo(token).Where(push => push.Title == "Your trip is soon").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_failed_sms_is_retried_by_the_job_and_can_be_resent_by_an_admin()
    {
        var payer = NotificationApiFactory.Customer();
        var booking = Confirmed(payer.UserId);
        api.Sms.FailNext(booking.PassengerPhone, 2);

        await api.PublishAsync(booking);
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == booking.PassengerPhone && message.Status == MessageStatus.Failed, Cancel));

        await api.InScopeAsync<NotificationJobsService, int>(jobs => jobs.RetryFailedAsync(Cancel));
        var afterJob = await LoggedAsync(booking.PassengerPhone);
        afterJob.Status.ShouldBe(MessageStatus.Failed);
        afterJob.Attempts.ShouldBe(2);

        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var resent = await admin.PostAsync(new Uri($"/api/notification/admin/messages/{afterJob.Id}/resend", UriKind.Relative), null, Cancel);
        resent.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await resent.Content.ReadFromJsonAsync<MessageResponse>(Cancel);
        body.ShouldNotBeNull().Status.ShouldBe(MessageStatus.Sent);
        body.Attempts.ShouldBe(3);
        api.Sms.SentTo(booking.PassengerPhone).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Admins_edit_templates_but_only_with_known_placeholders()
    {
        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var templates = await admin.GetFromJsonAsync<List<TemplateResponse>>("/api/notification/admin/templates", Cancel);
        templates.ShouldNotBeNull().Count.ShouldBe(36);
        var sinhalaQuote = templates.Single(template => template.Key == TemplateKeys.HireQuote && template.Language == Language.Sinhala);
        sinhalaQuote.Placeholders.ShouldBe(["operator", "price"]);

        var typo = await admin.PutAsJsonAsync($"/api/notification/admin/templates/{sinhalaQuote.Id}", new UpdateTemplateRequest("Quote", "{{operatr}} {{price}}", true), Cancel);
        typo.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // Switching the Sinhala text off makes Sinhala devices get the English one.
        var off = await admin.PutAsJsonAsync($"/api/notification/admin/templates/{sinhalaQuote.Id}", new UpdateTemplateRequest(sinhalaQuote.Subject, sinhalaQuote.Body, false), Cancel);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);
        try
        {
            var customer = NotificationApiFactory.Customer();
            var token = await RegisterDeviceAsync(customer, "si");
            await api.PublishAsync(new HireQuoteReceived(Guid.NewGuid(), Guid.NewGuid(), customer.UserId, "Owner", 7000m, "LKR", DateTime.UtcNow.AddHours(4)));
            await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == token, Cancel));
            api.Push.SentTo(token).ShouldHaveSingleItem().Title.ShouldBe("New quote");
        }
        finally
        {
            await admin.PutAsJsonAsync($"/api/notification/admin/templates/{sinhalaQuote.Id}", new UpdateTemplateRequest(sinhalaQuote.Subject, sinhalaQuote.Body, true), Cancel);
        }
    }

    [Fact]
    public async Task The_message_log_is_for_admins_and_searchable()
    {
        var phone = NotificationApiFactory.RandomPhone();
        await api.PublishAsync(new OtpRequested(phone, "905511", "en", 5));
        await api.WaitUntilAsync(db => db.Messages.AnyAsync(message => message.Recipient == phone, Cancel));

        var customer = await api.ClientFor(NotificationApiFactory.Customer()).GetAsync(new Uri("/api/notification/admin/messages", UriKind.Relative), Cancel);
        customer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var page = await admin.GetFromJsonAsync<PageOf<MessageResponse>>($"/api/notification/admin/messages?search={Uri.EscapeDataString(phone)}", Cancel);
        var row = page.ShouldNotBeNull().Items.ShouldHaveSingleItem();
        row.Body.ShouldNotContain("905511");
        row.CanResend.ShouldBeFalse();
    }

    [Fact]
    public async Task Admins_can_send_a_test_sms()
    {
        var admin = api.ClientFor(NotificationApiFactory.Admin());
        var response = await admin.PostAsJsonAsync("/api/notification/admin/test", new TestMessageRequest(NotificationChannel.Sms, "0771234567", "Payani test message"), Cancel);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        api.Sms.SentTo("+94771234567").ShouldContain(item => item.Text == "Payani test message");
    }

    private async Task<string> RegisterDeviceAsync(Payani.ServiceDefaults.Security.TokenSubject user, string language)
    {
        var token = NotificationApiFactory.RandomPushToken();
        var response = await api.ClientFor(user).PostAsJsonAsync("/api/notification/devices", new RegisterDeviceRequest(token, DevicePlatform.Android, "customer", language), Cancel);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return token;
    }

    private async Task<NotificationMessage> LoggedAsync(string recipient)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        return await db.Messages.AsNoTracking().Where(message => message.Recipient == recipient).OrderBy(message => message.CreatedAt).FirstAsync(Cancel);
    }

    private static BookingConfirmed Confirmed(Guid payerUserId, string? email = null, string language = "en", Guid? tripId = null) =>
        new(
            Guid.NewGuid(),
            "PY" + Random.Shared.Next(100000, 999999),
            tripId ?? Guid.NewGuid(),
            Guid.NewGuid(),
            payerUserId,
            "Kavitha Raj",
            NotificationApiFactory.RandomPhone(),
            ["A1", "A2"],
            new DateTime(2026, 12, 12, 15, 0, 0, DateTimeKind.Utc),
            5250m,
            "LKR",
            language,
            PaymentMethod.PayHere,
            "Jaffna",
            "Colombo Fort",
            ["AAAA1111", "BBBB2222"],
            email);

    private static BookingContact Contact(Guid payerUserId, DateTime departure, DateTime confirmed) =>
        new(Guid.NewGuid(), "PY" + Random.Shared.Next(100000, 999999), Guid.NewGuid(), payerUserId, "Nimal Perera", NotificationApiFactory.RandomPhone(), null, Language.English, "Jaffna", "Colombo Fort", "C3", departure, confirmed);

    private sealed record PageOf<T>(List<T> Items, int Page, int PageSize, int TotalCount);
}
