using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Checkout;
using Payani.Payment.Application.Notifications;
using Payani.Payment.Application.Owners;
using Payani.Payment.Application.Payouts;
using Payani.ServiceDefaults.Http;

namespace Payani.Payment.Api.Endpoints;

/// <summary>Customer checkout, the PayHere notify webhook and the operator's earnings.</summary>
public static class PaymentEndpoints
{
    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/payment/checkout", async (StartCheckoutRequest request, ICurrentUser user, CheckoutService service, CancellationToken cancellationToken) =>
                (await service.StartAsync(user.UserId!.Value, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Authenticated)
            .WithTags("Checkout")
            .WithSummary("Start paying a booking with PayHere: post the returned fields as a form to actionUrl")
            .Produces<CheckoutResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // PayHere calls this server to server (form post). It always gets 200 so it stops retrying a message we
        // have stored or deliberately ignored; problems are in the logs and the admin payment detail.
        app.MapPost("/api/payment/webhooks/payhere", async (HttpRequest request, PayHereNotificationService service, CancellationToken cancellationToken) =>
            {
                if (!request.HasFormContentType)
                {
                    return Results.BadRequest();
                }

                var form = await request.ReadFormAsync(cancellationToken);
                var fields = form.ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
                var outcome = await service.HandleAsync(fields, cancellationToken);
                return outcome == NotificationOutcome.InvalidSignature ? Results.BadRequest() : Results.Ok();
            })
            .AllowAnonymous()
            .DisableAntiforgery()
            .WithTags("Webhooks")
            .WithSummary("PayHere notify_url (application/x-www-form-urlencoded, signed with md5sig)")
            .Accepts<IFormCollection>("application/x-www-form-urlencoded")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        var owner = app.MapGroup("/api/payment/owner").WithTags("Owner: earnings").RequireAuthorization(PayaniPolicies.Owner);
        owner.MapGet("/balance", async (OwnerEarningsService service, CancellationToken cancellationToken) =>
                (await service.BalanceAsync(cancellationToken)).ToHttpResult())
            .WithSummary("What Payani owes me (positive) or I owe Payani (negative), by type")
            .Produces<OwnerBalanceResponse>();
        owner.MapGet("/ledger", async (int? page, int? pageSize, OwnerEarningsService service, CancellationToken cancellationToken) =>
                (await service.LedgerAsync(new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)).ToHttpResult())
            .WithSummary("My ledger lines, newest first: fares, commission, refunds and cash collected")
            .Produces<PagedResult<LedgerEntryResponse>>();
        owner.MapGet("/earnings", async (DateOnly from, DateOnly to, PayoutService service, CancellationToken cancellationToken) =>
                (await service.EarningsAsync(from, to, cancellationToken)).ToHttpResult())
            .WithSummary("My earnings between two dates (Sri Lanka time, inclusive) and what is not paid out yet")
            .Produces<EarningsSummary>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        owner.MapGet("/payouts", async (int? page, int? pageSize, PayoutService service, CancellationToken cancellationToken) =>
                (await service.MineAsync(new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)).ToHttpResult())
            .WithSummary("My weekly payouts, newest first")
            .Produces<PagedResult<PayoutListItem>>();
        owner.MapGet("/payouts/{payoutId:guid}", async (Guid payoutId, PayoutService service, CancellationToken cancellationToken) =>
                (await service.MineAsync(payoutId, cancellationToken)).ToHttpResult())
            .WithSummary("One of my payouts with its lines")
            .Produces<PayoutDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
