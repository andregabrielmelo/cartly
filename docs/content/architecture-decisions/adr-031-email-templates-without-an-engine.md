---
title: "ADR 031: Email templates without an engine"
weight: 310
---

# ADR 031: Email templates without an engine

## Status
Superseded by [ADR 039]({{< relref "architecture-decisions/adr-039-liquid-email-templates-and-one-sender" >}}).

## Context
Cartly sends four emails: the account confirmation, the password reset link, the reset code (Identity's code-only flow) and the list invitation. Each was one plain-text template in `Infrastructure/Email/Templates/`, a static class with a `Subject` and a `Body(...)`, and a link written out in full. The first deployment showed two problems with that:
- **A bare link isn't a good email.** People expect a button, and the account emails carried a long URL with a code in it.
- **The emails look the same as spam.** A message with a heading, a short paragraph and one clear action reads as Cartly's.

HTML email needs inline styles and table layouts, because many clients drop `<style>` blocks and ignore modern CSS. It also needs a plain-text alternative, for clients that don't show HTML and for spam filters.

Alternatives considered:
- **Resend's hosted templates.** Resend is the production SMTP provider. Its templates are edited in its dashboard and filled in by its HTTP API, not over SMTP. Using them means:
  - a second, Resend-only sender next to `MimeKitEmailSender`;
  - the wording living outside git, unreviewed and untested;
  - Mailpit in development can't render them, so development and production send different emails;
  - switching providers means rewriting every email.
- **A template engine** (Fluid/Liquid, Scriban, RazorLight, or MJML for responsive markup). It keeps the templates in the repository and testable, and it suits many emails or templates edited by people who don't code. For four short emails, it adds a dependency, a rendering step and a template language to learn, and Liquid's auto-escaping still has to be turned on and trusted.

## Decision
**One small HTML layout in C#, no engine.**
- `Infrastructure/Email/Templates/EmailLayout` (internal static) builds the HTML: the Cartly name, a heading, a paragraph, then a button with the link written out below it (`WithButton`) or a code (`WithCode`), and a footer. It uses a table layout and inline styles in the theme's neutrals.
- **Every value is HTML-encoded inside the layout** (`WebUtility.HtmlEncode`). Templates pass plain text, user input included: an invitation's list and inviter names are typed by users.
- **Each template keeps its `Subject` and its plain-text `Body(...)` and gains `Html(...)`,** which fills in the layout. The two bodies share the footer text.
- **`IEmailSender.SendAsync` takes both bodies** (`textBody`, and `htmlBody`, which may be null). `MimeKitEmailSender` builds the message with MimeKit's `BodyBuilder`, which sends `multipart/alternative` when there's an HTML body.
- **Links that carry a code or token put it in the fragment** (`/auth/reset-password#email=…&code=…`, `/invite#t=…`), so the button's address never reaches a server's access log (`WebAppSettings.LinkWithFragment`).

## Consequences
- **The emails are reviewed, tested and versioned with the code.** `EmailNotificationServiceSendInvitation` checks that names are encoded, and `MimeKitEmailSenderSend` (against Mailpit) that the message carries both parts.
- **Development shows the real emails.** Mailpit renders the same HTML and text that production sends.
- **Any SMTP provider works.** Resend stays a plain SMTP server.
- **The layout is code, not a template language.** A designer can't edit it without a pull request, and a richer design (columns, images, dark mode) is harder to write by hand.
- **Reconsider an engine** (Fluid is the first candidate: Liquid, sandboxed, no Razor runtime) when there are many emails, when people who don't code need to edit them, or when the layout needs responsive markup (MJML).
