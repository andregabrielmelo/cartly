using Microsoft.EntityFrameworkCore.Design;

namespace Cartly.Infrastructure.Data;

/// <summary>
/// Builds <see cref="ApplicationDatabaseContext"/> for EF Core's tools (<c>dotnet ef</c> and the
/// migration bundle Aspire publishes), without starting the API: its <c>Program.cs</c> needs
/// settings the tools don't have, such as the connection string while publishing. The tools take
/// this factory over the application's service provider. Npgsql and snake_case, as
/// <see cref="InfrastructureServiceExtensions.AddApplicationDatabase"/> configures it, so both
/// build the same model; retrying, because the bundle can start before Postgres accepts
/// connections.
/// </summary>
public class ApplicationDatabaseContextFactory
    : IDesignTimeDbContextFactory<ApplicationDatabaseContext>
{
    /// <summary>
    /// Read when the tools connect; the bundle passes its own (<c>--connection</c>) instead.
    /// </summary>
    private const string ConnectionStringVariable = "ConnectionStrings__cartly";

    /// <summary>
    /// For the commands that never connect (<c>migrations add</c>, building the bundle).
    /// </summary>
    private const string PlaceholderConnectionString = "Host=localhost;Database=cartly";

    /// <inheritdoc />
    public ApplicationDatabaseContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? PlaceholderConnectionString;

        var options = new DbContextOptionsBuilder<ApplicationDatabaseContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ApplicationDatabaseContext(options);
    }
}
