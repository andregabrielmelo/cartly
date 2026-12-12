using System.Collections.Concurrent;
using Cartly.Infrastructure.Email;
using MimeKit;

namespace Cartly.FunctionalTests;

/// <summary>An email the fake delivered: <see cref="Body"/> is the plain-text part.</summary>
public sealed record SentEmail(string To, string From, string Subject, string Body, string? Html);

/// <summary>
/// Stands in for SMTP: records each message the application composed, exactly as it would have
/// been delivered.
/// </summary>
public sealed class FakeEmailTransport : IEmailTransport
{
    public ConcurrentQueue<SentEmail> Sent { get; } = new();

    /// <summary>When set, every send throws this, like an SMTP outage.</summary>
    public Exception? FailWith { get; set; }

    public Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (FailWith is not null)
        {
            throw FailWith;
        }
        Sent.Enqueue(
            new SentEmail(
                message.To.Mailboxes.Single().Address,
                message.From.Mailboxes.Single().Address,
                message.Subject ?? string.Empty,
                message.TextBody ?? string.Empty,
                message.HtmlBody
            )
        );
        return Task.CompletedTask;
    }

    /// <summary>
    /// The parameters in the fragment of the last link emailed to <paramref name="to"/> (an
    /// account email: <c>#userId=…&amp;code=…</c>).
    /// </summary>
    public IReadOnlyDictionary<string, string> LastLinkParamsTo(string to)
    {
        var link = new Uri(
            Sent.Last(email => email.To == to)
                .Body.Split(['\n', '\r', ' '])
                .Single(word =>
                    word.StartsWith(
                        CustomWebApplicationFactory<Program>.ClientUrl,
                        StringComparison.Ordinal
                    )
                )
        );
        return Microsoft
            .AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Fragment.TrimStart('#'))
            .ToDictionary(part => part.Key, part => part.Value.ToString());
    }
}
