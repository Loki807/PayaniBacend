namespace Payani.Booking.Domain;

/// <summary>
/// Booking Service's copy of the payment settings owned by Payment Service (kept up to date by the
/// PaymentSettingsChanged event): which payment methods a customer may pick, and the cash limit.
/// </summary>
public sealed class BookingSettings
{
    public const int SingletonId = 1;

    private BookingSettings()
    {
    }

    public BookingSettings(bool cashEnabled, bool payHereEnabled, decimal cashLimitPerBooking, DateTime updatedAtUtc)
    {
        Id = SingletonId;
        Update(cashEnabled, payHereEnabled, cashLimitPerBooking, updatedAtUtc);
    }

    public int Id { get; private set; }

    public bool CashEnabled { get; private set; }

    public bool PayHereEnabled { get; private set; }

    public decimal CashLimitPerBooking { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>Applies a newer copy; an older event (delivered late) is ignored.</summary>
    public bool Update(bool cashEnabled, bool payHereEnabled, decimal cashLimitPerBooking, DateTime updatedAtUtc)
    {
        if (updatedAtUtc < UpdatedAt)
        {
            return false;
        }

        CashEnabled = cashEnabled;
        PayHereEnabled = payHereEnabled;
        CashLimitPerBooking = cashLimitPerBooking;
        UpdatedAt = updatedAtUtc;
        return true;
    }
}
