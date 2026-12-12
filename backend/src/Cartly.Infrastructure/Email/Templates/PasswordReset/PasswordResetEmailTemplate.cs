using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email.Templates.PasswordReset;

/// <summary>The password reset, linking to <c>/auth/reset-password#email=…&amp;code=…</c>.</summary>
internal sealed class PasswordResetEmailTemplate(IOptions<WebAppSettings> webAppOptions)
    : IEmailTemplate<PasswordResetEmail>
{
    private readonly WebAppSettings _webApp = webAppOptions.Value;

    public string Name => "PasswordReset";

    public IReadOnlyDictionary<string, string> Values(PasswordResetEmail email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return new Dictionary<string, string>
        {
            ["link"] = _webApp.LinkWithFragment(
                "/auth/reset-password",
                [new("email", email.To), new("code", email.Code)]
            ),
        };
    }
}
