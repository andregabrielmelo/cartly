namespace Cartly.SharedKernel.Results;

/// <summary>
/// A failure a user can cause: a stable <see cref="Code"/> (from <c>ErrorCodes</c>), a
/// <see cref="Description"/> written for the user, and its <see cref="Type"/>. Built only with
/// the factories, whose names are the type, so no error gets a status by default. Converts to any
/// <see cref="Result{T}"/> and to <see cref="Result"/>.
/// </summary>
public sealed record Error
{
    private Error(string code, string description, ErrorType type)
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

    public static Error Validation(string code, string description) =>
        new(code, description, ErrorType.Validation);

    public static Error Unauthorized(string code, string description) =>
        new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) =>
        new(code, description, ErrorType.Forbidden);

    public static Error NotFound(string code, string description) =>
        new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) =>
        new(code, description, ErrorType.Conflict);

    public static Error PreconditionFailed(string code, string description) =>
        new(code, description, ErrorType.PreconditionFailed);

    public static Error Unavailable(string code, string description) =>
        new(code, description, ErrorType.Unavailable);

    public static Error Unexpected(string code, string description) =>
        new(code, description, ErrorType.Unexpected);
}
