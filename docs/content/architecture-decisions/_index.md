---
title: "Architecture Decisions"
weight: 60
---

# Architecture Decisions

Records of the significant architectural decisions made in Cartly: the context, the decision and its consequences. A record is history: when a decision changes, a newer ADR supersedes or amends it, and the older one's Status links to it. [The ADR process]({{< relref "architecture-decisions/process" >}}) explains how they're written and when to add one.

**Reading them:** start with the newest ADR on a topic, or follow the "Changed by" links below; an older record's body describes the code as it was then. [Goals & Design Decisions]({{< relref "architecture/design-decisions" >}}) is the overview of where things stand now.

| ADR | Decision | Status | Changed by |
|---|---|---|---|
| [001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}}) | Clean Architecture layering | Accepted | — |
| [002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}}) | .NET Aspire for local orchestration | Accepted, superseded in part | [033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}), [034]({{< relref "architecture-decisions/adr-034-migrations-in-a-worker" >}}) |
| [003]({{< relref "architecture-decisions/adr-003-fastendpoints-mediator" >}}) | FastEndpoints + Mediator over Controllers + MediatR | Accepted, superseded in part | [023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}}) |
| [004]({{< relref "architecture-decisions/adr-004-postgresql" >}}) | PostgreSQL as the database | Accepted | — |
| [005]({{< relref "architecture-decisions/adr-005-vogen-strongly-typed-ids" >}}) | Vogen for strongly-typed IDs and value objects | Accepted, superseded in part | [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}) |
| [006]({{< relref "architecture-decisions/adr-006-testing-strategy" >}}) | xUnit, NSubstitute, and functional tests against real Postgres | Accepted, amended | [035]({{< relref "architecture-decisions/adr-035-microsoft-testing-platform" >}}) |
| [007]({{< relref "architecture-decisions/adr-007-authentication-backend-for-frontend-keycloak" >}}) | Keycloak, a backend for frontend, and JWT Bearer for the API | Superseded | [010]({{< relref "architecture-decisions/adr-010-authentication-api-issued-tokens" >}}) |
| [008]({{< relref "architecture-decisions/adr-008-permission-based-authorization" >}}) | Permission-based authorization with Keycloak client roles | Superseded | [011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}}) |
| [009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}) | Problem details for use case results | Accepted, amended | [032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}), [040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) |
| [010]({{< relref "architecture-decisions/adr-010-authentication-api-issued-tokens" >}}) | The API issues access and refresh tokens | Superseded | [012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}}) |
| [011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}}) | Permissions granted by the user's role | Accepted, amended | [013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}}), [015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}) |
| [012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}}) | JWT authentication with FastEndpoints.Security | Superseded | [013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}}), [015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}) |
| [013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}}) | User management with ASP.NET Core Identity | Accepted, amended | [015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}) |
| [014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}}) | Rate limiting | Accepted | — |
| [015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}) | Cookie sessions with ASP.NET Core Identity | Accepted, amended | [018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}}) |
| [016]({{< relref "architecture-decisions/adr-016-https-in-development" >}}) | HTTPS in development with the ASP.NET Core development certificate | Accepted | — |
| [017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}}) | HybridCache for user reads, with Redis as its distributed layer | Accepted, amended | [040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) |
| [018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}}) | Bearer tokens for non-browser clients, next to the session cookie | Accepted | — |
| [019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}) | Domain primitives: Vogen for ids and values, enums for closed sets, SmartEnum only when values carry data | Accepted, superseded in part | [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}) |
| [020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}) | Optimistic concurrency for shopping lists with xmin and ETags | Accepted, superseded in part | [024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}), [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}), [038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}) |
| [021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}}) | Sharing lists with roles and invitation tokens | Accepted, superseded in part | [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}) |
| [022]({{< relref "architecture-decisions/adr-022-pragmatic-resource-oriented-endpoints" >}}) | Pragmatic resource-oriented endpoints | Accepted, superseded in part | [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}) |
| [023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}}) | A folder per endpoint, one type per file | Accepted | — |
| [024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}) | Application-managed aggregate versions | Accepted, superseded in part | [038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}) |
| [025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}}) | Spartan UI, a light and dark theme, and the frontend's UI patterns | Accepted, amended | [030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}) |
| [026]({{< relref "architecture-decisions/adr-026-signal-forms" >}}) | Signal Forms, with every error of a field shown | Accepted | — |
| [027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}}) | Frontend structure | Accepted | — |
| [028]({{< relref "architecture-decisions/adr-028-logging-with-ilogger" >}}) | Logging with ILogger and source-generated hot paths | Accepted | — |
| [029]({{< relref "architecture-decisions/adr-029-domain-services" >}}) | Domain services, only when no single object owns the rule | Accepted | — |
| [030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}) | Paged collections are sorted and searched by the API | Accepted | — |
| [031]({{< relref "architecture-decisions/adr-031-email-templates-without-an-engine" >}}) | Email templates without an engine | Accepted | — |
| [032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}) | Aggregates throw domain exceptions | Accepted, amended | [040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) |
| [033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}) | Production is an Aspire-published Docker Compose file behind a YARP gateway | Accepted | — |
| [034]({{< relref "architecture-decisions/adr-034-migrations-in-a-worker" >}}) | Migrations run in a worker the API waits for | Accepted | — |
| [035]({{< relref "architecture-decisions/adr-035-microsoft-testing-platform" >}}) | Tests run on Microsoft.Testing.Platform | Accepted | — |
| [036]({{< relref "architecture-decisions/adr-036-public-api-reference-and-committed-contract" >}}) | A public API reference and a committed contract | Accepted | — |
| [037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}) | The simple shopping list and its money model | Accepted | — |
| [038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}) | One save per write, and versions raised on save | Accepted | — |
| [040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) | Results as C# union types | Accepted | — |

The decisions behind features Cartly leaves out (Keycloak and the backend for frontend, background jobs, the transactional outbox, auditing, output caching, file storage, API versioning, third-party sign-in) are recorded in the full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template/tree/main/docs/content/architecture-decisions). Its numbers differ: its ADRs 010 and 014 are 008 and 009 here, and the HybridCache half of its ADR 011 is ADR 017 here.
