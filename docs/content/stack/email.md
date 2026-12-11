---
title: "Email"
weight: 45
---

# Email

## Overview
Cartly sends four kinds of email: the email confirmation (which doubles as the welcome), the password reset link, the password reset code, and the list invitation. [MailKit](https://github.com/jstedfast/MailKit) delivers them over SMTP, and [MimeKit](https://github.com/jstedfast/MimeKit), which comes with it, builds the messages. Each one has a plain-text body and an HTML body, sent together as `multipart/alternative`.

Locally, the AppHost starts [Mailpit](https://mailpit.axllent.org/), which catches every email and shows it in a web UI, so nothing reaches a real inbox. In production the API talks to an SMTP provider; the live site uses [Resend](https://resend.com/docs/send-with-smtp).

## Why Cartly uses it
- **SMTP keeps the provider swappable.** Any provider, or Mailpit, is a host name, a port and a login, with no SDK in the code.
- **Templates are code.** Each email is a small class with its subject, its text and its HTML, filling one shared layout that HTML-encodes every value. There's no template engine and no provider-hosted templates, so a template is reviewed and tested like any other code ([ADR 031]({{< relref "architecture-decisions/adr-031-email-templates-without-an-engine" >}})).
- **Links never come from the request.** They're built from the `WebApp:Url` setting, never from `Host` or `Origin`, which a client sets, so an attacker can't make Cartly email a link to their own site.

## Configuration
- **Delivery:** `backend/src/Cartly.Infrastructure/Email/MimeKitEmailSender.cs`, the only class that talks SMTP, behind Core's `IEmailSender`.
- **Settings:** `backend/src/Cartly.Infrastructure/Email/MailserverConfiguration.cs`, the `Mailserver` section: `Hostname`, `Port`, `Security` (MailKit's `SecureSocketOptions`, `Auto` by default), `FromAddress`, and an optional `Username` and `Password`. They're validated at startup in `backend/src/Cartly.Web/Configurations/OptionConfigurations.cs`.
- **The links' base:** `WebApp:Url`, read through `backend/src/Cartly.Infrastructure/WebAppSettings.cs`.
- **The templates:** `backend/src/Cartly.Infrastructure/Email/Templates/`, one `internal static` class per email, plus `EmailLayout`.
- **Locally:** the AppHost adds Mailpit in run mode and passes its host and port to the API as `Mailserver__Hostname` and `Mailserver__Port`; `appsettings.Development.json` holds the development `FromAddress`.
- **In production:** the AppHost's `mailserver-*` parameters (`MailServerExtensions.WithMailServerParameters`) become the Compose file's settings. For Resend: host `smtp.resend.com`, port 465, `Security` `SslOnConnect`, user name `resend`, and an API key as the password ([Deploying]({{< relref "guides/deploying" >}})).

**A password only ever travels over TLS.** With a login, startup validation requires `Security` to be `SslOnConnect` (port 465) or `StartTls` (port 587), which make MailKit refuse a server that offers no TLS; `Auto`, `None` and `StartTlsWhenAvailable` would fall back to plain text.

`backend/src/Cartly.Web/Configurations/OptionConfigurations.cs`:
```csharp
// A password only ever travels over TLS: with a login, Security must make MailKit
// require it (SslOnConnect on 465, StartTls elsewhere), so a server, or anyone in
// between, that offers no TLS fails the send before the password goes out. Auto and
// StartTlsWhenAvailable fall back to plain text when STARTTLS isn't offered.
```

## Usage in Cartly
Two routes lead to `IEmailSender`:

**Account emails** are asked for by ASP.NET Core Identity. `IdentityService` builds the link (confirmation, reset) or takes the code, and calls Identity's `IEmailSender<ApplicationUser>`, implemented by `AccountEmailSender`, which renders the template and sends it.

**Application emails** are asked for by a use case, through the output port `UseCases/Interfaces/IEmailNotificationService`, one method per email. The model carries data, never a link: `EmailNotificationService` builds the link, renders the template and sends it.

`backend/src/Cartly.Infrastructure/Email/EmailNotificationService.cs`:
```csharp
// The token goes in the link's fragment, which browsers never send to a server.
var link = _webApp.LinkWithFragment("/invite", [new("t", model.Token)]);
return _emailSender.SendAsync(
    model.To,
    _mailserver.FromAddress,
    InvitationEmail.Subject(model.InviterName, model.ListName),
    InvitationEmail.Body(model.InviterName, model.ListName, link, model.ExpiresAtUtc),
    InvitationEmail.Html(model.InviterName, model.ListName, link, model.ExpiresAtUtc),
    cancellationToken
);
```

**A template** has a `Subject`, a plain-text `Body(...)` and an `Html(...)` that fills the layout: `EmailLayout.WithButton` (a heading, a paragraph, a button with the link also written out, a footer) or `EmailLayout.WithCode` (the same with a code instead of a button). The layout uses tables and inline styles, which email clients render reliably, and HTML-encodes every value, so a list name a user typed can't inject markup.

**A link with a secret** (a confirmation or reset code, an invitation token) carries it in the fragment, through `WebAppSettings.LinkWithFragment` (`/invite#t=…`), which browsers never send to a server, so no server or proxy logs it. The Angular page reads it with `takeFragmentParams`, which also clears the address bar.

**A failed send never fails the request** after the data is saved. Registration, resend-confirmation and forgot-password log the failure with the user's id and still succeed; an invitation answers `emailSent: false`, and the owner can share the link instead.

**Reading the emails locally:** open Mailpit from the Aspire dashboard.

## Project conventions
- **A new email** is a template class in `Templates/`, a method on `IEmailNotificationService` (or Identity's sender, for an account email), and its implementation in `EmailNotificationService`. The [cookbook]({{< relref "guides/cookbook#send-an-email" >}}) has the steps.
- **Never log addresses, links, tokens or codes.** `MimeKitEmailSender` logs the subject only.
- **Build every link from `WebAppSettings`,** and put any secret in the fragment.
- **Encode every value** that goes into HTML; `EmailLayout` does it for its arguments, so pass plain text.
- **Test with the doubles:** functional tests replace `IEmailSender` with `FakeEmailSender` (`factory.EmailSender`, whose `LastLinkParamsTo(email)` follows an emailed link), and integration tests with `RecordingEmailSender`. `MimeKitEmailSenderSend` (integration) runs a Mailpit container to test delivery itself.

## Gotchas and limitations
- **Email is best-effort.** It's sent in the request, after the save, and nothing retries it: a send that fails is lost, and a slow server slows the request down. Work that must reliably happen needs a transactional outbox, which Cartly leaves out ([Transactions and side effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}})).
- **Mailpit runs in run mode only.** A published deployment must be given an SMTP server through the `mailserver-*` parameters.
- **One connection per email.** `MimeKitEmailSender` connects, sends and disconnects each time, which is fine at Cartly's volume but not for bulk mail.
- **HTML email is its own world.** Test a template change in Mailpit, and in a real client when the layout changes; many clients ignore `<style>` blocks and modern CSS.
- **Sending reputation is the provider's.** SPF, DKIM and DMARC records for the sending domain are set up at the provider and the DNS host, not in Cartly.

## Further reading
- [MailKit](https://github.com/jstedfast/MailKit) and [MimeKit](https://github.com/jstedfast/MimeKit), and MailKit's [`SecureSocketOptions`](https://mimekit.net/docs/html/T_MailKit_Security_SecureSocketOptions.htm).
- [Mailpit](https://mailpit.axllent.org/docs/), and [Resend over SMTP](https://resend.com/docs/send-with-smtp).
- [Account confirmation and password recovery in ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm).
