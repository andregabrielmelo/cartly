---
title: "Observability"
weight: 50
---

# Observability

## Overview
Cartly's services report what they do as three kinds of telemetry:
- **Logs,** written through Microsoft.Extensions.Logging's `ILogger<T>` in every layer.
- **Traces,** a span per request, SQL command and outgoing HTTP call, linked into one trace per request.
- **Metrics,** counters and histograms for requests, the runtime, the connection pool and EF Core.

[Serilog](https://serilog.net/) writes the logs to the console. [OpenTelemetry](https://opentelemetry.io/docs/languages/dotnet/), set up once in `Cartly.ServiceDefaults`, exports all three over OTLP to the **Aspire dashboard**, which shows them per resource and lets you jump from a log line to its trace.

## Why Cartly uses it
- **One logging API everywhere.** Core and UseCases log through `ILogger<T>` and know nothing about Serilog or OpenTelemetry, so the providers can change without touching the domain ([ADR 028]({{< relref "architecture-decisions/adr-028-logging-with-ilogger" >}})).
- **The dashboard comes with Aspire.** Locally and on the server, it receives the telemetry of every service with no extra backend to run ([ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}})).
- **The console stays readable** for `docker compose logs` and for running the API alone, which is what Serilog's console sink gives; it's the shape of ardalis/CleanArchitecture's `LoggerConfigs`.

## Configuration
- **Serilog:** `backend/src/Cartly.Web/Configurations/LoggerConfigs.cs`, reading the `Serilog` section of `appsettings.json` for its levels.
- **OpenTelemetry:** `backend/src/Cartly.ServiceDefaults/Extensions.cs`, `ConfigureOpenTelemetry`, called by `AddServiceDefaults()` in the API and the migrations worker. Its logs read the `Logging` section's levels. The exporter is on only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, which Aspire does for every service it starts.
- **Hot-path messages:** `backend/src/Cartly.Web/Logging/LogMessages.cs`.
- **The user's id on each request:** `backend/src/Cartly.Web/Middleware/UserContextEnrichmentMiddleware.cs`, right after `UseAuthentication`.

`backend/src/Cartly.ServiceDefaults/Extensions.cs`:
```csharp
.WithMetrics(metrics =>
{
    metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter("Npgsql") // Connection pool and command metrics; Npgsql emits them itself
        .AddMeter("Microsoft.EntityFrameworkCore"); // EF Core's own metrics (queries, SaveChanges).
})
```

Traces add ASP.NET Core (without the health probes), HttpClient, Npgsql's spans (one per SQL command) and the application's own `ActivitySource`.

## Usage in Cartly
**Two providers, one set of logs.** `AddLoggerConfigs` clears the default providers and adds Serilog, and `AddServiceDefaults` then adds OpenTelemetry's, so each log line goes to the console once and to the dashboard once.

`backend/src/Cartly.Web/Configurations/LoggerConfigs.cs`:
```csharp
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", builder.Environment.ApplicationName)
    .WriteTo.Console()
    .CreateLogger();
```

`Log.Logger` also writes the startup lines, before the host exists: `Program.cs` wraps it in a logger factory and passes an `ILogger<Program>` to each `Add...Configurations` method.

**Ordinary logging** is a message template with PascalCase placeholders, never interpolation, so each value becomes a field the dashboard can filter on: `_logger.LogInformation("User {UserId} registered", notification.UserId)` (`UserRegisteredEventHandler`).

**Hot paths,** what runs on every request or query, use source-generated messages, grouped per project in an `internal static partial class LogMessages`. Each has an event id from its project's range: SharedKernel 1000s, Core 2000s, UseCases 3000s, Infrastructure 4000s, Web 5000s.

`backend/src/Cartly.Web/Logging/LogMessages.cs`:
```csharp
[LoggerMessage(
    EventId = 5002,
    Level = LogLevel.Information,
    Message = "Handled {RequestName} in {ElapsedMilliseconds} ms"
)]
```

`LoggingBehavior` logs every command and query by name and duration, and `CachingBehavior` each cache miss.

**Filtering by user.** For a signed-in request, `UserContextEnrichmentMiddleware` tags the trace with `user.id` and opens a log scope with `UserId` (the profile id, never the email), so the dashboard can show one user's requests and logs.

**The dashboard.** Locally, it opens with the AppHost (its URL is in the AppHost's output). On the server it's the Compose file's `compose-dashboard` service, reached through an SSH tunnel ([Deploying]({{< relref "guides/deploying" >}})). To diagnose a failed request: find it under **Traces** by its route and time, or filter **Structured logs** on its path. The trace shows every span, the failing one marked, with its logs and any exception attached. Error responses carry no trace id ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})).

**In tests,** handlers get `NullLogger<T>.Instance`, and a test that asserts what was logged uses `FakeLogger<T>` from Microsoft.Extensions.Diagnostics.Testing (`UserRegisteredEventHandlerHandle`).

## Project conventions
- **Inject `ILogger<T>`,** where `T` is the class that logs. Never the static `Serilog.Log`, outside startup.
- **Log ids, never data.** Ids, operation names, counts, durations and status codes may be logged. Emails, passwords, tokens, codes, links, cookies, request bodies and whole commands, queries or DTOs may not: nothing is redacted, and a record's `ToString()` prints every property.
- **Source-generate only on hot paths;** everything else is a plain `LogInformation`. CA1848 and CA1873, which ask for it everywhere, stay suggestions.
- **Guard an expensive argument** with `if (_logger.IsEnabled(level))`: arguments are evaluated before any level check, generated or not. Ordinary arguments need no check.
- **Keep the two level sections in step.** The console's levels are in `Serilog`, the dashboard's in `Logging`. ASP.NET Core, EF Core and HttpClient log at Warning and above; lower one while debugging, and don't commit it.
- **Metric tags stay bounded:** never a user id, email or anything from input, since each distinct value is a new time series. Business metrics (lists created, emails sent) would get their own `Meter`, registered in `WithMetrics`; the full template's `ApplicationMetrics` is the reference.

## Gotchas and limitations
- **EF Core and HttpClient log too much at Information:** every SQL command, and full URLs with their query strings. That's why they're at Warning.
- **Serilog ignores `Logging`.** Changing a level in `Logging` alone changes the dashboard, not the console.
- **Telemetry on the server isn't kept.** The dashboard holds it in memory, so it's gone when the container restarts, and it isn't a log store or an alerting system. A long-lived deployment would point `OTEL_EXPORTER_OTLP_ENDPOINT` at a collector instead.
- **A failure before the host starts** that isn't a migration or an invalid setting (a missing connection string, say) isn't logged: the process ends with .NET's unhandled-exception output.

## Further reading
- [Logging in .NET](https://learn.microsoft.com/dotnet/core/extensions/logging), and [compile-time logging source generation](https://learn.microsoft.com/dotnet/core/extensions/logger-message-generator).
- [OpenTelemetry for .NET](https://opentelemetry.io/docs/languages/dotnet/), and [Aspire telemetry](https://aspire.dev/fundamentals/telemetry/).
- [Serilog.AspNetCore](https://github.com/serilog/serilog-aspnetcore).
- [Best practices: Logging]({{< relref "architecture/best-practices#logging" >}}).
