using Cartly.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cartly.MigrationService;

/// <summary>
/// Applies the pending migrations once and stops the host. A failure sets a non-zero exit code, so
/// the API, which waits for this service to complete successfully, doesn't start on an old schema.
/// </summary>
public class MigrationWorker(
    IServiceProvider serviceProvider,
    IHostApplicationLifetime lifetime,
    ILogger<MigrationWorker> logger
) : BackgroundService
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IHostApplicationLifetime _lifetime = lifetime;
    private readonly ILogger<MigrationWorker> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDatabaseContext>();

            // Aspire's retrying strategy: it also waits out a database that isn't accepting
            // connections yet, since Compose starts this service as soon as Postgres has started.
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(
                async cancellationToken =>
                {
                    var pending = (
                        await db.Database.GetPendingMigrationsAsync(cancellationToken)
                    ).ToList();
                    _logger.LogInformation("Applying {Count} pending migrations", pending.Count);
                    await db.Database.MigrateAsync(cancellationToken);
                },
                stoppingToken
            );

            _logger.LogInformation("The database is up to date");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Applying the migrations failed");
            Environment.ExitCode = 1;
        }
        finally
        {
            _lifetime.StopApplication();
        }
    }
}
