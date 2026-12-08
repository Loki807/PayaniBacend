namespace Payani.BuildingBlocks.Contracts.Common;

/// <summary>The kinds of trip a customer can search for and book.</summary>
public enum TripType
{
    Bus = 1,
    SharedVan = 2,
    PrivateHire = 3,
    AirportTransfer = 4,
}

public enum VehicleType
{
    Bus = 1,
    Van = 2,
    Car = 3,
}

public enum PaymentMethod
{
    PayHere = 1,
    CashToDriver = 2,
}

/// <summary>Supported UI and notification languages.</summary>
public enum Language
{
    English = 1,
    Tamil = 2,
    Sinhala = 3,
}

public static class LanguageCodes
{
    public const string English = "en";
    public const string Tamil = "ta";
    public const string Sinhala = "si";

    public static string ToCode(this Language language) => language switch
    {
        Language.Tamil => Tamil,
        Language.Sinhala => Sinhala,
        _ => English,
    };

    public static Language FromCode(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        Tamil => Language.Tamil,
        Sinhala => Language.Sinhala,
        _ => Language.English,
    };
}
