using System.Globalization;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.JavaScript;

namespace Cartly.AppHost;

/// <summary>What the AppHost passes the API that depends on the composition, not the API's own settings.</summary>
internal static class AppHostExtensions
{
    /// <summary>
    /// Serves the Angular dev server (<c>ng serve</c>) over HTTPS with the development certificate,
    /// on the port Aspire picks (<c>PORT</c>). Both legs are HTTPS: the browser to <c>ng serve</c>,
    /// and its <c>/api</c> proxy (frontend/proxy.conf.mjs) to the API, which trusts the API's
    /// certificate. Declaring an https endpoint alone isn't enough: without <c>--ssl</c> and the
    /// certificate's files, <c>ng serve</c> answers plain HTTP on it.
    /// </summary>
    public static IResourceBuilder<JavaScriptAppResource> WithDevelopmentCertificate(
        this IResourceBuilder<JavaScriptAppResource> frontend
    )
    {
#pragma warning disable ASPIRECERTIFICATES001 // Aspire's HTTPS certificate APIs are experimental.
        return frontend
            .WithHttpsEndpoint(env: "PORT")
            .WithHttpsDeveloperCertificate()
            .WithHttpsCertificateConfiguration(context =>
            {
                // npm's separator: without it, npm takes --ssl* as its own options and ng serve only
                // gets the bare file paths. Aspire adds it only for its own run-script arguments.
                context.Arguments.Add("--");
                context.Arguments.Add("--ssl");
                context.Arguments.Add("--ssl-cert");
                context.Arguments.Add(context.CertificatePath);
                context.Arguments.Add("--ssl-key");
                context.Arguments.Add(context.KeyPath);
                return Task.CompletedTask;
            })
            // Node trusts the development certificate, so the /api proxy can verify the API's.
            .WithDeveloperCertificateTrust(true)
            .WithHttpHealthCheck("/", endpointName: "https")
            .WithExternalHttpEndpoints();
#pragma warning restore ASPIRECERTIFICATES001
    }

    /// <summary>
    /// Locally, Mailpit: a development SMTP catcher whose web UI (the <c>mailpit</c> resource's
    /// http endpoint) shows every email the API sends. Local tooling only, never published.
    /// </summary>
    public static IResourceBuilder<T> WithMailpit<T>(this IResourceBuilder<T> api)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport
    {
        var mailpit = api.ApplicationBuilder.AddMailPit("mailpit", httpPort: 8025, smtpPort: 1025);
        var smtp = mailpit.GetEndpoint("smtp");
        return api.WithEnvironment("Mailserver__Hostname", smtp.Property(EndpointProperty.Host))
            .WithEnvironment("Mailserver__Port", smtp.Property(EndpointProperty.Port))
            .WaitFor(mailpit);
    }

    /// <summary>
    /// Publishes the resource's <paramref name="containerPort"/> on the host's loopback only, at the
    /// port the deployment chooses (<paramref name="hostPort"/>, a variable in the Compose
    /// <c>.env</c>), reached through an SSH tunnel. Never on every interface: Docker's published
    /// ports bypass the host's firewall. Replaces the service's published ports, so applying it twice is
    /// harmless.
    /// </summary>
    public static IResourceBuilder<T> PublishOnLoopback<T>(
        this IResourceBuilder<T> resource,
        IResourceBuilder<ParameterResource> hostPort,
        int containerPort
    )
        where T : IResourceWithEndpoints, IComputeResource
    {
        // Fail at publish time, not on the server, when the port isn't one the resource serves.
        if (
            !resource
                .Resource.Annotations.OfType<EndpointAnnotation>()
                .Any(endpoint => endpoint.TargetPort == containerPort)
        )
        {
            throw new InvalidOperationException(
                $"'{resource.Resource.Name}' has no endpoint on container port {containerPort}."
            );
        }

        return resource.PublishAsDockerComposeService(
            (composeService, service) =>
            {
                service.Ports =
                [
                    $"127.0.0.1:{hostPort.AsEnvironmentPlaceholder(composeService)}:{containerPort}",
                ];
                // Expose only documents ports: on the Compose network every port is reachable. Drop
                // it, since Aspire lists endpoints the container doesn't serve (the API's https).
                service.Expose = [];
            }
        );
    }

    /// <summary>
    /// Publishes the gateway as the deployment's edge: the host's ports 80 and 443, on every
    /// interface, to <paramref name="httpPort"/> and <paramref name="httpsPort"/> in the container,
    /// with the certificate from the host's <paramref name="certificatesDirectory"/> (certbot's,
    /// copied there by deploy/server/cartly-cert-hook.sh) and certbot's webroot,
    /// <paramref name="acmeDirectory"/>, both read-only. Both are the parameters' <c>.env</c>
    /// variables (<c>GATEWAY_CERTS_DIR</c>, <c>GATEWAY_ACME_DIR</c>).
    /// </summary>
    public static IResourceBuilder<T> PublishAsEdge<T>(
        this IResourceBuilder<T> gateway,
        IResourceBuilder<ParameterResource> certificatesDirectory,
        IResourceBuilder<ParameterResource> acmeDirectory,
        int httpPort,
        int httpsPort
    )
        where T : IResourceWithEnvironment, IComputeResource
    {
        const string CertificatesMount = "/certs";
        const string AcmeMount = "/acme";
        // Plain strings: an interpolated one would bind to Aspire's ReferenceExpression overload.
        var httpUrl = string.Create(CultureInfo.InvariantCulture, $"http://+:{httpPort}");
        var httpsUrl = string.Create(CultureInfo.InvariantCulture, $"https://+:{httpsPort}");
        return gateway
            .WithEnvironment("Kestrel__Endpoints__Http__Url", httpUrl)
            .WithEnvironment("Kestrel__Endpoints__Https__Url", httpsUrl)
            .WithEnvironment(
                "Kestrel__Endpoints__Https__Certificate__Path",
                $"{CertificatesMount}/fullchain.pem"
            )
            .WithEnvironment(
                "Kestrel__Endpoints__Https__Certificate__KeyPath",
                $"{CertificatesMount}/privkey.pem"
            )
            // certbot --webroot writes its challenges under .well-known/acme-challenge.
            .WithEnvironment(
                "Gateway__AcmeChallengePath",
                AcmeMount + "/.well-known/acme-challenge"
            )
            .PublishAsDockerComposeService(
                (composeService, service) =>
                {
                    service.Ports = [$"80:{httpPort}", $"443:{httpsPort}"];
                    service.Expose = [];
                    service.Volumes.Add(
                        new Volume
                        {
                            Name = "certs",
                            Type = "bind",
                            Source = certificatesDirectory.AsEnvironmentPlaceholder(composeService),
                            Target = CertificatesMount,
                            ReadOnly = true,
                        }
                    );
                    service.Volumes.Add(
                        new Volume
                        {
                            Name = "acme",
                            Type = "bind",
                            Source = acmeDirectory.AsEnvironmentPlaceholder(composeService),
                            Target = AcmeMount,
                            ReadOnly = true,
                        }
                    );
                    // The edge must not trust a client's X-Forwarded-For: Aspire's flag would make
                    // it the client's address, and so the API's rate-limit partition.
                    service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED");
                }
            );
    }

    /// <summary>
    /// Gives the environment's Compose network, the one every service joins, the subnet in
    /// <paramref name="subnet"/> (a CIDR such as <c>172.30.0.0/24</c>), so the API can trust exactly
    /// that network as its proxy's. The subnet is the parameter's <c>.env</c> variable, which the
    /// API's <c>ForwardedHeaders__KnownNetworks__0</c> also reads.
    /// </summary>
    public static IResourceBuilder<DockerComposeEnvironmentResource> WithNetworkSubnet(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose,
        IResourceBuilder<ParameterResource> subnet
    )
    {
        // The network Aspire creates for the environment (DefaultNetworkName only names an
        // external one, which we don't use).
        const string NetworkName = "aspire";
        var variable = subnet.Resource.Name.ToUpperInvariant().Replace('-', '_');
        return compose.ConfigureComposeFile(file =>
        {
            if (!file.Networks.TryGetValue(NetworkName, out var network))
            {
                throw new InvalidOperationException(
                    $"The Compose file has no '{NetworkName}' network."
                );
            }

            network.Ipam = new() { Config = [new() { ["subnet"] = $"${{{variable}}}" }] };
        });
    }

    /// <summary>
    /// When deployed, the provider's SMTP server and sender, as the deployment's parameters
    /// (<c>Parameters:mailserver-hostname</c>, ... in configuration, or environment variables),
    /// with its login: for Resend, the user name <c>resend</c> and an API key, a secret.
    /// </summary>
    public static IResourceBuilder<T> WithMailServerParameters<T>(this IResourceBuilder<T> api)
        where T : IResourceWithEnvironment
    {
        var builder = api.ApplicationBuilder;
        return api.WithEnvironment(
                "Mailserver__Hostname",
                builder.AddParameter("mailserver-hostname")
            )
            .WithEnvironment("Mailserver__Port", builder.AddParameter("mailserver-port"))
            .WithEnvironment(
                "Mailserver__FromAddress",
                builder.AddParameter("mailserver-from-address")
            )
            .WithEnvironment("Mailserver__Security", builder.AddParameter("mailserver-security"))
            .WithEnvironment("Mailserver__Username", builder.AddParameter("mailserver-username"))
            .WithEnvironment(
                "Mailserver__Password",
                builder.AddParameter("mailserver-password", secret: true)
            );
    }
}
