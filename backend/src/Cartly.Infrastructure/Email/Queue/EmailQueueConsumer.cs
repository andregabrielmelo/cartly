using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Cartly.Infrastructure.Email.Queue;

/// <summary>
/// Sends the queued emails over SMTP, one at a time (ADR 049). One that fails goes to the retry
/// queue and comes back after <see cref="EmailQueueSettings.RetryDelay"/>, up to
/// <see cref="EmailQueueSettings.MaxAttempts"/> tries, then to the failed queue. A message leaves
/// the queue only once it's sent or safely in another one, so stopping the API loses nothing; it
/// can send an email twice, when it stops between the two. While RabbitMQ can't be reached, it
/// keeps trying to connect.
/// </summary>
public sealed class EmailQueueConsumer(
    EmailQueue queue,
    SmtpEmailSender smtp,
    IOptions<EmailQueueSettings> settings,
    TimeProvider time,
    ILogger<EmailQueueConsumer> logger
) : BackgroundService
{
    public static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(10);

    private readonly EmailQueue _queue = queue;
    private readonly SmtpEmailSender _smtp = smtp;
    private readonly EmailQueueSettings _settings = settings.Value;
    private readonly TimeProvider _time = time;
    private readonly ILogger<EmailQueueConsumer> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    await ConsumeUntilClosedAsync(stoppingToken);
                    _logger.LogWarning(
                        "Stopped reading the email queue, connecting again in {Delay}",
                        ReconnectDelay
                    );
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogWarning(
                        "Could not reach the email queue, trying again in {Delay}: {Error}",
                        ReconnectDelay,
                        exception.Message
                    );
                }
                await Task.Delay(ReconnectDelay, _time, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task ConsumeUntilClosedAsync(CancellationToken stoppingToken)
    {
        await using var channel = await _queue.OpenChannelAsync(stoppingToken);

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        // One at a time: the next email stays in the queue, for another instance to take.
        await channel.BasicQosAsync(0, prefetchCount: 1, global: false, stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            if (!await TryHandleAsync(channel, delivery, stoppingToken))
            {
                // The message is neither sent nor in another queue. Ending here closes the channel,
                // which gives it back to its queue, and the loop connects again after a pause.
                closed.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(
            EmailQueue.SendQueue,
            autoAck: false,
            consumer,
            stoppingToken
        );

        await closed.Task.WaitAsync(stoppingToken);
    }

    /// <summary>Handles one message. False when RabbitMQ couldn't be told what became of it.</summary>
    private async Task<bool> TryHandleAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken
    )
    {
        try
        {
            if (await SendOrRetryAsync(delivery, stoppingToken))
            {
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            }
            else
            {
                // Rejected without requeueing: RabbitMQ moves it to the failed queue.
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, stoppingToken);
            }
            return true;
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Could not finish handling the queued email {EmailId}: {Error}",
                delivery.BasicProperties.MessageId,
                exception.Message
            );
            return false;
        }
        catch (Exception) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping: the closing channel gives the message back to its queue.
            return false;
        }
    }

    /// <summary>
    /// Whether the message is done with here: sent, or in the retry queue. When it isn't, it
    /// belongs in the failed queue.
    /// </summary>
    private async Task<bool> SendOrRetryAsync(
        BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken
    )
    {
        var id = delivery.BasicProperties.MessageId;
        QueuedEmail email;
        try
        {
            email = _queue.Read(delivery.Body);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            // Trying again can't help.
            _logger.LogError("Could not read the queued email {EmailId}", id);
            return false;
        }

        var attempt = EmailQueue.AttemptOf(delivery.BasicProperties);
        try
        {
            await _smtp.SendAsync(email, stoppingToken);
            _logger.LogInformation("Sent the email {EmailId} on try {Attempt}", id, attempt);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The kind of error only: an SMTP server's answer can repeat the address.
            var error = exception.GetType().Name;
            if (attempt >= _settings.MaxAttempts)
            {
                _logger.LogError(
                    "Gave up on the email {EmailId} after {Attempt} tries: {Error}",
                    id,
                    attempt,
                    error
                );
                return false;
            }

            _logger.LogWarning(
                "Could not send the email {EmailId} on try {Attempt}, trying again in {Delay}: {Error}",
                id,
                attempt,
                _settings.RetryDelay,
                error
            );
            await _queue.RetryAsync(
                id,
                attempt + 1,
                delivery.Body,
                _settings.RetryDelay,
                stoppingToken
            );
            return true;
        }
    }
}
