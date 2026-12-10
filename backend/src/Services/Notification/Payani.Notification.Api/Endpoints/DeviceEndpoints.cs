using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Notification.Application.Devices;
using Payani.ServiceDefaults.Http;

namespace Payani.Notification.Api.Endpoints;

/// <summary>Push token registration for the customer and driver apps.</summary>
public static class DeviceEndpoints
{
    public static IEndpointRouteBuilder MapDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        var devices = app.MapGroup("/api/notification/devices").WithTags("Push devices").RequireAuthorization(PayaniPolicies.Authenticated);

        devices.MapPost("/", async (RegisterDeviceRequest request, HttpContext http, ICurrentUser user, DeviceService service, CancellationToken cancellationToken) =>
                (await service.RegisterAsync(user.RequireUserId(), RequestLanguage.Resolve(http, user, null), request, cancellationToken)).ToHttpResult())
            .WithSummary("Register (or refresh) this device's Expo push token for the signed-in user. Send it again when the app language changes.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem();

        devices.MapDelete("/{token}", async (string token, ICurrentUser user, DeviceService service, CancellationToken cancellationToken) =>
            {
                await service.UnregisterAsync(user.RequireUserId(), token, cancellationToken);
                return Results.NoContent();
            })
            .WithSummary("Stop pushes to this device (call on sign-out)")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
