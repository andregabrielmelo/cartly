namespace Cartly.UseCases;

/// <summary>Converts between Ardalis results without losing the failure's status and messages.</summary>
public static class ResultConversions
{
    /// <summary>The same outcome without a value: success, or the same failure.</summary>
    public static Result WithoutValue<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status switch
        {
            ResultStatus.Ok or ResultStatus.Created or ResultStatus.NoContent => Result.Success(),
            ResultStatus.Invalid => Result.Invalid([.. result.ValidationErrors]),
            ResultStatus.NotFound => Result.NotFound([.. result.Errors]),
            ResultStatus.Forbidden => Result.Forbidden([.. result.Errors]),
            ResultStatus.Unauthorized => Result.Unauthorized([.. result.Errors]),
            ResultStatus.Conflict => Result.Conflict([.. result.Errors]),
            ResultStatus.Unavailable => Result.Unavailable([.. result.Errors]),
            ResultStatus.CriticalError => Result.CriticalError([.. result.Errors]),
            _ => Result.Error(new ErrorList(result.Errors)),
        };
    }

    /// <summary>The same failure, typed for a handler that returns a <typeparamref name="T"/>.</summary>
    public static Result<T> Failed<T>(this IResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var errors = result.Errors.ToArray();
        return result.Status switch
        {
            ResultStatus.Invalid => Result<T>.Invalid([.. result.ValidationErrors]),
            ResultStatus.NotFound => Result<T>.NotFound(errors),
            ResultStatus.Forbidden => Result<T>.Forbidden(errors),
            ResultStatus.Unauthorized => Result<T>.Unauthorized(errors),
            ResultStatus.Conflict => Result<T>.Conflict(errors),
            ResultStatus.Unavailable => Result<T>.Unavailable(errors),
            ResultStatus.CriticalError => Result<T>.CriticalError(errors),
            ResultStatus.Ok or ResultStatus.Created or ResultStatus.NoContent =>
                throw new InvalidOperationException("A successful result isn't a failure."),
            _ => Result<T>.Error(new ErrorList(errors)),
        };
    }
}
