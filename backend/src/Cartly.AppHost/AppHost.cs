using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// The deployment target of `aspire publish` and `aspire do prepare-compose`: a Docker Compose
// file with every resource below as a service (docs/content/guides/deploying.md).
builder.AddDockerComposeEnvironment("compose");

// Add Postgre SQL Server container
var postgres = builder
    .AddPostgres("postgres")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

// Add the database
var applicationDatabase = postgres.AddDatabase("cartly");

// Redis: HybridCache's distributed (L2) cache, shared by every API instance so cache entries and
// invalidations reach all of them (ADR 017). Persistent, with a data volume, so the container and
// its entries outlive an AppHost run; Redis Insight (its own resource) browses the keys.
var cache = builder
    .AddRedis("cache")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithRedisInsight();

// The API project, linked to the database and the cache. HTTPS only (its "https" launch profile),
// with the ASP.NET Core development certificate (ADR 016).
//
// What the AppHost passes the API is only what depends on this composition: connection strings
// (WithReference), the Angular app's address and the SMTP server (WithEnvironment, below), and
// outside Development the deployment's values (AddParameter). Everything else, development defaults
// included (the sender address, loopback as a known proxy), is the API's own configuration, in
// Cartly.Web/appsettings.Development.json.
// AddProject is obsolete in Aspire 17 (AddDotnetProject replaces it), but still supported with
// the AppHost SDK this project keeps for now; see the note in Cartly.AppHost.csproj.
#pragma warning disable CS0618
var api = builder
    .AddProject<Projects.Cartly_Web>("web", launchProfileName: "https")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithReference(applicationDatabase)
    .WaitFor(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache)
    // Readiness (Postgres reachable): resources that WaitFor(api) start only once it's ready.
    .WithHttpHealthCheck("/health", endpointName: "https");
#pragma warning restore CS0618

// The Angular dev server is the browser's single origin: its proxy (frontend/proxy.conf.mjs)
// forwards /api to the Web API, found through the services__web__https__0 variable that
// WithReference(api) sets. Same origin, so there is no CORS. Both legs are HTTPS: ng serve gets
// the development certificate's files as arguments, and Node trusts the certificate when the
// proxy connects to the API (ADR 016).
var frontend = builder
    .AddJavaScriptApp("angular", "../../../frontend", runScriptName: "start")
    .WithNpm(installCommand: "ci")
    .WithReference(api)
    .WaitFor(api)
    // Published, the app is its `ng build` output served by a YARP container, never ng serve.
    // Caddy (below) sends /api to the API itself, so the API sees one proxy and the caller's
    // address (the rate limiter partitions by it, ADR 014).
    .PublishAsStaticWebsite(options => options.OutputPath = "dist/frontend/browser");

if (builder.ExecutionContext.IsRunMode)
{
    // ng serve over HTTPS with the development certificate (ADR 016).
#pragma warning disable ASPIRECERTIFICATES001 // Aspire's HTTPS certificate APIs are experimental.
    frontend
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
        .WithDeveloperCertificateTrust(true)
        .WithHttpHealthCheck("/", endpointName: "https")
        .WithExternalHttpEndpoints();
#pragma warning restore ASPIRECERTIFICATES001

    // Account emails (confirmation, password reset, invitations) link to the Angular app's pages.
    api.WithEnvironment("WebApp__Url", frontend.GetEndpoint("https"));
}
else
{
    // The static website's YARP serves plain HTTP on 5000 inside the Compose network; Caddy is
    // the only way in from outside.
    frontend.WithHttpEndpoint(targetPort: 5000, name: "http");

    // The site's domain, such as cartly.example.com: Caddy gets its certificate for it, and the
    // API's emailed links point at it.
    var siteAddress = builder.AddParameter("site-address");
    api.WithEnvironment("WebApp__Url", ReferenceExpression.Create($"https://{siteAddress}"));

    // Caddy is the deployment's single origin: the TLS certificate for the site's domain, the
    // security headers, /api to the API (prefix stripped) and everything else to the static
    // website, configured by the Caddyfile beside this file. Locally the Angular dev server is the
    // origin instead.
    builder
        .AddContainer("caddy", "caddy", "2.10")
        .WithBindMount("Caddyfile", "/etc/caddy/Caddyfile", isReadOnly: true)
        .WithVolume("caddy-data", "/data") // the certificates, kept across restarts
        .WithHttpEndpoint(port: 80, targetPort: 80, name: "http")
        .WithHttpsEndpoint(port: 443, targetPort: 443, name: "https")
        .WithExternalHttpEndpoints()
        .WithEnvironment("SITE_ADDRESS", siteAddress)
        .WithEnvironment(
            "API_UPSTREAM",
            api.GetEndpoint("http").Property(EndpointProperty.HostAndPort)
        )
        .WithEnvironment(
            "APP_UPSTREAM",
            frontend.GetEndpoint("http").Property(EndpointProperty.HostAndPort)
        )
        .WaitFor(api)
        .WaitFor(frontend);
}

if (builder.Environment.IsDevelopment())
{
    // Development SMTP catcher: the API's emails (IEmailSender, such as the welcome email) go
    // here, and can be read in Mailpit's web UI (the "mailpit" resource's http endpoint).
    var mailpit = builder.AddMailPit("mailpit", httpPort: 8025, smtpPort: 1025);

    var smtp = mailpit.GetEndpoint("smtp");
    api.WithEnvironment("Mailserver__Hostname", smtp.Property(EndpointProperty.Host))
        .WithEnvironment("Mailserver__Port", smtp.Property(EndpointProperty.Port))
        .WaitFor(mailpit);

    // The key that signs the bearer tokens (ADR 018): a random one per run, so there is no
    // development key to leak into production; tokens don't survive a restart.
    var developmentJwtSigningKey = builder.AddParameter(
        "jwt-signing-key",
        new GenerateParameterDefault { MinLength = 44, Special = false },
        secret: true
    );
    api.WithEnvironment("Authentication__Jwt__SigningKey", developmentJwtSigningKey);
}
else
{
    // The SMTP server the API's emails (IEmailSender) go to, and their sender: the deployment's
    // values, as parameters (Parameters:mailserver-hostname, ... in configuration, or environment
    // variables).
    var mailserverHostname = builder.AddParameter("mailserver-hostname");
    var mailserverPort = builder.AddParameter("mailserver-port");
    var mailserverFromAddress = builder.AddParameter("mailserver-from-address");
    // The provider's SMTP login (for Resend: the user name `resend` and an API key), sent only
    // over TLS (MimeKitEmailSender.SocketOptionsFor).
    var mailserverUsername = builder.AddParameter("mailserver-username");
    var mailserverPassword = builder.AddParameter("mailserver-password", secret: true);

    api.WithEnvironment("Mailserver__Hostname", mailserverHostname)
        .WithEnvironment("Mailserver__Port", mailserverPort)
        .WithEnvironment("Mailserver__FromAddress", mailserverFromAddress)
        .WithEnvironment("Mailserver__Username", mailserverUsername)
        .WithEnvironment("Mailserver__Password", mailserverPassword);

    // The key that signs the bearer tokens (ADR 018), a secret.
    var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);
    api.WithEnvironment("Authentication__Jwt__SigningKey", jwtSigningKey);
}

builder.Build().Run();
