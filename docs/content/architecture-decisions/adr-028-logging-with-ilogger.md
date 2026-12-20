---
title: "ADR 028: Logging with ILogger and source-generated hot paths"
weight: 280
---

# ADR 028: Logging with ILogger and source-generated hot paths

## Status
Accepted. It replaces the logger adapter (`ILoggerAdapter<T>`, after NimblePros/eShopOnWeb) that every layer used to log through.

## Context
Core declared `ILoggerAdapter<T>`, and Infrastructure's `LoggerAdapter<T>` forwarded it to `Microsoft.Extensions.Logging`. The aim was to keep Core and UseCases off that package. In practice:

- **It was a smaller copy of `ILogger<T>`:** four methods, with no scopes, no event ids and no `IsEnabled`. Code that needed a scope (`UserContextEnrichmentMiddleware`) used `ILogger<T>` anyway.
- **It cost an allocation on every call:** `params object?[]` builds an array and boxes each value at the call site, before the adapter runs, even when the level is off.
- **It ruled out source-generated logging.** `[LoggerMessage]` parses the template at compile time and takes typed parameters, so nothing is boxed and no array is built. It needs an `ILogger`.
- **The dependency it avoided was small:** `Microsoft.Extensions.Logging.Abstractions` is the provider-neutral interface the whole .NET stack logs through. SharedKernel, below Core, already used it for `MediatorDomainEventDispatcher`.

## Decision
- **Every layer injects `ILogger<T>`.** `T` is the class that logs, and the parameter is kept in a `private readonly` field as with any dependency.
  - Core and UseCases get `Microsoft.Extensions.Logging.Abstractions` from the framework (part of `Microsoft.NETCore.App` since .NET 11, so no project references the package; SharedKernel did before). They never use a provider or a logger factory: `LayerDependencyTests.CoreAndUseCases_LogOnlyThroughTheAbstractions` forbids Serilog, OpenTelemetry, `LoggerFactory` and `ILoggerFactory` there.
  - Choosing and configuring providers stays Web's job.
  - Startup, before the host exists, logs through `startupLoggerFactory.CreateLogger<Program>()` in `Program.cs`, which is passed to each `Add...Configurations` method.
- **Hot paths use source-generated messages.** A hot path is a log that runs on every request or query: `LoggingBehavior` twice per request, `CachingBehavior` on each cache miss.
  - The messages are grouped in their project's `internal static partial class LogMessages` (`Cartly.Web/Logging/LogMessages.cs`). The classes that log don't become `partial`.
  - Each message is a `public static partial void` that takes the `ILogger` first, so it also works inside `static` lambdas:

    ```csharp
    [LoggerMessage(EventId = 5003, Level = LogLevel.Debug, Message = "Cache miss for {CacheKey}")]
    public static partial void CacheMiss(ILogger logger, string cacheKey);
    ```

  - The method is named for the event (`HandlingRequest`, `CacheMiss`), and called as `LogMessages.CacheMiss(_logger, key)`.
  - A project that can't see Web's class (an inner layer) gets its own `LogMessages`. Event ids are unique across the app, one range per project:

    | Project | Ids |
    |---|---|
    | SharedKernel | 1000-1999 |
    | Core | 2000-2999 |
    | UseCases | 3000-3999 |
    | Infrastructure | 4000-4999 |
    | Web | 5000-5999 |

  - The name `LogMessages` avoids a clash with Serilog's static `Log`.
- **Everything else is a plain call:** startup lines, event handlers, a failed invitation email, a sent email. For example, `_logger.LogInformation("User {UserId} registered", notification.UserId)`. These run rarely, or next to I/O that dwarfs the cost, so a generated method would only add ceremony.
  - CA1848 and CA1873 stay IDE suggestions (`.editorconfig`), not build errors.
  - Promote a plain call to `LogMessages` when it moves onto a hot path.
- **Expensive arguments get an `IsEnabled` check.** Source generation removes the boxing, the array and the template parsing, but C# evaluates arguments before the call. A generated method's own level check runs only after an expensive argument has been built:

  ```csharp
  if (_logger.IsEnabled(LogLevel.Debug))
  {
      LogMessages.ListSnapshot(_logger, JsonSerializer.Serialize(summary));
  }
  ```

  Ordinary arguments (strings, ids, numbers, elapsed times) never get the check.
- **The rules that don't change:**
  - message templates with PascalCase placeholders, never interpolated strings;
  - ids and names only, never tokens, passwords, personal data, requests or DTOs (nothing redacts them);
  - scopes through `ILogger.BeginScope`, as `UserContextEnrichmentMiddleware` does.

## Consequences
- **One logging API instead of two.** Scopes, `IsEnabled` and event ids are available everywhere, and the adapter, its registration and its tests are gone.
- **The hot paths stop allocating per call,** and their events carry stable ids and names that the logs and the Aspire dashboard can filter on.
- **Core and UseCases depend on `Microsoft.Extensions.Logging.Abstractions`,** an interface package with no provider. A provider can't creep in, because the layer test forbids it.
- **Tests read logs with `FakeLogger<T>`** (`Microsoft.Extensions.Diagnostics.Testing`) instead of substituting the adapter, and assert the level, the message and the structured values. `NullLogger<T>.Instance` stands in where the logs don't matter.
