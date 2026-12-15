using Aspire.Hosting.EntityFrameworkCore;
using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;
using Cartly.AppHost.Extensions;
using Yarp.ReverseProxy.Transforms;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target of `aspire publish` and `aspire do prepare-compose`: a Docker Compose file
// the server runs on its own, with the gateway (YARP) as its only public service.
var compose = builder.AddDockerComposeEnvironment("compose");

// Postgres, with a persistent data volume, and the application's database. On a server, the
// migration bundle creates the database.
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
    .WaitFor(cache);

// Applies the EF Core migrations, then exits: a migration bundle in a container, which the API
// waits for in the Compose file. Publish mode only, for now: in Aspire 17.0.1 an API that waits
// for its EF migrations resource starts without its reference-derived environment (Mailpit's host
// and port) and fails its options validation (microsoft/aspire#18860, fixed by
// microsoft/aspire#20198 after 17.0.1), so locally the API migrates the database itself (below).
// Declared here, before the Angular app, because the Compose file lists services in declaration
// order and deploy.sh refuses a release whose Compose file differs from the server's.
IResourceBuilder<EFMigrationResource>? migrations = null;
if (!builder.ExecutionContext.IsRunMode)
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
    api.WaitForCompletion(migrations);
}

// The Angular app
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci");

if (builder.ExecutionContext.IsRunMode)
{
    // A development SMTP catcher: its web UI shows every email the API sends.
    var mailpit = builder.AddMailPit("mailpit");
    var smtp = mailpit.GetEndpoint("smtp");

    // Locally the API migrates the database itself on startup, as it does in Development
    // (DatabaseConfigurations.StartDatabase), until an Aspire release fixes the migrations
    // resource above in run mode.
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
    // The images go to a registry (`aspire do push`); the server only pulls them. Its address and
    // repository are the deployment's (Parameters:registry-endpoint, e.g. ghcr.io, and
    // registry-repository, e.g. andregabrielmelo/cartly). The tag is Deployment:ImageTag
    // (Deployment__ImageTag=<commit>), so each release can be rolled back.
    var registryEndpoint = builder.AddParameter("registry-endpoint");
    var registryRepository = builder.AddParameter("registry-repository");

    var registry = builder.AddContainerRegistry(
        "container-registry",
        registryEndpoint,
        registryRepository
    );

    var imageTag = builder.Configuration["Deployment:ImageTag"];
    if (string.IsNullOrWhiteSpace(imageTag))
    {
        throw new InvalidOperationException(
            "Missing configuration 'Deployment:ImageTag'. "
                + "Set Deployment__ImageTag to the Git commit SHA."
        );
    }

    // The gateway's HTTPS port inside its container, which Kestrel listens on, published as the
    // server's 443. The only published port; Aspire chooses the others.
    const int GatewayContainerPort = 8443;

    // The Compose network's subnet (COMPOSE_SUBNET), and the one network the API takes
    // X-Forwarded-For, -Proto and -Prefix from: the gateway reaches it from there. Without it the
    // API sees every request as plain HTTP from the gateway, so antiforgery refuses to issue
    // tokens and every client shares one rate-limit partition.
    var composeSubnet = builder.AddParameter("compose-subnet");
    compose.WithNetworkSubnet(composeSubnet);

    api.WithMailServerParameters()
        .WithEnvironment("WebApp__Url", builder.AddParameter("webapp-url"))
        .WithEnvironment("ForwardedHeaders__KnownNetworks__0", composeSubnet)
        .WithContainerRegistry(registry)
        .WithRemoteImageTag(imageTag)
        .PublishAsDockerComposeService(
            (_, service) =>
                // Aspire's flag adds a second forwarded-headers middleware; the API's own
                // (ForwardedHeaders settings) is the one that decides whom to trust.
                service.Environment.Remove("ASPNETCORE_FORWARDEDHEADERS_ENABLED")
        );

    migrations!.WithContainerRegistry(registry).WithRemoteImageTag(imageTag);

    // The production build, served by a small static-site container. The gateway routes /api to
    // the API itself, so the site proxies nothing.
    frontend
        .PublishAsStaticWebsite(options => options.OutputPath = "dist/frontend/browser")
        // The lock file is npm 12's (package.json's packageManager): the default node:22 image's
        // npm 10 refuses it in `npm ci`; Node 24's npm 11 takes it.
        .WithDockerfileBaseImage(buildImage: "node:24-slim")
        // The gateway's routes resolve the site through an http endpoint, but the one
        // PublishAsStaticWebsite declares comes out as tcp (WithHttpEndpoint's too), and publishing
        // fails ("Cannot find a http or https endpoint"). Aspire still chooses the port (5000).
        .WithEndpoint("http", endpoint => endpoint.UriScheme = "http")
        .WithContainerRegistry(registry)
        .WithRemoteImageTag(imageTag);

    var certificateDirectory = builder.Configuration["Deployment:CertificateDirectory"]
        ?? throw new InvalidOperationException(
            "Deployment:CertificateDirectory must be configured."
        );

    // The only public service: TLS, the routes and the security headers. Proxying the app too,
    // rather than serving its files here, puts the headers on index.html: YARP's transforms reach
    // only proxied responses. The order makes /api win, and only extensionless paths (the app's
    // routes) fall back to index.html, so a missing file stays a 404.
    builder
        .AddYarp("gateway")
        .WithHttpsEndpoint(port: 443, targetPort: GatewayContainerPort, name: "https")
        // External: published on the server's port 443, on every interface. YARP's own http
        // endpoint stays internal (WithExternalHttpEndpoints would publish it too).
        .WithEndpoint("https", endpoint => endpoint.IsExternal = true)
        .WithConfiguration(yarp =>
        {
            yarp.AddRoute("/api/{**catch-all}", api)
                .WithTransformPathRemovePrefix("/api")
                // YARP's own prefix is the request's PathBase, empty here: send the stripped one.
                .WithTransformXForwarded(
                    "X-Forwarded-",
                    ForwardedTransformActions.Set,
                    xPrefix: ForwardedTransformActions.Off
                )
                // Set, not appended to a prefix the client sent.
                .WithTransformRequestHeader("X-Forwarded-Prefix", "/api", append: false)
                .WithSecurityHeaders()
                .WithOrder(0);
            yarp.AddRoute("/{**path:nonfile}", frontend)
                .WithTransformPathSet("/index.html")
                .WithSecurityHeaders()
                .WithOrder(1);
            yarp.AddRoute("/{**catch-all}", frontend).WithSecurityHeaders().WithOrder(2);
        })
        .WithHttpsCertificateFiles(GatewayContainerPort, certificateDirectory);
#pragma warning restore ASPIRECOMPUTE003, ASPIREPIPELINES003
}

builder.Build().Run();
