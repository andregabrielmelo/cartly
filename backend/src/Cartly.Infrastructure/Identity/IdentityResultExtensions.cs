using Cartly.UseCases.Authentication;
using Cartly.UseCases.Users;
using Microsoft.AspNetCore.Identity;

namespace Cartly.Infrastructure.Identity;

/// <summary>
/// Translates Identity's results into the application's errors. It knows Identity's error codes.
/// </summary>
public static class IdentityResultExtensions
{
    // Identity's password rules (PasswordOptions), recognized by name rather than by the
    // "Password" prefix, which PasswordMismatch shares.
    private static readonly HashSet<string> PasswordRuleCodes = new(StringComparer.Ordinal)
    {
        nameof(IdentityErrorDescriber.PasswordTooShort),
        nameof(IdentityErrorDescriber.PasswordRequiresDigit),
        nameof(IdentityErrorDescriber.PasswordRequiresLower),
        nameof(IdentityErrorDescriber.PasswordRequiresUpper),
        nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric),
        nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars),
    };

    /// <summary>
    /// Identity's result as the application's:
    /// <list type="bullet">
    /// <item>a taken email (<c>DuplicateEmail</c>, <c>DuplicateUserName</c>) →
    /// <see cref="UserErrors.EmailNotUnique"/> (409);</item>
    /// <item>a wrong or expired code (<c>InvalidToken</c>) →
    /// <see cref="AccountErrors.InvalidCode"/>;</item>
    /// <item>a wrong current password (<c>PasswordMismatch</c>) →
    /// <see cref="AccountErrors.CurrentPasswordIncorrect"/>;</item>
    /// <item>a password that breaks only Identity's password rules →
    /// <see cref="AccountErrors.PasswordRejected"/>, with Identity's descriptions;</item>
    /// <item>anything else → <see cref="AccountErrors.IdentityFailed"/> carrying the descriptions, which answers 500
    /// without sending them to the client (ResultExtensions).</item>
    /// </list>
    /// </summary>
    public static Result ToApplicationResult(this IdentityResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Succeeded ? Success.Instance : result.ToError();
    }

    /// <summary>A failed Identity result as the application's error (see <see cref="ToApplicationResult"/>).</summary>
    public static Error ToError(this IdentityResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Succeeded)
        {
            throw new InvalidOperationException("A successful Identity result is no error.");
        }

        var codes = result.Errors.Select(error => error.Code).ToHashSet(StringComparer.Ordinal);
        if (
            codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail))
            || codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName))
        )
        {
            return UserErrors.EmailNotUnique;
        }
        if (codes.Contains(nameof(IdentityErrorDescriber.InvalidToken)))
        {
            return AccountErrors.InvalidCode;
        }
        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            return AccountErrors.CurrentPasswordIncorrect;
        }

        var descriptions = result.Errors.Select(error => error.Description);
        return codes.IsSubsetOf(PasswordRuleCodes)
            ? AccountErrors.PasswordRejected(descriptions)
            : AccountErrors.IdentityFailed(descriptions);
    }
}
