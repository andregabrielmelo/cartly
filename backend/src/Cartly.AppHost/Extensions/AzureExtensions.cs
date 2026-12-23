using Aspire.Hosting.Azure;
using Azure.Provisioning.AppContainers;

namespace Cartly.AppHost.Extensions;

/// <summary>
/// The Azure deployment's sizes and network (ADR 050): Azure Container Apps for the containers and
/// Azure Database for PostgreSQL for the data. Chosen with <c>Deployment:Target=azure</c>; the
/// default is the server's Docker Compose file.
/// </summary>
internal static class AzureExtensions
{
    /// <summary>
    /// The range Azure reserves inside a Container Apps environment, where its ingress and
    /// containers connect from. The API takes the forwarded headers from it alone, and nothing
    /// outside the environment reaches the API directly: only the gateway is public.
    /// </summary>
    public const string ContainerAppsNetwork = "100.100.0.0/16";

    /// <summary>
    /// Runs the smallest container Azure offers (0.25 vCPU, 0.5 GiB), one replica at most, and
    /// none while idle when <paramref name="scaleToZero"/> is set: the next request then waits for
    /// it to start. For <c>PublishAsAzureContainerApp</c>.
    /// </summary>
    public static Action<AzureResourceInfrastructure, ContainerApp> SmallestSize(
        bool scaleToZero
    ) =>
        (_, app) =>
        {
            app.Template.Scale.MinReplicas = scaleToZero ? 0 : 1;
            app.Template.Scale.MaxReplicas = 1;

            var container = app.Template.Containers[0].Value!;
            container.Resources = new AppContainerResources { Cpu = 0.25, Memory = "0.5Gi" };
        };

    /// <summary>
    /// Removes the flag Aspire sets on .NET apps, which adds a second forwarded-headers middleware
    /// that trusts every peer; the API's own (<c>ForwardedHeaders</c> settings) decides whom to
    /// trust. For <c>PublishAsAzureContainerApp</c>, on the API.
    /// </summary>
    public static void RemoveForwardedHeadersFlag(AzureResourceInfrastructure _, ContainerApp app)
    {
        var variables = app.Template.Containers[0].Value!.Env;
        var flag = variables.Single(variable =>
            variable.Value!.Name.Value == "ASPNETCORE_FORWARDEDHEADERS_ENABLED"
        );
        variables.Remove(flag);
    }
}
