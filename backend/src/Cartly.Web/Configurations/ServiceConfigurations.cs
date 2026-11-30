using Cartly.Core.Interfaces;
using Cartly.Infrastructure;
using Cartly.Infrastructure.Email;

namespace Cartly.Web.Configurations;

public static class ServiceConfigurations
{
    public static IServiceCollection AddServiceConfigurations(
        this IServiceCollection services,
        ILoggerAdapter<Program> logger,
        WebApplicationBuilder builder
    )
    {
        builder.AddInfrastructureServices(builder.Configuration, logger);
        services.AddMediatorSourceGenerator(logger);

        services.AddScoped<IEmailSender, MimeKitEmailSender>();

        logger.LogInformation(
            "{Project} services registered",
            "Mediator Source Generator and Email Sender"
        );

        return services;
    }
}
