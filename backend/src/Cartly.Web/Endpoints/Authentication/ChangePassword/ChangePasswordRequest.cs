namespace Cartly.Web.Endpoints.Authentication.ChangePassword;

public sealed class ChangePasswordRequest
{
    public required string CurrentPassword { get; set; }
    public required string NewPassword { get; set; }
}
