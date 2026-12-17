---
title: "Common tasks"
weight: 30
---

# Common tasks

Short recipes for things that come up after the first feature. Each one lists the files to touch and a file in the repository that already does it. For a whole new feature, follow [Adding a feature, step by step]({{< relref "guides/adding-a-feature" >}}) instead.

## Add a permission and protect an endpoint

1. Add an instance to the `Permission` smart enum (`UseCases/Authorization/Permission.cs`): `public static readonly Permission ProjectsRead = new(nameof(ProjectsRead), "projects:read");`. `Permission.List` picks it up.
2. Grant it to the roles that should have it in `UseCases/Authorization/Role.cs` (`Admin` gets `[.. Permission.List]` already). Users get it at their next sign-in or security stamp check, within 30 minutes (`ApplicationClaimsPrincipalFactory` writes it as a `permissions` claim).
3. Protect the endpoint in the way that fits:
    - **Who you are** decides it: `Permissions(Permission.X)` in `Configure()`. See `Web/Endpoints/Users/List/ListUsersEndpoint.cs`.
    - **What you touch** decides it ("the owner, or anyone with X"): check in the handler with `ICurrentUser`, and return a `Forbidden` error from `<Aggregate>Errors` that names the action (`UserErrors.CannotUpdateOthers`). See `UseCases/Users/Update/UpdateUserHandler.cs`.
4. Add it to `frontend/src/app/core/enums/permissions.ts`, so the UI can hide what the user can't do.
5. In functional tests, sign in with a role that has it and one that doesn't (`factory.CreateSignedInSessionAsync(Role.Admin)` and `factory.CreateSignedInSessionAsync()`), and test both. Add a case to `RolePermissionsFor` (unit tests) for the roles that get it. In text, write `Permission.X.Value`: its `ToString()` is the C# name.

## Make an endpoint public

1. Call `AllowAnonymous()` in `Configure()`. Without it, FastEndpoints requires a signed-in user.
2. Add the route to `ExpectedAnonymousRoutes` in `FunctionalTests/EndpointAuthorization.cs`. The test fails until you do, so making something public is always a reviewed change.
3. Give it a rate limit policy ([below](#limit-one-endpoint)), especially if it does anything expensive or sends email.
4. The SPA reaches it like any other `api/...` URL; the browser sends the session cookie only if there is one, and a public endpoint simply ignores it.

## Sort and search a list

A paged collection is sorted and searched by the API, never by the browser ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}), [Designing the API]({{< relref "guides/api-design#sorting-and-searching-collections" >}})). `ListShoppingLists` is the example to copy:

1. **The fields:** an enum of what may be sorted, next to the query (`UseCases/ShoppingLists/List/ShoppingListSortField.cs`), and a `SortOrder<TField>` (`UseCases/Sorting`) on the query record, with the search text.
2. **The request:** `sort` and `q`, bound from `PaginationConstants.SortParameter` and `SearchParameter` (`ListShoppingListsRequest`). The validator accepts only the enum's names, with an optional leading minus (`SortParameter.IsValid<TField>`, its message from `SortParameter.Describe<TField>()`), and caps `q` at `PaginationConstants.MaxSearchLength`. The endpoint turns `sort` into a `SortOrder<TField>` with `SortParameter.TryParse`.
3. **Search in SQL:** the query service's `FromSqlRaw` keeps every value a `{n}` parameter, and matches ignoring case and accents:
    ```sql
    AND ({1} = '' OR unaccent(name) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\')
    ```
    with `SearchPatterns.Literal(search)` as the parameter, which escapes `\`, `%` and `_` so they match themselves. An empty search matches every row. Never build SQL text from a request value.
4. **Sort in LINQ:** an `ApplyOrdering(sort)` extension for the entity (`Data/Queries/ShoppingListQueryExtensions`), chained after `AsNoTracking()`. It's a `switch` over `sort.Field` to a fixed `OrderBy` or `OrderByDescending`, then one `.ThenBy(list => list.Id)` after the `switch`, so pages neither repeat nor skip rows. A nullable field first sorts by whether it's missing (`OrderBy(list => list.Store == null)`), so missing values come last either way. The count can run on the ordered query: EF Core leaves the order out of it.
5. **Cache key:** if the query is `ICacheable`, its key includes the sort and the search, as `ListUsersQuery`'s does.
6. **The frontend:** the table's state lives in the URL through `injectTableQuery`, and `app-data-table` sends `sort` and `q` ([A table]({{< relref "guides/frontend#a-table" >}})).
7. **Tests:** the query service in integration tests (`ListShoppingListsQueryServiceList`: each order, the search with accents and wildcards), and the endpoint's 400 for an unknown field in functional tests.

## Send an email

Everything about email is in `Infrastructure/Email/` ([Email]({{< relref "stack/email" >}}), [ADR 040]({{< relref "architecture-decisions/adr-040-liquid-email-templates-and-one-sender" >}})). Every email goes through Core's one `IEmailSender`. The caller passes a record that says what to tell whom, and Infrastructure:

- picks its template;
- builds its link;
- renders its Liquid files with Fluid;
- delivers it over MailKit to the `Mailserver` host, which is Mailpit when you run the AppHost.

Open the `mailpit` resource's http endpoint in the Aspire dashboard to read what was sent.

1. **The record:** a `sealed record` implementing `IEmail` (`Core/Interfaces`) with what the email says, the data only, never a link or any wording.
    - An email about an aggregate goes next to it in Core, like `Core/Aggregates/ListInvitationAggregate/InvitationEmail.cs`.
    - An email only Infrastructure sends goes next to its template, like `EmailConfirmationEmail`.
2. **The template class:** a folder `Infrastructure/Email/Templates/<Name>/` (PascalCase) with an `internal sealed` class implementing `IEmailTemplate<TEmail>` (like `InvitationEmailTemplate`).
    - `Name` is the folder.
    - `Values` returns what the files read besides the record's properties, typically `link`. Build it with `WebAppSettings.Link(path)`, or `LinkWithFragment` when it carries a code or token. Use `WebApp:Url`, never the request's `Host` or `Origin`.
3. **The Liquid files** in that folder. Each reads the record's properties by name (`{{ inviterName }}`) and the values (`{{ link }}`).
    - `Subject.liquid`: one line.
    - `Text.liquid`: the plain-text body, with the link on a line of its own.
    - `Html.liquid`: a heading and paragraphs, then `{% render 'Shared/Button.liquid', label: '…', url: link %}` and `{% render 'Shared/Footer.liquid', text: "…" %}`. The renderer puts it inside `Shared/Layout.liquid` and HTML-encodes every value. Never use `raw`.
4. **Register the template** in `InfrastructureServiceExtensions`: `.AddSingleton<IEmailTemplate<YourEmail>, YourEmailTemplate>()`.
5. **The sender** injects `IEmailSender` and calls `SendAsync(new YourEmail(...), cancellationToken)`. An email that follows a change is sent by a [domain event handler](#react-to-a-domain-event) ([ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}})), as `ListInvitationCreatedEventHandler` does: a failed send is logged and the request still succeeds, so make sure the user has another way (the owner always gets the invitation's link). Its unit test substitutes `IEmailSender` (`ListInvitationCreatedEventHandlerHandle`).
6. **Tests:**
    - Add the email's subject, text, HTML and link to `LiquidEmailRendererRender` (integration). That class also fails when an `IEmail` has no registered template or a template doesn't parse.
    - In functional tests the factory replaces `IEmailSender` with `FakeEmailSender`, which renders the email for real; assert on `factory.EmailSender.Sent`.
7. Don't log the email address, the subject, the link or the body. They're personal data, and nothing redacts logs.

Sending inside the request adds the SMTP round trip to its time, and a failure isn't retried. For mail that must arrive, use a transactional outbox (see the full template).

## Send an account email

Emails that carry an Identity code (confirmation, password reset, and anything like them you add, such as an email change) are sent by `IdentityService`, which generates the code, through the same `IEmailSender` ([ADR 013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}})):

1. **Port:** add a method to `UseCases/Interfaces/IIdentityService.cs`, taking and returning only the application's types (`UserId`, `EmailAddress`, `Result`).
2. **The code:** in `Infrastructure/Identity/IdentityService.cs`, generate the code with `UserManager` (`Generate...TokenAsync`) and Base64Url-encode it (`WebEncoders.Base64UrlEncode`).
3. **The email:** a record and template as in [Send an email](#send-an-email), in `Infrastructure/Email/Templates/<Name>/`.
    - The record carries the code (and the user's id if the link needs it).
    - The template builds the link with `WebAppSettings.LinkWithFragment("/auth/your-page", ...)`, so the code travels in the fragment (`#userId=…&code=…`), which browsers never send to a server or log.
    - `IdentityService` sends it with `_emails.SendAsync(...)`. A failed send is logged with the user's id, and the request still succeeds.
4. **The endpoints:** a use case and an anonymous endpoint that takes the code back, with the `authentication` rate limit policy ([Limit one endpoint](#limit-one-endpoint)). The endpoint that sends answers the same whether or not the address has an account (202), and the one that takes the code answers a wrong or expired one with a 400 whose `detail` says so (`AccountErrors.InvalidCode`).
5. **The page:** a page in `frontend/src/app/features/auth/pages/`, a route in `auth.routes.ts` at the link's path, reading the code from the fragment with `takeFragmentParams` (`core/router/fragment-params.ts`, which also clears it from the address bar), and a call in `services/account-service.ts`.
6. **Tests:** `IdentityServiceEmailFlows` (integration, with the fixture's `RecordingEmailSender`) and a functional test per endpoint that follows the link (`factory.EmailSender.LastLinkParamsTo(email)`). Add the anonymous route to `EndpointAuthorization`.

Never log the link, the code or the address. The codes are protected with Data Protection keys kept in Postgres, so a link works on every instance and after a restart.

## React to a domain event

A domain event lets one part of the system react to something without the aggregate knowing who listens. Cartly has two, end to end: inviting someone raises `ListInvitationCreatedEvent`, whose handler in Core emails the invitation, and registering publishes `UserRegisteredDomainEvent`, whose handler logs it.

```csharp
// Core/Aggregates/UserAggregate/Events/UserRegisteredDomainEvent.cs
public sealed record UserRegisteredDomainEvent(UserId UserId, UserName Name, EmailAddress Email)
    : DomainEventBase;

// Core/Aggregates/UserAggregate/Handlers/UserRegisteredEventHandler.cs
public class UserRegisteredEventHandler(ILogger<UserRegisteredEventHandler> logger)
    : INotificationHandler<UserRegisteredDomainEvent>
{
    private readonly ILogger<UserRegisteredEventHandler> _logger = logger;

    public ValueTask Handle(
        UserRegisteredDomainEvent notification,
        CancellationToken cancellationToken
    )
    {
        _logger.LogInformation("User {UserId} registered", notification.UserId);
        return ValueTask.CompletedTask;
    }
}
```

`UserRegisteredEventHandlerHandle` (unit tests) covers it. **Handlers live in Core**, next to their aggregate, and use only Core ports and `ILogger<T>`; `ConventionTests.DomainEventHandlers_LiveInCore` fails the build otherwise. A reaction that needs a UseCases port belongs in the use case: `RegisterUserHandler` sends the confirmation email itself, because that needs `IIdentityService` (`AuthRegisterPost` checks it arrives). To add a second reaction, add another `INotificationHandler<UserRegisteredDomainEvent>` in Core. A handler must be `public`: Mediator's source generator registers it from the Web project.

**How this works:**

- **Registration is automatic.** Mediator's source generator finds every handler.
- **To raise your own event,** create a record deriving from `DomainEventBase` in the aggregate's `Events/` folder (`DomainEventBase` comes from `Redakas.SharedKernel`, and its events are Mediator `INotification`s, ADR 041), carrying ids and values rather than the aggregate itself, and call `RegisterDomainEvent(new YourEvent(...))` in the aggregate method where it happens. An event that needs the database-assigned id is published by the use case once the entity is saved, as `RegisterUserHandler` does with `IMediator.Publish`.
- **When the handler runs:** after `SaveChanges` succeeds, in the same request (`EventDispatchInterceptor`); if it throws, the error is logged and the request still succeeds. Or when the use case publishes it itself right after saving (`RegisterUserHandler`); then a throwing handler fails the request, after the user was saved. Inside an explicit transaction, it runs before the commit. See [Transactions And Side Effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}}).
- **Keep handlers short.** They add to the request's time.

## Add a role

1. Add an instance to the `Role` smart enum (`UseCases/Authorization/Role.cs`) with the next `Value` and the permissions it grants: `public static readonly Role Support = new(nameof(Support), 3, [Permission.UsersRead]);`.
2. Give it a fixed concurrency stamp in `Infrastructure/Data/Configurations/IdentityRoleConfiguration.cs` (it seeds `Role.List`), then add a migration for the new row. Postgres doesn't advance the identity column for seeded ids, so roles are never created at runtime.
3. To give someone the role, add a method to `IIdentityService` that calls `UserManager.AddToRoleAsync(account, role.Name)` in `IdentityService`, and a use case and endpoint over it (protected by a permission). It reaches the user's sessions at their next security stamp check, within 30 minutes.
4. Test it: a case in `RolePermissionsFor`, `factory.CreateSignedInSessionAsync(Role.Support)` in functional tests; `IdentityServiceCreateUser.TheMigrationsSeedTheRoles` checks the seeded rows against `Role.List`.

## Add a setting

Settings are classes bound from configuration and validated at startup, never read ad hoc with `configuration["Key"]`. Follow `MailserverConfiguration` (`Infrastructure/Email/`):

1. **The class:** a `SectionName` constant, properties, and safe defaults in the class (not in `appsettings.json`).

    ```csharp
    public class WelcomeEmailOptions
    {
        public const string SectionName = "WelcomeEmail";

        public string Subject { get; set; } = "Welcome!";
        public string SupportAddress { get; set; } = "support@cartly.local";
    }
    ```

2. **Register and validate it** in `Web/Configurations/OptionConfigurations.cs`:
    ```csharp
    services
        .AddOptions<WelcomeEmailOptions>()
        .Bind(configuration.GetSection(WelcomeEmailOptions.SectionName))
        .Validate(
            o => !string.IsNullOrWhiteSpace(o.Subject) && o.SupportAddress.Contains('@', StringComparison.Ordinal),
            "WelcomeEmail needs a Subject and a valid SupportAddress."
        )
        .ValidateOnStart();
    ```
3. **Use it** by injecting `IOptions<WelcomeEmailOptions>` and reading `.Value`.
4. **Test it:** add the type to `WebOptions()` in `FunctionalTests/OptionsRegistration.cs`, which checks it's registered and validated.
5. **Set values per environment** in `appsettings.{Environment}.json`, environment variables (`WelcomeEmail__Subject`) or, for local secrets, user secrets. A secret never goes in a committed file.

A required value with no sensible default fails startup when missing: validate that it's present. An optional feature is off when its setting is empty, but once turned on, every setting is validated (Options, in [Best Practices]({{< relref "architecture/best-practices#options" >}})).

## Talk to an external service

Anything outside the process, such as an HTTP API, a payment provider or a message queue, sits behind a port:

1. **The interface** goes in `Core/Interfaces/`, in your domain's terms rather than the vendor's. Its doc comment names the implementation and who uses it (see `IEmailSender.cs`). A port in use-case terms (with use-case types) goes in `UseCases/Interfaces/` instead, as `IIdentityService` does.
2. **The implementation** goes in `Infrastructure/<Concern>/` (for example `Infrastructure/Payments/`), with its options class next to it.
3. **Register it** in `Infrastructure/InfrastructureServiceExtensions.cs`. For HTTP, use `services.AddHttpClient<IThing, ThingClient>(...)`; ServiceDefaults adds retries and timeouts to every `HttpClient`. Pass the request's `CancellationToken` through, so the call stops when the client goes away.
4. **Tests:**
    - Handlers depend on the interface, so unit tests substitute it.
    - In functional tests, replace it with a fake in `CustomWebApplicationFactory`, as `FakeEmailSender` replaces `IEmailSender`.
    - Test the real client against a stub HTTP handler, not the live service.
5. **Health:** if the app can't serve anything without it, add a health check tagged `ready`; otherwise, make the calling code fail gracefully ([Health checks]({{< relref "architecture/best-practices#health-checks" >}})).

## Limit one endpoint

Every request already counts against the global limiter ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})). To add a stricter limit to a public form, an expensive call, or anything that sends email:

1. **The usual case:** reuse the `authentication` policy (5 a minute per client address) in the endpoint's `Configure()`, as `ForgotPasswordEndpoint` does:
    ```csharp
    Options(builder => builder.RequireRateLimiting(RateLimitingConfigurations.AuthenticationPolicy));
    s.Responses[429] = "Too many attempts from this address"; // in Summary()
    ```
2. **A limit of its own:** add a constant and a policy next to `AuthenticationPolicy` in `Configurations/RateLimitingConfigurations.cs`, with its limit in `RateLimitSettings` (validated in `OptionConfigurations`):

    ```csharp
    public const string NewsletterPolicy = "newsletter";

    options.AddPolicy(
        NewsletterPolicy,
        context => FixedWindow(
            $"newsletter:{AddressPartition(context.Connection.RemoteIpAddress)}",
            settings.NewsletterPermitLimit
        )
    );
    ```

    Partition by the client address (`AddressPartition`, which groups an IPv6 address by its /64) or by the session's `user_id`, as `InvitationsPolicy` does (`context.User.FindFirst(AppClaimTypes.UserId)`), never by a header the client sends.

3. **Test it** with a low-limit factory, as `Security/RateLimiting.cs` does (`LowRateLimitsFactory`); the shared factory raises the limits so other tests don't hit them.

The client address comes from `X-Forwarded-For` only when the peer is in `ForwardedHeaders:KnownProxies` or a network in `ForwardedHeaders:KnownNetworks`. Don't use FastEndpoints' `Throttle`: it trusts the raw header.

## Cache a read

Let the Mediator pipeline cache a query ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})), as `GetUserQuery` does:

1. Implement `ICacheable` on the query: a `CacheKey` of the query's name and everything the result depends on (`$"{nameof(GetUserQuery)}-{UserId.Value}"`, `$"{nameof(ListUsersQuery)}-{EffectivePage}-{EffectivePerPage}-{EffectiveSort}-{EffectiveSearch}"`), and `CacheTags` (`CacheTags.User(id)` for data about one user, a list tag such as `CacheTags.UserList` for pages that depend on many, or a tag of your own). `CachingBehavior` then caches successful results in HybridCache; failures always reach the handler.
2. To cache for another lifetime than the default, override `CacheProfile` (`CacheProfile.Short` or `CacheProfile.Long`). A new profile is a `CacheProfile` value plus its default lifetimes in `CachingSettings.Profiles`, overridable under `Caching:Profiles:{Name}`.
3. Keep the result JSON round-trippable (records, Vogen types, value objects with a public constructor, as `PhoneNumber`, or a `JsonConverter` of their own, as `EmailAddress`), and check it like `CachedResultRoundTrip`.
4. In every write that changes the result, inject `HybridCache` and call `RemoveByTagAsync(tag)` after saving.
5. Add a functional test that reads, writes and reads again (`Caching/UserCaching`).

On a hit the handler doesn't run: don't mark a query cacheable if its handler decides authorization per caller, and never cache what depends on the caller (permissions) under a key without the caller.

## Change the database schema

1. Change the entity and its `IEntityTypeConfiguration` in `Infrastructure/Data/Configurations/`.
2. From `backend/`, create the migration and format it:
    ```bash
    dotnet ef migrations add DescribeTheChange --project src/Cartly.Infrastructure --startup-project src/Cartly.Web -o Data/Migrations
    dotnet csharpier format .
    ```
3. Read the generated migration:
    - **Adding a required column to a table with rows:** EF adds a `defaultValue` to fill the existing rows. Unless the model declares that default, drop it in the same migration, or inserts that forget the column silently get it.
    - **Renames:** EF may generate drop-and-add, which loses data. Change it to `RenameColumn`.
4. Run the tests. `MigrationDrift` (integration tests) fails if the model and the migrations disagree.

Under the AppHost, locally and in production, the `migrations` resource (`AddEFMigrations()`: `dotnet ef database update` locally, a migration bundle in production) applies them before the API starts, and a failed migration keeps the API from starting ([ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}})). The API also migrates on startup in Development when it runs alone. Make every migration safe to apply while the previous release is still serving: add before you remove ([PostgreSQL & migrations]({{< relref "architecture/best-practices#postgresql--migrations" >}})).

## Version an aggregate

Give an aggregate optimistic concurrency, as `ShoppingList` and `ListInvitation` have ([ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}), [ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})):

1. **The root** implements `IHasOptimisticLock` (`Core/Interfaces`) and declares `public int Version { get; private set; } = 1;`. The domain never changes it.
2. **The configuration** marks it `builder.Property(x => x.Version).IsConcurrencyToken();`, so EF checks it in the root's `UPDATE` and `DELETE`. `OptimisticLockInterceptor` raises it on every save that changes the aggregate, its children included, with nothing else to register.
3. **Writes save once.** A lost race throws EF Core's `DbUpdateConcurrencyException`, which `ConcurrencyConflictMiddleware` answers with 409; nothing retries. Save a tracked aggregate with `repository.SaveChangesAsync`, never `UpdateAsync`, whose `Update()` would mark new children with set ids as existing rows.
4. **ETag and If-Match** (optional, for a resource a person edits): the endpoint writes the version as a strong `ETag` (`ShoppingListRecord.ToResponse`), the request binds `[FromHeader("If-Match", isRequired: false)]`, the endpoint passes `EntityTags.ExpectedVersion(request.IfMatch)` to the command, and the handler returns `ConcurrencyErrors.StaleVersion()` (412) when `ConcurrencyErrors.Matches` is false.
5. **Tests:** `OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken` picks up the new entity by itself; add a functional test for 412 and one for the 409.

## Add a closed set of values

A closed set is a C# `enum`, or an `Ardalis.SmartEnum` when each value carries data, as `Currency` (its minor units and symbol) and `MeasurementUnit` (whether it allows fractions) do ([ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}})):

1. Put it in `Core/Enumerations/` when more than one aggregate uses it, or next to its aggregate.
2. **Store it by name**, never by number: add `RegisterSmartEnum<T>(builder)` (or `RegisterEnum<T>`) to `Infrastructure/Data/Converters/EnumEfCoreConverters.cs`, then a migration.
3. **Over the wire it's the name** too: the request takes a string, and the validator checks it with `T.TryFromName(value, ignoreCase: true, out _)` (SmartEnum, as `CreateShoppingListValidator` does for `Currency`) or `Enum.TryParse` with a names-only check.
4. **The frontend** mirrors it in `core/enums/` as an `as const` object with a union type (`measurement-unit.ts`), with its labels in `core/constants/` when the UI needs them.

## Add a page only some users can open

1. Create the page in `features/<feature>/pages/`, with its HTTP calls in the feature's service (`services/`).
2. Add a route in the feature's `<feature>.routes.ts` with `canActivate: [permissionGuard(Permission.X)]`; `authGuard` already runs on every signed-in page (the `AppLayout` parent in `app.routes.ts`). See `features/users/users.routes.ts`.
3. Show the link only when it's allowed: in the component, `protected readonly canX = () => this.currentUser.hasPermission(Permission.X);`, then `@if (canX()) { ... }` in the template. See `shared/components/app-header/app-header.ts` (the Users link).
4. Handle a 403 from the API anyway. The guard is a convenience, and the API is what enforces it (see `features/users/pages/user-list-page/user-list-page.ts`).

## Call the API from a script or an app

Browsers use the session cookie. A client that isn't a browser on the app's origin (a script, a mobile or desktop app, another service) gets a bearer token instead ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})):

```bash
TOKEN=$(curl -s https://localhost:7243/auth/token -H 'Content-Type: application/json' \
  -d '{"email":"admin@example.com","password":"Admin123!"}' | jq -r .accessToken)
curl -s https://localhost:7243/users/me -H "Authorization: Bearer $TOKEN"
```

- It authorizes exactly what the user's session would, with the same permissions, and needs no antiforgery token.
- It expires after `Authentication:Jwt:TokenLifetimeMinutes` (15); then ask for a new one. Nothing revokes it sooner, not even signing out or changing the password, so don't raise the lifetime to avoid asking.
- In tests, get one with `POST /auth/token` as `Security/BearerAuthentication` does.

## Need more than Cartly has?

The full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template), has these built, tested and documented. Copy the code, its tests and its ADR together:

| Need                                                              | Look for, in the full template                                                                 |
| ----------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| Recurring or background work                                      | Hangfire, `Infrastructure/Jobs/`, ADRs 012 and 013                                             |
| Work that must follow a database change reliably                  | the transactional outbox and inbox, `Infrastructure/Outbox/`, `Infrastructure/Inbox/`, ADR 016 |
| A record of who changed what                                      | `Infrastructure/Auditing/`, ADR 017                                                            |
| Caching whole HTTP responses                                      | output caching, `AuthorizedSharedResponsePolicy`, ADR 011                                      |
| File uploads                                                      | `IFileStorage` over S3 (Garage locally), image processing, ADR 018                             |
| Versioned URLs (`/v1/...`)                                        | ADR 015                                                                                        |
| Keycloak sign-in through a backend for frontend, external sign-in | its backend-for-frontend project, the Keycloak realm, ADR 007                                  |
| Log redaction, a global request timeout                           | `ServiceDefaults/Logging/`, `RequestTimeoutConfigurations`                                     |
| Business metrics                                                  | `UseCases/Telemetry/ApplicationMetrics.cs`                                                     |
