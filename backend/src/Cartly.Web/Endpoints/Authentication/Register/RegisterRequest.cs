namespace Cartly.Web.Endpoints.Authentication.Register;

public sealed class RegisterRequest
{
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string Password { get; set; }
}
