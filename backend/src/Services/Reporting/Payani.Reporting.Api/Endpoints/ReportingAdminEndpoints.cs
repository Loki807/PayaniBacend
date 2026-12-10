using Microsoft.AspNetCore.Mvc;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Reporting.Application.Reports;
using Payani.ServiceDefaults.Http;

namespace Payani.Reporting.Api.Endpoints;

/// <summary>Admin dashboard: sales, Payani's revenue, top routes and operators, cancellations; CSV export.</summary>
public static class ReportingAdminEndpoints
{
    public static IEndpointRouteBuilder MapReportingAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/reporting/admin").WithTags("Admin: reports").RequireAuthorization(PayaniPolicies.Admin);

        admin.MapGet("/dashboard", async (DateOnly? from, DateOnly? to, ReportQueries queries, CancellationToken cancellationToken) =>
                (await queries.DashboardAsync(from, to, cancellationToken)).ToHttpResult())
            .WithSummary("Totals, the same-length period before, a day-by-day series, trip types, top routes and top operators. Default: the last 30 days (Sri Lanka booking date).")
            .Produces<DashboardResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapGet("/bookings.csv", async (DateOnly? from, DateOnly? to, ReportQueries queries, CancellationToken cancellationToken) =>
            {
                var file = await queries.BookingsCsvAsync(from, to, cancellationToken);
                return file.IsSuccess ? Results.File(file.Value.Content, "text/csv", file.Value.FileName) : file.ToHttpResult();
            })
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Every booking of the period with its money, as CSV")
            .Produces<FileContentResult>(StatusCodes.Status200OK, "text/csv")
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapPost("/rebuild", async (RebuildRequest request, DailySalesBuilder builder, CancellationToken cancellationToken) =>
            {
                var days = request.To.DayNumber - request.From.DayNumber + 1;
                if (days is < 1 or > ReportQueries.MaxDays)
                {
                    return ((BuildingBlocks.Application.Results.Result<RebuildResponse>)ReportQueries.RangeError).ToHttpResult();
                }

                return Results.Ok(new RebuildResponse(await builder.RebuildAsync(request.From, request.To, cancellationToken)));
            })
            .RequireAuthorization(PayaniPolicies.SuperAdmin)
            .WithSummary("Recalculate the daily totals of a period from the booking facts")
            .Produces<RebuildResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
