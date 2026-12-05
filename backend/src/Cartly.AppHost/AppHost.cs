using Cartly.AppHost;
using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target of `aspire publish` and `aspire do prepare-compose`: a Docker Compose file
builder.AddDockerComposeEnvironment("compose");

// Postgres, with a persistent data volume, and the application's database.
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

// The API, HTTPS only
var api = builder
    .AddDotnetProject(
        "web",
        "../Cartly.Web/Cartly.Web.csproj",
        options => options.LaunchProfileName = "https"
    )
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithReference(applicationDatabase)
    .WaitFor(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache);

// The Angular app
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci")
    .WithReference(api)
    .WaitFor(api);

if (builder.ExecutionContext.IsRunMode)
{
    // Readiness (Postgres reachable): resources that WaitFor(api) start only once it's ready.
    api.WithHttpHealthCheck("/health", endpointName: "https")
        .WithEnvironment("WebApp__Url", frontend.GetEndpoint("https"))
        .WithMailpit();
    frontend.WithDevelopmentCertificate();
}
else
{
    api.WithMailServerParameters()
        .WithEnvironment("WebApp__Url", builder.AddParameter("webapp-url"));
}

if (builder.Environment.IsDevelopment())
{
    var developmentJwtSigningKey = builder.AddParameter(
        "jwt-signing-key",
        new GenerateParameterDefault
        {
            MinLength = 44,
            Special = false
        },
        secret: true);

    api.WithEnvironment(
        "Authentication__Jwt__SigningKey",
        developmentJwtSigningKey);
}
else
{
    var jwtSigningKey = builder.AddParameter(
        "jwt-signing-key",
        secret: true);

    api.WithEnvironment(
        "Authentication__Jwt__SigningKey",
        jwtSigningKey);
}

builder.Build().Run();
