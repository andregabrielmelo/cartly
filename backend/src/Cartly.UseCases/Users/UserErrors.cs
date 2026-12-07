namespace Cartly.UseCases.Users;

/// <summary>
/// The user failures handlers (and <c>IIdentityService</c>) report, each a complete result
/// returned as is (<c>return UserErrors.NotFound;</c>). The messages reach the person as the
/// problem details' <c>detail</c>, so each is one readable sentence (the client shows it as it
/// is).
/// </summary>
public static class UserErrors
{
    public static readonly Result EmailNotUnique = Result.Conflict(
        "An account with this email already exists. Sign in instead."
    );

    public static readonly Result NotFound = Result.NotFound("This user doesn't exist.");
}
