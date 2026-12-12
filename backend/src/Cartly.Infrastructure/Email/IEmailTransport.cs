using MimeKit;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Delivers a finished message: only how it travels, never what it says. Tests replace it to read
/// the exact messages the application composes.
/// </summary>
public interface IEmailTransport
{
    /// <summary>Delivers <paramref name="message"/> to its recipients.</summary>
    Task SendAsync(MimeMessage message, CancellationToken cancellationToken);
}
