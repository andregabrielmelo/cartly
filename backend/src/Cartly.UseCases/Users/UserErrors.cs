using Cartly.Core.Errors;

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

    /// <summary>Spike: the union twin of <see cref="NotFound"/>, which it replaces once Users is ported.</summary>
    public static readonly SharedKernel.Results.Error NotFoundError =
        SharedKernel.Results.Error.NotFound(ErrorCodes.UserNotFound, "This user doesn't exist.");
}
