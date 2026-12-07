namespace Cartly.Gateway;

/// <summary>
/// The security headers of every response, the app's and the API's alike. They're set just before
/// the response starts, after YARP has copied the API's own, so these always win (the API sends
/// HSTS of its own, <c>UseHsts</c>, and Kestrel's <c>Server</c>).
/// </summary>
public sealed class EdgeHeadersMiddleware(RequestDelegate next)
{
    // The Angular dev server's CSP (frontend/angular.json) without its live-reload sources.
    private const string AppContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

    // The API reference (Scalar): its page runs an inline script and a worker.
    private const string ScalarContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

    // includeSubDomains covers the gateway's host's subdomains only, never its parent domain; no
    // preload, which needs the parent domain and is hard to undo.
    private const string StrictTransportSecurity = "max-age=31536000; includeSubDomains";

    private readonly RequestDelegate _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(
            static state =>
            {
                SetHeaders((HttpContext)state);
                return Task.CompletedTask;
            },
            context
        );
        return _next(context);
    }

    private static void SetHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;
        var isApiReference = context.Request.Path.StartsWithSegments(
            "/api/scalar",
            StringComparison.OrdinalIgnoreCase
        );
        headers.ContentSecurityPolicy = isApiReference
            ? ScalarContentSecurityPolicy
            : AppContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers.XFrameOptions = "DENY";
        if (context.Request.IsHttps)
        {
            headers.StrictTransportSecurity = StrictTransportSecurity;
        }
        else
        {
            headers.Remove("Strict-Transport-Security");
        }
        // Kestrel's own is off (AddServerHeader); this drops the one copied from the API.
        headers.Remove("Server");
    }
}
