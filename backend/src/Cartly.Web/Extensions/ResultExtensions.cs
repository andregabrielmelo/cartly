using System.Text.Json;
using Cartly.UseCases.Concurrency;

namespace Cartly.Web.Extensions;

/// <summary>
/// The only place an <see cref="Ardalis.Result.IResult"/> becomes an HTTP response, so every
/// endpoint reports the same outcome with the same status code and problem details body
/// (ADR 009). Endpoints return <c>Results&lt;Success, ProblemHttpResult&gt;</c>.
/// </summary>
public static class ResultExtensions
{
    public static Results<Ok<TResponse>, ProblemHttpResult> ToOkResult<TValue, TResponse>(
        this Result<TValue> result,
        Func<TValue, TResponse> mapResponse
    ) => result.IsSuccess ? TypedResults.Ok(mapResponse(result.Value)) : result.ToProblem();

    public static Results<Created<TResponse>, ProblemHttpResult> ToCreatedResult<TValue, TResponse>(
        this Result<TValue> result,
        Func<TValue, string> locationBuilder,
        Func<TValue, TResponse> mapResponse
    ) =>
        result.IsSuccess
            ? TypedResults.Created(locationBuilder(result.Value), mapResponse(result.Value))
            : result.ToProblem();

    public static Results<NoContent, ProblemHttpResult> ToNoContentResult(this Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();

    public static Results<Accepted, ProblemHttpResult> ToAcceptedResult(this Result result) =>
        result.IsSuccess ? TypedResults.Accepted((string?)null) : result.ToProblem();

    /// <summary>
    /// Maps a failed result to its status code. Messages from <c>Invalid</c>, <c>Forbidden</c>,
    /// <c>NotFound</c> and <c>Conflict</c> are written by use cases for the caller and are passed
    /// on (a <c>Forbidden</c> without one gets a generic detail).
    /// <c>Error</c>, <c>CriticalError</c> and <c>Unavailable</c> get a generic detail, because
    /// their messages may describe internals. Use cases log those details themselves.
    /// </summary>
    public static ProblemHttpResult ToProblem(this Ardalis.Result.IResult result) =>
        result.Status switch
        {
            ResultStatus.Invalid => InvalidProblem(result),
            // A stale If-Match (ADR 020): the caller saw an older version of the resource.
            ResultStatus.Error when result.Errors.Contains(ConcurrencyErrors.PreconditionFailed) =>
                Problem(
                    StatusCodes.Status412PreconditionFailed,
                    "The list has changed since you loaded it. Load it again and retry."
                ),
            ResultStatus.Unauthorized => Problem(
                StatusCodes.Status401Unauthorized,
                MessagesOf(result)
            ),
            ResultStatus.Forbidden => Problem(
                StatusCodes.Status403Forbidden,
                MessagesOf(result) ?? "You don't have permission to perform this operation."
            ),
            ResultStatus.NotFound => Problem(StatusCodes.Status404NotFound, MessagesOf(result)),
            ResultStatus.Conflict => Problem(StatusCodes.Status409Conflict, MessagesOf(result)),
            ResultStatus.Unavailable => Problem(
                StatusCodes.Status503ServiceUnavailable,
                "The service is temporarily unavailable. Please try again later."
            ),
            ResultStatus.Ok or ResultStatus.Created or ResultStatus.NoContent =>
                throw new InvalidOperationException(
                    $"A successful result ({result.Status}) has no problem response."
                ),
            _ => Problem(StatusCodes.Status500InternalServerError, "An unexpected error occurred."),
        };

    /// <summary>
    /// A 400 like FastEndpoints' validation failures: <c>errors</c> by the camelCase JSON field name
    /// (the key is empty for an error that names no field), and <c>codes</c>, the messages of the
    /// errors that carry an error code, by code. A client ties a code to its form field.
    /// </summary>
    private static ProblemHttpResult InvalidProblem(Ardalis.Result.IResult result)
    {
        var problem = new HttpValidationProblemDetails(
            result
                .ValidationErrors.GroupBy(error =>
                    JsonNamingPolicy.CamelCase.ConvertName(error.Identifier ?? string.Empty)
                )
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.ErrorMessage).ToArray()
                )
        )
        {
            Status = StatusCodes.Status400BadRequest,
        };
        var codes = result
            .ValidationErrors.Where(error => !string.IsNullOrEmpty(error.ErrorCode))
            .GroupBy(error => error.ErrorCode)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).ToArray()
            );
        if (codes.Count > 0)
        {
            problem.Extensions["codes"] = codes;
        }
        return TypedResults.Problem(problem);
    }

    private static string? MessagesOf(Ardalis.Result.IResult result) =>
        result.Errors.Any() ? string.Join("; ", result.Errors) : null;

    // Title and type come from the status code (ProblemDetailsDefaults).
    private static ProblemHttpResult Problem(int statusCode, string? detail) =>
        TypedResults.Problem(detail: detail, statusCode: statusCode);
}
