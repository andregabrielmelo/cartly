using Aspire.Hosting.JavaScript;

namespace Cartly.AppHost;

/// <summary>What the AppHost passes the API that depends on the composition, not the API's own settings.</summary>
internal static class AppHostExtensions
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

    /// <summary>
    /// Locally, Mailpit: a development SMTP catcher whose web UI (the <c>mailpit</c> resource's
    /// http endpoint) shows every email the API sends. Local tooling only, never published.
    /// </summary>
    public static IResourceBuilder<T> WithMailpit<T>(this IResourceBuilder<T> api)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport
    {
        var mailpit = api.ApplicationBuilder.AddMailPit("mailpit", httpPort: 8025, smtpPort: 1025);
        var smtp = mailpit.GetEndpoint("smtp");
        return api.WithEnvironment("Mailserver__Hostname", smtp.Property(EndpointProperty.Host))
            .WithEnvironment("Mailserver__Port", smtp.Property(EndpointProperty.Port))
            .WaitFor(mailpit);
    }

    /// <summary>
    /// When deployed, the provider's SMTP server and sender, as the deployment's parameters
    /// (<c>Parameters:mailserver-hostname</c>, ... in configuration, or environment variables),
    /// with its login: for Resend, the user name <c>resend</c> and an API key, a secret.
    /// </summary>
    public static IResourceBuilder<T> WithMailServerParameters<T>(this IResourceBuilder<T> api)
        where T : IResourceWithEnvironment
    {
        var builder = api.ApplicationBuilder;
        return api.WithEnvironment(
                "Mailserver__Hostname",
                builder.AddParameter("mailserver-hostname")
            )
            .WithEnvironment("Mailserver__Port", builder.AddParameter("mailserver-port"))
            .WithEnvironment(
                "Mailserver__FromAddress",
                builder.AddParameter("mailserver-from-address")
            )
            .WithEnvironment("Mailserver__Username", builder.AddParameter("mailserver-username"))
            .WithEnvironment(
                "Mailserver__Password",
                builder.AddParameter("mailserver-password", secret: true)
            );
    }
}
