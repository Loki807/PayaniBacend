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
            "Payani booking {{reference}} is cancelled. Refund: LKR {{refund}}. Card refunds take 5-7 working days."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Sms, Language.Tamil, null,
            "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது. திருப்பித் தொகை: LKR {{refund}}. அட்டைப் பணம் 5-7 வேலை நாட்களில் வரும்."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Sms, Language.Sinhala, null,
            "Payani වෙන්කිරීම {{reference}} අවලංගු කළා. ආපසු ගෙවීම: LKR {{refund}}. කාඩ්පත් ගෙවීම් වැඩ කරන දින 5-7 කින් ලැබේ."),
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

        // Added in Phase 7. New rows go at the end so the seeded ids of earlier rows never change.
        (TemplateKeys.TripStarted, NotificationChannel.Push, Language.English, "Your trip has started",
            "{{from}} to {{to}} is on the way. Tap to follow the vehicle live."),
        (TemplateKeys.TripStarted, NotificationChannel.Push, Language.Tamil, "உங்கள் பயணம் தொடங்கியது",
            "{{from}} முதல் {{to}} வரையான பயணம் புறப்பட்டுவிட்டது. வாகனத்தை நேரலையில் பார்க்கத் தட்டவும்."),
        (TemplateKeys.TripStarted, NotificationChannel.Push, Language.Sinhala, "ඔබගේ ගමන ආරම්භ විය",
            "{{from}} සිට {{to}} දක්වා ගමන ආරම්භ විය. වාහනය සජීවීව බැලීමට තට්ටු කරන්න."),

        (TemplateKeys.HireQuote, NotificationChannel.Push, Language.English, "New quote",
            "{{operator}} offers LKR {{price}} for your trip. Tap to compare quotes and accept one."),
        (TemplateKeys.HireQuote, NotificationChannel.Push, Language.Tamil, "புதிய விலைக்குறிப்பு",
            "{{operator}} உங்கள் பயணத்திற்கு LKR {{price}} வழங்குகிறது. விலைகளை ஒப்பிட்டு ஒன்றை ஏற்கத் தட்டவும்."),
        (TemplateKeys.HireQuote, NotificationChannel.Push, Language.Sinhala, "නව මිල ගණන්",
            "{{operator}} ඔබගේ ගමනට LKR {{price}} ක් ඉදිරිපත් කරයි. මිල සසඳා එකක් පිළිගැනීමට තට්ටු කරන්න."),

        (TemplateKeys.BookingConfirmed, NotificationChannel.Email, Language.English, "Your Payani booking {{reference}} is confirmed",
            "Hello {{name}},\n\nYour booking {{reference}} is confirmed.\n\nTrip: {{from}} to {{to}}\nDate: {{date}} at {{time}}\nSeats: {{seats}}\nTotal: LKR {{amount}}\n\nYour QR tickets: {{link}}\nShow the QR code to the driver when you board, and be at the pickup point 15 minutes early.\n\nThank you for travelling with Payani."),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Email, Language.Tamil, "உங்கள் Payani முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது",
            "வணக்கம் {{name}},\n\nஉங்கள் முன்பதிவு {{reference}} உறுதிசெய்யப்பட்டது.\n\nபயணம்: {{from}} முதல் {{to}} வரை\nதிகதி: {{date}}, நேரம் {{time}}\nஇருக்கைகள்: {{seats}}\nமொத்தம்: LKR {{amount}}\n\nஉங்கள் QR டிக்கெட்டுகள்: {{link}}\nஏறும்போது சாரதியிடம் QR குறியீட்டைக் காட்டவும். ஏறும் இடத்திற்கு 15 நிமிடங்கள் முன்னதாக வரவும்.\n\nPayani உடன் பயணிப்பதற்கு நன்றி."),
        (TemplateKeys.BookingConfirmed, NotificationChannel.Email, Language.Sinhala, "ඔබගේ Payani වෙන්කිරීම {{reference}} තහවුරුයි",
            "ආයුබෝවන් {{name}},\n\nඔබගේ වෙන්කිරීම {{reference}} තහවුරු කළා.\n\nගමන: {{from}} සිට {{to}} දක්වා\nදිනය: {{date}}, වේලාව {{time}}\nආසන: {{seats}}\nමුළු මුදල: LKR {{amount}}\n\nඔබගේ QR ටිකට්පත්: {{link}}\nගොඩවන විට රියදුරුට QR කේතය පෙන්වන්න. ගොඩවන ස්ථානයට මිනිත්තු 15 කට කලින් පැමිණෙන්න.\n\nPayani සමඟ ගමන් කිරීම ගැන ස්තූතියි."),

        (TemplateKeys.BookingCancelled, NotificationChannel.Email, Language.English, "Payani booking {{reference}} is cancelled",
            "Your booking {{reference}} ({{from}} to {{to}}, {{date}} at {{time}}) is cancelled.\n\nRefund: LKR {{refund}}. Card refunds reach your account in 5-7 working days.\n\nIf you did not ask for this, please contact Payani support."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Email, Language.Tamil, "Payani முன்பதிவு {{reference}} ரத்துசெய்யப்பட்டது",
            "உங்கள் முன்பதிவு {{reference}} ({{from}} முதல் {{to}} வரை, {{date}} {{time}}) ரத்துசெய்யப்பட்டது.\n\nதிருப்பிச் செலுத்தும் தொகை: LKR {{refund}}. அட்டை மூலம் செலுத்திய பணம் 5-7 வேலை நாட்களில் உங்கள் கணக்கிற்கு வரும்.\n\nஇதை நீங்கள் கேட்கவில்லை என்றால் Payani உதவி சேவையைத் தொடர்புகொள்ளவும்."),
        (TemplateKeys.BookingCancelled, NotificationChannel.Email, Language.Sinhala, "Payani වෙන්කිරීම {{reference}} අවලංගුයි",
            "ඔබගේ වෙන්කිරීම {{reference}} ({{from}} සිට {{to}} දක්වා, {{date}} {{time}}) අවලංගු කළා.\n\nආපසු ගෙවීම: LKR {{refund}}. කාඩ්පත් ගෙවීම් වැඩ කරන දින 5-7 ක් ඇතුළත ඔබගේ ගිණුමට ලැබේ.\n\nඔබ මෙය ඉල්ලුවේ නැත්නම් Payani සහාය සේවාව අමතන්න."),

        // Added in Phase 8; kept last so the seeded ids above do not change.
        (TemplateKeys.PayoutPaid, NotificationChannel.Sms, Language.English, null,
            "Payani paid LKR {{amount}} to your bank for {{from}} to {{to}}. Bank reference: {{reference}}."),
        (TemplateKeys.PayoutPaid, NotificationChannel.Sms, Language.Tamil, null,
            "{{from}} முதல் {{to}} வரையான காலத்துக்கு LKR {{amount}} உங்கள் வங்கிக் கணக்கில் Payani செலுத்தியது. வங்கி குறிப்பு: {{reference}}."),
        (TemplateKeys.PayoutPaid, NotificationChannel.Sms, Language.Sinhala, null,
            "{{from}} සිට {{to}} දක්වා කාලය සඳහා LKR {{amount}} Payani ඔබගේ බැංකු ගිණුමට ගෙවීය. බැංකු යොමුව: {{reference}}."),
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
