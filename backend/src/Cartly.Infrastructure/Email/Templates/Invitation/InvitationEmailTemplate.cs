using Cartly.Core.Aggregates.ListInvitationAggregate;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email.Templates.Invitation;

/// <summary>The invitation to a shopping list, linking to <c>/invite#t={token}</c>.</summary>
internal sealed class InvitationEmailTemplate(IOptions<WebAppSettings> webAppOptions)
    : IEmailTemplate<InvitationEmail>
{
    private readonly WebAppSettings _webApp = webAppOptions.Value;

    public string Name => "Invitation";

    public IReadOnlyDictionary<string, string> Values(InvitationEmail email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return new Dictionary<string, string>
        {
            ["link"] = _webApp.LinkWithFragment("/invite", [new("t", email.Token)]),
        };
    }
}
