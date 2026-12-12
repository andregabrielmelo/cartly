---
title: "ADR 040: Liquid email templates and one email sender"
weight: 400
---

# ADR 040: Liquid email templates and one email sender

## Status
Accepted. Supersedes [ADR 031]({{< relref "architecture-decisions/adr-031-email-templates-without-an-engine" >}}).

## Context
ADR 031 kept every email in C#. Each email was an `internal static` class with a `Subject`, a plain-text `Body(...)` and an `Html(...)`, and the HTML was a raw string in `EmailLayout`. Three classes sent email, each repeating the same steps: pick the template, build the link, read `Mailserver:FromAddress`, then call the transport.
- `MimeKitEmailSender` was Core's `IEmailSender`. It took five positional strings, so the text and HTML bodies were easy to swap by mistake.
- `AccountEmailSender` was ASP.NET Core Identity's `IEmailSender<ApplicationUser>`, called only by `IdentityService`.
- `EmailNotificationService` was the use cases' `IEmailNotificationService`, called only by `CreateInvitationHandler`.

That had costs:
- **A new email touched three places,** and which three depended on who asked for it. An account email meant a method on `AccountEmailSender`; any other meant a method on the port and on its implementation.
- **The wording and markup were C# strings.** Each email wrote its sentences twice, once in `Body()` and once in `Html()`. Its HTML only made sense read through `EmailLayout`'s raw string.
- **Encoding was a discipline, not a default.** The HTML was safe only because `EmailLayout` passed every argument through `WebUtility.HtmlEncode`. A value added to the layout without it would have let a list name inject markup.
- **The sender logged each subject,** and an invitation's subject names its inviter and its list.

ADR 031 named Fluid as the engine to reconsider and named the triggers. The trigger now is that the wording and markup should live in files that read as the email, and that every email should go through one sender.

## Decision
**One sender.** Core's `IEmailSender.SendAsync<TEmail>(TEmail email, CancellationToken)` takes a typed record that implements `IEmail` (`string To`). The record carries data only: names, ids, codes, tokens. It never carries a link or markup.
- Every caller uses this port: use cases (`CreateInvitationHandler` sends an `InvitationEmail`) and `IdentityService` (`EmailConfirmationEmail`, `PasswordResetEmail`).
- Identity's `IEmailSender<TUser>` is no longer implemented. The app uses `AddIdentity`, not `MapIdentityApi`, so nothing in Identity calls it.

**Each email is a folder in `Infrastructure/Email/Templates/<Name>/`.** It holds:
- the record, unless a use case owns it (`InvitationEmail` is in `UseCases/Invitations/CreateInvitation`);
- an `IEmailTemplate<TEmail>`, which gives the folder name and the values the files read besides the record's properties. That's the link, built in C# with `WebAppSettings.LinkWithFragment`, so a code or token always goes in the fragment (ADR 021);
- `Subject.liquid`, `Text.liquid` and `Html.liquid`.

`Shared/` holds the HTML layout and the button and footer partials. The files are embedded resources. Each template is registered in `InfrastructureServiceExtensions`.

**[Fluid](https://github.com/sebastienros/fluid) (`Fluid.Core`) renders them,** configured in one place, `LiquidEmailRenderer`:
- strict variables and filters, so a misspelled name fails the send instead of leaving a blank;
- `Html.liquid` renders with `HtmlEncoder.Create(UnicodeRanges.All)`, which encodes every value but keeps accented letters readable;
- the subject and text render without an encoder;
- the rendered HTML enters `Shared/Layout.liquid` already encoded (`StringValue.Create(html, encode: false)`), so no template ever uses `raw`.

**`EmailSender` composes, `IEmailTransport` delivers.** `EmailSender` resolves the email's template, renders it, and builds the `MimeMessage` with both bodies as `multipart/alternative`. `SmtpEmailTransport` (MailKit) only delivers that message. The log names the kind of email, never its subject, address, link or code.

## Consequences
- **A new email** is a record, a template class, three Liquid files and a registration line. Whoever sends it calls the same port.
- **The wording and markup read as what they are.** The text and HTML of one email sit side by side, and the HTML is HTML. Each email still writes its sentences once per body, as mailers usually do, because the two bodies differ in layout.
- **Encoding is a default.** User input can't write markup unless a template uses `raw`, and `EmailSenderSend` fails the build if one does. The same test checks that every `IEmail` has a registered template and that every file parses. Templates aren't compiled, so a broken one fails these tests or the send, not the build.
- **Tests read the real message.** The functional and integration fakes replace `IEmailTransport` and record the `MimeMessage` exactly as composed.
- **A dependency.** Fluid.Core (MIT) brings Parlot. Its templates are trusted files from the repository, so its sandbox limits aren't needed.
- **Still no provider-hosted templates.** Mailpit renders exactly what production sends, and any SMTP provider works.
- Sending stays best-effort and inside the request, as before: a failed send isn't retried.
