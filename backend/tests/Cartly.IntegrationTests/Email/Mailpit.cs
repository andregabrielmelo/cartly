using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Cartly.IntegrationTests.Email;

/// <summary>A real SMTP server in a container, whose API shows the emails it received.</summary>
public sealed class Mailpit : IAsyncDisposable
{
    private const string Image = "docker.io/axllent/mailpit:v1.31.2";
    private const int SmtpContainerPort = 1025;
    private const int HttpContainerPort = 8025;

    private readonly IContainer _container;

    private Mailpit(IContainer container) => _container = container;

    public string Hostname => _container.Hostname;

    public int SmtpPort => _container.GetMappedPublicPort(SmtpContainerPort);

    public static async Task<Mailpit> StartAsync(params (string Name, string Value)[] environment)
    {
        var builder = new ContainerBuilder(Image)
            .WithPortBinding(SmtpContainerPort, assignRandomHostPort: true)
            .WithPortBinding(HttpContainerPort, assignRandomHostPort: true)
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request =>
                        request.ForPath("/livez").ForPort(HttpContainerPort)
                    )
            );
        foreach (var (name, value) in environment)
        {
            builder = builder.WithEnvironment(name, value);
        }
        var container = builder.Build();
        await container.StartAsync(TestContext.Current.CancellationToken);
        return new Mailpit(container);
    }

    public HttpClient Api() =>
        new()
        {
            BaseAddress = new Uri(
                $"http://{Hostname}:{_container.GetMappedPublicPort(HttpContainerPort)}"
            ),
        };

    public async Task<IReadOnlyList<string>> SubjectsAsync()
    {
        using var http = Api();
        var page = await http.GetFromJsonAsync<JsonElement>(
            "/api/v1/messages",
            TestContext.Current.CancellationToken
        );
        return
        [
            .. page.GetProperty("messages")
                .EnumerateArray()
                .Select(message => message.GetProperty("Subject").GetString() ?? string.Empty),
        ];
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
