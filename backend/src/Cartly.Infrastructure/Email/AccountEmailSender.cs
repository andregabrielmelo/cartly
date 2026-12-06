using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email.Templates;
using Cartly.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// ASP.NET Core Identity's account emails (its <see cref="IEmailSender{TUser}"/>), rendered from
/// the templates and sent through the one <see cref="IEmailSender"/>. The links come from
/// <see cref="IdentityService"/>; they carry single-use codes, so never log them.
/// </summary>
public sealed class AccountEmailSender(
    IEmailSender emailSender,
    IOptions<MailserverConfiguration> mailserverOptions
) : IEmailSender<ApplicationUser>
{
    private readonly IEmailSender _emailSender = emailSender;
    private readonly MailserverConfiguration _mailserver = mailserverOptions.Value;

    public Task SendConfirmationLinkAsync(
        ApplicationUser user,
        string email,
        string confirmationLink
    ) =>
        _emailSender.SendAsync(
            email,
            _mailserver.FromAddress,
            EmailConfirmationEmail.Subject,
            EmailConfirmationEmail.Body(confirmationLink),
            EmailConfirmationEmail.Html(confirmationLink)
        );

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        _emailSender.SendAsync(
            email,
            _mailserver.FromAddress,
            PasswordResetEmail.Subject,
            PasswordResetEmail.Body(resetLink),
            PasswordResetEmail.Html(resetLink)
        );

    // Identity's code-only reset flow (MapIdentityApi). This API sends links instead.
    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        _emailSender.SendAsync(
            email,
            _mailserver.FromAddress,
            PasswordResetCodeEmail.Subject,
            PasswordResetCodeEmail.Body(resetCode),
            PasswordResetCodeEmail.Html(resetCode)
        );
}
