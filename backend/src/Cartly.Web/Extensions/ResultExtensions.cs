namespace Cartly.Web.Extensions;

/// <summary>
/// The only place a <see cref="Result{T}"/> or <see cref="Result"/> becomes an HTTP response, so
/// every endpoint reports the same outcome with the same status code and problem details body
/// (ADR 009). Endpoints return <c>Results&lt;Success, ProblemHttpResult&gt;</c>. An endpoint that
/// answers one error code its own way switches on the result itself, and ends with
/// <c>Error error =&gt; error.ToProblem()</c>.
/// </summary>
public static class ResultExtensions
{
    public static Results<Ok<TResponse>, ProblemHttpResult> ToOkResult<TValue, TResponse>(
        this Result<TValue> result,
        Func<TValue, TResponse> mapResponse
    )
    {
        ArgumentNullException.ThrowIfNull(mapResponse);
        return result switch
        {
            TValue value => TypedResults.Ok(mapResponse(value)),
            Error error => error.ToProblem(),
            null => throw EmptyResult(),
        };
    }

    public static Results<Created<TResponse>, ProblemHttpResult> ToCreatedResult<TValue, TResponse>(
        this Result<TValue> result,
        Func<TValue, string> locationBuilder,
        Func<TValue, TResponse> mapResponse
    )
    {
        ArgumentNullException.ThrowIfNull(locationBuilder);
        ArgumentNullException.ThrowIfNull(mapResponse);
        return result switch
        {
            TValue value => TypedResults.Created(locationBuilder(value), mapResponse(value)),
            Error error => error.ToProblem(),
            null => throw EmptyResult(),
        };
    }

    public static Results<NoContent, ProblemHttpResult> ToNoContentResult(this Result result) =>
        result switch
        {
            Success => TypedResults.NoContent(),
            Error error => error.ToProblem(),
            null => throw EmptyResult(),
        };

    public static Results<Accepted, ProblemHttpResult> ToAcceptedResult(this Result result) =>
        result switch
        {
            Success => TypedResults.Accepted((string?)null),
            Error error => error.ToProblem(),
            null => throw EmptyResult(),
        };

    /// <summary>
    /// An error's status comes from its <see cref="ErrorType"/>, and its description is the
    /// problem's <c>detail</c>, except for <c>Unavailable</c> and <c>Unexpected</c>, whose
    /// descriptions may describe internals: use cases log those themselves.
    /// </summary>
    public static ProblemHttpResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Type switch
        {
            ErrorType.Invalid => Problem(StatusCodes.Status400BadRequest, error.Description),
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

    // A default(Result<T>) holds no case: a bug in the use case, never an outcome.
    private static InvalidOperationException EmptyResult() =>
        new("The result holds neither a value nor an error.");

    // Title and type come from the status code (ProblemDetailsDefaults).
    private static ProblemHttpResult Problem(int statusCode, string detail) =>
        TypedResults.Problem(detail: detail, statusCode: statusCode);
}
