using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cartly.Web.Configurations;

public static class DatabaseConfigurations
{
    public static async Task<IApplicationBuilder> StartDatabase(this WebApplication app)
    {
        // Migrate in Development, or anywhere Database:ApplyMigrationsOnStartup is set. Seed data
        // is demo fixtures, so it's only ever added in Development.
        var shouldMigrate =
            app.Environment.IsDevelopment()
            || app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup");

        if (shouldMigrate)
        {
            await MigrateDatabaseAsync(app);
        }

        if (app.Environment.IsDevelopment())
        {
            await SeedDatabaseAsync(app);
        }

        return app;
    }

    static async Task MigrateDatabaseAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerAdapter<Program>>();
        var context = services.GetRequiredService<ApplicationDatabaseContext>();

        try
        {
            var pendingMigrations = await context.Database.GetPendingMigrationsAsync();
            if (pendingMigrations.Any())
            {
                logger.LogInformation("Applying database migrations...");
                foreach (var migration in pendingMigrations)
                {
                    logger.LogInformation("Pending migration: {Migration}", migration);
                }

                await context.Database.MigrateAsync();
            }
        }
        catch (Exception ex)
        {
            // Logged here because nothing else logs it: the host hasn't started yet.
            logger.LogError(
                ex,
                "An error occurred migrating the DB. {ExceptionMessage}",
                ex.Message
            );
            throw; // Re-throw to make startup fail if migrations fail
        }
    }

    static async Task SeedDatabaseAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerAdapter<Program>>();

        try
        {
            logger.LogInformation("Seeding database...");
            await SeedData.InitializeAsync(services);
            logger.LogInformation("Database seeded successfully");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred seeding the DB. {ExceptionMessage}", ex.Message);
            // Don't re-throw for seeding errors - it's not critical
        }
    }
}
