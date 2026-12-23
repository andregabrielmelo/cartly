using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Queue;
using Cartly.Infrastructure.Email.Templates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The email queue end to end (ADR 049), against a real RabbitMQ and a real SMTP server: a queued
/// email is sent, one that fails is tried again and set aside in the end, a dropped connection comes
/// back, and nothing personal is readable in RabbitMQ.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public sealed class EmailQueueDelivery(RabbitMqTestBroker broker)
    : IClassFixture<RabbitMqTestBroker>,
        IAsyncLifetime
{
    private static readonly QueuedEmail Hello = new(
        "bea@example.com",
        "noreply@app.test",
        "Hello",
        "https://app.test/invite#t=secret-token",
        null
    );

    private readonly EmailQueue _queue = QueueOn(broker.ConnectionString);
    private readonly FakeLogCollector _logs = new();

    // Read on every send, so a test can move the server while the consumer runs.
    private readonly MailserverConfiguration _mailserver = new()
    {
        Hostname = "127.0.0.1",
        FromAddress = "noreply@app.test",
    };

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var channel = await _queue.OpenChannelAsync(CancellationToken);
        foreach (
            var queue in (string[])
                [EmailQueue.SendQueue, EmailQueue.RetryQueue, EmailQueue.FailedQueue]
        )
        {
            await channel.QueuePurgeAsync(queue, CancellationToken);
        }
    }

    public ValueTask DisposeAsync() => _queue.DisposeAsync();

    [Fact]
    public async Task SendsATemplatedEmailFromTheFromAddress()
    {
        await using var mailpit = await StartMailpitAsync();
        using var consumer = await StartConsumerAsync();

        await SenderFor(_queue)
            .SendAsync(
                new InvitationEmail(
                    "bea@example.com",
                    "Ada",
                    "Party",
                    "token",
                    DateTimeOffset.UtcNow
                ),
                CancellationToken
            );

        await EventuallyAsync(async () => (await mailpit.SubjectsAsync()).Count == 1);
        using var http = mailpit.Api();
        var message = await http.GetFromJsonAsync<JsonElement>(
            "/api/v1/message/latest",
            CancellationToken
        );
        message
            .GetProperty("Subject")
            .GetString()
            .ShouldBe("Ada shared the list \"Party\" with you");
        message.GetProperty("From").GetProperty("Address").GetString().ShouldBe("noreply@app.test");
        message.GetProperty("Text").GetString()!.ShouldContain("https://app.test/invite#t=token");
        message.GetProperty("HTML").GetString()!.ShouldContain("Open the invitation</a>");
        await consumer.StopAsync(CancellationToken);
    }

    [Fact]
    public async Task KeepsTheEmailUntilSmtpIsBack()
    {
        _mailserver.Port = ClosedPort();
        using var consumer = await StartConsumerAsync();
        await _queue.AddAsync(Hello, CancellationToken);
        await EventuallyAsync(() =>
            Task.FromResult(LoggedAny("Could not send the email", LogLevel.Warning))
        );

        await using var mailpit = await StartMailpitAsync();

        await EventuallyAsync(async () => (await mailpit.SubjectsAsync()).Count > 0);
        (await mailpit.SubjectsAsync()).ShouldBe(["Hello"]);
        await consumer.StopAsync(CancellationToken);
        (await TakeAsync(EmailQueue.SendQueue)).ShouldBeNull();
        (await TakeAsync(EmailQueue.FailedQueue)).ShouldBeNull();
    }

    [Fact]
    public async Task SetsTheEmailAsideAfterTheLastTry()
    {
        _mailserver.Port = ClosedPort();
        using var consumer = await StartConsumerAsync(maxAttempts: 3);

        await _queue.AddAsync(Hello, CancellationToken);

        var failed = await EventuallyTakeAsync(EmailQueue.FailedQueue);
        EmailQueue.AttemptOf(failed.BasicProperties).ShouldBe(3);
        _queue.Read(failed.Body).ShouldBe(Hello);
        await consumer.StopAsync(CancellationToken);
    }

    [Fact]
    public async Task SetsAsideAMessageItCannotDecrypt()
    {
        await using var mailpit = await StartMailpitAsync();
        await using var stranger = QueueOn(broker.ConnectionString);
        using var consumer = await StartConsumerAsync();

        // Encrypted with other keys, as a message put there by anyone but this API would be.
        await stranger.AddAsync(Hello, CancellationToken);

        await EventuallyTakeAsync(EmailQueue.FailedQueue);
        (await mailpit.SubjectsAsync()).ShouldBeEmpty();
        await consumer.StopAsync(CancellationToken);
    }

    [Fact]
    public async Task ConnectsAgainAfterTheConnectionDrops()
    {
        await using var mailpit = await StartMailpitAsync();
        using var consumer = await StartConsumerAsync();
        await _queue.AddAsync(Hello, CancellationToken);
        await EventuallyAsync(async () => (await mailpit.SubjectsAsync()).Count == 1);

        await broker.CloseAllConnectionsAsync();
        await EventuallyAsync(() =>
            Task.FromResult(LoggedAny("Stopped reading the email queue", LogLevel.Warning))
        );
        await _queue.AddAsync(Hello with { Subject = "Again" }, CancellationToken);

        await EventuallyAsync(async () => (await mailpit.SubjectsAsync()).Contains("Again"));
        await consumer.StopAsync(CancellationToken);
    }

    [Fact]
    public async Task ShowsNothingPersonalInRabbitMq()
    {
        await _queue.AddAsync(Hello, CancellationToken);

        var message = await TakeAsync(EmailQueue.SendQueue);

        var body = Encoding.UTF8.GetString(message.ShouldNotBeNull().Body.Span);
        body.ShouldNotContain("bea@example.com");
        body.ShouldNotContain("secret-token");
    }

    [Fact]
    public async Task FailsTheSendWhenRabbitMqIsDown()
    {
        await using var unreachable = QueueOn($"amqp://127.0.0.1:{ClosedPort()}");

        await Should.ThrowAsync<Exception>(() => unreachable.AddAsync(Hello, CancellationToken));
    }

    private static EmailQueue QueueOn(string connectionString) =>
        new(
            new ConnectionFactory
            {
                Uri = new Uri(connectionString),
                AutomaticRecoveryEnabled = false,
            },
            new EphemeralDataProtectionProvider()
        );

    private async Task<Mailpit> StartMailpitAsync()
    {
        var mailpit = await Mailpit.StartAsync();
        _mailserver.Port = mailpit.SmtpPort;
        return mailpit;
    }

    private async Task<EmailQueueConsumer> StartConsumerAsync(int maxAttempts = 1000)
    {
        var consumer = new EmailQueueConsumer(
            _queue,
            new SmtpEmailSender(Options.Create(_mailserver)),
            Options.Create(
                new EmailQueueSettings
                {
                    RetryDelay = TimeSpan.FromMilliseconds(200),
                    MaxAttempts = maxAttempts,
                }
            ),
            TimeProvider.System,
            new FakeLogger<EmailQueueConsumer>(_logs)
        );
        await consumer.StartAsync(CancellationToken);
        return consumer;
    }

    /// <summary>The real Liquid files, with the invitation's link built by a stand-in template.</summary>
    private QueuedEmailSender SenderFor(EmailQueue queue)
    {
        var template = Substitute.For<IEmailTemplate<InvitationEmail>>();
        template.Name.Returns("Invitation");
        template
            .Values(Arg.Any<InvitationEmail>())
            .Returns(call => new Dictionary<string, string>
            {
                ["link"] = $"https://app.test/invite#t={call.Arg<InvitationEmail>().Token}",
            });
        return new QueuedEmailSender(
            new FakeLogger<QueuedEmailSender>(_logs),
            Options.Create(_mailserver),
            new LiquidEmailRenderer(
                new ServiceCollection().AddSingleton(template).BuildServiceProvider()
            ),
            queue
        );
    }

    private bool LoggedAny(string text, LogLevel level) =>
        _logs
            .GetSnapshot()
            .Any(log => log.Level == level && log.Message.Contains(text, StringComparison.Ordinal));

    private async Task<BasicGetResult?> TakeAsync(string queue)
    {
        await using var channel = await _queue.OpenChannelAsync(CancellationToken);
        return await channel.BasicGetAsync(queue, autoAck: true, CancellationToken);
    }

    private async Task<BasicGetResult> EventuallyTakeAsync(string queue)
    {
        BasicGetResult? message = null;
        await EventuallyAsync(async () => (message = await TakeAsync(queue)) is not null);
        return message!;
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (!await condition())
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    // A port nothing listens on: taken, then released.
    private static int ClosedPort()
    {
        using var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
