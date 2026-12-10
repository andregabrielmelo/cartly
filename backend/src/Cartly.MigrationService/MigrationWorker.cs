using System.Diagnostics;
using System.Security.Cryptography;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cartly.MigrationService;

/// <summary>
/// Applies the pending migrations once, seeds the development accounts in Development, and stops
/// the host, recording a "Migrating database" trace. A failed migration sets a non-zero exit code,
/// so the API, which waits for this service to complete successfully, doesn't start on an old
/// schema.
/// </summary>
public class MigrationWorker(
    IServiceProvider serviceProvider,
    IHostApplicationLifetime lifetime,
    IHostEnvironment environment,
    ILogger<MigrationWorker> logger
) : BackgroundService
{
    /// <summary>The name of the worker's activity source, registered for tracing in Program.cs.</summary>
    public const string ActivitySourceName = "Migrations";

    /// <summary>The account to sign in with locally; it has the Admin role.</summary>
    private const string AdminEmail = "admin@example.com";
    private const string AdminPassword = "Admin123!";
    private const int NumberOfSeedMembers = 25;

    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IHostApplicationLifetime _hostApplicationLifetime = lifetime;
    private readonly IHostEnvironment _environment = environment;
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

            // Demo accounts, never outside Development (the AppHost sets the environment only in
            // run mode, so a published container never seeds).
            if (_environment.IsDevelopment())
            {
                await SeedDataAsync(scope.ServiceProvider, stoppingToken);
            }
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

    /// <summary>
    /// Creates the admin and <see cref="NumberOfSeedMembers"/> members, confirmed (the members
    /// with random passwords nobody knows), unless the database already has profiles: this runs
    /// on every start. A failure is logged and isn't fatal, so the API still starts.
    /// </summary>
    private async Task SeedDataAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ApplicationDatabaseContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        if (await db.UserProfiles.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("The database already has users; not seeding");
            return;
        }

        try
        {
            _logger.LogInformation("Seeding the development accounts");

            var accounts = Enumerable
                .Range(1, NumberOfSeedMembers)
                .Select(i =>
                    (
                        Name: $"User {i}",
                        Email: $"user{i}@example.com",
                        Password: RandomNumberGenerator.GetHexString(32),
                        Role: Role.Member
                    )
                )
                .Prepend(("Admin", AdminEmail, AdminPassword, Role.Admin));

            foreach (var (name, email, password, role) in accounts)
            {
                // The profile is saved with its account (one SaveChanges, through the account's
                // Profile), and the email is also the user name, as in IdentityService.
                var profile = User.Create(UserName.From(name));
                var account = new ApplicationUser
                {
                    ProfileId = profile.Id,
                    Profile = profile,
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                };

                var result = await userManager.CreateAsync(account, password);
                if (result.Succeeded)
                {
                    result = await userManager.AddToRoleAsync(account, role.Name);
                }
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Seeding {email} failed: {string.Join("; ", result.Errors.Select(error => error.Description))}"
                    );
                }
            }

            _logger.LogInformation("The development accounts were seeded");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Seeding the development accounts failed");
        }
    }
}
