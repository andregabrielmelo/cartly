using Cartly.Gateway;
using Cartly.ServiceDefaults;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

// The production edge (ADR 033): TLS, the security headers, compression, the Angular app's files
// (copied into wwwroot when the image is built) and /api, stripped, to the API.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.ConfigureHttpsDefaults(TlsConfiguration.Apply);
});

builder
    .Services.AddOptions<GatewaySettings>()
    .Bind(builder.Configuration.GetSection(GatewaySettings.SectionName))
    .Validate(
        settings =>
            settings.AcmeChallengePath is null || Directory.Exists(settings.AcmeChallengePath),
        "Gateway:AcmeChallengePath must be an existing folder."
    )
    .ValidateOnStart();

// The public port, whatever port the container listens on; 308 keeps the method.
builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = 443;
    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
});

// Compressing HTTPS is safe from BREACH here: the session cookie is SameSite=Strict, so another
// site can't have the browser fetch a signed-in response to measure (ADR 033).
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([
        "image/svg+xml",
        "application/problem+json",
    ]);
});

// Routes and the cluster are in appsettings.json; http://web resolves through Aspire's service
// discovery (services__web__http__0).
builder
    .Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

// Let's Encrypt asks over plain HTTP, so challenges are answered before the HTTPS redirect.
var acmeChallengePath = app
    .Services.GetRequiredService<IOptions<GatewaySettings>>()
    .Value.AcmeChallengePath;
if (acmeChallengePath is not null)
{
    app.UseStaticFiles(
        new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(acmeChallengePath),
            RequestPath = "/.well-known/acme-challenge",
            ServeUnknownFileTypes = true, // the tokens have no extension
            DefaultContentType = "text/plain",
        }
    );
}

app.UseHttpsRedirection();
app.UseMiddleware<EdgeHeadersMiddleware>();
app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = StaticFileCachePolicy.Apply });

// After the files: otherwise routing runs first, the fallback matches extensionless paths (an ACME
// token) and static files, which skip a request that already has an endpoint, never serve them.
app.UseRouting();

// FastEndpoints 8.3+ maps this outside its pipeline, anonymously, listing every route (ADR 012).
app.Map("/api/_test_url_cache_/{**rest}", () => Results.NotFound());
app.MapReverseProxy();

// The app's routes (/lists/…, /invite) get index.html; a path with an extension (/missing.js)
// keeps its 404.
app.MapFallbackToFile(
    "index.html",
    new StaticFileOptions { OnPrepareResponse = StaticFileCachePolicy.Apply }
);

app.MapDefaultEndpoints();

await app.RunAsync();

// Public, so the tests can host it (WebApplicationFactory<Program>).
public partial class Program { }
