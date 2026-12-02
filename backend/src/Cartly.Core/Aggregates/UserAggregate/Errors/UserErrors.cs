namespace Cartly.Core.Aggregates.UserAggregate.Errors;

/// <summary>
/// Provides predefined errors related to users.
/// </summary>
public static class UserErrors
{
    /// <summary>
    /// The messages reach the person as the problem details' <c>detail</c>, so each is one
    /// readable sentence (the client shows it as it is).
    /// </summary>
    public static readonly Result EmailNotUnique = Result.Conflict(
        "An account with this email already exists. Sign in instead."
    );

    public static readonly Result NotFound = Result.NotFound("This user doesn't exist.");
}
