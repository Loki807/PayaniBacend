using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Domain;

namespace Payani.Notification.Infrastructure.Persistence;

/// <summary>Starter templates in English, Tamil and Sinhala. Admins can change the wording later.</summary>
internal static class NotificationSeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly (string Key, NotificationChannel Channel, Language Language, string? Subject, string Body)[] Templates =
    [
        (TemplateKeys.OtpLogin, NotificationChannel.Sms, Language.English, null,
            "{{code}} is your Payani login code. It expires in {{minutes}} minutes. Do not share it with anyone."),
        (TemplateKeys.OtpLogin, NotificationChannel.Sms, Language.Tamil, null,
            "{{code}} உங்கள் Payani உள்நுழைவு குறியீடு. இது {{minutes}} நிமிடங்களில் காலாவதியாகும். யாருடனும் பகிர வேண்டாம்."),
        (TemplateKeys.OtpLogin, NotificationChannel.Sms, Language.Sinhala, null,
            "{{code}} ඔබගේ Payani පිවිසුම් කේතයයි. එය මිනිත්තු {{minutes}} කින් කල් ඉකුත් වේ. කිසිවෙකු සමඟ බෙදා නොගන්න."),

        (TemplateKeys.BookingConfirmed, NotificationChannel.Sms, Language.English, null,
            "Payani booking {{reference}} confirmed. {{from}} to {{to}}, {{date}} {{time}}. Seats: {{seats}}. Ticket: {{link}}"),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Sms, Language.Tamil, null,
            "Payani முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது. {{from}} முதல் {{to}} வரை, {{date}} {{time}}. இருக்கைகள்: {{seats}}. டிக்கெட்: {{link}}"),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Sms, Language.Sinhala, null,
            "Payani වෙන්කිරීම {{reference}} තහවුරු කළා. {{from}} සිට {{to}} දක්වා, {{date}} {{time}}. ආසන: {{seats}}. ටිකට්පත: {{link}}"),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Push, Language.English, "Booking confirmed",
            "{{from}} to {{to}} on {{date}} at {{time}}. Seats {{seats}}. Show your QR ticket when boarding."),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Push, Language.Tamil, "முன்பதிவு உறுதிசெய்யப்பட்டது",
            "{{date}} அன்று {{time}} மணிக்கு {{from}} முதல் {{to}} வரை. இருக்கைகள் {{seats}}. ஏறும்போது QR டிக்கெட்டைக் காட்டவும்."),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Push, Language.Sinhala, "වෙන්කිරීම තහවුරුයි",
            "{{date}} {{time}} ට {{from}} සිට {{to}} දක්වා. ආසන {{seats}}. ගොඩවන විට QR ටිකට්පත පෙන්වන්න."),

        (TemplateKeys.BookingCancelled, NotificationChannel.Sms, Language.English, null,
            "Payani booking {{reference}} is cancelled. Refund: LKR {{refund}}. It reaches your card in 5-7 working days."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Sms, Language.Tamil, null,
            "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பிச் செலுத்தும் தொகை: LKR {{refund}}. 5-7 வேலை நாட்களில் உங்கள் அட்டைக்கு வரும்."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Sms, Language.Sinhala, null,
            "Payani වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම: LKR {{refund}}. වැඩ කරන දින 5-7 ක් ඇතුළත ඔබගේ කාඩ්පතට ලැබේ."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Push, Language.English, "Booking cancelled",
            "Booking {{reference}} is cancelled. Refund LKR {{refund}}."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Push, Language.Tamil, "முன்பதிவு ரத்துசெய்யப்பட்டது",
            "முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பித் தொகை LKR {{refund}}."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Push, Language.Sinhala, "වෙන්කිරීම අවලංගුයි",
            "වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම LKR {{refund}}."),

        (TemplateKeys.TripReminder, NotificationChannel.Push, Language.English, "Your trip is soon",
            "{{from}} to {{to}} leaves at {{time}}. Pickup: {{pickup}}. Please be there 15 minutes early."),
        (TemplateKeys.TripReminder, NotificationChannel.Push, Language.Tamil, "உங்கள் பயணம் விரைவில்",
            "{{from}} முதல் {{to}} வரை {{time}} மணிக்குப் புறப்படும். ஏறும் இடம்: {{pickup}}. 15 நிமிடங்கள் முன்னதாக வரவும்."),
        (TemplateKeys.TripReminder, NotificationChannel.Push, Language.Sinhala, "ඔබගේ ගමන ළඟයි",
            "{{from}} සිට {{to}} දක්වා {{time}} ට පිටත් වේ. ගොඩවන ස්ථානය: {{pickup}}. මිනිත්තු 15 කට කලින් පැමිණෙන්න."),
        (TemplateKeys.TripReminder, NotificationChannel.Sms, Language.English, null,
            "Reminder: Payani {{reference}}, {{from}} to {{to}} at {{time}}. Pickup: {{pickup}}."),
        (TemplateKeys.TripReminder, NotificationChannel.Sms, Language.Tamil, null,
            "நினைவூட்டல்: Payani {{reference}}, {{from}} முதல் {{to}} வரை {{time}} மணிக்கு. ஏறும் இடம்: {{pickup}}."),
        (TemplateKeys.TripReminder, NotificationChannel.Sms, Language.Sinhala, null,
            "මතක් කිරීම: Payani {{reference}}, {{from}} සිට {{to}} දක්වා {{time}} ට. ගොඩවන ස්ථානය: {{pickup}}."),
    ];

    public static void Apply(ModelBuilder modelBuilder)
    {
        var rows = Templates.Select((template, index) => new
        {
            Id = Guid.Parse($"60000000-0000-4000-8000-{index + 1:D12}"),
            template.Key,
            template.Channel,
            template.Language,
            template.Subject,
            template.Body,
            IsActive = true,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });

        modelBuilder.Entity<NotificationTemplate>().HasData(rows);
    }
}
