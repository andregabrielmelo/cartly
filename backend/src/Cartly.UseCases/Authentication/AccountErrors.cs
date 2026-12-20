using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication;

/// <summary>
/// The account refusals a client can act on, as <see cref="Interfaces.IIdentityService"/> reports
/// them. A taken email is <c>UserErrors.EmailNotUnique</c> (409), and anything else Identity
/// refuses is <see cref="IdentityFailed"/> (500).
/// </summary>
public static class AccountErrors
{
    /// <summary>
    /// Signing in refused: the same answer for an unknown email, a wrong password and a locked-out
    /// account, so it doesn't tell which emails have accounts (401).
    /// </summary>
    public static readonly Error WrongCredentials = Result.Unauthorized(
        "Wrong email or password. After 5 wrong attempts, wait 5 minutes or reset your password."
    );

    /// <summary>The right password for an account whose email isn't confirmed yet (403).</summary>
    public static readonly Error EmailNotConfirmed = Result.Forbidden(
        "Confirm your email address before signing in."
    );

    /// <summary>
    /// An email address <see cref="EmailAddress"/> refuses. Request validators only look for an
    /// <c>@</c>, so a handler that takes one answers this.
    /// </summary>
    public static readonly Error InvalidEmail = Result.Invalid(EmailAddress.InvalidMessage);

    /// <summary>A confirmation or reset code that's wrong, expired or malformed.</summary>
    public static readonly Error InvalidCode = Result.Invalid(
        "The link is invalid or has expired. Ask for a new one."
    );

    /// <summary>The current password given to change it is wrong.</summary>
    public static readonly Error CurrentPasswordIncorrect = Result.Invalid(
        "The current password is wrong."
    );

    /// <summary>
    /// A new password that breaks Identity's password rules: one error whose description is
    /// Identity's description of each broken rule.
    /// </summary>
    public static Error PasswordRejected(IEnumerable<string> descriptions) =>
        Result.Invalid(string.Join(" ", descriptions));

    /// <summary>
    /// Anything else Identity refused. The description may describe internals, so the client
    /// gets a generic 500 detail.
    /// </summary>
    public static Error IdentityFailed(IEnumerable<string> descriptions) =>
        Result.Unexpected(string.Join("; ", descriptions));
}
