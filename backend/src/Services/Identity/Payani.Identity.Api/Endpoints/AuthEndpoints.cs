using Payani.Identity.Application.Auth;
using Payani.ServiceDefaults.Http;

namespace Payani.Identity.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/identity/auth").WithTags("Auth").AllowAnonymous();

        auth.MapPost("/otp/request", async (RequestOtpRequest request, AuthService service, CancellationToken cancellationToken) =>
                (await service.RequestOtpAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Send a one-time code by SMS")
            .WithDescription("Phone numbers can be 0771234567, 94771234567 or +94771234567; diaspora numbers need the + country code.")
            .Produces<RequestOtpResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        auth.MapPost("/otp/verify", async (VerifyOtpRequest request, AuthService service, CancellationToken cancellationToken) =>
                (await service.VerifyOtpAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Check the code and sign in (creates the account on first sign-in)")
            .Produces<AuthResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        auth.MapPost("/refresh", async (RefreshRequest request, AuthService service, CancellationToken cancellationToken) =>
                (await service.RefreshAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Swap a refresh token for new tokens (the old refresh token stops working)")
            .Produces<AuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (LogoutRequest request, AuthService service, CancellationToken cancellationToken) =>
                (await service.LogoutAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Sign out this device, or every device with allDevices = true")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
