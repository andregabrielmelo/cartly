using Cartly.Core.Errors;

namespace Cartly.UseCases.Results;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.SharedKernel.Results;

/// <summary>
/// Spike, and the migration's bridge: an Ardalis.Result from code not yet ported (Core's value
/// objects) as a union <see cref="Result{T}"/>. Deleted with Ardalis.Result.
/// </summary>
public static class ArdalisResultBridge
{
    public static Result<T> ToUnion<T>(this Ardalis.Result.Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status switch
        {
            Ardalis.Result.ResultStatus.Ok => result.Value,
            Ardalis.Result.ResultStatus.Invalid => Error.Validation(
                ErrorCodes.Bridged,
                string.Join(" ", result.ValidationErrors.Select(error => error.ErrorMessage))
            ),
            _ => Error.Unexpected(ErrorCodes.Bridged, string.Join("; ", result.Errors)),
        };
    }
}
