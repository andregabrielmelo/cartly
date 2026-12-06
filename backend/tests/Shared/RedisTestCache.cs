using Testcontainers.Redis;

namespace Cartly.Tests;

/// <summary>
/// One real Redis container for the whole test run, HybridCache's L2 (the API requires it, ADR
/// 017), started on first use and removed when the test process exits, as
/// <see cref="PostgresTestDatabase"/> is. Test hosts share it, so each one gives its keys their
/// own prefix (<c>RedisCacheOptions.InstanceName</c>): every host has its own database, whose ids
/// start again at 1.
/// </summary>
public static class RedisTestCache
{
    // Same version the AppHost runs (Aspire.Hosting.Redis's default image).
    private const string Image = "redis:8.6";

    private static readonly Lazy<Task<RedisContainer>> Container = new(StartAsync);

    public static async Task<string> ConnectionStringAsync() =>
        (await Container.Value).GetConnectionString();

    private static async Task<RedisContainer> StartAsync()
    {
        var container = new RedisBuilder(Image).Build();
        try
        {
            await container.StartAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "These tests run against a real Redis in Docker (Testcontainers), and it "
                    + "couldn't be started - is Docker running? To run only the tests that "
                    + $"don't need it: dotnet test --filter \"{TestCategories.Name}!={TestCategories.RequiresDocker}\" --ignore-exit-code 8",
                ex
            );
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            container.DisposeAsync().AsTask().GetAwaiter().GetResult();
        return container;
    }
}
