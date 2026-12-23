---
title: "ADR 049: Emails go through a RabbitMQ queue"
weight: 490
---

# ADR 049: Emails go through a RabbitMQ queue

## Status
Accepted. Decided on 2026-12-22. Amends [ADR 040]({{< relref "architecture-decisions/adr-040-liquid-email-templates-and-one-sender" >}}) (what implements `IEmailSender`) and [ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}}) (the email is no longer sent during the request, and its link is stored, encrypted, while it waits).

## Context
Every email was sent over SMTP inside the request that caused it. A slow server slowed the request down, and a send that failed was lost: nothing tried again, and whoever registered or was invited simply got no email.

Alternatives considered:
- **Retry inside the request.** It makes a slow request slower, and an outage of a few minutes still loses the email.
- **An in-memory queue with a background service.** It's the least code, but every deploy or crash empties it.
- **Hangfire, as in the full template.** It keeps jobs in Postgres, with retries and a dashboard, and needs no new server. It's the closest alternative. Its job arguments would hold the link in the database in plain text unless we encrypted them too, and it brings a job framework for one kind of job.
- **MassTransit or another bus library over RabbitMQ.** Retries and error queues come ready, but it hides the parts this project wants to show, for one message type.
- **A transactional outbox.** It closes the last gap (below), and still needs something to do the sending. It can be added in front of this queue later.

## Decision
**`IEmailSender` puts emails in RabbitMQ, and a background service in the API sends them.** The code is in `Infrastructure/Email/Queue/`; callers don't change.
- **`QueuedEmailSender`** implements `IEmailSender`. It renders the email and publishes it, and returns once RabbitMQ confirms that it's on disk.
- **`EmailQueueConsumer`**, a hosted service, takes one email at a time and sends it with `SmtpEmailSender`, now the only class that talks SMTP. It acknowledges a message only once the email is sent or is safely in another queue.
- **Three quorum queues.** `emails` holds what to send. A failed email goes to `emails.retry` with an expiration, and RabbitMQ moves it back when that passes. After `EmailQueue:MaxAttempts` tries (30, a minute apart by default) it goes to `emails.failed`, which keeps it for seven days.

**The message is encrypted.** ADR 046 says a secret such as an invitation's token must never be stored, and a queued email holds one, inside its link. So the body is encrypted with ASP.NET Core Data Protection, whose keys are in Postgres. RabbitMQ's disk, its management page and anyone reading the queue see no address, name or link, and a message this API didn't write is set aside, never sent.

**RabbitMQ is optional at runtime.** The API needs the `messaging` connection string to start, but connects on first use and doesn't report RabbitMQ in its readiness check. While it's down, an email fails as it did when SMTP was down: it's logged, and the request succeeds.

**The consumer runs inside the API,** not in a process of its own: at Cartly's volume a second service would only add something to deploy. Several API instances share the queue safely.

## Consequences
- A request no longer waits for SMTP, and an outage of up to about half an hour delays emails instead of losing them.
- **An email can arrive twice:** when the API stops after SMTP accepted it and before RabbitMQ heard so. Delivery is at least once.
- **An email can still be lost** if the API stops between saving the change and publishing, or if RabbitMQ is down at that moment. Closing that gap takes the transactional outbox, which Cartly still leaves out.
- A retried email can arrive late. Its link's lifetime counts from when it was made, not from when it arrives.
- Every try counts the same, so an address the server refuses for good is also tried thirty times.
- There's one more container to run, with a password and a volume to keep. Its node name is fixed (`RABBITMQ_NODENAME`), because RabbitMQ stores its data under that name and Compose would otherwise change it with every new container.
