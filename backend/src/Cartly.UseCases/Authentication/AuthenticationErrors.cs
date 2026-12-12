using Cartly.Core.Errors;
using Cartly.SharedKernel.Results;

namespace Cartly.UseCases.Authentication;

/// <summary>Failures about who the caller is.</summary>
public static class AuthenticationErrors
{
    /// <summary>No signed-in caller where one is needed (401).</summary>
    public static readonly Error NotSignedIn = Error.Unauthorized(
        ErrorCodes.NotSignedIn,
        "Sign in to continue."
    );
}
