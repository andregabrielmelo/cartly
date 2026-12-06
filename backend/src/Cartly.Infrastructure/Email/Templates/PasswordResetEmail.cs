namespace Cartly.Infrastructure.Email.Templates;

/// <summary>
/// The email with a link to choose a new password. The link carries a single-use code in its
/// fragment, so never log it.
/// </summary>
internal static class PasswordResetEmail
{
    public const string Subject = "Reset your password";

    public static string Body(string resetLink) =>
        $"Choose a new password here:\n\n{resetLink}\n\n" + Footer;

    public static string Html(string resetLink) =>
        EmailLayout.WithButton(
            "Reset your password",
            "Choose a new password for your Cartly account.",
            "Choose a new password",
            resetLink,
            Footer
        );

    private const string Footer =
        "If you didn't ask for this, you can ignore this email; your password is unchanged.";
}
