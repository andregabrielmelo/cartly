using Aspire.Hosting.EntityFrameworkCore;
using Cartly.AppHost.Extensions;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target (Deployment:Target): the server's Docker Compose file, unless it's "azure"
// (ADR 050). Running locally is the same for both.
var deployToAzure =
    !builder.ExecutionContext.IsRunMode
    && string.Equals(
        builder.Configuration["Deployment:Target"],
        "azure",
        StringComparison.OrdinalIgnoreCase
    );

// Postgres and the application's database: a container with a persistent data volume, or Azure's
// managed server. It signs in with a password on both, so the API connects the same way.
IResourceBuilder<IResourceWithConnectionString> applicationDatabase = deployToAzure
    ? builder
        .AddAzurePostgresFlexibleServer("postgres")
        .WithPasswordAuthentication()
        .AddDatabase("cartly")
    : builder
        .AddPostgres("postgres")
        .WithDataVolume()
        .WithLifetime(ContainerLifetime.Persistent)
        .AddDatabase("cartly");

// Redis: HybridCache's distributed (L2) cache, shared by every API instance
var cache = builder.AddRedis("cache").WithLifetime(ContainerLifetime.Persistent).WithRedisInsight();

// RabbitMQ: the queue the API sends its emails through (ADR 049). RabbitMQ keeps its data in a
// folder named after its node, by default the container's host name, which changes whenever Compose
// recreates the container: a fixed node name keeps the queued emails.
var messaging = builder
    .AddRabbitMQ("messaging")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithEnvironment("RABBITMQ_NODENAME", "messaging@localhost");

// No volumes on Azure: there they are network file shares, which neither store is made for. The
// cache fills itself again; emails still queued when RabbitMQ's container is replaced are lost.
if (!deployToAzure)
{
    cache.WithDataVolume();
    messaging.WithDataVolume();
}

// Signs the bearer tokens (ADR 018). Generated locally; on a server, JWT_SIGNING_KEY in .env
// (`aspire do prepare-compose` generates one when it's empty).
var jwtSigningKey = builder.AddParameter(
    "jwt-signing-key",
    new GenerateParameterDefault { MinLength = 44, Special = false },
    secret: true
);

// Hashes the invitation tokens (ADR 021). Generated locally; on a server, TOKEN_HASHING_KEY in
// .env. Changing it makes every open invitation unusable, so keep the server's.
var tokenHashingKey = builder.AddParameter(
    "token-hashing-key",
    new GenerateParameterDefault { MinLength = 44, Special = false },
    secret: true
);

var api = builder.AddDotnetProject("web", "../Cartly.Web/Cartly.Web.csproj");

// The API, HTTPS only.
api.WithEnvironment("Authentication__Jwt__SigningKey", jwtSigningKey)
    .WithEnvironment("TokenHashing__Key", tokenHashingKey)
    .WithReference(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(messaging)
    .WaitFor(messaging);

// Applies the EF Core migrations, then exits: a migration bundle in a container, which the API
// waits for in the Compose file. Publish mode only, for now: up to Aspire 17.0.2 an API that waits
// for its EF migrations resource starts without its reference-derived environment (its connection
// strings, Mailpit's host and port) and fails at startup (microsoft/aspire#18860, fixed by
// microsoft/aspire#20198, planned for 17.1), so locally the API migrates the database itself.
// Declared here, before the Angular app, because the Compose file lists services in declaration
// order and deploy.sh refuses a release whose Compose file differs from the server's.
// On Azure the API migrates the database itself too: a container that exits is restarted there.
IResourceBuilder<EFMigrationResource>? migrations = null;
if (!builder.ExecutionContext.IsRunMode && !deployToAzure)
{
    migrations = api.AddEFMigrations("migrations")
        .WithMigrationsProject("../Cartly.Infrastructure/Cartly.Infrastructure.csproj")
        .WithReference(applicationDatabase)
        .WaitFor(applicationDatabase)
        .RunDatabaseUpdateOnStart()
        // The default image falls back to .NET 10's runtime; the projects target .NET 11.
        .PublishAsMigrationBundle(
            publishContainer: true,
            baseImage: "mcr.microsoft.com/dotnet/aspnet:11.0"
        )
        .PublishAsDockerComposeService((_, service) => service.Restart = "no");

    // In Compose, `depends_on: condition: service_completed_successfully`: WaitFor would only
    // wait for the bundle to start.
    api.WaitForCompletion(migrations);
}

// The Angular app
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci");

if (builder.ExecutionContext.IsRunMode)
{
    // RabbitMQ's web page, to look into the queues.
    messaging.WithManagementPlugin();

    // A development SMTP catcher: its web UI shows every email the API sends.
    var mailpit = builder.AddMailPit("mailpit");
    var smtp = mailpit.GetEndpoint("smtp");

    // Locally the API migrates the database itself on startup, as it does in Development
    // (DatabaseConfigurations.StartDatabase), until an Aspire release fixes the migrations
    // resource in run mode.
    api.WaitFor(applicationDatabase);

    // Readiness (Postgres reachable): resources that WaitFor(api) start only once it's ready.
    api.WithHttpHealthCheck("/health", endpointName: "https")
        .WithEnvironment("WebApp__Url", frontend.GetEndpoint("https"))
        .WithEnvironment("Mailserver__Hostname", smtp.Property(EndpointProperty.Host))
        .WithEnvironment("Mailserver__Port", smtp.Property(EndpointProperty.Port))
        .WaitFor(mailpit);

    // ng serve proxies /api to the API (frontend/proxy.conf.mjs); when deployed, the gateway does.
    frontend.WithReference(api).WaitFor(api).WithDevelopmentCertificate();
}
else
{
#pragma warning disable ASPIRECOMPUTE003, ASPIREPIPELINES003 // Aspire's registry and image tag APIs are experimental.
    api.WithEnvironment("Mailserver__Hostname", builder.AddParameter("mailserver-hostname"))
        .WithEnvironment("Mailserver__Port", builder.AddParameter("mailserver-port"))
        .WithEnvironment("Mailserver__FromAddress", builder.AddParameter("mailserver-from-address"))
        .WithEnvironment("Mailserver__Security", builder.AddParameter("mailserver-security"))
        .WithEnvironment("Mailserver__Username", builder.AddParameter("mailserver-username"))
        .WithEnvironment(
            "Mailserver__Password",
            builder.AddParameter("mailserver-password", secret: true)
        );

    // The production build, served by a small static-site container. The gateway routes /api to
    // the API itself, so the site proxies nothing.
    frontend
        .PublishAsStaticWebsite(options => options.OutputPath = "dist/frontend/browser")
        // The lock file is npm 12's: the default node:22 image's npm 10 refuses it in `npm ci`.
        .WithDockerfileBaseImage(buildImage: "node:24-slim")
        // The endpoint PublishAsStaticWebsite declares comes out as tcp, and publishing fails
        // ("Cannot find a http or https endpoint"). Aspire still chooses the port (5000).
        .WithEndpoint("http", endpoint => endpoint.UriScheme = "http");

    // The one public service: it routes /api and the app, and sets the security headers.
    var gateway = builder.AddYarp("gateway").WithCartlyRoutes(api, frontend);

    if (deployToAzure)
    {
        builder.AddAzureContainerAppEnvironment("azure");

        api.WithEnvironment("WebApp__Url", gateway.GetEndpoint("http"))
            .WithEnvironment("Database__ApplyMigrationsOnStartup", "true")
            .WithEnvironment(
                "ForwardedHeaders__KnownNetworks__0",
                AzureExtensions.ContainerAppsNetwork
            )
            .PublishAsAzureContainerApp(AzureExtensions.RemoveForwardedHeadersFlag)
            .PublishAsAzureContainerApp(AzureExtensions.SmallestSize(scaleToZero: true));
        frontend.PublishAsAzureContainerApp(AzureExtensions.SmallestSize(scaleToZero: true));
        gateway
            .WithExternalHttpEndpoints()
            .PublishAsAzureContainerApp(AzureExtensions.SmallestSize(scaleToZero: true));

        // Reached over TCP, which wakes nothing up: they stay on.
        cache.PublishAsAzureContainerApp(AzureExtensions.SmallestSize(scaleToZero: false));
        messaging.PublishAsAzureContainerApp(AzureExtensions.SmallestSize(scaleToZero: false));
    }
    else
    {
        var compose = builder.AddDockerComposeEnvironment("compose");

        // The registry's endpoint (Parameters:registry-endpoint, e.g. ghcr.io)
        var registryEndpoint = builder.AddParameter("registry-endpoint");

        // The registry's repository (Parameters:registry-repository, e.g. andregabrielmelo/cartly)
        var registryRepository = builder.AddParameter("registry-repository");

        // The registry to push the images to, and the repository to push them under.
        var registry = builder.AddContainerRegistry(
            "container-registry",
            registryEndpoint,
            registryRepository
        );

        // The image tag to push the images under (Deployment:ImageTag, the Git commit SHA), so each
        // release can be rolled back. Required: no fallback to "latest".
        var imageTag = builder.Configuration["Deployment:ImageTag"] ?? "latest";
        if (string.IsNullOrWhiteSpace(imageTag))
        {
            throw new InvalidOperationException(
                "Missing configuration 'Deployment:ImageTag'. Set Deployment__ImageTag to the Git commit SHA."
            );
        }

        // The Compose network's subnet (COMPOSE_SUBNET), and the one network the API takes
        // X-Forwarded-For, -Proto and -Prefix from: the gateway reaches it from there, and the shared
        // nginx reaches the gateway from that network's gateway address (Docker's port mapping).
        // Without it the API sees every request as plain HTTP from the gateway, so antiforgery refuses
        // to issue tokens and every client shares one rate-limit partition.
        var composeSubnet = builder.AddParameter("compose-subnet");

        // The Compose file reads the parameter from .env, where Aspire names it COMPOSE_SUBNET: a
        // Compose variable can't have a hyphen (`$compose-subnet` would be `$compose`, then "-subnet").
        const string NetworkName = "aspire";
        var subnetVariable = composeSubnet.Resource.Name.ToUpperInvariant().Replace('-', '_');
        compose.ConfigureComposeFile(file =>
        {
            if (!file.Networks.TryGetValue(NetworkName, out var network))
            {
                throw new InvalidOperationException(
                    $"The Compose file has no '{NetworkName}' network."
                );
            }

            network.Ipam = new() { Config = [new() { ["subnet"] = $"${{{subnetVariable}}}" }] };
        });

        migrations!.WithContainerRegistry(registry).WithRemoteImageTag(imageTag);

        api.WithEnvironment("WebApp__Url", builder.AddParameter("webapp-url"))
            .WithEnvironment("ForwardedHeaders__KnownNetworks__0", composeSubnet)
            .WithContainerRegistry(registry)
            .WithRemoteImageTag(imageTag)
            .PublishAsDockerComposeService(
                (_, service) =>
                    // Aspire's flag adds a second forwarded-headers middleware that trusts every
                    // peer; the API's own (ForwardedHeaders settings) is the one that decides whom
                    // to trust.
                    service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED")
            );
        frontend.WithContainerRegistry(registry).WithRemoteImageTag(imageTag);

        // Behind the server's shared nginx (ADR 043), which terminates TLS for every site on the
        // server: plain HTTP on the host's 127.0.0.1:8080 only, where nginx proxies
        // cartly.andremelo.me.
        gateway.PublishOnLoopback(hostPort: 8080);
    }
#pragma warning restore ASPIRECOMPUTE003, ASPIREPIPELINES003
}

builder.Build().Run();
