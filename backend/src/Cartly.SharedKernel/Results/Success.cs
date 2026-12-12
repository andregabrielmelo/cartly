namespace Cartly.SharedKernel.Results;

/// <summary>The success case of <see cref="Result"/>, for an operation that returns nothing.</summary>
public sealed record Success
{
    public static readonly Success Instance = new();

    private Success() { }
}
