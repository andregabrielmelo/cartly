using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using RabbitMQ.Client;

namespace Cartly.Infrastructure.Email.Queue;

/// <summary>
/// The email queue in RabbitMQ (ADR 049): its connection, its three queues and what a message looks
/// like. <see cref="QueuedEmailSender"/> adds emails and <see cref="EmailQueueConsumer"/> sends
/// them. A message's body is encrypted with Data Protection, so neither the broker, its disk nor
/// its management page shows an address or a link, and a message this API didn't write is refused.
/// </summary>
public sealed class EmailQueue(IConnectionFactory connections, IDataProtectionProvider protection)
    : IAsyncDisposable
{
    /// <summary>Emails to send.</summary>
    public const string SendQueue = "emails";

    /// <summary>
    /// Failed emails waiting to be tried again. Nothing consumes it: when a message's time is up,
    /// RabbitMQ moves it back to <see cref="SendQueue"/>.
    /// </summary>
    public const string RetryQueue = "emails.retry";

    /// <summary>Emails given up on, kept for <see cref="FailedRetention"/> to look into.</summary>
    public const string FailedQueue = "emails.failed";

    private const string AttemptHeader = "attempt";

    private static readonly TimeSpan FailedRetention = TimeSpan.FromDays(7);

    // A request waits for this: a broker that accepts the connection but no messages (its disk is
    // full, for example) must not hold it.
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(10);

    private readonly IConnectionFactory _connections = connections;
    private readonly IDataProtector _protector = protection.CreateProtector("Cartly.EmailQueue");
    private readonly SemaphoreSlim _connecting = new(1, 1);
    private IConnection? _connection;

    /// <summary>
    /// Puts an email in the queue and waits until RabbitMQ confirms it has stored it. Returns the
    /// message's id, for the logs.
    /// </summary>
    public async Task<string> AddAsync(QueuedEmail email, CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7().ToString();
        var body = _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(email));
        await PublishAsync(SendQueue, id, attempt: 1, body, expiration: null, cancellationToken);
        return id;
    }

    /// <summary>Puts a failed email back, to be tried again after <paramref name="delay"/>.</summary>
    public Task RetryAsync(
        string? id,
        int attempt,
        ReadOnlyMemory<byte> body,
        TimeSpan delay,
        CancellationToken cancellationToken
    ) => PublishAsync(RetryQueue, id, attempt, body, delay, cancellationToken);

    /// <summary>
    /// Decrypts a message's email. Throws <see cref="CryptographicException"/> for one this API
    /// didn't write.
    /// </summary>
    public QueuedEmail Read(ReadOnlyMemory<byte> body) =>
        JsonSerializer.Deserialize<QueuedEmail>(_protector.Unprotect(body.ToArray()))
        ?? throw new JsonException("The queued email is empty.");

    /// <summary>Which try a delivered message is, from 1.</summary>
    public static int AttemptOf(IReadOnlyBasicProperties properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        return
            properties.Headers is not null
            && properties.Headers.TryGetValue(AttemptHeader, out var value)
            && value is int attempt
            ? attempt
            : 1;
    }

    /// <summary>
    /// A new channel, on the one connection this instance keeps. The connection is opened on first
    /// use and again after it drops, never at startup, so the API runs while RabbitMQ is down.
    /// </summary>
    public async Task<IChannel> OpenChannelAsync(CancellationToken cancellationToken)
    {
        await _connecting.WaitAsync(cancellationToken);
        try
        {
            if (_connection is null || !_connection.IsOpen)
            {
                if (_connection is not null)
                {
                    await _connection.DisposeAsync();
                    _connection = null;
                }

                var connection = await _connections.CreateConnectionAsync(cancellationToken);
                try
                {
                    await DeclareQueuesAsync(connection, cancellationToken);
                }
                catch
                {
                    await connection.DisposeAsync();
                    throw;
                }
                _connection = connection;
            }

            return await _connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true
                ),
                cancellationToken
            );
        }
        finally
        {
            _connecting.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
        _connecting.Dispose();
    }

    // Declaring a queue that exists with the same arguments does nothing; with others it fails, so
    // what can change (the retry delay) travels on the message instead.
    private static async Task DeclareQueuesAsync(
        IConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using var channel = await connection.CreateChannelAsync(
            cancellationToken: cancellationToken
        );

        // Rejected here, or redelivered too often because the API keeps stopping halfway: failed.
        await DeclareAsync(SendQueue, new() { ["x-dead-letter-routing-key"] = FailedQueue });
        await DeclareAsync(RetryQueue, new() { ["x-dead-letter-routing-key"] = SendQueue });
        await DeclareAsync(
            FailedQueue,
            new() { ["x-message-ttl"] = (long)FailedRetention.TotalMilliseconds }
        );

        Task DeclareAsync(string queue, Dictionary<string, object?> arguments)
        {
            // Quorum queues write every message to disk before confirming it.
            arguments["x-queue-type"] = "quorum";
            if (arguments.ContainsKey("x-dead-letter-routing-key"))
            {
                // The default exchange, which routes to the queue the routing key names.
                arguments["x-dead-letter-exchange"] = string.Empty;
            }
            return channel.QueueDeclareAsync(
                queue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments,
                cancellationToken: cancellationToken
            );
        }
    }

    private async Task PublishAsync(
        string queue,
        string? id,
        int attempt,
        ReadOnlyMemory<byte> body,
        TimeSpan? expiration,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);
        try
        {
            await using var channel = await OpenChannelAsync(timeout.Token);
            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = id,
                Headers = new Dictionary<string, object?> { [AttemptHeader] = attempt },
            };
            if (expiration is not null)
            {
                properties.Expiration = expiration.Value.TotalMilliseconds.ToString(
                    "F0",
                    System.Globalization.CultureInfo.InvariantCulture
                );
            }

            // Mandatory, and with confirmations: this throws unless a queue has stored the message.
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: queue,
                mandatory: true,
                properties,
                body,
                timeout.Token
            );
        }
        catch (OperationCanceledException exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            // Callers let cancellation through and handle everything else as a failed email.
            throw new TimeoutException("RabbitMQ didn't store the email in time.", exception);
        }
    }
}
