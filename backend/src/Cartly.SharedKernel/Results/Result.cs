using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Cartly.SharedKernel.Results;

/// <summary>
/// The outcome of an operation that returns nothing: <see cref="Success"/> or an
/// <see cref="Error"/> (a C# 15 union). Return <c>Success.Instance</c> or an error as is, and pass
/// a failure on with <c>if (result is Error error) return error;</c>.
/// </summary>
public union Result(Success, Error);

/// <summary>
/// The outcome of an operation that returns a <typeparamref name="T"/>: the value or an
/// <see cref="Error"/> (a C# 15 union). Return the value or an error as is; both convert.
/// <para>
/// HybridCache stores cached query results as JSON. A value and an <see cref="Error"/> are both
/// JSON objects, so the structural classifier tells them apart by their property names.
/// </para>
/// </summary>
[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
public union Result<T>(T, Error)
{
    /// <summary>
    /// The value, or the error to pass on:
    /// <c>if (!created.TryGetValue(out var price, out var error)) return error;</c>
    /// </summary>
    public bool TryGetValue(
        [MaybeNullWhen(false)] out T value,
        [NotNullWhen(false)] out Error? error
    )
    {
        if (Value is Error failure)
        {
            value = default;
            error = failure;
            return false;
        }
        value = (T)Value!;
        error = null;
        return true;
    }
}
