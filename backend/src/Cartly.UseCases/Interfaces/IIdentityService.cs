using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Interfaces;

/// <summary>
/// Accounts: credentials, email confirmation, password reset, roles and lockout. Implemented in
/// Infrastructure over ASP.NET Core Identity (ADR 013); nothing here exposes an Identity type.
/// An account belongs to one <see cref="User"/> profile and is addressed by its <see cref="UserId"/>.
/// Refusals a client can act on come back as <see cref="AccountErrors"/>; anything else Identity
/// refuses is <see cref="AccountErrors.IdentityFailed"/>, a generic 500.
/// </summary>
public interface IIdentityService
{
    /// <summary>The account of a profile; <c>null</c> when the user was deleted.</summary>
    Task<AccountDto?> GetUserAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the profile and its unconfirmed account, with no roles, in one save: a refused
    /// account leaves no profile behind. <c>UserErrors.EmailNotUnique</c> (a <c>Conflict</c>) for
    /// a taken email, including when a concurrent registration took it first, and
    /// <see cref="AccountErrors.PasswordRejected"/> for a password Identity's rules refuse. Add roles with <see cref="AddToRolesAsync"/>.
    /// </summary>
    Task<Result<UserId>> CreateUserAsync(
        UserName name,
        EmailAddress email,
        string password,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Creates a guest's profile and account (ADR 048), in <see cref="Role.Guest"/>, in one
    /// transaction, so no guest exists outside the role that gets it deleted. The account has a
    /// made-up address at <see cref="Constants.GuestConstants.EmailDomain"/>, counts as confirmed,
    /// and has no password: it can only ever be signed in with <see cref="SignInAsync"/>.
    /// </summary>
    Task<Result<UserId>> CreateGuestAsync(UserName name, CancellationToken cancellationToken);

    /// <summary>The profiles of every account in <paramref name="role"/>.</summary>
    Task<IReadOnlyList<UserId>> ListUserIdsInRoleAsync(
        Role role,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Adds the account to <paramref name="roles"/>, skipping those it already has. A role listed
    /// twice is a caller's mistake, refused with <c>Error</c> before anything changes;
    /// <see cref="Users.UserErrors.NotFound"/> for an unknown user. The other sessions get the new permissions at their
    /// next security stamp check.
    /// </summary>
    Task<Result> AddToRolesAsync(
        UserId userId,
        IEnumerable<Role> roles,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Checks a sign-in attempt, counting failures toward lockout. A wrong password, an unknown
    /// email and a locked-out account all get the same <see cref="AccountErrors.WrongCredentials"/>;
    /// a correct password on an unconfirmed email gets <see cref="AccountErrors.EmailNotConfirmed"/>.
    /// </summary>
    Task<Result<AccountDto>> CheckPasswordAsync(
        EmailAddress email,
        string password,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Signs the account in for the current request: Identity sets its session cookie, with the
    /// claims its claims factory builds (roles, permissions, the profile's id).
    /// </summary>
    Task SignInAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// Reissues the current session's cookie, with the account's new security stamp, so this
    /// session stays signed in after a password change.
    /// </summary>
    Task RefreshSignInAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>Ends the current session: Identity deletes its cookie.</summary>
    Task SignOutAsync();

    /// <summary>Emails a confirmation link, unless the address is already confirmed.</summary>
    Task SendEmailConfirmationAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// The same, by email, for someone who lost the first one. Does nothing for an unknown
    /// email, so the answer never reveals who has an account.
    /// </summary>
    Task SendEmailConfirmationAsync(EmailAddress email, CancellationToken cancellationToken);

    /// <summary><see cref="AccountErrors.InvalidCode"/> for an unknown account or a wrong, expired or malformed code.</summary>
    Task<Result> ConfirmEmailAsync(UserId userId, string code, CancellationToken cancellationToken);

    /// <summary>Emails a password reset link to a confirmed account; otherwise does nothing.</summary>
    Task SendPasswordResetAsync(EmailAddress email, CancellationToken cancellationToken);

    /// <summary>
    /// Sets a new password with a reset code, and lifts any lockout.
    /// <see cref="AccountErrors.InvalidCode"/> for a wrong, expired or malformed code, and
    /// <see cref="AccountErrors.PasswordRejected"/> for a password Identity's rules refuse. Changes the security stamp,
    /// so Identity ends every session at its next stamp check.
    /// </summary>
    Task<Result> ResetPasswordAsync(
        EmailAddress email,
        string code,
        string newPassword,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// <see cref="AccountErrors.CurrentPasswordIncorrect"/> for a wrong current password, and
    /// <see cref="AccountErrors.PasswordRejected"/> for a new one Identity's rules refuse. Changes the
    /// security stamp, so Identity ends every session at its next stamp check.
    /// </summary>
    Task<Result> ChangePasswordAsync(
        UserId userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken
    );
}
