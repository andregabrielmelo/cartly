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
}
