using System.Collections.Concurrent;
using Cartly.Core.Interfaces;

namespace Cartly.FunctionalTests;

public sealed record SentEmail(string To, string From, string Subject, string Body);

public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<SentEmail> Sent { get; } = new();

    /// <summary>When set, every send throws this, like an SMTP outage.</summary>
    public Exception? FailWith { get; set; }

    public Task SendAsync(
        string to,
        string from,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
        Sent.Enqueue(new SentEmail(to, from, subject, body));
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
                .Body.Split(['\n', ' '])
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
