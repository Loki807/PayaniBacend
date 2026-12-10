using Payani.Booking.Application.Admin;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;

namespace Payani.Booking.Api.Endpoints;

/// <summary>Admin panel: bookings, cancellations with refunds, cash collection and the payment settings copy.</summary>
public static class BookingAdminEndpoints
{
    public static IEndpointRouteBuilder MapBookingAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/booking/admin").WithTags("Admin: bookings");

        admin.MapGet("/summary", async (BookingAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SummaryAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("Today's bookings at a glance (Sri Lanka day)")
            .Produces<BookingAdminSummary>();

        admin.MapGet("/bookings", async (string? search, BookingStatus? status, PaymentState? paymentState, PaymentMethod? paymentMethod, TripType? tripType, Guid? tripId, DateOnly? departureFrom, DateOnly? departureTo, int? page, int? pageSize, BookingAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(new AdminBookingFilter(search, status, paymentState, paymentMethod, tripType, tripId, departureFrom, departureTo), new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("Search bookings by reference, phone, name or email, with filters; newest first")
            .Produces<PagedResult<AdminBookingListItem>>();

        admin.MapGet("/bookings/{bookingId:guid}", async (Guid bookingId, BookingAdminService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(bookingId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        admin.MapPost("/bookings/{bookingId:guid}/cancel", async (Guid bookingId, AdminCancelRequest request, ICurrentUser user, BookingAdminService service, CancellationToken cancellationToken) =>
                (await service.CancelAsync(bookingId, user.UserId!.Value, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Cancel a booking for the customer: policy refund, or a full refund including the booking fee")
            .Produces<BookingResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapPost("/bookings/{bookingId:guid}/cash-collected", async (Guid bookingId, BookingAdminService service, CancellationToken cancellationToken) =>
                (await service.MarkCashCollectedAsync(bookingId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Record that the cash for a cash-to-driver booking was received")
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapGet("/settings", async (BookingAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SettingsAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("The payment methods Booking Service currently allows (change them in Payment Service)")
            .Produces<BookingSettingsResponse>();

        var promos = app.MapGroup("/api/booking/admin/promo-codes").WithTags("Admin: promo codes");
        promos.MapGet(string.Empty, async (string? search, bool? isActive, int? page, int? pageSize, PromoAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(new PromoCodeFilter(search, isActive), new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("Promo codes with how often they were used and the discount given")
            .Produces<PagedResult<PromoCodeResponse>>();
        promos.MapGet("/{promoId:guid}/redemptions", async (Guid promoId, PromoAdminService service, CancellationToken cancellationToken) =>
                (await service.RedemptionsAsync(promoId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("The latest 200 bookings that used the code")
            .Produces<IReadOnlyList<PromoRedemptionResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        promos.MapPost(string.Empty, async (CreatePromoCodeRequest request, PromoAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Create a promo code: percent or fixed amount, dates, limits, and optionally one trip type or route")
            .Produces<PromoCodeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        promos.MapPut("/{promoId:guid}", async (Guid promoId, UpdatePromoCodeRequest request, PromoAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdateAsync(promoId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Change the description, end date, cap and limits")
            .Produces<PromoCodeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        promos.MapPost("/{promoId:guid}/activate", async (Guid promoId, PromoAdminService service, CancellationToken cancellationToken) =>
                (await service.SetActiveAsync(promoId, true, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<PromoCodeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        promos.MapPost("/{promoId:guid}/deactivate", async (Guid promoId, PromoAdminService service, CancellationToken cancellationToken) =>
                (await service.SetActiveAsync(promoId, false, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<PromoCodeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
