using System.Collections.Concurrent;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace Cartly.FunctionalTests;

/// <summary>An email the fake sent: <see cref="Body"/> is the plain-text part.</summary>
public sealed record SentEmail(string To, string From, string Subject, string Body, string? Html);

/// <summary>
/// Stands in for the email queue: records each email instead of sending it. A templated email is rendered by
/// the real <see cref="LiquidEmailRenderer"/> first, so tests read its real subject, bodies and link.
/// </summary>
public sealed class FakeEmailSender(
    LiquidEmailRenderer renderer,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailSender
{
    private readonly LiquidEmailRenderer _renderer = renderer;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public ConcurrentQueue<SentEmail> Sent { get; } = new();

    /// <summary>When set, every send throws this, like a RabbitMQ outage.</summary>
    public Exception? FailWith { get; set; }

    public async Task SendAsync<TEmail>(TEmail email, CancellationToken cancellationToken)
        where TEmail : IEmail
    {
        ArgumentNullException.ThrowIfNull(email);
        var rendered = await _renderer.RenderAsync(email);
        await SendAsync(
            email.To,
            _mailserver.FromAddress,
            rendered.Subject,
            rendered.Text,
            rendered.Html,
            cancellationToken
        );
    }

    public Task SendAsync(
        string to,
        string from,
        string subject,
        string textBody,
        string? htmlBody,
        CancellationToken cancellationToken = default
    )
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
        Sent.Enqueue(new SentEmail(to, from, subject, textBody, htmlBody));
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
