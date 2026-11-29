namespace Cartly.Web.Endpoints.Authentication.ConfirmEmail;

public sealed class ConfirmEmailRequest
{
    public int UserId { get; set; }
    public required string Code { get; set; }
}
