using Aspire.Hosting.JavaScript;

namespace Cartly.AppHost.Extensions;

/// <summary>The Angular app's run-mode setup: the dev server over HTTPS.</summary>
internal static class FrontendExtensions
{
    /// <summary>
    /// Serves the Angular dev server (<c>ng serve</c>) over HTTPS with the development certificate,
    /// on the port Aspire picks (<c>PORT</c>). Both legs are HTTPS: the browser to <c>ng serve</c>,
    /// and its <c>/api</c> proxy (frontend/proxy.conf.mjs) to the API, which trusts the API's
    /// certificate. Declaring an https endpoint alone isn't enough: without <c>--ssl</c> and the
    /// certificate's files, <c>ng serve</c> answers plain HTTP on it.
    /// </summary>
    public static IResourceBuilder<JavaScriptAppResource> WithDevelopmentCertificate(
        this IResourceBuilder<JavaScriptAppResource> frontend
    )
    {
#pragma warning disable ASPIRECERTIFICATES001 // Aspire's HTTPS certificate APIs are experimental.
        return frontend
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
            // Node trusts the development certificate, so the /api proxy can verify the API's.
            .WithDeveloperCertificateTrust(true)
            .WithHttpHealthCheck("/", endpointName: "https")
            .WithExternalHttpEndpoints();
#pragma warning restore ASPIRECERTIFICATES001
    }
}
