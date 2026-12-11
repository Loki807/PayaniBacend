using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Payment.Application.Admin;
using Microsoft.AspNetCore.Mvc;
using Payani.Payment.Application.Payouts;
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

        var payouts = admin.MapGroup("/payouts").WithTags("Admin: payouts").RequireAuthorization(PayaniPolicies.Finance);
        payouts.MapGet(string.Empty, async (PayoutStatus? status, DateOnly? periodStart, Guid? ownerId, int? page, int? pageSize, PayoutService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(new PayoutFilter(status, periodStart, ownerId), new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .WithSummary("Weekly payouts, newest week first")
            .Produces<PagedResult<PayoutListItem>>();
        payouts.MapPost("/generate", async (GeneratePayoutsRequest request, PayoutService service, CancellationToken cancellationToken) =>
                (await service.GenerateAsync(request.WeekStart, cancellationToken)).ToHttpResult())
            .WithSummary("Make draft payouts for a finished week (Monday to Sunday; default last week). The job does this every Monday at 03:00.")
            .Produces<PayoutRunResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        payouts.MapGet("/report", async (DateOnly weekStart, PayoutService service, CancellationToken cancellationToken) =>
            {
                var report = await service.SettlementReportAsync(weekStart, cancellationToken);
                return report.IsSuccess ? Results.File(report.Value.Content, "text/csv", report.Value.FileName) : report.ToHttpResult();
            })
            .WithSummary("Weekly settlement report (CSV) with each owner's bank account, for the bank transfer")
            .Produces<FileContentResult>(StatusCodes.Status200OK, "text/csv")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        payouts.MapGet("/{payoutId:guid}", async (Guid payoutId, PayoutService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(payoutId, cancellationToken)).ToHttpResult())
            .WithSummary("A payout with its payee and ledger lines")
            .Produces<PayoutDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        payouts.MapPost("/{payoutId:guid}/approve", async (Guid payoutId, PayoutService service, CancellationToken cancellationToken) =>
                (await service.ApproveAsync(payoutId, cancellationToken)).ToHttpResult())
            .WithSummary("Approve a draft payout (the owner needs a bank account)")
            .Produces<PayoutDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        payouts.MapPost("/{payoutId:guid}/paid", async (Guid payoutId, MarkPayoutPaidRequest request, PayoutService service, CancellationToken cancellationToken) =>
                (await service.MarkPaidAsync(payoutId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Record the bank transfer of an approved payout; the owner gets an SMS")
            .Produces<PayoutDetail>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        payouts.MapPost("/{payoutId:guid}/failed", async (Guid payoutId, PayoutActionRequest request, PayoutService service, CancellationToken cancellationToken) =>
                (await service.MarkFailedAsync(payoutId, request, cancellationToken)).ToHttpResult())
            .WithSummary("The bank returned an approved payout; its lines go back into the next week")
            .Produces<PayoutDetail>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        payouts.MapPost("/{payoutId:guid}/cancel", async (Guid payoutId, PayoutActionRequest request, PayoutService service, CancellationToken cancellationToken) =>
                (await service.CancelAsync(payoutId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Cancel a draft or approved payout; its lines go back into the next week")
            .Produces<PayoutDetail>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
