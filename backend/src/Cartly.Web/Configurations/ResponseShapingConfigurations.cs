using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cartly.Web.ResponseShaping;
using Microsoft.AspNetCore.Http.Json;

namespace Cartly.Web.Configurations;

public static class ResponseShapingConfigurations
{
    /// <summary>
    /// The <c>fields</c> query parameter (ADR 039): <see cref="SparseFieldsModifier"/> leaves out
    /// the properties a request didn't select. ASP.NET Core's JSON options write the typed results
    /// (<c>TypedResults.Ok</c>); FastEndpoints' own serializer, set up in
    /// <see cref="UseResponseShaping"/>, writes <c>Send.OkAsync</c>.
    /// </summary>
    public static IServiceCollection AddResponseShapingConfigurations(
        this IServiceCollection services,
        ILogger<Program> logger
    )
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<SparseFieldsModifier>();
        services
            .AddOptions<JsonOptions>()
            .Configure<SparseFieldsModifier>(
                (options, modifier) => AddModifier(options.SerializerOptions, modifier)
            );

        logger.LogInformation("{Project} were configured", "Response fields and expansions");

        return services;
    }

    /// <summary>Adds the modifier to FastEndpoints' serializer, from its configuration.</summary>
    public static void UseResponseShaping(this Config config, IServiceProvider services) =>
        AddModifier(config.Serializer.Options, services.GetRequiredService<SparseFieldsModifier>());

    private static void AddModifier(JsonSerializerOptions options, SparseFieldsModifier modifier) =>
        options.TypeInfoResolver = (
            options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver()
        ).WithAddedModifier(modifier.Modify);
}
