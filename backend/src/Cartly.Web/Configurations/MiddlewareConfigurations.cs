using Cartly.Web.Middleware;
using Scalar.AspNetCore;

namespace Cartly.Web.Configurations;

public static class MiddlewareConfigurations
{
    private const string OpenApiDocumentPath = "/openapi/{documentName}.json";

    public static async Task<IApplicationBuilder> UseAppMiddleware(this WebApplication app)
    {
        // First: the client address, scheme and path prefix (/api behind the gateway and the Angular
        // proxy) from a known proxy (ForwardedHeadersSettings), before anything reads them.
        app.UseForwardedHeaders();

        // Every request is HTTPS (ADR 016): the API listens on HTTPS only, and behind a host that
        // terminates TLS the forwarded scheme decides. A plain HTTP request is redirected.
        app.UseHttpsRedirection();

        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            // FastEndpoints' handler: logs the exception, and answers 500 without its message.
            app.UseDefaultExceptionHandler(useGenericReason: true);
            app.UseHsts();
        }

        // Right after authentication, the signed-in user's id tags the trace and scopes the logs.
        // The rate limiter runs after authentication, so it can count a signed-in caller by id;
        // then a signed-in session's unsafe requests need an antiforgery token (CSRF, ADR 015).
        app.UseAuthentication()
            .UseMiddleware<UserContextEnrichmentMiddleware>()
            .UseRateLimiter()
            .UseSessionAntiforgery()
            .UseAuthorization();

        // A write that lost a race to another write is 409 (ADR 020), not a 500.
        app.UseMiddleware<ConcurrencyConflictMiddleware>();

        // A business rule an aggregate refused is 409, or 404 for something not in it (ADR 032).
        app.UseMiddleware<DomainExceptionMiddleware>();

        app.UseFastEndpoints(config => config.UseResponseShaping(app.Services));

        // The API reference is public in every environment: the API serves a public web app,
        // which already shows every route it calls, and the reference documents them. The
        // document and Scalar's page are anonymous; calls made from the page still need a session
        // or a bearer token. Behind a prefix, the forwarded PathBase keeps their links under it.
        app.UseOpenApi(options => options.Path = OpenApiDocumentPath);
        app.MapScalarApiReference(options =>
            {
                options.WithTitle("Cartly API");
                options.WithOpenApiRoutePattern(OpenApiDocumentPath);
            })
            .AllowAnonymous(); // a browser page, open before signing in

        // Swagger UI too, in Development only: one reference page in production.
        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerUi(settings =>
            {
                settings.ConfigureDefaults();
                settings.Path = "/swagger";
                settings.DocumentPath = OpenApiDocumentPath;
            });
        }

        return app;
    }
}
