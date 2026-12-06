using Microsoft.AspNetCore.Http;

namespace Cartly.Infrastructure;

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

    /// <summary>
    /// An absolute link to <paramref name="path"/> with <paramref name="parameters"/> in its
    /// fragment, encoded like a query string (<c>/invite#t=…</c>). Browsers never send the fragment,
    /// so the codes and tokens it carries stay out of access logs, proxies and <c>Referer</c>.
    /// </summary>
    public string LinkWithFragment(
        string path,
        IEnumerable<KeyValuePair<string, string?>> parameters
    ) => $"{Link(path)}#{QueryString.Create(parameters).ToUriComponent().TrimStart('?')}";
}
