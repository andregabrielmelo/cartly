using Cartly.SharedKernel.Results;

namespace Cartly.Web.Extensions;

/// <summary>
/// Spike: the union <see cref="Result{T}"/>'s side of <see cref="ResultExtensions"/>, the only
/// place a result becomes an HTTP response (ADR 009). Replaces it once every handler is ported.
/// </summary>
public static class UnionResultExtensions
{
    public static Results<Ok<TResponse>, ProblemHttpResult> ToOkResult<TValue, TResponse>(
        this SharedKernel.Results.Result<TValue> result,
        Func<TValue, TResponse> mapResponse
    ) =>
        result switch
        {
            TValue value => TypedResults.Ok(mapResponse(value)),
            Error error => error.ToProblem(),
        };

    public static Results<Created<TResponse>, ProblemHttpResult> ToCreatedResult<TValue, TResponse>(
        this SharedKernel.Results.Result<TValue> result,
        Func<TValue, string> locationBuilder,
        Func<TValue, TResponse> mapResponse
    ) =>
        result switch
        {
            TValue value => TypedResults.Created(locationBuilder(value), mapResponse(value)),
            Error error => error.ToProblem(),
        };

    public static Results<NoContent, ProblemHttpResult> ToNoContentResult(
        this SharedKernel.Results.Result result
    ) =>
        result switch
        {
            Success => TypedResults.NoContent(),
            Error error => error.ToProblem(),
        };

    public static Results<Accepted, ProblemHttpResult> ToAcceptedResult(
        this SharedKernel.Results.Result result
    ) =>
        result switch
        {
            Success => TypedResults.Accepted((string?)null),
            Error error => error.ToProblem(),
        };

    /// <summary>
    /// An error's status comes from its <see cref="ErrorType"/>, and its description is the
    /// problem's detail, except for <c>Unavailable</c> and <c>Unexpected</c>, whose descriptions
    /// may describe internals: use cases log those themselves. No discard arm: CS8509 is an error,
    /// so a new <see cref="ErrorType"/> doesn't build until it's mapped here.
    /// </summary>
    public static ProblemHttpResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Type switch
        {
            ErrorType.Validation => Problem(StatusCodes.Status400BadRequest, error.Description),
            ErrorType.Unauthorized => Problem(StatusCodes.Status401Unauthorized, error.Description),
            ErrorType.Forbidden => Problem(StatusCodes.Status403Forbidden, error.Description),
            ErrorType.NotFound => Problem(StatusCodes.Status404NotFound, error.Description),
            ErrorType.Conflict => Problem(StatusCodes.Status409Conflict, error.Description),
            ErrorType.PreconditionFailed => Problem(
                StatusCodes.Status412PreconditionFailed,
                error.Description
            ),
            ErrorType.Unavailable => Problem(
                StatusCodes.Status503ServiceUnavailable,
                "The service is temporarily unavailable. Please try again later."
            ),
            ErrorType.Unexpected => Problem(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred."
            ),
        };
    }

    // Title and type come from the status code (ProblemDetailsDefaults).
    private static ProblemHttpResult Problem(int statusCode, string detail) =>
        TypedResults.Problem(detail: detail, statusCode: statusCode);
}
