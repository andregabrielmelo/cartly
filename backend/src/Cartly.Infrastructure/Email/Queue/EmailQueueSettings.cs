namespace Cartly.Infrastructure.Email.Queue;

/// <summary>How a failed email is tried again (ADR 049), bound from <c>EmailQueue</c>.</summary>
public class EmailQueueSettings
{
    public const string SectionName = "EmailQueue";

    /// <summary>How long a failed email waits before it's tried again.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How many times an email is tried before it's set aside in the failed queue. With the default
    /// delay, thirty tries ride out an SMTP outage of about half an hour.
    /// </summary>
    public int MaxAttempts { get; set; } = 30;
}
