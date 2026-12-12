namespace Cartly.SharedKernel.Results;

/// <summary>
/// The exception for a <c>default</c> <see cref="Result"/> or <see cref="Result{T}"/>, which holds
/// no case: a bug, never an outcome. Every member throws it rather than answer, so an empty result
/// can't pass for a failure (<c>if (!r.IsSuccess) return r.Error;</c>) and travel on.
/// </summary>
internal static class EmptyResult
{
    public static InvalidOperationException Exception() =>
        new("The result is empty (a default value): return a value, Result.Success or an Error.");
}
