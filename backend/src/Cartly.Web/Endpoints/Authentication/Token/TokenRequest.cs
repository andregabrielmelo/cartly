namespace Cartly.Web.Endpoints.Authentication.Token;

public sealed class TokenRequest
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}
