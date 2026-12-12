namespace Cartly.UseCases.Users;

/// <summary>
/// The user failures handlers (and <c>IIdentityService</c>) report, each an <see cref="Error"/>
/// returned as is (<c>return UserErrors.NotFound;</c>). The descriptions reach the person as the
/// problem details' <c>detail</c>, so each is one readable sentence (the client shows it as it
/// is).
/// </summary>
public static class UserErrors
{
    public static readonly Error EmailNotUnique = Result.Conflict(
        ErrorCodes.UserEmailNotUnique,
        "An account with this email already exists. Sign in instead."
    );

    public static readonly Error NotFound = Result.NotFound(
        ErrorCodes.UserNotFound,
        "This user doesn't exist."
    );

    /// <summary>Changing someone else's profile without <c>users:write</c>.</summary>
    public static readonly Error CannotUpdateOthers = Result.Forbidden(
        ErrorCodes.UserCannotUpdateOthers,
        "You don't have permission to perform this operation."
    );

    /// <summary>A phone number with a country code but no number, or the other way round.</summary>
    public static readonly Error PhoneNumberIncomplete = Result.Invalid(
        ErrorCodes.UserPhoneNumberIncomplete,
        "A phone number needs both its country code and its number."
    );
}
