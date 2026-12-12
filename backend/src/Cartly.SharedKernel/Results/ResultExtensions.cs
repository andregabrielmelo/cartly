using System.Diagnostics.CodeAnalysis;

namespace Cartly.SharedKernel.Results;

public static class ResultExtensions
{
    /// <summary>
    /// The value, or the error to pass on:
    /// <c>if (!created.TryGetValue(out var price, out var error)) return error;</c>
    /// </summary>
    public static bool TryGetValue<T>(
        this Result<T> result,
        [MaybeNullWhen(false)] out T value,
        [NotNullWhen(false)] out Error? error
    )
    {
        switch (result)
        {
            case Error failure:
                value = default;
                error = failure;
                return false;
            case T success:
                value = success;
                error = null;
                return true;
            default:
                throw new InvalidOperationException(
                    "The result holds neither a value nor an error."
                );
        }
    }
}
