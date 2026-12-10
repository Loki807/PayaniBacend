using Payani.Booking.Domain;
using Payani.BuildingBlocks.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Bookings;

internal static class BookingMapper
{
    public static BookingResponse ToResponse(BookingEntity booking, IReadOnlyCollection<Ticket> tickets, Review? review, DateTime now)
    {
        var byPassenger = tickets.ToDictionary(ticket => ticket.PassengerId);
        return new BookingResponse(
            booking.Id,
            booking.Reference,
            booking.TripId,
            booking.TripType,
            booking.Status,
            booking.PaymentMethod,
            booking.PaymentState,
            booking.RouteName,
            booking.OperatorName,
            booking.FromStopName,
            booking.ToStopName,
            booking.PickupPointName,
            booking.DropPointName,
            booking.DepartureUtc,
            SriLankaTime.ToLocalOffset(booking.DepartureUtc),
            booking.ArrivalUtc,
            booking.SeatSubtotal,
            booking.BookingFee,
            booking.DiscountAmount,
            booking.TotalAmount,
            booking.Currency,
            booking.PromoCode,
            booking.HoldExpiresAt,
            booking.ContactName,
            booking.ContactPhone,
            booking.ContactEmail,
            booking.IsForSomeoneElse,
            booking.CreatedAt,
            booking.ConfirmedAt,
            booking.CancelledAt,
            booking.CancellationReason,
            booking.RefundAmount,
            BookingEntity.ParseTerms(booking.RefundTerms).Select(rule => new RefundRuleResponse(rule.MinHours, rule.Percent)).ToList(),
            booking.Passengers
                .OrderBy(passenger => passenger.SeatNumber)
                .Select(passenger => new PassengerResponse(
                    passenger.Id,
                    passenger.FullName,
                    passenger.PhoneNumber,
                    passenger.Gender,
                    passenger.SeatNumber,
                    passenger.Status,
                    byPassenger.TryGetValue(passenger.Id, out var ticket) ? new TicketResponse(ticket.Code, ticket.QrPayload, ticket.IsVoid, ticket.ScannedAt) : null))
                .ToList(),
            review is null ? null : ReviewService.ToResponse(review),
            ReviewService.CanReview(booking, review is not null, now));
    }

    public static BookingListItem ToListItem(BookingEntity booking) =>
        new(
            booking.Id,
            booking.Reference,
            booking.Status,
            booking.PaymentState,
            booking.TripType,
            booking.FromStopName,
            booking.ToStopName,
            booking.DepartureUtc,
            SriLankaTime.ToLocalOffset(booking.DepartureUtc),
            booking.Passengers.Count,
            booking.TotalAmount,
            booking.Currency,
            booking.CreatedAt);
}
