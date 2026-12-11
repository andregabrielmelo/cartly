namespace Cartly.UseCases.Authentication;

/// <summary>
/// The account refusals a client can act on, as <see cref="Interfaces.IIdentityService"/> reports them:
/// what went wrong, never which request field it belongs to. Each is an <c>Invalid</c> result
/// whose errors carry an error code and no identifier; the 400 problem lists their messages by
/// code (<c>codes</c>), and the client ties each code to its form field. A taken email is
/// <c>UserErrors.EmailNotUnique</c> (409), and anything else Identity refuses is a generic
/// <c>Error</c> (500).
/// </summary>
public static class AccountErrors
{
    /// <summary>A confirmation or reset code that's wrong, expired or malformed.</summary>
    public const string InvalidCode = "Account.InvalidCode";

    /// <summary>The current password given to change it is wrong.</summary>
    public const string CurrentPasswordIncorrect = "Account.CurrentPasswordIncorrect";

    /// <summary>A new password that breaks one of Identity's password rules.</summary>
    public const string PasswordRejected = "Account.PasswordRejected";

    /// <summary>
    /// Signing in refused: the same answer for an unknown email, a wrong password and a locked-out
    /// account, so it doesn't tell which emails have accounts (an <c>Unauthorized</c>, 401).
    /// </summary>
    public static readonly Result WrongCredentials = Result.Unauthorized(
        "Wrong email or password. After 5 wrong attempts, wait 5 minutes or reset your password."
    );

    public static readonly Result InvalidCodeResult = Result.Invalid(
        new ValidationError
        {
            ErrorCode = InvalidCode,
            ErrorMessage = "The link is invalid or has expired. Ask for a new one.",
        }
    );

    public static readonly Result CurrentPasswordIncorrectResult = Result.Invalid(
        new ValidationError
        {
            ErrorCode = CurrentPasswordIncorrect,
            ErrorMessage = "The current password is wrong.",
        }
    );

    /// <summary>One error per broken rule, each with Identity's description of the rule.</summary>
    public static Result PasswordRejectedResult(IEnumerable<string> descriptions) =>
        Result.Invalid([
            .. descriptions.Select(description => new ValidationError
            {
                ErrorCode = PasswordRejected,
                ErrorMessage = description,
            }),
        ]);
}
