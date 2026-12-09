using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Refunds;
using Payani.Payment.Domain;
using Payani.ServiceDefaults.Http;

namespace Payani.Payment.Api.Endpoints;

/// <summary>Finance desk in the admin panel.</summary>
public static class PaymentAdminEndpoints
{
    public static IEndpointRouteBuilder MapPaymentAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/payment/admin");

        var settings = admin.MapGroup("/settings").WithTags("Admin: payment settings");
        settings.MapGet(string.Empty, async (PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SettingsAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<PaymentSettingsResponse>();
        settings.MapPut(string.Empty, async (UpdatePaymentSettingsRequest request, PaymentAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdateSettingsAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Turn cash-to-driver and PayHere on or off, and set the cash limit per booking")
            .Produces<PaymentSettingsResponse>()
            .ProducesValidationProblem();

        var commission = admin.MapGroup("/commission-rates").WithTags("Admin: commission");
        commission.MapGet(string.Empty, async (PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.CommissionRatesAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<IReadOnlyList<CommissionRateResponse>>();
        commission.MapPost(string.Empty, async (CreateCommissionRateRequest request, PaymentAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateCommissionRateAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Add a commission rate: platform-wide, per trip type, per operator, or per operator and trip type")
            .Produces<CommissionRateResponse>()
            .ProducesValidationProblem();
        commission.MapPost("/{rateId:guid}/end", async (Guid rateId, EndCommissionRateRequest request, PaymentAdminService service, CancellationToken cancellationToken) =>
                (await service.EndCommissionRateAsync(rateId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Stop a rate after the given day")
            .Produces<CommissionRateResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var payments = admin.MapGroup(string.Empty).WithTags("Admin: payments");
        payments.MapGet("/summary", async (PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SummaryAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("Today's money at a glance (Sri Lanka day)")
            .Produces<PaymentAdminSummary>();
        payments.MapGet("/payments", async (string? search, PaymentStatus? status, DateOnly? from, DateOnly? to, int? page, int? pageSize, PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.PaymentsAsync(search, status, from, to, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("Payments, newest first; search by booking reference, order id or PayHere payment id")
            .Produces<PagedResult<PaymentListItem>>();
        payments.MapGet("/payments/{paymentId:guid}", async (Guid paymentId, PaymentAdminService service, CancellationToken cancellationToken) =>
                (await service.PaymentAsync(paymentId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithSummary("A payment with its refunds and the PayHere notifications received")
            .Produces<PaymentDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        payments.MapGet("/refunds", async (RefundStatus? status, int? page, int? pageSize, PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.RefundsAsync(status, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<PagedResult<RefundListItem>>();
        payments.MapPost("/refunds/{refundId:guid}/retry", async (Guid refundId, RefundProcessor processor, CancellationToken cancellationToken) =>
                (await processor.RetryAsync(refundId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Send a failed refund to PayHere again")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var ledger = admin.MapGroup("/owners/{ownerId:guid}").WithTags("Admin: operator ledger");
        ledger.MapGet("/balance", async (Guid ownerId, PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.BalanceAsync(ownerId, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<OwnerBalanceResponse>();
        ledger.MapGet("/ledger", async (Guid ownerId, int? page, int? pageSize, PaymentAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.LedgerAsync(ownerId, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<PagedResult<LedgerEntryResponse>>();

        return app;
    }
}
