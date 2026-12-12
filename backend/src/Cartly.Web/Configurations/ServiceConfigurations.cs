using Cartly.Infrastructure;

namespace Cartly.Web.Configurations;

public static class ServiceConfigurations
{
    public static IServiceCollection AddServiceConfigurations(
        this IServiceCollection services,
        ILogger<Program> logger,
        WebApplicationBuilder builder
    )
    {
        builder.AddInfrastructureServices(builder.Configuration, logger);
        services.AddMediatorSourceGenerator(logger);

        logger.LogInformation("{Project} services registered", "Mediator Source Generator");

        return services;
    }
}
