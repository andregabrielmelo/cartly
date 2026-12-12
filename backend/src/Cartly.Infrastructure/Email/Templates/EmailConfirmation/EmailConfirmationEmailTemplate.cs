using System.Globalization;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email.Templates.EmailConfirmation;

/// <summary>
/// The account confirmation, linking to <c>/auth/confirm-email#userId=…&amp;code=…</c>.
/// </summary>
internal sealed class EmailConfirmationEmailTemplate(IOptions<WebAppSettings> webAppOptions)
    : IEmailTemplate<EmailConfirmationEmail>
{
    private readonly WebAppSettings _webApp = webAppOptions.Value;

    public string Name => "EmailConfirmation";

    public IReadOnlyDictionary<string, string> Values(EmailConfirmationEmail email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return new Dictionary<string, string>
        {
            ["link"] = _webApp.LinkWithFragment(
                "/auth/confirm-email",
                [
                    new("userId", email.UserId.Value.ToString(CultureInfo.InvariantCulture)),
                    new("code", email.Code),
                ]
            ),
        };
    }
}
