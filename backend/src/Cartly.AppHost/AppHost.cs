using Cartly.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target of `aspire publish` and `aspire do prepare-compose`: a Docker Compose file
// the server runs on its own, behind its nginx (docs/content/guides/deploying.md).
var compose = builder.AddDockerComposeEnvironment("compose");

// Postgres, with a persistent data volume, and the application's database. Locally, AddDatabase
// creates it; on a server the AppHost doesn't run, and the migrations worker creates it instead
// (MigrateAsync creates a missing database before applying the migrations).
var postgres = builder
    .AddPostgres("postgres")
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

// Signs the bearer tokens (ADR 018). Generated locally; on a server, JWT_SIGNING_KEY in .env
// (`aspire do prepare-compose` generates one when it's empty).
var jwtSigningKey = builder.AddParameter(
    "jwt-signing-key",
    new GenerateParameterDefault { MinLength = 44, Special = false },
    secret: true
);

// The API, HTTPS only. Its environment comes from its launch profile locally (Development) and
// defaults to Production in a container. The database is ready once the migrations are.
var api = builder
    .AddDotnetProject("web", "../Cartly.Web/Cartly.Web.csproj")
    .WithEnvironment("Authentication__Jwt__SigningKey", jwtSigningKey)
    .WithReference(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache)
    .WaitForCompletion(migrations);

// The Angular app
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci");

if (builder.ExecutionContext.IsRunMode)
{
    // A development SMTP catcher: its web UI shows every email the API sends.
    var mailpit = builder.AddMailPit("mailpit");
    var smtp = mailpit.GetEndpoint("smtp");

    // Readiness (Postgres reachable): resources that WaitFor(api) start only once it's ready.
    api.WithHttpHealthCheck("/health", endpointName: "https")
        .WithEnvironment("WebApp__Url", frontend.GetEndpoint("https"))
        .WithEnvironment("Mailserver__Hostname", smtp.Property(EndpointProperty.Host))
        .WithEnvironment("Mailserver__Port", smtp.Property(EndpointProperty.Port))
        .WaitFor(mailpit);
    // ng serve proxies /api to the API (frontend/proxy.conf.mjs); when deployed, nginx does.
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

    // The ports inside the containers, never published as is: the API's own, and the one Aspire's
    // static-site container listens on.
    const int WebContainerPort = 8080;
    const int StaticSiteContainerPort = 5000;

    // The Compose network's subnet, and the one network the API trusts X-Forwarded-For from:
    // nginx on the host reaches the containers through Docker's port mapping, from that network.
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
        .PublishOnLoopback(builder.AddParameter("web-host-port"), WebContainerPort)
        .PublishAsDockerComposeService(
            (_, service) =>
                // Aspire's flag adds a second forwarded-headers middleware that trusts every
                // proxy; the API's own (ForwardedHeaders settings) trusts only the subnet.
                service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED")
        );

    migrations.WithContainerRegistry(registry).WithRemoteImageTag(imageTag);

    // The production build, served by a small static-site container. nginx routes /api to the
    // API itself, so the site proxies nothing.
    frontend
        .PublishAsStaticWebsite(options => options.OutputPath = "dist/frontend/browser")
        // The lock file is npm 12's (package.json's packageManager): the default node:22 image's
        // npm 10 refuses it in `npm ci`; Node 24's npm 11 takes it.
        .WithDockerfileBaseImage(buildImage: "node:24-slim")
        .WithHttpEndpoint(targetPort: StaticSiteContainerPort, name: "http")
        .WithContainerRegistry(registry)
        .WithRemoteImageTag(imageTag)
        .PublishOnLoopback(builder.AddParameter("angular-host-port"), StaticSiteContainerPort);
#pragma warning restore ASPIRECOMPUTE003, ASPIREPIPELINES003
}

builder.Build().Run();
