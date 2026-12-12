---
title: "FastEndpoints"
weight: 10
---

# FastEndpoints

## Overview

[FastEndpoints](https://fast-endpoints.com/) is a library on top of ASP.NET Core's minimal APIs. Each HTTP operation is one class, with its own request type, response type, validator and mapper: the REPR pattern (Request, Endpoint, Response).

It handles routing, model binding, validation with FluentValidation, authorization, and OpenAPI generation. Cartly has no MVC controllers.

## Why Cartly uses it

An endpoint class owns exactly one operation, so the HTTP layer stays thin and a change to one operation can't leak into another. FastEndpoints also binds and validates requests without the ceremony of controllers.

The decision is [ADR 003]({{< relref "architecture-decisions/adr-003-fastendpoints-mediator" >}}). The folder layout, one folder per endpoint, is [ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}}).

## Configuration

- **Registration:** `backend/src/Cartly.Web/Program.cs`, with `AddFastEndpoints()` and `SwaggerDocument(...)`. `ShortSchemaNames` names OpenAPI schemas after their type alone, and `MarkNonNullablePropsAsRequired()` makes the generated TypeScript types non-optional where the C# type is non-nullable.
- **Middleware:** `backend/src/Cartly.Web/Configurations/MiddlewareConfigurations.cs`, with `UseFastEndpoints()`. It runs after forwarded headers, the HTTPS redirect, the exception handler, authentication, `UserContextEnrichmentMiddleware`, the rate limiter, the antiforgery check and authorization, so those already ran when an endpoint starts. Just before it, `ConcurrencyConflictMiddleware` and `DomainExceptionMiddleware` catch what an endpoint's use case throws for a lost race or a refused business rule and answer with problem details (409, or 404 for the not-found rules).
- **Errors:** outside Development, `UseDefaultExceptionHandler(useGenericReason: true)` logs an unhandled exception and answers a 500 without its message.

## Usage in Cartly

**An endpoint** declares its route and authorization in `Configure()`, then turns the request into a command or query for [Mediator]({{< relref "stack/mediator" >}}). Endpoints are authenticated unless marked otherwise, and coarse permission checks happen here, before Mediator runs.

`backend/src/Cartly.Web/Endpoints/Users/List/ListUsersEndpoint.cs`:

```csharp
public override void Configure()
{
    Get("/users");
    Permissions(Permission.UsersRead);
```

**A public endpoint** says so explicitly, and gets a rate-limit policy of its own.

`backend/src/Cartly.Web/Endpoints/Authentication/Login/LoginEndpoint.cs`:

```csharp
Post("/auth/login");
AllowAnonymous();
Options(builder =>
    builder.RequireRateLimiting(RateLimitingConfigurations.AuthenticationPolicy)
);
```

**The request** is a plain class in the endpoint's folder. Route values, headers and the body bind into the same object: `{id}` in `/shopping-lists/{id}/items` fills `Id`, and `[FromHeader("If-Match", isRequired: false)]` reads an optional header. Query parameters are named with `[BindFrom("per_page")]`.

**The validator** checks the request's shape before the endpoint runs. FastEndpoints discovers it by its `Validator<TRequest>` base class, and an invalid request gets a 400 with an `errors` map keyed by field.

`backend/src/Cartly.Web/Endpoints/ShoppingListItems/Add/AddShoppingListItemValidator.cs`:

```csharp
public sealed class AddShoppingListItemValidator : Validator<AddShoppingListItemRequest>
{
    // ...
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEqual(Guid.Empty);
        RuleFor(x => x.Name)
            .NotEmpty()
```

**The result** of a use case is a `Result<T>` or `Result`, a C# union of a value and an `Error` ([ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}})). Endpoints turn it into HTTP only through `Web/Extensions/ResultExtensions.cs`, which switches over the union and writes RFC 9457 problem details for an error, with its description as `detail` and its code as `code` ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})).

`backend/src/Cartly.Web/Extensions/ResultExtensions.cs`:

```csharp
return result switch
{
    TValue value => TypedResults.Ok(mapResponse(value)),
    Error error => error.ToProblem(),
// ...
ErrorType.NotFound => Problem(
    StatusCodes.Status404NotFound,
    error.Description,
    error.Code
),
```

**`Summary`, `Tags` and `Description`** in `Configure()` describe the operation for OpenAPI. Together with the XML comments on the request, they become `backend/openapi/v1.json`, from which the frontend's types are generated.

## Project conventions

- **One folder per endpoint,** `Web/Endpoints/<Feature>/<Verb>/`, the same folder as the use case it calls (`ShoppingListItems/Add/`). The class is `<Verb><Noun>Endpoint` (`AddShoppingListItemEndpoint`).
- **The request and validator live next to their endpoint** and are never shared with another endpoint, and endpoints never inherit from each other. A response or mapper only one endpoint uses lives there too. Records that several endpoints return (`ShoppingListRecord`, `UserRecord`) stay at the feature level.
- **Permissions are declared in `Configure()`** (`Permissions(Permission.X)`). Rules that depend on the resource, such as "only the list's owner", belong in the use case.
- **A public endpoint says `AllowAnonymous()`** and gets a rate-limit policy, and `EndpointAuthorization` (a functional test) pins the list of anonymous routes, so update it when you add one.
- **Results map only through `ResultExtensions`** (`ToOkResult`, `ToCreatedResult`, `ToNoContentResult`, `ToAcceptedResult`, `ToProblem`), so every error has the same shape. An endpoint that answers one error code its own way switches on the result and ends with `Error error => error.ToProblem()`. Endpoints declare their typed results (`Results<Ok<T>, ProblemHttpResult>`), which also document the responses.
- **Routes are resources,** with a few deliberate exceptions. Read [Designing the API]({{< relref "guides/api-design" >}}) before adding one.
- **After changing an endpoint, request or response,** run `scripts/export-openapi.sh`, then `npm run api:generate` in `frontend/`. CI fails if either file is stale.

## Gotchas and limitations

- **Operation ids come from namespaces.** FastEndpoints builds each operation's id from the endpoint's namespace and class (`CartlyWebEndpointsUsersGetUserGetUserEndpoint`), so moving or renaming an endpoint's folder changes `v1.json` and `api-types.ts`. Schema names come from the type names alone, and the Angular app uses only those.
- **Static state.** FastEndpoints keeps configuration in static state, so the functional test classes run one at a time (`xunit.runner.json`) rather than in parallel.
- **Validation answers 400 before the use case runs.** A request the validator rejects never reaches Mediator, so the domain keeps its own checks for invariants: a validator protects the API, not the model.

> [!WARNING]
> **Never set `FastEndpoints:ExposeTestUrlCache`.** With it `true`, FastEndpoints 9 maps `GET /_test_url_cache_` outside its own pipeline, anonymously, and it lists every route and endpoint type. It exists for out-of-process tests (Aspire, Native AOT) that call endpoints by type; Cartly's tests run in process and don't need it, so it's set nowhere and the route answers 404 (`Security/TestUrlCache`, functional). FastEndpoints 8.3 and earlier mapped it always ([ADR 012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}})).

> [!WARNING]
> **Don't use FastEndpoints' `Throttle`.** It partitions callers by a header the client sends, so a client can sidestep it. Rate limiting is ASP.NET Core's limiter, partitioned by the signed-in user or the connection's address ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})).

## Further reading

- [FastEndpoints documentation](https://fast-endpoints.com/docs/get-started): endpoints, model binding, validation, security and Swagger.
- [REPR design pattern](https://deviq.com/design-patterns/repr-design-pattern) on DevIQ.
- [Designing the API]({{< relref "guides/api-design" >}}) and [Adding a feature]({{< relref "guides/adding-a-feature#6-web-the-endpoints" >}}), whose step 6 builds complete endpoints.
