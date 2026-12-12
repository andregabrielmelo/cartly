namespace Cartly.Core.Interfaces;

/// <summary>
/// Sends the application's emails: every email, whoever asks for it, goes through this one port.
/// The implementation renders the email with its template and delivers it.
/// </summary>
public interface IEmailSender
{
    /// <summary>Renders <paramref name="email"/> with its template and delivers it.</summary>
    Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail;
}
