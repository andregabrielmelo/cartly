using Cartly.Core.Interfaces;
using Cartly.Infrastructure;
using Cartly.Infrastructure.Email;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.Items;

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

        // Use case services the shopping list handlers share.
        services
            .AddScoped<ShoppingListAccess>()
            .AddScoped<ShoppingListDtoBuilder>()
            .AddScoped<ItemWrite>();

        logger.LogInformation(
            "{Project} services registered",
            "Mediator Source Generator and Email Sender"
        );

        return services;
    }
}
