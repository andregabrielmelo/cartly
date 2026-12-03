namespace Cartly.Infrastructure.Email;

/// <summary>
/// Where the web app is (<c>WebApp</c> in settings), for the links emails carry. It comes from
/// configuration, never from the request: a client sets <c>Host</c> and <c>Origin</c>, so trusting
/// them would let anyone send someone a reset email that links to another site.
/// </summary>
public sealed class WebAppSettings
{
    public const string SectionName = "WebApp";

    /// <summary>The web app's origin, such as <c>https://app.example.com</c>.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>An absolute link to <paramref name="path"/> in the web app.</summary>
    public string Link(string path) => $"{Url.TrimEnd('/')}{path}";

    public static bool IsValid(WebAppSettings settings) =>
        settings is not null
        && Uri.TryCreate(settings.Url, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);
}
