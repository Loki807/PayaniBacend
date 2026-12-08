using Microsoft.AspNetCore.Http;
using Payani.BuildingBlocks.Application.Results;

namespace Payani.ServiceDefaults.Http;

/// <summary>Maps application <see cref="Result"/> values to minimal API responses.</summary>
public static class ResultExtensions
{
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();

    public static IResult ToCreatedResult<T>(this Result<T> result, Func<T, string> location) =>
        result.IsSuccess ? Results.Created(location(result.Value), result.Value) : result.Error.ToProblem();

    public static IResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (error.Type == ErrorType.Validation && error.Details is not null)
        {
            return Results.ValidationProblem(
                error.Details.ToDictionary(pair => pair.Key, pair => pair.Value),
                title: error.Message,
                type: $"https://payani.lk/problems/{error.Code}",
                extensions: new Dictionary<string, object?> { ["code"] = error.Code });
        }

        return Results.Problem(
            statusCode: ToStatusCode(error.Type),
            title: error.Message,
            type: $"https://payani.lk/problems/{error.Code}",
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }

    public static int ToStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };
}
