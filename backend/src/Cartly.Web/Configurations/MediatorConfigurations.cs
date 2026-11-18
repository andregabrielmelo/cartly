using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure;
using Cartly.UseCases.Users.Register;
using Cartly.Web.Behaviors;

namespace Cartly.Web.Configurations;

public static class MediatorConfigurations
{
    public static IServiceCollection AddMediatorSourceGenerator(
        this IServiceCollection services,
        ILoggerAdapter<Program> logger
    )
    {
        logger.LogInformation("Registering Mediator SourceGen and Behaviors");
        services.AddMediator(options =>
        {
            // Lifetime: Singleton is fastest per docs; Scoped/Transient also supported.
            options.ServiceLifetime = ServiceLifetime.Scoped;

            // Supply any TYPE from each assembly you want scanned (the generator finds the assembly from the type)
            options.Assemblies =
            [
                typeof(User), // Core
                typeof(RegisterUserCommand), // UseCases
                typeof(InfrastructureServiceExtensions), // Infrastructure
                typeof(MediatorConfigurations), // Web
            ];

            // Register pipeline behaviors here (order matters): logging is outermost, so cache
            // hits are logged and timed too.
            options.PipelineBehaviors = [typeof(LoggingBehavior<,>), typeof(CachingBehavior<,>)];

            // If you have stream behaviors:
            // options.StreamPipelineBehaviors = [ typeof(YourStreamBehavior<,>) ];
        });

        // Alternative: register behaviors via DI yourself (useful if not doing AOT):
        // services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        // services.AddScoped(typeof(IPipelineBehavior<,>), typeof(CachingBehavior<,>));

        return services;
    }
}
