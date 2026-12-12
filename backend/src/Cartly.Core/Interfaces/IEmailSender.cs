namespace Cartly.Core.Interfaces;

/// <summary>
/// Sends emails, in one of two ways: an <see cref="IEmail"/>, rendered with its template, or a
/// message given whole. The application's own emails are templates (ADR 040).
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Renders <paramref name="email"/> with its template and sends it from the application's
    /// address.
    /// </summary>
    Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail;

    /// <summary>
    /// Sends one email as given: <paramref name="textBody"/> alone, or with
    /// <paramref name="htmlBody"/> as the plain-text alternative for clients that don't show HTML.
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
