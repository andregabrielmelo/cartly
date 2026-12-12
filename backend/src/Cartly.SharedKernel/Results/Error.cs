namespace Cartly.SharedKernel.Results;

/// <summary>
/// A failure a user can cause: a stable <see cref="Code"/> (from <c>ErrorCodes</c>), a
/// <see cref="Description"/> written for the user, and its <see cref="Type"/>. Built only with
/// <see cref="Result"/>'s factories, named for the type (<c>Result.NotFound(code, description)</c>),
/// so no error gets a status by default. Converts to any <see cref="Result{T}"/> and to
/// <see cref="Result"/>.
/// </summary>
public sealed record Error
{
    internal Error(string code, string description, ErrorType type)
    {
        Code = code;
        Description = description;
        Type = type;
    }

    /// <summary>Stable and unique, such as <c>ShoppingList.NotFound</c>.</summary>
    public string Code { get; }

    /// <summary>For the user: the problem's <c>detail</c> (generic for 500 and 503).</summary>
    public string Description { get; }

    public ErrorType Type { get; }
}
