using Payani.BuildingBlocks.Contracts.Security;
using Payani.Identity.Application.Profile;
using Payani.ServiceDefaults.Http;

namespace Payani.Identity.Api.Endpoints;

public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var me = app.MapGroup("/api/identity/me").WithTags("Profile").RequireAuthorization(PayaniPolicies.Authenticated);

        me.MapGet("/", async (ProfileService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(cancellationToken)).ToHttpResult())
            .WithSummary("My profile")
            .Produces<ProfileResponse>();

        me.MapPut("/", async (UpdateProfileRequest request, ProfileService service, CancellationToken cancellationToken) =>
                (await service.UpdateAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Update my name, email and language")
            .Produces<ProfileResponse>()
            .ProducesValidationProblem();

        var passengers = me.MapGroup("/passengers").WithTags("Saved passengers");

        passengers.MapGet("/", async (ProfileService service, CancellationToken cancellationToken) =>
                (await service.ListPassengersAsync(cancellationToken)).ToHttpResult())
            .Produces<IReadOnlyList<SavedPassengerResponse>>();

        passengers.MapPost("/", async (SavedPassengerRequest request, ProfileService service, CancellationToken cancellationToken) =>
                (await service.AddPassengerAsync(request, cancellationToken))
                    .ToCreatedResult(passenger => $"/api/identity/me/passengers/{passenger.Id}"))
            .Produces<SavedPassengerResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        passengers.MapPut("/{passengerId:guid}", async (Guid passengerId, SavedPassengerRequest request, ProfileService service, CancellationToken cancellationToken) =>
                (await service.UpdatePassengerAsync(passengerId, request, cancellationToken)).ToHttpResult())
            .Produces<SavedPassengerResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        passengers.MapDelete("/{passengerId:guid}", async (Guid passengerId, ProfileService service, CancellationToken cancellationToken) =>
                (await service.RemovePassengerAsync(passengerId, cancellationToken)).ToHttpResult())
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
