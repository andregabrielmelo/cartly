namespace Cartly.Web.Endpoints.Authentication.ResetPassword;

public sealed class ResetPasswordRequest
{
    public required string Email { get; set; }
    public required string Code { get; set; }
    public required string NewPassword { get; set; }
}
