using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Holds;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;

namespace Payani.Booking.Api.Endpoints;

/// <summary>The customer booking flow: seat map, seat hold, booking, my bookings and cancellation.</summary>
public static class BookingEndpoints
{
    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/booking/trips/{tripId:guid}/seats", async (Guid tripId, Guid? fromStopId, Guid? toStopId, string? lang, HttpContext http, ICurrentUser user, SeatHoldService service, CancellationToken cancellationToken) =>
                (await service.SeatMapAsync(tripId, fromStopId, toStopId, RequestLanguage.Resolve(http, user, lang), cancellationToken)).ToHttpResult())
            .AllowAnonymous()
            .WithTags("Seats")
            .WithSummary("Live seat map: which seats are free, held by someone else or booked")
            .Produces<SeatMapResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/api/booking/payment-options", async (PaymentOptionsQuery query, CancellationToken cancellationToken) =>
                Results.Ok(await query.GetAsync(cancellationToken)))
            .AllowAnonymous()
            .WithTags("Bookings")
            .WithSummary("Payment methods the customer may pick now (card through PayHere, cash to the driver) and the cash limit")
            .Produces<PaymentOptionsResponse>();

        app.MapGet("/api/booking/trips/{tripId:guid}/travelling", async (Guid tripId, ICurrentUser user, BookingQueries queries, CancellationToken cancellationToken) =>
                await queries.IsTravellingAsync(user.UserId!.Value, tripId, cancellationToken) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization(PayaniPolicies.Authenticated)
            .WithTags("Bookings")
            .WithSummary("204 when I have a confirmed or completed booking on this trip (Tracking Service asks before showing the live map)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        var holds = app.MapGroup("/api/booking/holds").WithTags("Seats").RequireAuthorization(PayaniPolicies.Authenticated);
        holds.MapPost(string.Empty, async (CreateHoldRequest request, string? lang, HttpContext http, ICurrentUser user, SeatHoldService service, CancellationToken cancellationToken) =>
                (await service.HoldAsync(user.UserId!.Value, request, RequestLanguage.Resolve(http, user, lang), cancellationToken)).ToHttpResult())
            .WithSummary("Hold seats for 10 minutes while the customer adds passengers and pays. Give seat numbers, or a seat count to take the next free seats.")
            .Produces<HoldResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        holds.MapDelete("/{holdId:guid}", async (Guid holdId, ICurrentUser user, SeatHoldService service, CancellationToken cancellationToken) =>
                (await service.ReleaseAsync(user.UserId!.Value, holdId, cancellationToken)).ToHttpResult())
            .WithSummary("Let held seats go (the customer went back)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        var bookings = app.MapGroup("/api/booking/bookings").WithTags("Bookings").RequireAuthorization(PayaniPolicies.Authenticated);
        bookings.MapPost(string.Empty, async (CreateBookingRequest request, ICurrentUser user, BookingCommands commands, CancellationToken cancellationToken) =>
                (await commands.CreateAsync(user.UserId!.Value, user.LanguageCode, request, cancellationToken)).ToCreatedResult(booking => $"/api/booking/bookings/{booking.Id}"))
            .WithSummary("Book the held seats. Card bookings wait for payment (start it with POST /api/payment/checkout); cash bookings are confirmed at once.")
            .Produces<BookingResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        bookings.MapGet(string.Empty, async (MyBookingsScope? scope, int? page, int? pageSize, ICurrentUser user, BookingQueries queries, CancellationToken cancellationToken) =>
                Results.Ok(await queries.MineAsync(user.UserId!.Value, scope ?? MyBookingsScope.Upcoming, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .WithSummary("My bookings: upcoming (soonest first), past, or all")
            .Produces<PagedResult<BookingListItem>>();
        bookings.MapGet("/{bookingId:guid}", async (Guid bookingId, ICurrentUser user, BookingQueries queries, CancellationToken cancellationToken) =>
                (await queries.GetMineAsync(bookingId, user.UserId!.Value, cancellationToken)).ToHttpResult())
            .WithSummary("One booking with passengers and QR e-tickets")
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        bookings.MapGet("/{bookingId:guid}/cancellation-quote", async (Guid bookingId, ICurrentUser user, BookingCommands commands, CancellationToken cancellationToken) =>
                (await commands.QuoteCancellationAsync(bookingId, user.UserId!.Value, cancellationToken)).ToHttpResult())
            .WithSummary("How much would come back if the booking were cancelled now")
            .Produces<CancellationQuote>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        bookings.MapPost("/{bookingId:guid}/cancel", async (Guid bookingId, CancelBookingRequest request, ICurrentUser user, BookingCommands commands, CancellationToken cancellationToken) =>
                (await commands.CancelByCustomerAsync(bookingId, user.UserId!.Value, request, cancellationToken)).ToHttpResult())
            .WithSummary("Cancel my booking; the refund follows the cancellation policy shown when booking")
            .Produces<BookingResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        bookings.MapPost("/{bookingId:guid}/review", async (Guid bookingId, ReviewRequest request, ICurrentUser user, ReviewService reviews, CancellationToken cancellationToken) =>
                (await reviews.AddAsync(bookingId, user.UserId!.Value, request, cancellationToken)).ToHttpResult())
            .WithSummary("Rate the trip (1-5 stars and a comment), once, after travelling")
            .Produces<ReviewResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
