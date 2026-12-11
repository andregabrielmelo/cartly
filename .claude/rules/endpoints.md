---
paths:
  - "backend/src/Cartly.Web/Endpoints/**"
  - "backend/src/Cartly.Web/Extensions/**"
  - "backend/openapi/**"
---

# Endpoints (Cartly's "controllers")

Extends [AGENTS.md](../../AGENTS.md) §3; when they disagree, AGENTS.md wins. Decisions: ADR 003 (FastEndpoints and Mediator), ADR 009 (problem details), ADR 011 (permissions), ADR 014 (rate limiting), ADR 022 (resource-oriented routes), ADR 023 (a folder per endpoint). The route design guide is [Designing the API](../../docs/content/guides/api-design.md); read it before adding or changing a route.

Cartly has no MVC controllers: each HTTP operation is one FastEndpoints class (REPR: Request, Endpoint, Response).

## When this applies
Adding or changing an HTTP operation, its request, validation, response or OpenAPI description. Model on `backend/src/Cartly.Web/Endpoints/ShoppingLists/AddShoppingListItem/` (a command with a body) and `backend/src/Cartly.Web/Endpoints/Users/GetUser/` (a query with a mapper and a permission).

## Steps
1. **Design the route** by [Designing the API](../../docs/content/guides/api-design.md): a resource and a standard method first; for a non-CRUD operation try a PATCHed field, then a sub-resource with PUT/DELETE, then a new resource in a related collection. An action route only when none fits, recorded in the guide's Exceptions table. Never a secret in a URL (an invitation token goes in the body).
2. **Write the use case first** ([use cases](use-cases.md)). The endpoint folder has the same name: `UseCases/ShoppingLists/AddShoppingListItem/` ↔ `Web/Endpoints/ShoppingLists/AddShoppingListItem/`, namespace `Cartly.Web.Endpoints.ShoppingLists.AddShoppingListItem`.
3. **The request,** `<Folder>Request.cs`: a `sealed class` with `{ get; set; }` properties named as the JSON fields, route values included (`Id`), primitives only (`Guid`, `string`, `decimal?`), `required` for required body fields, an XML `<summary>` on anything not obvious (it feeds the OpenAPI document). No Data Annotations.
4. **The validator,** `<Folder>Validator.cs`: `sealed class ... : Validator<<Folder>Request>`. Check shape and limits, using the domain's constants (`ShoppingListItemName.MaxLength`) and lookups (`MeasurementUnit.TryFromName`), so a bad value is a 400 and never a thrown exception in the endpoint.

   `backend/src/Cartly.Web/Endpoints/ShoppingLists/AddShoppingListItem/AddShoppingListItemValidator.cs`:
   ```csharp
   public sealed class AddShoppingListItemValidator : Validator<AddShoppingListItemRequest>
   // ...
       RuleFor(x => x.Name)
           .NotEmpty()
           .Must(text => text is null || !string.IsNullOrWhiteSpace(text))
           .WithMessage("Must not be blank.")
           .MaximumLength(ShoppingListItemName.MaxLength);
   ```
5. **The response:** a `<Name>Record` at `Web/Endpoints/<Aggregate>/` when several endpoints return it (`ShoppingListRecord`, `UserRecord`), or `<Name>Response.cs` / a `Mapper` in the folder when only this one does. Never return an entity, aggregate, value object or use-case DTO directly: map to primitives.
6. **The endpoint,** `<Folder>Endpoint.cs`: `public class <Folder>Endpoint(IMediator mediator) : Endpoint<<Folder>Request, Results<Ok<T>, ProblemHttpResult>>` (or `Created`, `NoContent`, `Accepted`).
7. **`Configure()`**, in this order:
   - the verb and route (`Post("/shopping-lists/{id}/items")`);
   - access: nothing for "any signed-in user", `Permissions(Permission.X)` for a coarse check, or `AllowAnonymous()` plus a rate-limit policy;
   - `Summary` (summary, description, an example request, every status in `s.Responses`), `Tags("<Aggregate>")`, and `Description(b => b.Accepts<...>().Produces<...>(200, ...).ProducesProblem(...))` for each problem status.

   `backend/src/Cartly.Web/Endpoints/Authentication/ConfirmEmail/ConfirmEmailEndpoint.cs`:
   ```csharp
   Post("/auth/confirm-email");
   AllowAnonymous();
   Options(builder =>
       builder.RequireRateLimiting(RateLimitingConfigurations.AuthenticationPolicy)
   );
   ```
8. **`ExecuteAsync`**: turn the request into a command or query (value objects built with `From`, which the validator has made safe; an optional field that's blank becomes `null`), send it once, and map the `Result` through `ResultExtensions`.

   `backend/src/Cartly.Web/Endpoints/Users/GetUser/GetUserEndpoint.cs`:
   ```csharp
   var result = await mediator.Send(
       new GetUserQuery(UserId.From(request.Id)),
       cancellationToken
   );
   return result.ToOkResult(Map.FromEntity);
   ```
9. **Regenerate the contract:** `scripts/export-openapi.sh` from the repository root, then `npm run api:generate` in `frontend/`. Commit `backend/openapi/v1.json` and `frontend/src/app/core/types/api-types.ts` with the change; CI fails when either is stale.
10. **Functional tests,** one class per route and verb (`ShoppingListItemsPost`): success, validation (400 with the field), each `Result` failure's status, and authorization ([testing](testing.md)). A new anonymous route goes into `EndpointAuthorization`'s list.

## Rules
- **Thin:** no business rules, no `DbContext`, repository or external SDK. One `mediator.Send` per request (only `GetAntiforgeryToken`, which talks to ASP.NET Core's antiforgery service, sends none).
- **Status codes come only from `ResultExtensions`** (`ToOkResult`, `ToCreatedResult`, `ToNoContentResult`, `ToAcceptedResult`, or a shared record's `ToResponse` that wraps them). Never build a `ProblemDetails` by hand or `switch` on `ResultStatus`.
- **Never share a request or validator** between endpoints, and never inherit between endpoints. Duplication between two validators is expected.
- **Authorization:** every endpoint is authenticated by default. `Permissions(Permission.UsersRead)` takes the smart enum, never a string. Rules about one resource ("only people on this list") are the handler's, not the endpoint's.
- **Anonymous, email-sending or expensive endpoints** get `RateLimitingConfigurations.AuthenticationPolicy` or a named policy of their own (`InvitationsPolicy`). Never FastEndpoints' `Throttle`.
- **Concurrency headers:** a PATCH or DELETE of a versioned aggregate takes `If-Match` as a request property (`[FromHeader("If-Match", isRequired: false)] public string? IfMatch`, a FastEndpoints binding attribute, not a Data Annotation), passes `EntityTags.ExpectedVersion(request.IfMatch)` to the command, and returns the version as an `ETag` through the shared record (`ShoppingListRecord.ToResponse`). A stale version is 412, a lost race 409 (ADR 024). Model on `ShoppingLists/DeleteShoppingList/`.
- **Shaping a GET (ADR 039):** a GET that returns a resource or a page of them takes `fields`. The request gets `[BindFrom(ResponseShapingParameters.Fields)] public string? Fields`, the validator gets `Must(FieldsParameter.IsValid<TRecord>)` with a message from `FieldsParameter.Describe<TRecord>()`, and the endpoint calls `HttpContext.SelectFields<TRecord>(request.Fields, ...)` before sending, with `TRecord` the record (the item's record on a page). A relation the default response leaves out becomes `expand`: a `[Flags]` enum next to the query (`ShoppingListExpansions`), validated with `ExpandParameter.IsValid`, parsed in the endpoint (`ExpandParameter.TryParse`) and passed to the query, and its names passed to `SelectFields` (`ExpandParameter.NamesOf`). Document both in `s.Params` with `Describe`. Test the selection, the expansion and a 400 for each. Model on `ShoppingLists/GetShoppingList/`.
- **Naming:** the folder and class follow the use case (`<VerbNoun>`, `<VerbNoun>Endpoint`). A few older types keep their names so the OpenAPI schema names don't change (`GetUserByIdRequest`, `GetByIdUserValidator`, `TokenRequest`); new ones use `<Folder>Request` and `<Folder>Validator`.
- **One type per file.**

## Checklist
- [ ] The route follows the API guide, or is recorded in its Exceptions table.
- [ ] Folder, namespace and class match the use case; request and validator are the endpoint's own.
- [ ] Access is explicit (`Permissions`, `AllowAnonymous` + rate limit, or deliberately any signed-in user).
- [ ] `Summary`, `Tags` and `Description` list every status the use case can return.
- [ ] `v1.json` and `api-types.ts` regenerated; functional tests added; `EndpointAuthorization` updated for a public route.
- [ ] From `backend/`: `dotnet build Cartly.slnx` and `dotnet test tests/Cartly.FunctionalTests` (Docker or Podman).
