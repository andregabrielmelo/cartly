---
title: "Further reading"
weight: 90
---

# Further reading

Where to look when the ADRs don't settle a design question. These are the sources Cartly's structure leans on; when a decision here follows one of them, the ADR says so.

## Templates this project builds on

- [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture): the Core / UseCases / Infrastructure / Web layout ([ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}})), ports in `Core/Interfaces`, query services in UseCases, `Ardalis.Result` (Cartly's results until ADR 040, now C# unions), `Ardalis.Specification` and REPR endpoints with FastEndpoints. Its [MailserverConfiguration](https://github.com/ardalis/CleanArchitecture/blob/main/src/Clean.Architecture.Infrastructure/Email/MailserverConfiguration.cs) is the shape of Cartly's typed settings.
- [jasontaylordev/CleanArchitecture](https://github.com/jasontaylordev/CleanArchitecture): application pipeline behaviors (its [PerformanceBehaviour](https://github.com/jasontaylordev/CleanArchitecture/blob/main/src/Application/Common/Behaviours/PerformanceBehaviour.cs) is the model for `Web/Behaviors`).
- [NimblePros/eShopOnWeb](https://github.com/NimblePros/eShopOnWeb): the token service and its settings validator (`ITokenClaimsService`, `JwtSettingsValidator`, [ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})), user context in traces and logs (`UserContextEnrichmentMiddleware`), the local build script (`scripts/BuildTestFormat.cs`), Playwright browser tests and the dev container. Its [pattern list](https://github.com/NimblePros/eShopOnWeb/blob/main/docs/explore/patterns.md) and [FAQ](https://github.com/NimblePros/eShopOnWeb/blob/main/docs/faq.md) are the models for this site's [Patterns]({{< relref "architecture/patterns" >}}) and [FAQ]({{< relref "faq" >}}).

## Articles behind specific decisions

By Milan Jovanović:

- [Clean Architecture](https://milanjovanovic.tech/articles/clean-architecture): the layering as a whole.
- [The Infrastructure layer in Clean Architecture](https://milanjovanovic.tech/blog/infrastructure-layer-clean-architecture): one folder per external concern in Infrastructure (Data, Email).
- [HybridCache in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0) and [Milan Jovanović's introduction to it](https://milanjovanovic.tech/blog/hybrid-cache-in-aspnetcore-new-caching-library): HybridCache with Redis as L2 ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})).
- The full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template), lists the articles behind its outbox, inbox, background jobs, audit log and caching, for when a project adds them.

## Design principles

- [Hexagonal architecture](https://alistair.cockburn.us/hexagonal-architecture/) (Alistair Cockburn): ports and adapters, the idea behind `IEmailNotificationService`: the use case owns the port, and Infrastructure's adapter decides how the email looks and is sent.
- [SOLID, DRY, KISS, YAGNI: design principles](https://geeksprogramming.com/key-principles-in-software-and-acronyms/#when-principles-collide): the principles and, in "When principles collide", how to choose between them ([Design principles]({{< relref "architecture/principles" >}})).
- [KISS, DRY, SOLID, YAGNI: a simple guide](https://medium.com/@hlfdev/kiss-dry-solid-yagni-a-simple-guide-to-some-principles-of-software-engineering-and-clean-code-05e60233c79f): a short introduction to the same principles.

## Frontend

- [Spartan](https://www.spartan.ng): the Angular components Cartly generates into `shared/ui`, built on its unstyled primitives ([ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}})).
- [Angular Signal Forms](https://angular.dev/guide/forms/signals/overview): forms as a signal model with a schema of validators ([ADR 026]({{< relref "architecture-decisions/adr-026-signal-forms" >}})).
- [Ismaestro/angular-example-app](https://github.com/Ismaestro/angular-example-app): the `core/`, `shared/`, `features/` layout ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}})).
- [TanStack Table](https://tanstack.com/table/latest/docs/framework/angular/angular-table): the headless table behind `shared/components/data-table`, after Spartan's data table ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})).

## Email

- [MailKit](https://github.com/jstedfast/MailKit) and [MimeKit](https://github.com/jstedfast/MimeKit): SMTP delivery and the `multipart/alternative` messages ([Email]({{< relref "stack/email" >}})).

## API design

- [Zalando RESTful API guidelines](https://opensource.zalando.com/restful-api-guidelines/): the detailed rules behind [Designing the API]({{< relref "guides/api-design" >}}), such as resource names, methods, status codes and query parameters.
- [Best practices for a pragmatic RESTful API](https://www.vinaysahni.com/best-practices-for-a-pragmatic-restful-api) (Vinay Sahni): how to weigh those rules, especially for operations that aren't CRUD. It's the source of the order the guide follows: a field, a sub-resource, a related collection, and only then an action route ([ADR 022]({{< relref "architecture-decisions/adr-022-pragmatic-resource-oriented-endpoints" >}})).

## Concurrency

- [Handling concurrency – Aggregate Pattern and EF Core](https://www.kamilgrzybek.com/blog/posts/handling-concurrency-aggregate-pattern-ef-core) (Kamil Grzybek) and [its sample](https://github.com/kgrzybek/efcore-concurrency-handling): one version for the whole aggregate, increased by any change inside it ([ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}})).
- [Handling concurrency conflicts](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) (EF Core docs): native and application-managed concurrency tokens, and resolving `DbUpdateConcurrencyException`.

## Money and units

- [NF-e/NFC-e technical layout](https://www.nfe.fazenda.gov.br/portal/principal.aspx) (SEFAZ): Brazil's fiscal receipt, the model for an item's quantity (`qCom`), unit price (`vUnCom`) and line total (`vProd`).
- [ISO 4217 at SIX](https://www.six-group.com/en/products-services/financial-information/market-reference-data/data-standards.html): currency codes and their minor units, which decide `Money`'s precision and rounding.
- [UNECE Recommendation 20](https://unece.org/trade/uncefact/cl-recommendations): standard codes for units of measure, for when `MeasurementUnit` grows.
- [Money](https://martinfowler.com/eaaCatalog/money.html), [Quantity](https://martinfowler.com/eaaDev/quantity.html) and [Value Object](https://martinfowler.com/bliki/ValueObject.html) (Martin Fowler): `Money` and `Quantity` as immutable values with their currency or unit, arithmetic that refuses to mix them, and allocation that keeps every cent. `TODO.md` lists what of them Cartly leaves out on purpose.
- [Intl.NumberFormat](https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/Intl/NumberFormat) (MDN): locale-aware money formatting in the frontend, and the currency's digits (`currencyDigits`).

## Blogs worth checking when in doubt

- [Milan Jovanović](https://milanjovanovic.tech/blog): practical .NET architecture, EF Core and messaging patterns.
- [Ardalis (Steve Smith)](https://ardalis.com/blog/): Clean Architecture, DDD, specifications and the Result pattern.
- [Jason Taylor](https://jasontaylor.dev/): Clean Architecture with ASP.NET Core and the reasoning behind his template.
- [Martin Fowler](https://martinfowler.com/): the patterns underneath (enterprise application architecture, refactoring, testing, distributed systems).

None of these is a rulebook. When one conflicts with an ADR, the ADR wins, and changing it means a new or amended ADR.
