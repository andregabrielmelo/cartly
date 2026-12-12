---
title: "How the project fits together"
weight: 10
---

# How the project fits together

A map of the repository for your first hour in it: where things live, what happens to a request, what the names mean, and where to look when you need to change something. Paths are relative to the repository root. For the tools it's built with, and how Cartly uses each one, see [The stack]({{< relref "stack" >}}).

## The repository

| Path | What's in it |
|---|---|
| `backend/` | The .NET solution (`Cartly.slnx`): the API, the Aspire host and the tests |
| `frontend/` | The Angular app |
| `docs/` | This documentation site (Hugo) |
| `deploy/` | What runs on the production server besides Docker Compose: certbot's deploy hook (`certbot/cartly-deploy-hook.sh`), which copies the renewed certificate to the gateway |
| `scripts/` | `BuildTestFormat.cs` (every CI check, locally), `export-openapi.sh` (after changing the API) and `check-doc-snippets.py` (after changing code these docs quote) |
| `.github/` | CI workflows, Dependabot, and path-specific instructions for agents |
| `AGENTS.md`, `CLAUDE.md` | Rules and commands for coding agents. Worth reading for people too |

### Backend projects (`backend/src/`)

Dependencies point inward: each project may use the ones listed above it, never the ones below. `AGENTS.md` §2 has the exact rules, and `Cartly.ArchitectureTests` enforces them.

| Project | Holds | Example |
|---|---|---|
| `Cartly.SharedKernel` | Base types every layer uses: `EntityBase`, `IRepository<T>`, domain event plumbing, the persistence exceptions use cases catch | `IRepository.cs` |
| `Cartly.Core` | The domain: aggregates with their value objects, specifications, domain events and handlers, and the exceptions they throw when a rule refuses an action; shared value objects (`Money`, `Quantity`) and smart enums (`Currency`, `MeasurementUnit`); interfaces ("ports") for things outside the process | `Aggregates/ShoppingListAggregate/ShoppingList.cs`, `Interfaces/IEmailSender.cs` |
| `Cartly.UseCases` | What the application does: one folder per command or query, with its handler, and each aggregate's ready-made errors (`ShoppingListErrors`). Also list query-service interfaces, the `Role` and `Permission` smart enums and the port `IIdentityService` | `ShoppingLists/AddShoppingListItem/AddShoppingListItemHandler.cs` |
| `Cartly.Infrastructure` | How it's done: EF Core and Postgres, repository and query-service implementations, ASP.NET Core Identity for accounts, email over SMTP | `Data/Queries/ListUsersQueryService.cs` |
| `Cartly.Web` | The HTTP API: endpoints, validation, authentication, middleware, error responses, and the composition root (`Program.cs`, `Configurations/`) | `Endpoints/ShoppingLists/AddShoppingListItem/AddShoppingListItemEndpoint.cs` |
| `Cartly.MigrationService` | A worker that applies the EF Core migrations and exits; the API waits for it to succeed ([ADR 034]({{< relref "architecture-decisions/adr-034-migrations-in-a-worker" >}})) | `MigrationWorker.cs` |
| `Cartly.ServiceDefaults` | Shared by every host: OpenTelemetry (logs, traces, metrics), health checks, service discovery | `Extensions.cs` |
| `Cartly.AppHost` | The topology: locally it starts Postgres, Redis, the migrations worker, Mailpit, the API and Angular together; `aspire publish` turns the same topology, plus the YARP gateway, into the production Docker Compose file | `AppHost.cs`, `Extensions/` |

### Tests (`backend/tests/`)

| Project | Tests | Needs |
|---|---|---|
| `Cartly.UnitTests` | Domain rules and handlers, with fakes (NSubstitute) | nothing |
| `Cartly.IntegrationTests` | Repositories, ASP.NET Core Identity (`IdentityService`), query services and migrations, against a real Postgres | Docker or Podman |
| `Cartly.FunctionalTests` | Real HTTP calls through the whole API (a folder per feature, such as `User/` and `ShoppingLists/`), against a real Postgres, signed in for real with the session cookie and antiforgery token, including logout and sessions ending | Docker or Podman |
| `Cartly.ArchitectureTests` | The layering and naming rules | nothing |
| `Cartly.AspireTests` | The real AppHost starts and the API turns healthy; browser tests of critical journeys (Playwright, `EndToEnd/`) | Docker or Podman, a trusted development certificate, Chromium |

### Frontend (`frontend/src/app/`)

| Folder | Holds |
|---|---|
| `core/` | What the app runs on, by kind: `constants/` (`API_BASE`, the measurement units' labels and symbols), `enums/` (`Permission`, `MeasurementUnit`, `Theme`), `interceptors/` (the auth interceptor), `router/` (the guards, `safeReturnUrl`, `takeFragmentParams`), `services/` (`AuthService`, `CurrentUserService`, `ThemeService`), `types/` (the generated API types, `ApiSchema<'X'>`, `problem.ts`) |
| `shared/` | What any feature reuses: `components/` (the layouts and header, the theme toggle, the data table, field errors, the reveal toggle), `validators/` (`fieldErrorsFrom`), `ui/` (Spartan's generated components), `testing/` (spec helpers) |
| `features/<feature>/` | Everything one feature owns: `<feature>.routes.ts`, `pages/` and `components/` (a folder each), `services/` (`<feature>-service.ts`, its HTTP calls), `types/` (`<feature>-model.ts`, its API types, aliases of the generated ones), `testing/` |

The rules, and the check `npm run lint` runs, are in `.github/instructions/frontend.instructions.md` (Project structure; [ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}})).

## What happens to a request

Saving your name on the profile page sends `PUT /api/users/7` with `{ "name": "Ada" }`. Here's its path, with the file that handles each step:

1. **Angular.** `ProfilePage` calls `ProfileService.update` (`features/profile/services/profile-service.ts`). The browser sends the session cookie by itself, and HttpClient adds the antiforgery token (`X-XSRF-TOKEN`, from the `XSRF-TOKEN` cookie). If the API answers 401 (the session ended), `auth-interceptor.ts` sends the user to sign in.
2. **Dev server proxy.** `frontend/proxy.conf.mjs` strips `/api` and forwards `PUT /users/7` to the API.
3. **API middleware** (`Web/Configurations/MiddlewareConfigurations.cs`, in this order): forwarded headers (from a known proxy only), the HTTPS redirect, error handling, authentication (Identity's cookie, with its security stamp check), `UserContextEnrichmentMiddleware` (the user's id on the trace and the log scope), the rate limiter (by `user_id`, or by address), the antiforgery check for a signed-in session's unsafe requests, authorization, which enforces the endpoint's `Permissions(...)`, then `ConcurrencyConflictMiddleware` (a lost race is 409) and `DomainExceptionMiddleware` (a rule the aggregate refused is 409, or 404).
4. **Endpoint.** FastEndpoints routes to `UpdateUserEndpoint` (`Web/Endpoints/Users/UpdateUser/UpdateUserEndpoint.cs`), binds `UpdateUserRequest`, and runs `UpdateUserValidator`. Invalid input stops here with a 400 (FastEndpoints' `ErrorResponse`). Otherwise the endpoint turns the request into an `UpdateUserCommand` and sends it.
5. **Mediator.** `LoggingBehavior` (`Web/Behaviors/`) logs the command's name (never its contents) and times it, then calls the handler. For a query marked `ICacheable` (such as `GetUserQuery`), `CachingBehavior` answers from HybridCache when it can (ADR 017).
6. **Handler.** `UpdateUserHandler` loads the user through `IRepository<User>` and checks, with `ICurrentUser`, that you may change it. It changes the user through a domain method (`User.UpdateName`), saves, and returns `Result<UserDto>`.
7. **Database.** `EntityFrameworkRepository` (Infrastructure) saves with EF Core to Postgres. After a successful save, `EventDispatchInterceptor` publishes any domain events the entity raised.
8. **Back out.** The endpoint maps the `Result` with `ResultExtensions.ToOkResult`. Success becomes `200` with an `UpdateUserResponse`; `NotFound`, `Forbidden` or `Invalid` becomes a problem details response, as does a `DomainException` an aggregate threw, through `DomainExceptionMiddleware` ([ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})) ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})).

To see this for yourself, run the app, open the Aspire dashboard's **Traces** tab, and open the trace for one request.

## Vocabulary

| Term | Here it means | Example |
|---|---|---|
| **Endpoint** | One class per HTTP operation (FastEndpoints, REPR: Request, Endpoint, Response). This replaces MVC controllers; there are none | `GetUserEndpoint` |
| **Request / response** | Plain classes for what goes over the wire. Never an entity | `UpdateUserRequest`, `UserRecord` |
| **Validator** | Checks a request's shape (required, length, format), in its own file next to the endpoint | `UpdateUserValidator` |
| **Mapper** | Turns a use case's DTO into the response | `GetUserByIdMapper` |
| **Command** | A request to change something, as a record. Returns `Result` or `Result<T>` | `UpdateUserCommand` |
| **Query** | A request to read something, as a record. Changes nothing | `GetUserQuery`, `ListUsersQuery` |
| **Handler** | The code that carries out one command or query. Endpoints send through Mediator; they never call a handler directly | `UpdateUserHandler` |
| **`Result`** | What a handler returns instead of throwing: `Success`, `NotFound`, `Forbidden`, `Invalid`, `Conflict`... `ResultExtensions` maps each one to an HTTP status | `Result<UserDto>.NotFound()` |
| **DTO** | What a handler returns: plain data, never the entity | `UserDto` |
| **Aggregate** | An entity that guards its own rules. Changed only through its methods, saved and loaded as a unit | `User` |
| **Value object** | A small type with a rule built in, so an invalid value can't exist: a Vogen type for an id or one value, a `ValueObject` subclass for several | `UserName`, `ShoppingListId` (Vogen); `EmailAddress`, `Money`, `Quantity` |
| **Domain exception** | What an aggregate throws when a business rule refuses an action; Web answers it with 409, or 404 for something not in the aggregate ([ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})) | `TooManyItemsException` |
| **Version / ETag** | A shopping list's `Version`, raised by every save that changes it, sent as a strong `ETag`; `If-Match` makes a change conditional, and a lost race is 409 | `IHasOptimisticLock`, `EntityTags` |
| **`Optional<T>`** | A PATCH field that may be absent (`default`, leave it) or given, `null` included (clear it) | `ShoppingListItemChanges` |
| **`ForField`** | `ResultFields`' extension: names the request field an `Invalid` result is about, so the 400 lands under that field | `price.ForField("unitPrice")` |
| **Repository** | `IRepository<T>`: load, add, update and delete aggregates. Use it when you're going to change something | `IRepository<User>` |
| **Specification** | A named, reusable query for the repository | `UserByIdSpecification` |
| **Query service** | An interface in UseCases, implemented in Infrastructure, that reads straight into DTOs. Use it for lists, projections and joins | `IListUsersQueryService` |
| **`PagedResult<T>`** | A page of items plus the page number, page size, total count and total pages | `ListUsersHandler` |
| **Domain event** | Something that happened in the domain, published in-process after the save | `UserRegisteredDomainEvent` |
| **Profile / account** | A person is a profile, the domain `User` (name, phone), and an ASP.NET Core Identity account, `ApplicationUser` (email, password, roles, lockout), linked by the profile's `UserId` | `User`, `IIdentityService` |
| **Port** | An interface in `Core/Interfaces` or `UseCases/Interfaces` for something outside the process. Infrastructure implements it | `IEmailSender` |
| **Permission** | Something a role grants, such as `users:read`, carried in the session's `permissions` claims and checked by FastEndpoints | `Permissions(Permission.UsersRead)` |
| **`ICurrentUser`** | The caller: their `Id` (the session's `user_id`) and permissions. Use it for "only the owner may..." rules | `UpdateUserHandler` |
| **Feature service** | The Angular class that makes a feature's HTTP calls. Components never use `HttpClient` directly | `UsersService` |

## To change X, look in Y

| To change... | Look in |
|---|---|
| The sign-in and registration pages, and the account pages (confirm email, forgot and reset password) | `frontend/src/app/features/auth/`: `auth.routes.ts`, `pages/` (`login-page/`, `register-page/`, the account pages), `components/resend-confirmation/` (shared by both), `services/account-service.ts` for the account flows; `core/router/safe-return-url.ts` (a safe `returnUrl`); the change-password form in `features/profile/` |
| Sign-in, registration and sign-out | `Web/Endpoints/Authentication/`, `UseCases/Authentication/`, `UseCases/Users/RegisterUser/` |
| Email confirmation, password reset and change | the endpoints and use cases above, `Infrastructure/Identity/` (`IdentityService`, `IdentityResultExtensions`), `Infrastructure/Email/Templates/` (`EmailConfirmation/`, `PasswordReset/`), `Infrastructure/WebAppSettings.cs`, `UseCases/Users/RegisterUser/RegisterUserHandler.cs` |
| Rate limits | `Web/Configurations/RateLimitingConfigurations.cs` (the `authentication` and `invitations` policies, the address partition), the `RateLimiting` and `ForwardedHeaders` settings (`Web/Settings/`), ADR 014 |
| Accounts: passwords, lockout, roles, the security stamp | `Infrastructure/Identity/` (`IdentityService`, `ApplicationUser`), the Identity options in `InfrastructureServiceExtensions`, `UseCases/Interfaces/IIdentityService.cs`, `UseCases/Constants/PasswordConstants.cs` |
| The roles, their permissions and their seeding | `UseCases/Authorization/Role.cs` (a smart enum), `Infrastructure/Data/Configurations/IdentityRoleConfiguration.cs` |
| The session: cookie, claims, lifetime, stamp checks | the `ConfigureApplicationCookie` and `SecurityStampValidatorOptions` settings in `InfrastructureServiceExtensions`, `Infrastructure/Identity/ApplicationClaimsPrincipalFactory.cs`, `UseCases/Authorization/AppClaimTypes.cs`, `Web/Services/CurrentUser.cs`, ADR 015 |
| CSRF: the antiforgery token | `Web/Configurations/AntiforgeryConfigurations.cs`, `Web/Endpoints/Authentication/GetAntiforgeryToken/GetAntiforgeryTokenEndpoint.cs`, `withXsrfConfiguration` in `frontend/src/app/app.config.ts` |
| What's proxied to the API | `frontend/proxy.conf.mjs` |
| Permissions, and which role has them | `UseCases/Authorization/Permission.cs` and `Role.cs` (smart enums), `frontend/src/app/core/enums/permissions.ts` |
| Error responses | `Web/Extensions/ResultExtensions.cs`, `Web/Configurations/MiddlewareConfigurations.cs` |
| Logging | `Web/Configurations/LoggerConfigs.cs`, the `Serilog` and `Logging` settings |
| Settings and their validation | `Web/Configurations/OptionConfigurations.cs`, and the options class next to what uses it |
| The database schema | `Infrastructure/Data/Configurations/`, then a migration in `Infrastructure/Data/Migrations/` |
| Seed data (Development only) | `Infrastructure/Data/SeedData.cs` |
| Email: delivery and the wording | `Infrastructure/Email/` (`EmailSender`, `LiquidEmailRenderer`, `SmtpEmailTransport`, `Templates/<Name>/` with each email's Liquid files and `Shared/Layout.liquid`), the `Mailserver` settings ([Email]({{< relref "stack/email" >}})) |
| Health checks | `ServiceDefaults/Extensions.cs`, `Infrastructure/InfrastructureServiceExtensions.cs` |
| Which services run, locally and in production | `AppHost/AppHost.cs`, `AppHost/Extensions/` |
| The production deployment: the gateway, its routes and headers, the images | `AppHost/AppHost.cs` (publish mode), `AppHost/Extensions/GatewayExtensions.cs`, `.github/workflows/publish.yml`, [Deploying]({{< relref "guides/deploying" >}}) |
| How migrations are applied | `src/Cartly.MigrationService/`, `Web/Configurations/DatabaseConfigurations.cs` (Development only) |
| Shopping lists and their items | `Core/Aggregates/ShoppingListAggregate/`, `UseCases/ShoppingLists/`, `Web/Endpoints/ShoppingLists/`, `Infrastructure/Data/Configurations/ShoppingList*Configuration.cs`, `Infrastructure/Data/Queries/ListShoppingListsQueryService.cs`, `frontend/src/app/features/shopping-lists/` |
| Sharing: members and invitations | `ShoppingList.AddMember` and friends, `Core/Aggregates/ListInvitationAggregate/`, `UseCases/Invitations/` (`ITokenHasher` in `UseCases/Interfaces`, `Infrastructure/Security/HmacTokenHasher`), `Web/Endpoints/Invitations/`, `frontend/src/app/features/invitations/` and `shopping-list-share-dialog` |
| Money, currencies and units | `Core/ValueObjects/` (`Money`, `Quantity`), `Core/Enumerations/` (`Currency`, `MeasurementUnit`), `Infrastructure/Data/Converters/EnumEfCoreConverters.cs`, `frontend/src/app/core/constants/measurement-units.ts` |
| Concurrency: versions, ETags, 409 and 412 | `SharedKernel/IHasOptimisticLock.cs`, `Infrastructure/Data/Interceptors/OptimisticLockInterceptor.cs`, `Web/Extensions/EntityTags.cs`, `UseCases/Concurrency/ConcurrencyErrors.cs`, `Web/Middleware/ConcurrencyConflictMiddleware.cs` |
| Sorting and searching a table | `Web/Extensions/SortParameter.cs`, the query service (`SearchPatterns`), `frontend/src/app/shared/components/data-table/` (`injectTableQuery`) |
| The theme | `frontend/src/styles.css` (the tokens), `core/services/theme-service.ts`, `public/theme-init.js` |
| The API contract the frontend uses | `backend/openapi/v1.json` and `frontend/src/app/core/types/api-types.ts`, both generated |
| Frontend routes | `frontend/src/app/app.routes.ts` |
| CI | `.github/workflows/` (see its `README.md`) |

## Naming

| Thing | Name and place |
|---|---|
| Aggregate | `Core/Aggregates/<Name>Aggregate/<Name>.cs`, with `<Name>Id.cs` and its value objects next to it |
| Specification | `Core/Aggregates/<Name>Aggregate/Specifications/<Name>By<What>Specification.cs` |
| Command or query | `UseCases/<Plural>/<UseCase>/<UseCase>Command.cs` or `<UseCase>Query.cs`, plus `<UseCase>Handler.cs`; domain event handlers in Core, `Core/Aggregates/<Aggregate>/Handlers/` |
| DTO | `UseCases/<Plural>/<Name>Dto.cs` |
| List query service | `UseCases/<Plural>/List<Plural>/IList<Plural>QueryService.cs`, implemented in `Infrastructure/Data/Queries/List<Plural>QueryService.cs` |
| Endpoint | `Web/Endpoints/<Plural>/<UseCase>/<UseCase>Endpoint.cs` (namespace `Cartly.Web.Endpoints.<Plural>.<UseCase>`), the same folder name as its use case, next to its own request, validator and mapper, one type per file ([ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}})); routes follow [Designing the API]({{< relref "guides/api-design" >}}) |
| EF configuration | `Infrastructure/Data/Configurations/<Name>Configuration.cs` |
| Vogen converter | an `[EfCoreConverter<T>]` line in `Infrastructure/Data/Converters/VogenEfCoreConverters.cs` |
| Domain service (rare, [ADR 029]({{< relref "architecture-decisions/adr-029-domain-services" >}})) | `Core/Services/<Operation>.cs`, named for the domain operation |
| Tests | One class per member or behavior: `UnitTests/Core/<Name>Aggregate/<Name><Member>.cs`, `UnitTests/UseCases/<Plural>/<UseCase>HandlerHandle.cs`, `IntegrationTests/Data/` (or `Identity/`), `FunctionalTests/<Feature>/<Name><Verb>.cs` (`User/UserGetById`) |
| Frontend | `features/<plural>/<plural>.routes.ts`, `services/<plural>-service.ts`, `types/<plural>-model.ts`, `pages/<singular>-list-page/` (or `<plural>-page/`), `components/<singular>-<role>/` |

The architecture tests check some of this: endpoints live in a feature namespace under `Cartly.Web`, handlers only in UseCases, and command and query names end in `Command` or `Query`.
