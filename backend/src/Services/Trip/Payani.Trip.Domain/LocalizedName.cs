namespace Payani.Trip.Domain;

/// <summary>A place name in English, Tamil and Sinhala (owned value).</summary>
public sealed record LocalizedName(string En, string Ta, string Si)
{
    public string For(string languageCode) => languageCode switch
    {
        "ta" => Ta,
        "si" => Si,
        _ => En,
    };
}
