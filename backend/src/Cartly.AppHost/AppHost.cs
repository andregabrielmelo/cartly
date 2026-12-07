using Cartly.AppHost;
using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target of `aspire publish` and `aspire do prepare-compose`: a Docker Compose file
// the server runs on its own, with the gateway as its edge (docs/content/guides/deploying.md).
var compose = builder.AddDockerComposeEnvironment("compose");

// Postgres, with a persistent data volume, and the application's database.
var postgres = builder
    .AddPostgres("postgres")
    .WithEnvironment("POSTGRES_DB", "cartly")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var applicationDatabase = postgres.AddDatabase("cartly");

// Redis: HybridCache's distributed (L2) cache, shared by every API instance
var cache = builder
    .AddRedis("cache")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithRedisInsight();

// Applies the EF Core migrations, then exits. The API starts only once it has succeeded, so a new
// deployment never runs against an old schema (docs/content/guides/deploying.md).
var migrations = builder
    .AddDotnetProject("migrations", "../Cartly.MigrationService/Cartly.MigrationService.csproj")
    .WithReference(applicationDatabase)
    .WaitFor(applicationDatabase);

// The API, HTTPS only
var api = builder
    .AddDotnetProject("web", "../Cartly.Web/Cartly.Web.csproj", options =>
        options.LaunchProfileName = "https"
    )
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithReference(applicationDatabase)
    .WaitFor(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache)
    .WaitForCompletion(migrations);

// The Angular app
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci");

if (builder.ExecutionContext.IsRunMode)
{
    // Readiness (Postgres reachable): resources that WaitFor(api) start only once it's ready.
    api.WithHttpHealthCheck("/health", endpointName: "https")
        .WithEnvironment("WebApp__Url", frontend.GetEndpoint("https"))
        .WithMailpit();
    // ng serve proxies /api to the API (frontend/proxy.conf.mjs); when deployed, the gateway does.
    frontend.WithReference(api).WaitFor(api).WithDevelopmentCertificate();
}
else
{
#pragma warning disable ASPIRECOMPUTE003, ASPIREPIPELINES003 // Aspire's registry and image tag APIs are experimental.
    // The images go to a registry (`aspire do push`); the server only pulls them. The tag is
    // Deployment:ImageTag (Deployment__ImageTag=<commit>), so each release can be rolled back.
    var registry = builder.AddContainerRegistry(
        "registry",
        builder.AddParameter("registry-endpoint"),
        builder.AddParameter("registry-repository")
    );

    var imageTag = builder.Configuration["Deployment:ImageTag"];
    if (string.IsNullOrWhiteSpace(imageTag))
    {
        throw new InvalidOperationException(
            "Missing configuration 'Deployment:ImageTag'. "
                + "Set Deployment__ImageTag to the Git commit SHA."
        );
    }

    // The ports inside the containers: the API's own, and the gateway's, which the .NET image's
    // non-root user can't bind as 80 and 443.
    const int WebContainerPort = 8080;
    const int GatewayHttpPort = 8080;
    const int GatewayHttpsPort = 8443;

    // The Compose network's subnet, and the one network the API trusts X-Forwarded-For from: the
    // gateway's.
    var composeSubnet = builder.AddParameter("compose-subnet");
    compose
        .WithDashboard(dashboard =>
            dashboard.PublishOnLoopback(builder.AddParameter("dashboard-host-port"), 18888)
        )
        .WithNetworkSubnet(composeSubnet);

    api.WithMailServerParameters()
        .WithEnvironment("WebApp__Url", builder.AddParameter("webapp-url"))
        .WithEnvironment("ForwardedHeaders__KnownNetworks__0", composeSubnet)
        .WithEndpoint("http", endpoint => endpoint.TargetPort = WebContainerPort)
        .WithContainerRegistry(registry)
        .WithRemoteImageTag(imageTag)
        // Reached only through the gateway, on the Compose network: no port on the host.
        .PublishAsDockerComposeService(
            (_, service) =>
            {
                service.Ports = [];
                // Expose only documents ports, and Aspire lists the https endpoint the container
                // doesn't serve (a WEB_PORT variable nothing sets).
                service.Expose = [];
                // Aspire's flag adds a second forwarded-headers middleware that trusts every
                // proxy; the API's own (ForwardedHeaders settings) trusts only the subnet.
                service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED");
            }
        );

    migrations.WithContainerRegistry(registry).WithRemoteImageTag(imageTag);

    // The production build, only built: its files go into the gateway's image.
    frontend
        // The lock file is npm 12's (package.json's packageManager): the default node:22 image's
        // npm 10 refuses it in `npm ci`; Node 24's npm 11 takes it.
        .WithDockerfileBaseImage(buildImage: "node:24-slim")
        // Angular's output folder, not the default /app/dist, which would nest it in wwwroot.
        .ClearContainerFilesSources()
        .WithContainerFilesSource("/app/dist/frontend/browser");

    // The edge (ADR 033): TLS, the security headers, the Angular app's files and /api to the API.
    builder
        .AddDotnetProject("gateway", "../Cartly.Gateway/Cartly.Gateway.csproj")
        // The API's plain HTTP endpoint only: inside the Compose network, TLS ends at the gateway.
        .WithReference(api.GetEndpoint("http"))
        .WaitFor(api)
        .PublishWithContainerFiles(frontend, "./wwwroot")
        .WithContainerRegistry(registry)
        .WithRemoteImageTag(imageTag)
        .PublishAsEdge(
            builder.AddParameter("gateway-certs-dir"),
            builder.AddParameter("gateway-acme-dir"),
            GatewayHttpPort,
            GatewayHttpsPort
        );
#pragma warning restore ASPIRECOMPUTE003, ASPIREPIPELINES003
}

if (builder.Environment.IsDevelopment())
{
    var developmentJwtSigningKey = builder.AddParameter(
        "jwt-signing-key",
        new GenerateParameterDefault { MinLength = 44, Special = false },
        secret: true
    );

    api.WithEnvironment("Authentication__Jwt__SigningKey", developmentJwtSigningKey);
}
else
{
    var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

    api.WithEnvironment("Authentication__Jwt__SigningKey", jwtSigningKey);
}

builder.Build().Run();
