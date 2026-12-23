---
title: "ADR 040: Liquid email templates and one email sender"
weight: 400
---

# ADR 040: Liquid email templates and one email sender

## Status
Accepted. Supersedes [ADR 031]({{< relref "architecture-decisions/adr-031-email-templates-without-an-engine" >}}). Amended by [ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}}) (`IEmailSender` puts emails in a queue).

**Update:** since [ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}}), `InvitationEmail` lives in Core and is sent by a domain event handler.

## Context
ADR 031 kept every email in C#. Each email was an `internal static` class with a `Subject`, a plain-text `Body(...)` and an `Html(...)`, and the HTML was a raw string in `EmailLayout`. Three classes sent email, each repeating the same steps: pick the template, build the link, read `Mailserver:FromAddress`, then send.
- `MimeKitEmailSender` was Core's `IEmailSender`. It took five positional strings and only delivered them; the other two called it.
- `AccountEmailSender` was ASP.NET Core Identity's `IEmailSender<ApplicationUser>`, called only by `IdentityService`.
- `EmailNotificationService` was the use cases' `IEmailNotificationService`, called only by `CreateInvitationHandler`.

That had costs:
- **A new email touched three places,** and which three depended on who asked for it. An account email meant a method on `AccountEmailSender`; any other meant a method on the port and on its implementation.
- **The wording and markup were C# strings.** Each email wrote its sentences twice, once in `Body()` and once in `Html()`. Its HTML only made sense read through `EmailLayout`'s raw string.
- **Encoding was a discipline, not a default.** The HTML was safe only because `EmailLayout` passed every argument through `WebUtility.HtmlEncode`. A value added to the layout without it would have let a list name inject markup.
- **The sender logged each subject,** and an invitation's subject names its inviter and its list.

ADR 031 named Fluid as the engine to reconsider and named the triggers. The trigger now is that the wording and markup should live in files that read as the email, and that every email should go through one sender.

## Decision
**One sender, two ways to send.** Core's `IEmailSender` has two methods, and `MimeKitEmailSender` implements both:
- `SendAsync<TEmail>(TEmail email, CancellationToken)` takes a typed record that implements `IEmail` (`string To`) and renders it with its template. The record carries data only: names, ids, codes, tokens. It never carries a link or markup. Every email the application sends this way: use cases (`CreateInvitationHandler` sends an `InvitationEmail`) and `IdentityService` (`EmailConfirmationEmail`, `PasswordResetEmail`).
- `SendAsync(to, from, subject, textBody, htmlBody)`, the method the port had before, sends a message given whole, for one that has no template. Nothing calls it today.
- Identity's `IEmailSender<TUser>` is no longer implemented. The app uses `AddIdentity`, not `MapIdentityApi`, so nothing in Identity calls it.

**Each email is a folder in `Infrastructure/Email/Templates/<Name>/`.** It holds:
- the record, unless a use case owns it (`InvitationEmail` is in `UseCases/Invitations/Create`);
- an `IEmailTemplate<TEmail>`, which gives the folder name and the values the files read besides the record's properties. That's the link, built in C# with `WebAppSettings.LinkWithFragment`, so a code or token always goes in the fragment (ADR 021);
- `Subject.liquid`, `Text.liquid` and `Html.liquid`.

`Shared/` holds the HTML layout and the button and footer partials. The files are embedded resources. Each template is registered in `InfrastructureServiceExtensions`.

**[Fluid](https://github.com/sebastienros/fluid) (`Fluid.Core`) renders them,** configured in one place, `LiquidEmailRenderer`:
- strict variables and filters, so a misspelled name fails the send instead of leaving a blank;
- `Html.liquid` renders with `HtmlEncoder.Create(UnicodeRanges.All)`, which encodes every value but keeps accented letters readable;
- the subject and text render without an encoder;
- the rendered HTML enters `Shared/Layout.liquid` already encoded (`StringValue.Create(html, encode: false)`), so no template ever uses `raw`.

**`MimeKitEmailSender` sends both.** For a templated email it asks `LiquidEmailRenderer` to render it (the renderer resolves the email's `IEmailTemplate<TEmail>`) and sends the result from `Mailserver:FromAddress`. Both methods then build the `MimeMessage`, with both bodies as `multipart/alternative`, and deliver it over SMTP with MailKit. The log names the kind of email, never its subject, address, link or code.

## Consequences
- **A new email** is a record, a template class, three Liquid files and a registration line. Whoever sends it calls the same port.
- **The wording and markup read as what they are.** The text and HTML of one email sit side by side, and the HTML is HTML. Each email still writes its sentences once per body, as mailers usually do, because the two bodies differ in layout.
- **Encoding is a default.** User input can't write markup unless a template uses `raw`, and `LiquidEmailRendererRender` fails the build if one does. The same test checks that every `IEmail` has a registered template and that every file parses. Templates aren't compiled, so a broken one fails these tests or the send, not the build.
- **Tests read the rendered email.** The functional and integration fakes implement `IEmailSender`; a templated email is rendered by the real `LiquidEmailRenderer` before they record it. `MimeKitEmailSenderSend` covers the SMTP part, both methods included, against a Mailpit container.
- **A message given whole is the caller's.** `SendAsync(to, from, subject, ...)` encodes nothing, so a caller that puts user input in `htmlBody` must encode it. Prefer a template.
- **A dependency.** Fluid.Core (MIT) brings Parlot. Its templates are trusted files from the repository, so its sandbox limits aren't needed.
- **Still no provider-hosted templates.** Mailpit renders exactly what production sends, and any SMTP provider works.
- Sending stays best-effort and inside the request, as before: a failed send isn't retried.
