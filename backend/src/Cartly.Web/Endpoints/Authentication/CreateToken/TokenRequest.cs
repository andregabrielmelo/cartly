namespace Cartly.Web.Endpoints.Authentication.CreateToken;

public sealed class TokenRequest
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}
