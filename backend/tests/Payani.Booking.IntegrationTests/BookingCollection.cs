namespace Payani.Booking.IntegrationTests;

/// <summary>
/// Booking test classes share one database whose payment settings some tests switch: they run one at a time.
/// </summary>
[CollectionDefinition(Name)]
public sealed class BookingCollection
{
    public const string Name = "booking-api";
}
