namespace Cartly.Web.Endpoints.Authentication.CreateToken;

/// <summary>A bearer token: send it as <c>Authorization: Bearer {AccessToken}</c>.</summary>
public sealed class TokenResponse
{
    /// <summary>The signed JWT.</summary>
    public required string AccessToken { get; set; }

    /// <summary>Always <c>Bearer</c>.</summary>
    public required string TokenType { get; set; }

    /// <summary>When the token stops being accepted; sign in again for a new one.</summary>
    public required DateTimeOffset ExpiresAt { get; set; }
}
