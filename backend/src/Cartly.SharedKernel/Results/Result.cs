using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Cartly.SharedKernel.Results;

/// <summary>
/// The outcome of an operation that returns nothing: <see cref="Results.Success"/> or an
/// <see cref="Results.Error"/> (a C# 15 union). Return <see cref="Success"/> or an error as is,
/// and pass a failure on with <c>if (!result.IsSuccess) return result.Error;</c>. Errors are made
/// here too, with the factory named for their <see cref="ErrorType"/> (<c>Result.NotFound("…")</c>),
/// which takes the message for the user; each converts to any result.
/// </summary>
public union Result(Success, Error)
{
    /// <summary>The success of an operation that returns nothing.</summary>
    public static Result Success => Results.Success.Instance;

    /// <summary>Whether this is <see cref="Success"/>; when it isn't, <see cref="Error"/> is set.</summary>
    /// <exception cref="InvalidOperationException">The result is empty (<c>default</c>).</exception>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess =>
        Value switch
        {
            Results.Error => false,
            null => throw EmptyResult.Exception(),
            _ => true,
        };

    /// <summary>The error, or <see langword="null"/> on success.</summary>
    /// <exception cref="InvalidOperationException">The result is empty (<c>default</c>).</exception>
    public Error? Error =>
        Value switch
        {
            Results.Error error => error,
            null => throw EmptyResult.Exception(),
            _ => null,
        };

    /// <summary>400: input the domain refuses, past the request validator.</summary>
    public static Error Invalid(string description) => new(description, ErrorType.Invalid);

    /// <summary>401: no signed-in caller where one is needed.</summary>
    public static Error Unauthorized(string description) =>
        new(description, ErrorType.Unauthorized);

    /// <summary>403: the caller may see the resource but not do this.</summary>
    public static Error Forbidden(string description) => new(description, ErrorType.Forbidden);

    /// <summary>404: no such resource, or the caller mustn't know it exists.</summary>
    public static Error NotFound(string description) => new(description, ErrorType.NotFound);

    /// <summary>409: a business rule refuses the action.</summary>
    public static Error Conflict(string description) => new(description, ErrorType.Conflict);

    /// <summary>412: a stale <c>If-Match</c>.</summary>
    public static Error PreconditionFailed(string description) =>
        new(description, ErrorType.PreconditionFailed);

    /// <summary>503: a dependency failed in a way the caller can retry.</summary>
    public static Error Unavailable(string description) => new(description, ErrorType.Unavailable);

    /// <summary>500: something the caller can't fix.</summary>
    public static Error Unexpected(string description) => new(description, ErrorType.Unexpected);
}

/// <summary>
/// The outcome of an operation that returns a <typeparamref name="T"/>: the value or an
/// <see cref="Results.Error"/> (a C# 15 union). Return the value or an error as is; both convert.
/// Check <see cref="IsSuccess"/>, then read <see cref="GetValue"/> or pass <see cref="Error"/>
/// on, or switch over the result (<c>T value => …, Error error => …</c>).
/// <para>
/// HybridCache stores cached query results as JSON. A value and an <see cref="Results.Error"/>
/// are both JSON objects, so the structural classifier tells them apart by their property names.
/// </para>
/// </summary>
[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
public union Result<T>(T, Error)
{
    /// <summary>Whether this holds a value; when it doesn't, <see cref="Error"/> is set.</summary>
    /// <exception cref="InvalidOperationException">The result is empty (<c>default</c>).</exception>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess =>
        Value switch
        {
            Results.Error => false,
            null => throw EmptyResult.Exception(),
            _ => true,
        };

    /// <summary>The error, or <see langword="null"/> on success.</summary>
    /// <exception cref="InvalidOperationException">The result is empty (<c>default</c>).</exception>
    public Error? Error =>
        Value switch
        {
            Results.Error error => error,
            null => throw EmptyResult.Exception(),
            _ => null,
        };

    /// <summary>
    /// The value. A union's own <c>Value</c> is always an <see cref="object"/>, so this is the
    /// typed one. Call it only after checking <see cref="IsSuccess"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The result is an error, or empty.</exception>
    public T GetValue() =>
        Value switch
        {
            T value => value,
            null => throw EmptyResult.Exception(),
            _ => throw new InvalidOperationException(
                "The result is an error: check IsSuccess before calling GetValue."
            ),
        };
}
