namespace Cartly.Infrastructure.Email.Templates;

/// <summary>The password reset code, for Identity's code-only flow. Never log the code.</summary>
internal static class PasswordResetCodeEmail
{
    public const string Subject = "Reset your password";

    public static string Body(string resetCode) => $"Your password reset code is: {resetCode}";
}
