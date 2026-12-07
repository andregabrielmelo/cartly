using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

[assembly: AssemblyFixture(typeof(Cartly.GatewayTests.GatewayFixture))]

namespace Cartly.GatewayTests;

/// <summary>
/// The gateway, hosted in memory with a web root standing in for the Angular build and an ACME
/// folder, in front of a stand-in API: a real Kestrel server on loopback, since YARP forwards over
/// HTTP. The stand-in echoes what it received and sends headers the gateway must replace, as the
/// API does (its HSTS, Kestrel's Server).
/// </summary>
public sealed class GatewayFixture : IAsyncDisposable
{
    public const string Host = "cartly.example.com";

    public const string HashedBundle = "main-2SNRQ5G3.js";

    public const string AcmeToken = "Ke8vJtJ6yQ-token";

    private readonly string _webRoot = Directory
        .CreateTempSubdirectory("cartly-gateway-web")
        .FullName;

    private readonly string _acmeRoot = Directory
        .CreateTempSubdirectory("cartly-gateway-acme")
        .FullName;

    private readonly WebApplication _upstream;

    private readonly WebApplicationFactory<Program> _factory;

    public GatewayFixture()
    {
        File.WriteAllText(
            Path.Combine(_webRoot, "index.html"),
            "<!doctype html><title>Cartly</title>"
        );
        // Over the compression threshold, and compressible.
        File.WriteAllText(
            Path.Combine(_webRoot, HashedBundle),
            string.Concat(Enumerable.Repeat("console.log('cartly');\n", 200))
        );
        File.WriteAllText(
            Path.Combine(_webRoot, "favicon.svg"),
            "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"
        );
        File.WriteAllText(Path.Combine(_acmeRoot, AcmeToken), AcmeToken + ".thumbprint");

        var upstream = WebApplication.CreateSlimBuilder();
        upstream.WebHost.UseUrls("http://127.0.0.1:0");
        _upstream = upstream.Build();
        _upstream.Run(async context =>
        {
            context.Response.Headers.StrictTransportSecurity = "max-age=1";
            context.Response.Headers.ContentSecurityPolicy = "default-src *";
            await context.Response.WriteAsJsonAsync(
                new UpstreamEcho(
                    context.Request.Path,
                    context.Request.QueryString.Value ?? string.Empty,
                    context.Request.Headers.ToDictionary(
                        header => header.Key,
                        header => header.Value.ToString(),
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            );
        });
        _upstream.StartAsync().GetAwaiter().GetResult();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseWebRoot(_webRoot);
            web.UseSetting("services:web:http:0", _upstream.Urls.Single());
            web.UseSetting("Gateway:AcmeChallengePath", _acmeRoot);
        });
    }

    /// <summary>A client of the gateway on <see cref="Host"/>, following no redirects.</summary>
    public HttpClient CreateClient(string scheme = "https") =>
        _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri($"{scheme}://{Host}"),
                AllowAutoRedirect = false,
            }
        );

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _upstream.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
        Directory.Delete(_acmeRoot, recursive: true);
    }
}
