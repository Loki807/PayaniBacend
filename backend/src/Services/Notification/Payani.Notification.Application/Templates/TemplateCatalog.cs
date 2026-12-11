using Payani.Notification.Domain;

namespace Payani.Notification.Application.Templates;

/// <summary>
/// The placeholders each template key is filled with. Admins may only use these when they edit a text, so a typo
/// cannot silently send an empty value to customers.
/// </summary>
public static class TemplateCatalog
{
    private static readonly Dictionary<string, string[]> Placeholders = new(StringComparer.Ordinal)
    {
        [TemplateKeys.OtpLogin] = ["code", "minutes"],
        [TemplateKeys.BookingConfirmed] = ["reference", "name", "from", "to", "date", "time", "seats", "link", "amount"],
        [TemplateKeys.BookingCancelled] = ["reference", "from", "to", "date", "time", "refund"],
        [TemplateKeys.TripReminder] = ["reference", "name", "from", "to", "date", "time", "pickup", "seats"],
        [TemplateKeys.TripStarted] = ["reference", "from", "to"],
        [TemplateKeys.HireQuote] = ["operator", "price"],
        [TemplateKeys.PayoutPaid] = ["amount", "from", "to", "reference"],
    };

    public static IReadOnlyList<string> PlaceholdersFor(string key) =>
        Placeholders.TryGetValue(key, out var names) ? names : [];

    /// <summary>Placeholders used in <paramref name="text"/> that <paramref name="key"/> does not provide.</summary>
    public static IReadOnlyList<string> UnknownPlaceholders(string key, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var allowed = PlaceholdersFor(key);
        return NotificationTemplate.PlaceholdersIn(text).Where(name => !allowed.Contains(name, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
    }
}
