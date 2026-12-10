using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Hire;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;

namespace Payani.Booking.Api.Endpoints;

/// <summary>Private van hire and airport transfers: requests, quotes, acceptance and the driver's jobs.</summary>
public static class HireEndpoints
{
    public static IEndpointRouteBuilder MapHireEndpoints(this IEndpointRouteBuilder app)
    {
        var customer = app.MapGroup("/api/booking/hire-requests").WithTags("Hire").RequireAuthorization(PayaniPolicies.Authenticated);
        customer.MapPost(string.Empty, async (CreateHireRequest request, ICurrentUser user, HireService service, CancellationToken cancellationToken) =>
                (await service.CreateAsync(user.UserId!.Value, user.LanguageCode, request, cancellationToken)).ToCreatedResult(hire => $"/api/booking/hire-requests/{hire.Id}"))
            .WithSummary("Ask for a private van or an airport transfer (at least 2 hours ahead). With a TransferRateId the fixed airport price is offered at once.")
            .Produces<HireRequestResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        customer.MapGet(string.Empty, async (int? page, int? pageSize, ICurrentUser user, HireService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.MineAsync(user.UserId!.Value, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .WithSummary("My hire requests, newest first, with their quotes")
            .Produces<PagedResult<HireRequestResponse>>();
        customer.MapGet("/{requestId:guid}", async (Guid requestId, ICurrentUser user, HireService service, CancellationToken cancellationToken) =>
                (await service.GetMineAsync(user.UserId!.Value, requestId, cancellationToken)).ToHttpResult())
            .Produces<HireRequestResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        customer.MapPost("/{requestId:guid}/cancel", async (Guid requestId, ICurrentUser user, HireService service, CancellationToken cancellationToken) =>
                (await service.CancelAsync(user.UserId!.Value, requestId, cancellationToken)).ToHttpResult())
            .WithSummary("Withdraw a request that has not been accepted yet")
            .Produces<HireRequestResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        customer.MapPost("/{requestId:guid}/quotes/{quoteId:guid}/accept", async (Guid requestId, Guid quoteId, AcceptQuoteRequest request, ICurrentUser user, HireService service, CancellationToken cancellationToken) =>
                (await service.AcceptAsync(user.UserId!.Value, user.LanguageCode, requestId, quoteId, request, cancellationToken)).ToCreatedResult(booking => $"/api/booking/bookings/{booking.Id}"))
            .WithSummary("Accept a quote: creates the booking. Card bookings are paid with POST /api/payment/checkout within 30 minutes; cash bookings are confirmed at once.")
            .Produces<BookingResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var owner = app.MapGroup("/api/booking/fleet").WithTags("Driver app: hire").RequireAuthorization(PayaniPolicies.Owner);
        owner.MapGet("/hire-requests", async (HireService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.OpenRequestsAsync(cancellationToken)))
            .WithSummary("Requests still taking quotes, soonest pickup first")
            .Produces<IReadOnlyList<OpenHireRequest>>();
        owner.MapPost("/hire-requests/{requestId:guid}/quotes", async (Guid requestId, SendQuoteRequest request, HireService service, CancellationToken cancellationToken) =>
                (await service.SendQuoteAsync(requestId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Send a price for one of my approved vehicles")
            .Produces<HireQuoteResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        owner.MapPost("/quotes/{quoteId:guid}/withdraw", async (Guid quoteId, HireService service, CancellationToken cancellationToken) =>
                (await service.WithdrawQuoteAsync(quoteId, cancellationToken)).ToHttpResult())
            .Produces<HireQuoteResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var jobs = app.MapGroup("/api/booking/fleet/hire-jobs").WithTags("Driver app: hire").RequireAuthorization(PayaniPolicies.Fleet);
        jobs.MapGet(string.Empty, async (HireService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.JobsAsync(cancellationToken)))
            .WithSummary("Accepted hires from 12 hours ago onwards, with the customer's contact details")
            .Produces<IReadOnlyList<HireJob>>();
        jobs.MapPost("/{bookingId:guid}/start", async (Guid bookingId, HireService service, CancellationToken cancellationToken) =>
                (await service.StartJobAsync(bookingId, cancellationToken)).ToHttpResult())
            .WithSummary("Start the hire (from 2 hours before pickup): live tracking begins")
            .Produces<HireJob>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        jobs.MapPost("/{bookingId:guid}/complete", async (Guid bookingId, HireService service, CancellationToken cancellationToken) =>
                (await service.CompleteJobAsync(bookingId, cancellationToken)).ToHttpResult())
            .WithSummary("End the hire")
            .Produces<HireJob>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
