using Testcontainers.RabbitMq;

namespace Cartly.IntegrationTests.Email;

/// <summary>A real RabbitMQ for one test class.</summary>
public sealed class RabbitMqTestBroker : IAsyncLifetime
{
    // Same version the AppHost runs (Aspire.Hosting.RabbitMQ's default image).
    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4.4").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    /// <summary>Drops every client, as a restart or a network failure would.</summary>
    public async Task CloseAllConnectionsAsync() =>
        (
            await _container.ExecAsync(["rabbitmqctl", "close_all_connections", "test"])
        ).ExitCode.ShouldBe(0);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
