using Cartly.Web.Configurations;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Cartly.FunctionalTests;

/// <summary>
/// A browser's side of a session: a cookie jar on <c>https://localhost</c> (HTTPS, because the
/// session cookie is Secure outside Development) that every request through <see cref="Client"/>
/// sends and updates, as a browser does. Signing in sets Identity's session cookie, then fetches an
/// antiforgery token, which every unsafe request sends as <c>X-XSRF-TOKEN</c>, as the SPA's
/// HttpClient does.
/// </summary>
public sealed class TestSession
{
    private static readonly Uri Origin = new("https://localhost/");

    /// <summary>Identity's application cookie, with its default name: the session.</summary>
    public static readonly string SessionCookieName =
        CookieAuthenticationDefaults.CookiePrefix + IdentityConstants.ApplicationScheme;
    private readonly CookieContainer _cookies = new();

    public TestSession(WebApplicationFactory<Program> factory) =>
        Client = factory.CreateDefaultClient(Origin, new CookieJar(this));

    public HttpClient Client { get; }

    /// <summary>The raw <c>Set-Cookie</c> headers of the last response.</summary>
    public IReadOnlyList<string> LastSetCookies { get; private set; } = [];

    /// <summary>The session cookie, as the browser holds it; <c>null</c> once deleted.</summary>
    public Cookie? SessionCookie =>
        _cookies
            .GetCookies(Origin)
            .FirstOrDefault(cookie => cookie.Name == SessionCookieName && !cookie.Expired);

    /// <summary>Replaces the session cookie's value, as a client tampering with it would.</summary>
    public void SetSessionCookie(string value) =>
        _cookies.Add(Origin, new Cookie(SessionCookieName, value) { Secure = true });

    /// <summary>The token this session sends as <c>X-XSRF-TOKEN</c>; <c>null</c> before it has one.</summary>
    public string? AntiforgeryToken =>
        _cookies
            .GetCookies(Origin)
            .FirstOrDefault(cookie =>
                cookie.Name == AntiforgeryConfigurations.RequestTokenCookieName && !cookie.Expired
            )
            ?.Value;

    /// <summary>Signs in, then fetches an antiforgery token for the new session, as the SPA does.</summary>
    public async Task<HttpResponseMessage> LoginAsync(
        string email,
        string password = CustomWebApplicationFactory<Program>.Password,
        bool fetchAntiforgeryToken = true
    )
    {
        var response = await Client.PostAsJsonAsync("/auth/login", new { email, password });
        if (response.IsSuccessStatusCode && fetchAntiforgeryToken)
        {
            await FetchAntiforgeryTokenAsync();
        }

        return response;
    }

    /// <summary>Signs in as a new guest ("Try it as a guest"), then fetches an antiforgery token.</summary>
    public async Task<HttpResponseMessage> SignInAsGuestAsync()
    {
        var response = await Client.PostAsync("/auth/guest", null);
        if (response.IsSuccessStatusCode)
        {
            await FetchAntiforgeryTokenAsync();
        }

        return response;
    }

    public async Task FetchAntiforgeryTokenAsync() =>
        (await Client.GetAsync("/auth/antiforgery-token")).EnsureSuccessStatusCode();

    public Task<HttpResponseMessage> RegisterAsync(
        string email,
        string password = CustomWebApplicationFactory<Program>.Password,
        string name = "Ada Lovelace"
    ) =>
        Client.PostAsJsonAsync(
            "/auth/register",
            new
            {
                name,
                email,
                password,
            }
        );

    public Task<HttpResponseMessage> ChangePasswordAsync(
        string currentPassword,
        string newPassword
    ) => Client.PostAsJsonAsync("/auth/change-password", new { currentPassword, newPassword });

    public Task<HttpResponseMessage> LogoutAsync() => Client.PostAsync("/auth/logout", null);

    /// <summary>
    /// Sends the jar's cookies with each request, and the antiforgery token with unsafe ones
    /// (as Angular's HttpClient does), and keeps what the response sets.
    /// </summary>
    private sealed class CookieJar(TestSession session) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var cookies = session._cookies.GetCookieHeader(request.RequestUri!);
            if (cookies.Length > 0)
            {
                request.Headers.Add("Cookie", cookies);
            }

            var safe = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head;
            if (
                !safe
                && session.AntiforgeryToken is not null
                && !request.Headers.Contains(AntiforgeryConfigurations.HeaderName)
            )
            {
                request.Headers.Add(AntiforgeryConfigurations.HeaderName, session.AntiforgeryToken);
            }

            var response = await base.SendAsync(request, cancellationToken);

            session.LastSetCookies = response.Headers.TryGetValues("Set-Cookie", out var headers)
                ? [.. headers]
                : [];
            foreach (var header in session.LastSetCookies)
            {
                session._cookies.SetCookies(request.RequestUri!, header);
            }

            return response;
        }
    }
}
