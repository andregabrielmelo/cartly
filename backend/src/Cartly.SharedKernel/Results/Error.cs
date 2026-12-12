namespace Cartly.SharedKernel.Results;

/// <summary>
/// A failure a user can cause: a <see cref="Description"/> written for the user, and its
/// <see cref="Type"/>. Built only with <see cref="Result"/>'s factories, named for the type
/// (<c>Result.NotFound("…")</c>), so no error gets a status by default. Two errors are equal when
/// their description and type are. Converts to any <see cref="Result{T}"/> and to
/// <see cref="Result"/>.
/// </summary>
public sealed record Error
{
    internal Error(string description, ErrorType type)
    {
        Description = description;
        Type = type;
    }

    /// <summary>For the user: the problem's <c>detail</c> (generic for 500 and 503).</summary>
    public string Description { get; }

    public ErrorType Type { get; }
}
