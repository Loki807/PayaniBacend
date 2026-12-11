using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Application.Templates;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Events;

/// <summary>
/// Turns integration events into messages: login codes, booking confirmations and cancellations (SMS, push and
/// e-mail), "your trip has started" and "you have a new quote" pushes. Each method saves its own changes.
/// </summary>
public sealed partial class NotificationEventHandler(
    INotificationDbContext db,
    NotificationDispatcher dispatcher,
    Audience.AudienceDirectory audience,
    IOptions<NotificationOptions> options,
    TimeProvider time,
    ILogger<NotificationEventHandler> logger)
{
    private NotificationOptions Options => options.Value;

    public async Task OnOtpRequestedAsync(OtpRequested otp, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(otp);
        var minutes = otp.ExpiresInMinutes.ToString(CultureInfo.InvariantCulture);
        await dispatcher.SendSmsAsync(
            new SmsRequest(
                null,
                otp.PhoneNumber,
                TemplateKeys.OtpLogin,
                LanguageCodes.FromCode(otp.LanguageCode),
                new Dictionary<string, string> { ["code"] = otp.Code, ["minutes"] = minutes },
                null,
                new Dictionary<string, string> { ["code"] = MessageFormat.MaskedCode, ["minutes"] = minutes }),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnBookingConfirmedAsync(BookingConfirmed confirmed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(confirmed);
        var language = LanguageCodes.FromCode(confirmed.LanguageCode);
        var seats = MessageFormat.Seats(confirmed.SeatNumbers, Math.Max(confirmed.TicketCodes.Count, 1));
        var contact = await db.BookingContacts.FirstOrDefaultAsync(item => item.Id == confirmed.BookingId, cancellationToken);
        if (contact is null)
        {
            contact = new BookingContact(
                confirmed.BookingId,
                confirmed.BookingReference,
                confirmed.TripId,
                confirmed.PayerUserId,
                confirmed.PassengerName,
                confirmed.PassengerPhone,
                confirmed.ContactEmail,
                language,
                confirmed.FromStopName,
                confirmed.ToStopName,
                seats,
                confirmed.DepartureUtc,
                time.GetUtcNow().UtcDateTime);
            contact.OnRoute(confirmed.Figures?.RouteId);
            db.BookingContacts.Add(contact);
        }

        await audience.UseBookingLanguageAsync(confirmed.PayerUserId, language, cancellationToken);

        var values = new Dictionary<string, string>
        {
            ["reference"] = confirmed.BookingReference,
            ["name"] = confirmed.PassengerName,
            ["from"] = confirmed.FromStopName,
            ["to"] = confirmed.ToStopName,
            ["date"] = MessageFormat.Date(confirmed.DepartureUtc),
            ["time"] = MessageFormat.Time(confirmed.DepartureUtc),
            ["seats"] = seats,
            ["link"] = MessageFormat.TicketLink(Options.WebBaseUrl, confirmed.TicketCodes),
            ["amount"] = MessageFormat.Money(confirmed.TotalAmount),
        };

        await dispatcher.SendSmsAsync(
            new SmsRequest(confirmed.PayerUserId, confirmed.PassengerPhone, TemplateKeys.BookingConfirmed, language, values, confirmed.BookingReference),
            cancellationToken);
        await dispatcher.SendPushAsync(
            new PushRequest(confirmed.PayerUserId, NotificationDispatcher.CustomerApp, TemplateKeys.BookingConfirmed, values, BookingData("booking", confirmed.BookingId), confirmed.BookingReference),
            cancellationToken);
        if (contact.ContactEmail is { } address)
        {
            await dispatcher.SendEmailAsync(
                new EmailRequest(confirmed.PayerUserId, address, confirmed.PassengerName, TemplateKeys.BookingConfirmed, language, values, confirmed.BookingReference),
                cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnBookingCancelledAsync(BookingCancelled cancelled, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cancelled);

        // Only bookings that were confirmed were announced; an unpaid hold that lapses needs no message.
        var contact = await db.BookingContacts.FirstOrDefaultAsync(item => item.Id == cancelled.BookingId, cancellationToken);
        if (contact is null || contact.IsCancelled)
        {
            LogNotAnnounced(cancelled.BookingReference);
            return;
        }

        contact.Cancel();
        var values = new Dictionary<string, string>
        {
            ["reference"] = contact.Reference,
            ["from"] = contact.FromName,
            ["to"] = contact.ToName,
            ["date"] = MessageFormat.Date(contact.DepartureUtc),
            ["time"] = MessageFormat.Time(contact.DepartureUtc),
            ["refund"] = MessageFormat.Money(cancelled.RefundAmount),
        };

        await dispatcher.SendSmsAsync(
            new SmsRequest(contact.PayerUserId, contact.ContactPhone, TemplateKeys.BookingCancelled, contact.Language, values, contact.Reference),
            cancellationToken);
        await dispatcher.SendPushAsync(
            new PushRequest(contact.PayerUserId, NotificationDispatcher.CustomerApp, TemplateKeys.BookingCancelled, values, BookingData("booking", contact.Id), contact.Reference),
            cancellationToken);
        if (contact.ContactEmail is { } address)
        {
            await dispatcher.SendEmailAsync(
                new EmailRequest(contact.PayerUserId, address, contact.ContactName, TemplateKeys.BookingCancelled, contact.Language, values, contact.Reference),
                cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Tells everyone booked on the trip (once per customer) that it has left and can be followed live.</summary>
    public async Task OnTripStartedAsync(TripStarted started, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(started);
        var contacts = await db.BookingContacts.AsNoTracking()
            .Where(contact => contact.TripId == started.TripId && !contact.IsCancelled)
            .ToListAsync(cancellationToken);
        foreach (var contact in contacts.GroupBy(item => item.PayerUserId).Select(group => group.First()))
        {
            var values = new Dictionary<string, string>
            {
                ["reference"] = contact.Reference,
                ["from"] = contact.FromName,
                ["to"] = contact.ToName,
            };
            var data = new Dictionary<string, string>
            {
                ["type"] = "trip-started",
                ["tripId"] = started.TripId.ToString(),
                ["bookingId"] = contact.Id.ToString(),
            };
            await dispatcher.SendPushAsync(
                new PushRequest(contact.PayerUserId, NotificationDispatcher.CustomerApp, TemplateKeys.TripStarted, values, data, contact.Reference),
                cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Tells the owner by SMS that their weekly payout reached the bank.</summary>
    public async Task OnPayoutPaidAsync(PayoutPaid paid, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paid);
        var owner = await db.AudienceMembers.AsNoTracking().FirstOrDefaultAsync(member => member.OwnerId == paid.OwnerId, cancellationToken);
        if (owner is null)
        {
            LogNoOwnerPhone(paid.OwnerId);
            return;
        }

        await dispatcher.SendSmsAsync(
            new SmsRequest(
                owner.UserId,
                owner.PhoneNumber,
                TemplateKeys.PayoutPaid,
                owner.Language,
                new Dictionary<string, string>
                {
                    ["amount"] = MessageFormat.Money(paid.NetAmount),
                    ["from"] = paid.PeriodStart.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                    ["to"] = paid.PeriodEnd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                    ["reference"] = paid.BankReference,
                },
                paid.PayoutId.ToString()),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No phone number is known for owner {OwnerId}; the payout SMS was not sent.")]
    private partial void LogNoOwnerPhone(Guid ownerId);

    public async Task OnHireQuoteReceivedAsync(HireQuoteReceived quote, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(quote);
        var values = new Dictionary<string, string>
        {
            ["operator"] = quote.OperatorName,
            ["price"] = MessageFormat.Money(quote.Price),
        };
        var data = new Dictionary<string, string>
        {
            ["type"] = "hire-quote",
            ["requestId"] = quote.HireRequestId.ToString(),
        };
        await dispatcher.SendPushAsync(
            new PushRequest(quote.CustomerUserId, NotificationDispatcher.CustomerApp, TemplateKeys.HireQuote, values, data, quote.QuoteId.ToString()),
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static Dictionary<string, string> BookingData(string type, Guid bookingId) => new()
    {
        ["type"] = type,
        ["bookingId"] = bookingId.ToString(),
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Booking {Reference} was cancelled before it was confirmed; no message")]
    private partial void LogNotAnnounced(string reference);
}
