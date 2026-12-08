using System.Diagnostics;
using Cartly.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cartly.MigrationService;

/// <summary>
/// Applies the pending migrations once and stops the host, recording a "Migrating database" trace.
/// A failure sets a non-zero exit code, so the API, which waits for this service to complete
/// successfully, doesn't start on an old schema.
/// </summary>
public class MigrationWorker(
    IServiceProvider serviceProvider,
    IHostApplicationLifetime lifetime,
    ILogger<MigrationWorker> logger
) : BackgroundService
{
    /// <summary>The name of the worker's activity source, registered for tracing in Program.cs.</summary>
    public const string ActivitySourceName = "Migrations";

    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IHostApplicationLifetime _hostApplicationLifetime = lifetime;
    private readonly ILogger<MigrationWorker> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var activity = ActivitySource.StartActivity(
            "Migrating database",
            ActivityKind.Client
        );

        try
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDatabaseContext>();

            await RunMigrationAsync(db, stoppingToken);
            // TODO: Seed the Development data here (SeedDataAsync), after the migrations, instead
            // of in the API (Cartly.Web/Configurations/DatabaseConfigurations.SeedDatabaseAsync).
            // See TODO.md.
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            activity?.AddException(exception);
            throw;
        }

        _hostApplicationLifetime.StopApplication();
    }

    /// <summary>Applies the pending migrations, inside Aspire's retrying execution strategy.</summary>
    private async Task RunMigrationAsync(
        ApplicationDatabaseContext applicationDatabaseContext,
        CancellationToken cancellationToken
    )
    {
        // Aspire's retrying strategy: it also waits out a database that isn't accepting
        // connections yet, since Compose starts this service as soon as Postgres has started.
        var strategy = applicationDatabaseContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            // Run migration in a transaction to avoid partial migration if it fails.
            var pendingMigrations =
                await applicationDatabaseContext.Database.GetPendingMigrationsAsync(
                    cancellationToken
                );
            _logger.LogInformation(
                "Applying {Count} pending migrations",
                pendingMigrations.Count()
            );
            await applicationDatabaseContext.Database.MigrateAsync(cancellationToken);
        });

        _logger.LogInformation("The database is up to date");
    }
}
