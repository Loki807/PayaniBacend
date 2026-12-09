using Payani.Trip.Domain;

namespace Payani.Trip.Application.Common;

/// <summary>Picks the stop name in the caller's language (en, ta or si; English otherwise).</summary>
public static class Localization
{
    public static string Pick(string languageCode, string en, string ta, string si) => languageCode switch
    {
        "ta" => string.IsNullOrWhiteSpace(ta) ? en : ta,
        "si" => string.IsNullOrWhiteSpace(si) ? en : si,
        _ => en,
    };

    public static string NameFor(this Stop stop, string languageCode) => Pick(languageCode, stop.NameEn, stop.NameTa, stop.NameSi);

    public static string NameFor(this PickupPoint point, string languageCode) => Pick(languageCode, point.NameEn, point.NameTa, point.NameSi);
}
