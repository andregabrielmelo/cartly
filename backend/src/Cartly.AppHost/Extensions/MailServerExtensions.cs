namespace Cartly.AppHost.Extensions;

/// <summary>What the API gets from the deployment to send email: the SMTP server and its login.</summary>
internal static class MailServerExtensions
{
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
            .WithEnvironment("Mailserver__Security", builder.AddParameter("mailserver-security"))
            .WithEnvironment("Mailserver__Username", builder.AddParameter("mailserver-username"))
            .WithEnvironment(
                "Mailserver__Password",
                builder.AddParameter("mailserver-password", secret: true)
            );
    }
}
