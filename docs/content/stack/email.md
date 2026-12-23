---
title: "Email"
weight: 45
---

# Email

## Overview
Cartly sends three kinds of email: the email confirmation (which doubles as the welcome), the password reset link, and the list invitation. Each one has a plain-text body and an HTML body, sent together as `multipart/alternative`:
- [RabbitMQ](https://www.rabbitmq.com/) holds them until they are sent, and again while a failed one waits for its next try;
- [MailKit](https://github.com/jstedfast/MailKit) delivers them over SMTP;
- [MimeKit](https://github.com/jstedfast/MimeKit), which comes with MailKit, builds the messages;
- [Fluid](https://github.com/sebastienros/fluid) renders their Liquid templates.

Locally, the AppHost starts [Mailpit](https://mailpit.axllent.org/), which catches every email and shows it in a web UI, so nothing reaches a real inbox. In production the API talks to an SMTP provider; the live site uses [Resend](https://resend.com/docs/send-with-smtp).

## Why Cartly uses it
- **One sender for every email.** A use case and `IdentityService` alike pass a typed email record to Core's `IEmailSender`, so a new email never needs a new sender or port. The same sender also takes a message given whole, for one that has no template ([ADR 040]({{< relref "architecture-decisions/adr-040-liquid-email-templates-and-one-sender" >}})).
- **Templates are files that read as the email.** Each email's subject, text and HTML are Liquid files in the repository, reviewed and tested like code. The HTML encodes every value by default.
- **A request never waits for SMTP, and an outage doesn't lose emails.** They wait in a queue and are tried again ([ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}})).
- **SMTP keeps the provider swappable.** Any provider, or Mailpit, is a host name, a port and a login, with no SDK and no provider-hosted templates.
- **Links never come from the request.** They're built from the `WebApp:Url` setting, never from `Host` or `Origin`, which a client sets, so an attacker can't make Cartly email a link to their own site.

## Configuration
- **The queue:** `backend/src/Cartly.Infrastructure/Email/Queue/`. `QueuedEmailSender` is behind Core's `IEmailSender`: it renders a templated email, or takes a message given whole, and puts it in RabbitMQ. `EmailQueue` holds the connection, the three queues and the encryption. `EmailQueueConsumer`, a hosted service, takes the emails out and sends them.
- **Delivery:** `backend/src/Cartly.Infrastructure/Email/SmtpEmailSender.cs`, the only class that talks SMTP. Only the consumer calls it.
- **Retries:** `backend/src/Cartly.Infrastructure/Email/Queue/EmailQueueSettings.cs`, the optional `EmailQueue` section: `RetryDelay` (one minute by default) and `MaxAttempts` (30).
- **RabbitMQ's address:** the `messaging` connection string, required at startup, from the AppHost.
- **Rendering:** `backend/src/Cartly.Infrastructure/Email/LiquidEmailRenderer.cs`, the one place Fluid is configured: it finds the email's template, and sets strict variables and filters, and the encoders.
- **The templates:** `backend/src/Cartly.Infrastructure/Email/Templates/`. Each email has a folder with its `IEmailTemplate<TEmail>` class and its `Subject.liquid`, `Text.liquid` and `Html.liquid`; `Shared/` holds the layout and the button and footer partials. The `.liquid` files are embedded resources (`Cartly.Infrastructure.csproj`).
- **Settings:** `backend/src/Cartly.Infrastructure/Email/MailserverConfiguration.cs`, the `Mailserver` section: `Hostname`, `Port`, `Security` (MailKit's `SecureSocketOptions`, `Auto` by default), `FromAddress`, and an optional `Username` and `Password`. They're validated at startup in `backend/src/Cartly.Web/Configurations/OptionConfigurations.cs`.
- **The links' base:** `WebApp:Url`, read through `backend/src/Cartly.Infrastructure/WebAppSettings.cs`.
- **Locally:** the AppHost adds Mailpit in run mode and passes its host and port to the API as `Mailserver__Hostname` and `Mailserver__Port`; `appsettings.Development.json` holds the development `FromAddress`.
- **In production:** the AppHost's `mailserver-*` parameters (`AppHost.cs`) become the Compose file's settings. For Resend: host `smtp.resend.com`, port 465, `Security` `SslOnConnect`, user name `resend`, and an API key as the password ([Deploying]({{< relref "guides/deploying" >}})).

**A password only ever travels over TLS.** With a login, startup validation requires `Security` to be `SslOnConnect` (port 465) or `StartTls` (port 587), which make MailKit refuse a server that offers no TLS; `Auto`, `None` and `StartTlsWhenAvailable` would fall back to plain text.

`backend/src/Cartly.Web/Configurations/OptionConfigurations.cs`:
```csharp
// A password only ever travels over TLS: with a login, Security must make MailKit
// require it (SslOnConnect on 465, StartTls elsewhere), so a server, or anyone in
// between, that offers no TLS fails the send before the password goes out. Auto and
// StartTlsWhenAvailable fall back to plain text when STARTTLS isn't offered.
```

## Usage in Cartly
**An email is a record** that implements `IEmail` (`string To`) and carries data only: names, ids, codes, tokens, never a link or any wording.
- `InvitationCreatedEventHandler` sends `InvitationEmail` (both in Core, next to the invitation).
- `IdentityService` sends `EmailConfirmationEmail` and `PasswordResetEmail`, which live next to their templates since only Infrastructure sends them.
- Whoever sends one calls the same port: `await emailSender.SendAsync(new InvitationEmail(...), cancellationToken)`.

**`QueuedEmailSender` renders a templated email** and queues it, to go from the application's address:

`backend/src/Cartly.Infrastructure/Email/Queue/QueuedEmailSender.cs`:
```csharp
var rendered = await _renderer.RenderAsync(email);
var id = await _queue.AddAsync(
```

**From there, `EmailQueueConsumer` sends it:**

```mermaid
flowchart LR
    sender["QueuedEmailSender"] --> emails[("emails")]
    emails --> consumer["EmailQueueConsumer"]
    consumer -->|"sent"| smtp["SMTP server"]
    consumer -->|"failed"| retry[("emails.retry")]
    retry -->|"after RetryDelay"| emails
    consumer -->|"after MaxAttempts,<br/>or unreadable"| failed[("emails.failed<br/>kept 7 days")]
```

- **A message is acknowledged last,** once the email is sent or RabbitMQ has confirmed it in another queue, so stopping the API at any point loses nothing.
- **The body is encrypted** with Data Protection, since it holds an address and often a secret link. The queue shows only an id, which the logs use too, and the number of the try.

**`LiquidEmailRenderer` finds the email's template** among the registered `IEmailTemplate<TEmail>`s:

`backend/src/Cartly.Infrastructure/Email/LiquidEmailRenderer.cs`:
```csharp
// A generic method can't take its template through the constructor.
var template = _services.GetRequiredService<IEmailTemplate<TEmail>>();
return RenderAsync(template.Name, email, template.Values(email));
```

**A message given whole,** `SendAsync(to, from, subject, textBody, htmlBody)`, goes as it is, for an email that has no template. It encodes nothing, so never put user input in its `htmlBody` unencoded; prefer a template.

**The template class** names the email's folder and adds the values its files read besides the record's properties: its link, built in C# so a secret always goes in the fragment.

`backend/src/Cartly.Infrastructure/Email/Templates/Invitation/InvitationEmailTemplate.cs`:
```csharp
public string Name => "Invitation";
// ...
["link"] = _webApp.LinkWithFragment("/invite", [new("t", email.Token)]),
```

**The Liquid files** read the record's properties by name (`{{ inviterName }}` is `InviterName`) and the values (`{{ link }}`). `Html.liquid` holds the email's own heading and paragraphs, rendering the shared partials for its button and footer. `LiquidEmailRenderer` puts the rendered HTML inside `Shared/Layout.liquid`, the table layout and inline styles that email clients render reliably.

`backend/src/Cartly.Infrastructure/Email/Templates/Invitation/Html.liquid`:
```liquid
{% render 'Shared/Button.liquid', label: 'Open the invitation', url: link %}
```

**Encoding is the renderer's, never a template's.**
- `Html.liquid` renders with `HtmlEncoder.Create(UnicodeRanges.All)`, so a list name a user typed can't inject markup, while "João" stays readable.
- The subject and the text render without an encoder.
- The rendered HTML enters the layout already encoded (`StringValue.Create(html, encode: false)`), so no template ever writes `raw`.

**A link with a secret** (a confirmation or reset code, an invitation token) carries it in the fragment, through `WebAppSettings.LinkWithFragment` (`/invite#t=…`), which browsers never send to a server, so no server or proxy logs it. The Angular page reads it with `takeFragmentParams`, which also clears the address bar.

**A failed send never fails the request.** An SMTP failure happens later, in the consumer, which tries again. If RabbitMQ is down, queueing the email fails, and that doesn't fail the request either once the data is saved. Registration, resend-confirmation and forgot-password log the failure with the user's id and still succeed. An invitation's email is sent by a domain event handler, so the dispatcher logs the failure, and the owner always gets the link to share.

**Reading the emails locally:** open Mailpit from the Aspire dashboard.

## Project conventions
- **A new email** is a record (`IEmail`), a template class (`IEmailTemplate<TEmail>`), the three Liquid files in a folder of their own, and a registration line in `InfrastructureServiceExtensions`. The [cookbook]({{< relref "guides/cookbook#send-an-email" >}}) has the steps.
- **Never use `raw`** in a template, and never pass markup in a value. `LiquidEmailRendererRender` fails on a template that uses `raw`.
- **Never log addresses, subjects, links, tokens or codes.** `QueuedEmailSender` logs the kind of email (`InvitationEmail`) and the message's id, and `EmailQueueConsumer` the id, the try and the type of an error, never its message, since an SMTP server can repeat the address in it.
- **Build every link in the template class from `WebAppSettings`,** and put any secret in the fragment.
- **Test with the doubles:**
  - Functional tests replace `IEmailSender` with `FakeEmailSender` (`factory.EmailSender`, whose `LastLinkParamsTo(email)` follows an emailed link). Integration tests use `RecordingEmailSender`. Both render a templated email with the real `LiquidEmailRenderer` and record it instead of sending it.
  - `LiquidEmailRendererRender` (integration) renders every email, and checks that each `IEmail` has a template and that every template parses.
  - `EmailQueueDelivery` (integration) runs the queue against real RabbitMQ and Mailpit containers: sending, retrying, giving up, a dropped connection, and that nothing personal is readable in RabbitMQ.
  - `SmtpEmailSenderSend` runs a Mailpit container to test delivery itself.

## Gotchas and limitations
- **An email can arrive twice.** The API can stop after SMTP took the email and before RabbitMQ heard so.
- **An email can still be lost** when the API stops between saving the change and queueing the email, or RabbitMQ is down at that moment. Work that must reliably happen needs a transactional outbox, which Cartly leaves out ([Transactions and side effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}})).
- **To see why an email failed,** look for its id in the logs. The message in `emails.failed` can't be read in RabbitMQ's page.
- **A queue's arguments can't change.** RabbitMQ refuses to declare an existing queue with others, so changing one in `EmailQueue` needs a new queue name, or the old queue deleted first.
- **Templates aren't compiled.** A misspelled variable or filter throws when the email is rendered (strict mode), not at build time; `LiquidEmailRendererRender` renders every email so the tests catch it.
- **A partial's values are only its parameters.** `{% render %}` runs in an isolated context: pass what it needs (`label: ..., url: link`).
- **Template folders are PascalCase.** Embedded resource names turn folders into dotted names and mangle hyphens.
- **Mailpit runs in run mode only.** A published deployment must be given an SMTP server through the `mailserver-*` parameters.
- **One connection per email.** `SmtpEmailSender` connects, sends and disconnects each time, which is fine at Cartly's volume but not for bulk mail.
- **HTML email is its own world.** Test a template change in Mailpit, and in a real client when the layout changes; many clients ignore `<style>` blocks and modern CSS.
- **Sending reputation is the provider's.** SPF, DKIM and DMARC records for the sending domain are set up at the provider and the DNS host, not in Cartly.

## Further reading
- [Fluid](https://github.com/sebastienros/fluid) and the [Liquid language](https://shopify.github.io/liquid/).
- [MailKit](https://github.com/jstedfast/MailKit) and [MimeKit](https://github.com/jstedfast/MimeKit), and MailKit's [`SecureSocketOptions`](https://mimekit.net/docs/html/T_MailKit_Security_SecureSocketOptions.htm).
- RabbitMQ's [quorum queues](https://www.rabbitmq.com/docs/quorum-queues), [dead lettering](https://www.rabbitmq.com/docs/dlx) and [publisher confirms](https://www.rabbitmq.com/docs/confirms).
- [Mailpit](https://mailpit.axllent.org/docs/), and [Resend over SMTP](https://resend.com/docs/send-with-smtp).
- [Account confirmation and password recovery in ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm).
