---
title: "ADR 046: Domain event handlers send the emails that follow a change"
weight: 460
---

# ADR 046: Domain event handlers send the emails that follow a change

## Status
Accepted. Decided on 2026-12-16. Amends [ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}}) (who emails an invitation, and what its response says) and [ADR 040]({{< relref "architecture-decisions/adr-040-liquid-email-templates-and-one-sender" >}}) (where `InvitationEmail` lives). Amended by [ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}}) (the email is queued, and its link is stored encrypted while it waits).

## Context
`CreateInvitationHandler` did two jobs. It created the invitation, then loaded the inviter, sent the email, caught a failed send, logged it and reported it as `emailSent`. Half of its dependencies and half of its tests were about the email, and an inviter it couldn't find was a 404 for an invitation already saved. Meanwhile the domain events had no real work: their handlers only logged.

Alternatives considered:
- **Keep the email in the use case.** It's the only way the response can say whether the email went out. But every reaction added later grows the same handler.
- **Keep `emailSent` by storing the result on the invitation.** It needs a column, a second save from inside an event handler and a higher version, all for one hint.
- **A transactional outbox.** It's the only way to guarantee the email. Cartly leaves it out ([Transactions and side effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}})), and the owner has the link anyway.

## Decision
**A use case makes its change. An email that follows from it is sent by a domain event handler in Core.**
- `ListInvitation.Create` raises `ListInvitationCreatedEvent`. `ListInvitationCreatedEventHandler` loads the inviter and the list and sends the `InvitationEmail` through `IEmailSender`. The record moves to Core, next to its aggregate.
- **The event carries the token.** The invitation keeps only the token's hash, so no handler could load it. The event stays in memory, and is never logged or stored.
- **`emailSent` leaves the API.** The dispatcher logs a failed handler and carries on, so the use case can't know. The share dialog always shows the emailed invitation's link, to copy if the email doesn't arrive.

**What stays in the use case:**
- **An email that is the use case** (`ForgotPasswordHandler`, `ResendConfirmationHandler`): no aggregate changes, so nothing happened for an event to announce.
- **Dropping cached reads.** A failure there must reach the client ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})); an event handler would hide it and leave stale data.
- **Changes that must commit together,** such as using an invitation and adding the member: one save.

`UserNameUpdatedEvent` is gone: its handler only logged, and an event is added when something reacts to it.

## Consequences
- `CreateInvitationHandler` only creates the invitation, and a new reaction to one is a new handler.
- The owner isn't told when a send fails. The log has the error, under the event's name, without the invitation's id.
- The email is still sent during the request, so its latency is still part of it, and a crash right after the save still loses it.
- A domain event that carries a secret must never be logged or persisted. An outbox, if one is added, can't store `ListInvitationCreatedEvent` as it is.
