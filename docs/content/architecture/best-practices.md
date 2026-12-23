---
title: "Best Practices"
weight: 40
aliases:
    - "/best-practices/"
---

# Best Practices

Explicit guidelines for working on Cartly, so the code stays consistent as it grows. These are conventions to _follow_, not a restatement of the [design decisions]({{< relref "architecture/design-decisions" >}}) (why the stack looks the way it does) or the [ADRs]({{< relref "architecture-decisions" >}}) (specific past decisions) - though there's naturally some overlap.

## C# & .NET

- **The build is the linter.** The recommended .NET analyzers run in every build and their warnings fail it (`backend/Directory.Build.props`), together with these from `backend/.editorconfig`: `throw ex;` (CA2200), unused usings (IDE0005), underscores in names (CA1707, so constants are PascalCase; off in `tests/`, whose method names may read `Subject_Behavior`) and the naming rules (IDE1006: `_camelCase` private fields, camelCase parameters with no underscore, primary-constructor ones too). Fix findings rather than silencing them. The few rules that fight the project's conventions (`…EventHandler` names, the `Get` namespaces, `CacheProfile.Short`, FastEndpoints' parameter names) are turned down in `.editorconfig`, each with its reason; anything else is suppressed only with a justified `[SuppressMessage]`.
- Follow [Microsoft's C# coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions) (PascalCase types/public members, `I`-prefixed interfaces, one statement per line). The compiler won't enforce this - `.editorconfig` and `dotnet csharpier` are what actually keep it consistent; don't fight them with inline overrides.
- **Never add `System.ComponentModel.DataAnnotations` attributes (`[Required]`, etc.) to FastEndpoints request DTOs.** FastEndpoints validates through FluentValidation `Validator<T>` classes, not Data Annotations - the attributes silently do nothing. The template Cartly started from shipped with exactly that mistake in every `User` endpoint until it was caught; if you ever see a Data Annotations attribute on a request class next to a `Validator<T>`, delete the attribute.
- Repository + Specification (`IRepository<T>`, `Ardalis.Specification`) is for the **write** path, where domain rules matter. Lists don't need it - project straight to a DTO in a query service (`ListShoppingListsQueryService`'s `FromSqlRaw`) instead of loading and mapping full entities. Specifications used purely for lookups (not followed by a change) call `.AsNoTracking()` (`UserByIdSpecification`, `UsersByIdsSpecification`); one a write loads with stays tracked and includes the children the write may change (`ShoppingListByIdSpecification`).
- Wrap a primitive in a [Vogen](https://github.com/SteveDunn/Vogen) value object when it has a real invariant to enforce or a real type-confusion risk (ids, names); a value made of several parts is a `ValueObject` (`Money`, `Quantity`). Don't wrap everything - plain DTOs and read-only projections (`UserDto`, `UserRecord`) are supposed to stay plain.
- EF Core: avoid queries in loops (N+1) - eager-load or batch instead. Reach for compiled queries only once a specific query is a measured hot path, not by default.
- Read the time from the injected `TimeProvider`, never `DateTime.Now` or `DateTimeOffset.UtcNow`: tests freeze it (`factory.Time`). The domain takes `DateTimeOffset now` as an argument.
- Inject `ILogger<T>` in every layer, never the static `Serilog.Log` (only startup uses it, before the host exists) ([ADR 028]({{< relref "architecture-decisions/adr-028-logging-with-ilogger" >}})). Core and UseCases use only the abstractions, never a provider. Startup code gets an `ILogger<Program>` as a parameter, since DI doesn't exist yet. Hot paths (what runs on every request or query) log through source-generated messages in their project's `LogMessages` class; everything else is a plain `_logger.LogInformation(...)`. Wrap an expensive argument in `if (_logger.IsEnabled(level))`: arguments are evaluated before any level check, generated or not. Tests read logs with `FakeLogger<T>`. Use message templates (`"{UserId} created", id`), not string interpolation - it's what makes structured log fields searchable. Change log levels in `appsettings.json` (see Logging below).
- Tests follow Arrange-Act-Assert, one behavior per test. See `Cartly.UnitTests` for the current shape.
- Endpoints require a signed-in session (Identity's cookie) by default. Only add `AllowAnonymous()` deliberately. Protect administrative operations with a permission (`Permissions(Permission.X)`), and put rules that depend on the loaded resource (ownership) in the use case via `ICurrentUser` (see [ADR 011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}})). Read the caller through `ICurrentUser`, never from the cookie or its claims directly. Someone who mustn't know a resource exists gets 404, never 403. The browser holds no credential the app can read: the session is an HttpOnly cookie, and signed-in requests other than GET also carry an antiforgery token (see [ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})). XSS can still act as the user while the page is open, which is why the strict CSP below matters.

## Angular

The frontend's conventions (structure, feature services and generated types, signals, Signal Forms, guards, errors, strict typing, accessibility) are in [The frontend]({{< relref "guides/frontend#conventions" >}}) and `.github/instructions/frontend.instructions.md`; its toolchain is [The frontend stack]({{< relref "stack/frontend" >}}).

## Security headers

The host that serves the app and `/api` in production sends them, the gateway in Cartly's deployment ([Deploying]({{< relref "guides/deploying#rules-for-any-production-host" >}}), [The gateway]({{< relref "stack/gateway" >}})); the API sets none of its own except HSTS ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})). What the code must do:

- **The Angular dev server sends the SPA's CSP** in development (`angular.json`, `serve.options.headers`), so a violation shows up locally.
- **Keep the build CSP-compatible.** The SPA must work under a strict `Content-Security-Policy`: scripts only from the same origin, no inline `<script>`, no inline event handlers, no `eval` (styles may allow `'unsafe-inline'`, because Angular injects component styles at runtime). Angular's critical CSS inlining is off in `angular.json`, because it adds an `onload` handler such a CSP blocks, which would leave the page unstyled. If you add a third-party script, font or image host, add its origin to the matching CSP directive instead of loosening `script-src`.
- **No `X-XSS-Protection`.** Browsers removed the filter it controlled, and enabling it could introduce leaks.
- **No response compression.** Compressing HTTPS responses that mix secrets with attacker-influenced input enables [BREACH](https://www.breachattack.com/)-style attacks. Don't add `UseResponseCompression()` to the API.

## Production deployment

The AppHost is for local development ([ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}})). [Deploying to production]({{< relref "guides/deploying" >}}) walks through a deployment step by step. Wherever you deploy:

- **Serve the SPA and `/api` from one origin** (as Cartly does): the host strips `/api` before forwarding to the API, as the dev server proxy does, so the session and antiforgery cookies (`SameSite=Strict`) stay first-party and no CORS is needed.
    - `app.example.com` with `api.example.com` (same site, different origins) also works: enable CORS on the API for exactly the app's origin with credentials, and send requests `withCredentials`. Angular's HttpClient then no longer adds the antiforgery header by itself (it only does for same-origin URLs), so add it in an interceptor.
    - A fully cross-site SPA and API needs a `SameSite=None; Secure` cookie and is not supported as is.
- **Security headers from the host,** for the SPA and `/api`: `Content-Security-Policy` (as above), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `X-Frame-Options: DENY` (or `frame-ancestors 'none'`), and `Strict-Transport-Security` over HTTPS. The API sends none of its own.
- **List the proxies in front of the API** in `ForwardedHeaders__KnownProxies__0` (and `__1`, ...), as IP addresses, or, when the proxy's address isn't fixed (a Docker network's gateway), the narrowest network it connects from in `ForwardedHeaders__KnownNetworks__0`, as a CIDR; in JSON settings they're the arrays `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks`. Only then are `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Prefix` honored; without it, every client behind the proxy shares the proxy's rate limit partition.
- **The web app's address:** `WebApp__Url` is the public URL of the web app, where the confirmation, reset and invitation links lead. Startup fails without it. It comes from configuration, never from the request's `Host` or `Origin`, which a client sets.
- **Data Protection keys** (which protect the confirmation and reset codes) are in the `data_protection_keys` table, so every instance shares them. Anyone who can read that table can forge codes; add `ProtectKeysWith...` (a certificate or key vault) if the database isn't trusted enough.
- **Sign-out ends one browser's session.** A copied session cookie stays valid until it expires (14 days, sliding) or the account's security stamp changes (a password change or reset); see [ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}). The Data Protection keys in Postgres also protect the cookie, so every instance accepts it.
- **Rate limits are per instance.** The limiter is in memory; with several instances, each counts separately, so use a distributed limiter or limit at the edge (WAF, CDN), which also stops attacks spread over many addresses.
- **The API reference is public** (`/openapi/v1.json` and Scalar's `/scalar/v1`, anonymous in every environment; Swagger UI only in Development). It documents routes the public web app already calls, and every call made from it still needs a session or a bearer token. The host sends `X-Forwarded-Prefix` with the prefix it strips, so the page's links stay under it, and gives Scalar's page a CSP that allows its inline script ([API Reference]({{< relref "stack/openapi" >}})).
- **Keep codes and tokens out of URLs a server sees.** Access logs, proxies and `Referer` record query strings, so emailed links carry them in the fragment (`#code=…`), which browsers never send.
- **Never set `FastEndpoints:ExposeTestUrlCache`.** With it `true`, FastEndpoints maps `/_test_url_cache_` outside its pipeline, listing every route and endpoint type to anyone. Since FastEndpoints 9 the route is off unless that setting is on, and Cartly sets it nowhere, so the route answers 404 (ADR 012).

## Logging

- **The setup** is in [Observability]({{< relref "stack/observability" >}}).
- **Two providers, one set of events.** `LoggerConfigs` (Web) adds Serilog, which writes the console; `AddServiceDefaults()` adds OpenTelemetry's logging provider, which exports the same events to the Aspire dashboard when `OTEL_EXPORTER_OTLP_ENDPOINT` is set (Aspire sets it). That's the shape of [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture)'s `LoggerConfigs`.
- **Levels:** the console's come from the `Serilog` section (Serilog ignores `Logging` for its own output), the dashboard's from `Logging:LogLevel`; keep them in step. ASP.NET Core, EF Core (every SQL command) and `System.Net.Http.HttpClient` (full URLs, query strings included) log at Warning and above. Lower one while debugging; don't commit it.
- **Nothing is redacted, so don't log what must not be read.** **What may be logged:** ids (`UserId`), names of operations, counts, durations, status codes and error codes. **What must not be logged:** emails, phone numbers, addresses, passwords, tokens and codes (antiforgery, confirmation, reset), API keys, cookies, request bodies, and whole commands, queries or DTOs (`{@Command}`, or a record's `ToString()`, prints every property). The full template has a redaction pipeline if a project needs one.
- `LoggingBehavior` logs every command and query by name, and how long it took, never its contents: registration and sign-in commands carry passwords, and a session carries tokens.
- **Diagnosing a failed request in the Aspire dashboard:**
    1. Note the failing request's route and time (error bodies carry no trace id, ADR 009).
    2. In the dashboard, open **Traces** and find the request by its route and time, or open **Structured logs** and filter on the request path.
    3. The trace shows every span: the API request, EF Core queries and outbound HTTP calls, with the failing one marked. Its logs, including any exception, are attached to the same trace.

## Rate limiting

- **ASP.NET Core's rate limiter** ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}}), `RateLimitingConfigurations`, the `RateLimiting` settings). A global fixed-window limiter counts a signed-in caller by `user_id` (600 a minute) and anyone else by address (120). The `authentication` policy (5 a minute per address) covers login, registration, the token endpoint and the anonymous account endpoints, on top of Identity's lockout, and the `invitations` policy (20 a minute per user) covers creating, previewing and accepting invitations. A rejection is a 429 problem with `Retry-After`.
- **New sensitive endpoints get a policy.** Anything anonymous, that sends email or that is expensive gets the `authentication` policy, or a named one of its own, with `Options(x => x.RequireRateLimiting(name))` (cookbook, Limit one endpoint).
- **Partitions are never client-controlled.** Read `user_id` only from the validated session, and the client address from `X-Forwarded-For` only when the connection comes from a known proxy.
- **Don't use FastEndpoints' `Throttle(...)`.** It keys on the raw `X-Forwarded-For` header, so a client can rotate it to get a fresh limit.
- **No request timeout.** Cartly sets none; pass the `CancellationToken` through to EF Core and HttpClient calls so work stops when the client goes away. The full template has a global timeout if a project needs one.

## Metrics

- ServiceDefaults exports ASP.NET Core, HttpClient, runtime, Npgsql and EF Core metrics over OpenTelemetry; they show up in the Aspire dashboard's **Metrics** tab.
- For business metrics (users signed up, emails sent), add one class built on `System.Diagnostics.Metrics` with its own meter, register the meter in ServiceDefaults' `WithMetrics`, and call it from the handlers. The full template's `ApplicationMetrics` is the reference.
- **Count what happened, where it happened.** Increment right after the call that makes it true, so a failure never counts, and test the increment point with `MetricCollector<T>`.
- **Tags must stay bounded.** Never a user id, email, file name or anything else per-user or from input: every distinct value is a new time series.

## Health checks

- **Policy: Postgres is required.** Without it an instance can't serve anything. Redis isn't checked: an outage only slows reads down (ADR 017). Neither is RabbitMQ: an outage only stops emails (ADR 049).
- **Two probes**, mapped by `MapDefaultEndpoints()` in **Development only**, as Aspire's template does (the AppHost's `WithHttpHealthCheck("/health")` uses `/health`). They answer only with `Healthy`/`Unhealthy`:

    | Probe     | Checks (tag)                                    | Fails with | Use it for                      |
    | --------- | ----------------------------------------------- | ---------- | ------------------------------- |
    | `/alive`  | the process itself (`live`)                     | 503        | liveness: restart the instance  |
    | `/health` | every check: the process and Postgres (`ready`) | 503        | readiness: stop sending traffic |

- **In production** they aren't mapped, so they answer 404, and the Compose deployment doesn't use them. To probe an instance, map them deliberately (read [Aspire's note](https://aka.ms/dotnet/aspire/healthchecks) first), keep them off the public gateway, and add them to `EndpointAuthorization`'s anonymous routes.

- **Adding a dependency:** let its check gate `/health` only if the app truly can't serve without it. An optional dependency (a cache, file storage) must not gate readiness, and the code that uses it must fail open; the full template reports those on a separate `/health/dependencies` probe. Never put a dependency in `live`: a database outage would restart every instance and make things worse.
- Give each check a short timeout, so a hanging dependency can't hang the probe.
- Aspire's client integrations add their own health checks, which gate `/health`. Turn off the ones for optional dependencies (`settings.DisableHealthChecks = true`, as Redis's is).

## .NET Aspire

- `Cartly.ServiceDefaults` (wired into `Web` via `AddServiceDefaults()`) is where cross-cutting concerns (OpenTelemetry, health checks, service discovery, retries) belong - once for the whole app, not duplicated per-service.
- The AppHost runs on your machine and in CI, never on the server: it starts everything locally and, in publish mode, writes the Docker Compose file the server runs ([ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}}), [ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}})). Pass the API only what depends on the composition (connection strings, URLs, secrets), each explicitly, never a whole configuration section.

## Options

Configuration reaches code through registered, validated options, never through values invented where they're used.

- **Register before use.** `AddOptions<T>().Bind(section)` with explicit validation rules and `ValidateOnStart()`. `ValidateOnStart` only runs the rules you wrote: without a rule, a missing value is just the default.
- **No fallbacks at the call site.** `GetSection(...).Get<T>() ?? new T()` and `configuration["Key"] ?? "literal"` hide a misspelt section or a forgotten registration behind defaults that look like they work. Read `IOptions<T>` when the consumer is built instead: in a DI factory, or for framework options with `AddOptions<TFramework>().Configure<IOptions<T>>(...)`. Registration-time code only registers.
- **Three kinds of settings.**
    - _Required_: validated as present, and missing fails startup with the key in the message. `WebApp:Url` is one: its rule checks it is an absolute http(s) URL.
    - _Optional feature_: empty means off, by design (for example a storage service URL). When it's on, every setting is validated, so a half-configured feature fails instead of silently switching itself off.
    - _Safe defaults_: the default lives in the options class and the bound result is still validated. `appsettings*.json` keeps only the values we set.
- **Tested per composition root.** Each host's tests list the options it needs and assert they're registered and validated (`OptionsRegistrationTests`), plus startup tests for a missing or invalid required value (`StartupConfigurationTests`). A global reflection rule would force every options type into every host, which is the wrong boundary.

## Third-party configuration files

Configuration files for services we run but don't write (the full template's `AppHost/Garage/garage.toml` is an example) list every option the pinned version supports:

- Options in effect are set explicitly, even when the value equals the default, and marked `(default)`. An upgrade that changes a default then can't silently change our setup.
- Options we don't use stay commented out, showing their default and when you'd set them, so the file doubles as a reference for the version we actually run. The online reference often describes a newer release.
- The file names the version it was checked against. When the image tag is bumped, re-check every option and default; many services silently ignore unknown keys, so a renamed option wouldn't fail loudly.

This applies to third-party service configuration only. `appsettings*.json` keeps just the values we set.

## PostgreSQL & migrations

- The API's own migration on startup (in `Development`, or with `Database:ApplyMigrationsOnStartup`; `DatabaseConfigurations.StartDatabase`) is a **local/demo convenience, not a production deployment strategy**. Auto-migrating on app startup means a bad migration blocks the app from starting at all, and with more than one replica, every instance races to apply migrations concurrently. For a real deployment, migrate in a step of its own that finishes before the new app version starts: the Compose deployment's `migrations` service (an EF Core [migration bundle](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying#bundles) that Aspire's `AddEFMigrations()` publishes as an image, and which the API waits for; [Deploying]({{< relref "guides/deploying#4-migrate-the-database" >}})), or the same bundle (`dotnet ef migrations bundle`) run from CI/CD.
- Index for the query patterns you actually have for each new table (`shopping_lists` has one on `owner_id`) - missing indexes are the most common cause of slow Postgres queries, more often than anything on the EF Core side.
- Don't hold a DB connection open across an `await` that doesn't need it - it ties up a slot in Npgsql's connection pool for no reason.
