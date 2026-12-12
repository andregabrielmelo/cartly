namespace Cartly.UseCases.Authentication;

/// <summary>Failures about who the caller is.</summary>
public static class AuthenticationErrors
{
    /// <summary>No signed-in caller where one is needed (401).</summary>
    public static readonly Error NotSignedIn = Result.Unauthorized(
        ErrorCodes.NotSignedIn,
        "Sign in to continue."
    );
}
