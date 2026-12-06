namespace Cartly.Infrastructure.Email.Templates;

/// <summary>The email with a link to choose a new password. The link carries a single-use code in its fragment, so never log it.</summary>
internal static class PasswordResetEmail
{
    public const string Subject = "Reset your password";

    public static string Body(string resetLink) =>
        $"Choose a new password here:\n\n{resetLink}\n\n"
        + "If you didn't ask for this, you can ignore this email; your password is unchanged.";
}
