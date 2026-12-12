namespace Cartly.SharedKernel.Results;

/// <summary>
/// The success case of <see cref="Result"/>, for an operation that returns nothing. Return
/// <see cref="Result.Success"/>.
/// </summary>
public sealed record Success
{
    internal static readonly Success Instance = new();

    private Success() { }
}
