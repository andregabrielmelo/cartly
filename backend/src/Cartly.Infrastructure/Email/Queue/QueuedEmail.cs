namespace Cartly.Infrastructure.Email.Queue;

/// <summary>
/// An email as it waits in the queue: rendered, ready to hand to SMTP. It names people and can hold
/// a secret link, so it's never logged, and only leaves the process encrypted.
/// </summary>
public sealed record QueuedEmail(
    string To,
    string From,
    string Subject,
    string TextBody,
    string? HtmlBody
);
