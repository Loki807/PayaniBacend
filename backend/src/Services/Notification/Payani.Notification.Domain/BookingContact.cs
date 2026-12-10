using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Notification.Domain;

/// <summary>
/// Who to tell about a confirmed booking, copied from <c>BookingConfirmed</c>: later events (cancellation, trip
/// started, the reminder) carry only ids, and Notification Service never reads Booking Service's database.
/// </summary>
public sealed class BookingContact : Entity
{
    private BookingContact()
    {
    }

    public BookingContact(
        Guid bookingId,
        string reference,
        Guid tripId,
        Guid payerUserId,
        string contactName,
        string contactPhone,
        string? contactEmail,
        Language language,
        string fromName,
        string toName,
        string seats,
        DateTime departureUtc,
        DateTime confirmedAtUtc)
        : base(bookingId)
    {
        ConfirmedAt = confirmedAtUtc;
        Reference = reference;
        TripId = tripId;
        PayerUserId = payerUserId;
        ContactName = contactName;
        ContactPhone = contactPhone;
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
        Language = language;
        FromName = fromName;
        ToName = toName;
        Seats = seats;
        DepartureUtc = departureUtc;
    }

    public string Reference { get; private set; } = string.Empty;

    public Guid TripId { get; private set; }

    public Guid PayerUserId { get; private set; }

    public string ContactName { get; private set; } = string.Empty;

    public string ContactPhone { get; private set; } = string.Empty;

    public string? ContactEmail { get; private set; }

    public Language Language { get; private set; }

    public string FromName { get; private set; } = string.Empty;

    public string ToName { get; private set; } = string.Empty;

    /// <summary>Seat numbers joined for messages ("12, 13"), or the passenger count for shared vans and hires.</summary>
    public string Seats { get; private set; } = string.Empty;

    public DateTime DepartureUtc { get; private set; }

    public DateTime ConfirmedAt { get; private set; }

    /// <summary>The scheduled route travelled, for "customers of a route" campaigns; null for hires.</summary>
    public Guid? RouteId { get; private set; }

    public bool IsCancelled { get; private set; }

    public DateTime? RemindedAt { get; private set; }

    public void Cancel() => IsCancelled = true;

    public void OnRoute(Guid? routeId) => RouteId = routeId;

    public void MarkReminded(DateTime utcNow) => RemindedAt = utcNow;

    /// <summary>
    /// A reminder is due once the departure is less than <paramref name="lead"/> away, unless the booking was made
    /// inside that window (the customer has just seen the confirmation) or the trip has already left.
    /// </summary>
    public bool NeedsReminder(DateTime utcNow, TimeSpan lead) =>
        !IsCancelled && RemindedAt is null && DepartureUtc > utcNow && DepartureUtc - lead <= utcNow && ConfirmedAt < DepartureUtc - lead;
}
