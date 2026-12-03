namespace Cartly.Infrastructure.Email;

/// <summary>The SMTP server outgoing mail goes to (Mailpit locally), bound from <c>Mailserver</c>.</summary>
public class MailserverConfiguration
{
    public const string SectionName = "Mailserver";

    public string Hostname { get; set; } = "localhost";
    public int Port { get; set; } = 25;

    /// <summary>The sender of every email the application sends.</summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>
    /// The SMTP login, with <see cref="Password"/>: both or neither. Set them for a provider such
    /// as Resend (user name <c>resend</c>, an API key as the password); leave them empty for
    /// Mailpit, which takes mail without a login.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>The SMTP password or API key, a secret: never logged.</summary>
    public string? Password { get; set; }

    /// <summary>Whether the sender logs in: both <see cref="Username"/> and <see cref="Password"/> are set.</summary>
    public bool HasCredentials =>
        !string.IsNullOrEmpty(Username) && !string.IsNullOrEmpty(Password);

    /// <summary>Set together or not at all, so a half-configured login fails at startup.</summary>
    public bool CredentialsAreComplete =>
        string.IsNullOrEmpty(Username) == string.IsNullOrEmpty(Password);
}
