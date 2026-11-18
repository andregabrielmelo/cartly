---
title: "Cartly docs"
type: "docs"
---

# Cartly

Cartly manages shopping lists for trips to the supermarket: items with quantities, units and prices, a running total against an optional budget, completed trips kept as history, and lists shared with other people as editors or viewers. See the [Roadmap]({{< relref "roadmap" >}}) and the [Backlog]({{< relref "backlog" >}}).

It started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`, and keeps that template's guides, design decisions and ADRs; Cartly's own decisions start at ADR 019.

## Stack

- **.NET 10** backend using **Clean Architecture** (Core / UseCases / Infrastructure / Web)
- **FastEndpoints** + the **REPR pattern** for API endpoints
- **Mediator** for CQRS-style command/query handling
- **EF Core** + **PostgreSQL** for persistence
- **Angular** frontend, proxying `/api` to the API from its dev server
- **Cookie sessions** with ASP.NET Core Identity (HttpOnly, `SameSite=Strict`, antiforgery tokens), with role-based permissions
- **.NET Aspire** to orchestrate the API, database, and frontend together in local dev

## Getting Started

Use the **Use this template** button on GitHub, then head to [Getting Started]({{< relref "getting-started" >}}) to rename the solution and run it locally.

The [Guides]({{< relref "guides" >}}) show how to work in it: how the project fits together, adding a feature step by step, and common tasks. See [Goals & Design Decisions]({{< relref "design-decisions" >}}) for why the stack is put together the way it is, [Architecture Decisions]({{< relref "architecture-decisions" >}}) for a record of the specific calls made along the way, [Best Practices]({{< relref "best-practices" >}}) for explicit conventions to follow, and [API Reference]({{< relref "api-reference" >}}) for how the OpenAPI docs work.

## Inspiration

Built on [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture) and [jasontaylordev/CleanArchitecture](https://github.com/jasontaylordev/CleanArchitecture). For design questions the ADRs don't answer, see [Further reading]({{< relref "further-reading" >}}).
