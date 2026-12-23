---
title: "Cartly docs"
type: "docs"
---

# Cartly

Cartly manages shopping lists for trips to the supermarket. A list has items with an optional note, quantity, unit and unit price, and it shows its running total and what's already in the cart. Its owner shares it with other people by email or link, and everyone on it edits it together. It runs at [cartly.andremelo.me](https://cartly.andremelo.me).

It started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`, and kept that template's architecture, guides and ADRs 001–018. Cartly's own decisions start at ADR 019.

## Where to start

| You want to… | Read |
|---|---|
| Run it on your machine | [Getting Started]({{< relref "getting-started" >}}) |
| Know what it does and what's next | [The product]({{< relref "product" >}}): the roadmap and the backlog |
| Change or add something | [Guides]({{< relref "guides" >}}): the project map, adding a feature, designing endpoints, the frontend, recipes, deploying |
| Understand why it's built this way | [Architecture]({{< relref "architecture" >}}) and the [Architecture Decisions]({{< relref "architecture-decisions" >}}) |
| Look up a tool or library | [The stack]({{< relref "stack" >}}): a page per tool, with how Cartly configures it and its gotchas |
| Get a quick answer | [FAQ]({{< relref "faq" >}}) and [Further reading]({{< relref "further-reading" >}}) |

## The stack in short

- **.NET 11** backend in **Clean Architecture** projects (Core, UseCases, Infrastructure, Web).
- **FastEndpoints**, one class per endpoint (REPR), and **Mediator** (source-generated) for commands and queries.
- **EF Core** on **PostgreSQL**, with a separate worker that applies the migrations.
- **ASP.NET Core Identity**: HttpOnly cookie sessions with antiforgery tokens for the app, short-lived bearer tokens for other clients, and permissions granted by role.
- **HybridCache** with **Redis**, **RabbitMQ** and **MailKit** for email, **Serilog** and **OpenTelemetry** for logs, traces and metrics.
- **Angular 22** with **Spartan** components, **Tailwind CSS 4**, **Signal Forms** and **TanStack Table**.
- **.NET Aspire** to run everything locally and to publish the production **Docker Compose** deployment, with a **YARP** gateway at its edge.

## Inspiration

Built on [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture) and [jasontaylordev/CleanArchitecture](https://github.com/jasontaylordev/CleanArchitecture), with patterns from [NimblePros/eShopOnWeb](https://github.com/NimblePros/eShopOnWeb). For design questions the ADRs don't settle, see [Further reading]({{< relref "further-reading" >}}).
