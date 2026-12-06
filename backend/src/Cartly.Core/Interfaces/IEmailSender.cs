namespace Cartly.Core.Interfaces;

/// <summary>
/// Provides an abstraction for sending email messages.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Sends one email: <paramref name="textBody"/> alone, or with <paramref name="htmlBody"/> as
    /// the plain-text alternative for clients that don't show HTML.
    /// </summary>
    Task SendAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken = default
    );
}
