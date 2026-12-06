namespace Cartly.Infrastructure.Email.Templates;

/// <summary>
/// The email that confirms a new account's address, which doubles as the welcome. The link
/// carries a single-use code in its fragment, so never log it.
/// </summary>
internal static class EmailConfirmationEmail
{
    public const string Subject = "Confirm your email";

    public static string Body(string confirmationLink) =>
        "Welcome! Confirm your email address to start using your account:\n\n"
        + $"{confirmationLink}\n\nIf you didn't sign up, you can ignore this email.";
}
