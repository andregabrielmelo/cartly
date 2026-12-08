---
title: "Adding a feature, step by step"
weight: 20
---

# Adding a feature, step by step

This guide builds a complete feature, **projects**, through every layer: domain model, database, use cases, endpoints, permissions, the Angular page, and tests. Every code block was compiled and tested against this codebase before it was written down. Follow the same steps for your own feature, replacing `Project` with your name.

Read [How the project fits together]({{< relref "guides/project-map" >}}) first if the words *command*, *handler* or *query service* aren't familiar yet. Each step names the `User` file it mirrors, so you can compare with working code in the repository.

## 1. Design the slice

Write down the operations and who may call each before you write code:

| Operation | Route | Success | Who may call it |
|---|---|---|---|
| Create a project | `POST /projects` | `201` with the project and a `Location` header | any signed-in user, who becomes the owner |
| List my projects | `GET /projects?page=1&per_page=10` | `200` with a page | any signed-in user; only their own projects |
| Get a project | `GET /projects/{id}` | `200` | the owner, or anyone with the new `projects:read` permission |
| Rename a project | `PUT /projects/{id}` | `200` | the owner |
| Delete a project | `DELETE /projects/{id}` | `204` | the owner |

The browser calls these as `/api/projects/...`. The Angular dev server's proxy strips `/api`; the browser sends the session cookie, and HttpClient the antiforgery token.

Two kinds of authorization show up here, and both are normal:
- **Permissions** decide by *who you are*. Declare them on the endpoint with `Permissions(Permission.X)`.
- **Resource rules** decide by *what you're touching*, such as "only the owner". They need the loaded data, so they live in the handler, using `ICurrentUser`, and return `Result.Forbidden()`.

## 2. Core: the domain model

Everything here lives in `backend/src/Cartly.Core/Aggregates/ProjectAggregate/`. It mirrors `Aggregates/UserAggregate/`.

**The id.** A [Vogen](https://github.com/SteveDunn/Vogen) value object, so a `ProjectId` can't be mixed up with a `UserId` or a plain `int`:

```csharp
// ProjectId.cs
namespace Cartly.Core.Aggregates.ProjectAggregate;

// The database generates ids. EF Core hands a new row a negative temporary id and converts it
// through Vogen's deserialization, so that path skips Validate; ProjectId.From(...) enforces it.
[ValueObject<int>(deserializationStrictness: DeserializationStrictness.AllowAnything)]
public readonly partial struct ProjectId
{
    private static Validation Validate(int value) =>
        value > 0 ? Validation.Ok : Validation.Invalid("ProjectId must be positive.");
}
```

**A value object with a rule.** The name can never be empty or too long, wherever it comes from:

```csharp
// ProjectName.cs
namespace Cartly.Core.Aggregates.ProjectAggregate;

[ValueObject<string>(conversions: Conversions.SystemTextJson)]
public partial struct ProjectName
{
    public const int MaxLength = 100;

    private static Validation Validate(in string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Validation.Invalid("Name cannot be empty");
        }

        if (name.Length > MaxLength)
        {
            return Validation.Invalid($"Name cannot be longer than {MaxLength} characters");
        }

        return Validation.Ok;
    }
}
```

**The aggregate.** It has private setters, a factory that checks its inputs, and methods for every change:

```csharp
// Project.cs
namespace Cartly.Core.Aggregates.ProjectAggregate;

/// <summary>
/// A project belongs to the user who created it, identified by their <see cref="UserId"/>
/// (the session's <c>user_id</c>). Only the owner may change it.
/// </summary>
public class Project(UserId ownerId, ProjectName name)
    : EntityBase<Project, ProjectId>,
        IAggregateRoot
{
    public UserId OwnerId { get; private set; } = ownerId;
    public ProjectName Name { get; private set; } = name;

    /// <summary>When the row was inserted; set by the database, so it's only known once saved.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Project Create(UserId ownerId, ProjectName name) => new(ownerId, name);

    public bool IsOwnedBy(UserId? userId) => userId == OwnerId;

    public Project Rename(ProjectName newName)
    {
        Name = newName;
        return this;
    }
}
```

`Project.cs` needs `using Cartly.Core.Aggregates.UserAggregate;` for `UserId`. The owner is stored as the user's id (what `ICurrentUser.Id` returns), without a foreign key to `users`. The handler can then authorize without loading the user. Add a real foreign key (`HasOne<User>().WithMany().HasForeignKey(...)`; `ApplicationUserConfiguration` does the same for the account's `ProfileId`) when the relationship matters to queries or a deleted user's projects must go too.

**A specification** for the read-only lookup:

```csharp
// Specifications/ProjectByIdSpecification.cs
namespace Cartly.Core.Aggregates.ProjectAggregate.Specifications;

/// <summary>
/// Read-only lookup (used by GetProjectHandler), so AsNoTracking. Writes load the project
/// with IRepository.GetByIdAsync instead, which tracks it.
/// </summary>
public class ProjectByIdSpecification : Specification<Project>
{
    public ProjectByIdSpecification(ProjectId projectId) =>
        Query.Where(project => project.Id == projectId).AsNoTracking();
}
```

Add `.AsNoTracking()` when nothing will change what's loaded. Leave it off when the handler changes the entity and saves it.

If something elsewhere should react when a project is created, raise a domain event with `RegisterDomainEvent`, as `User.UpdateName` does with `UserNameUpdatedEvent`, and handle it in Core (`Core/Aggregates/<Aggregate>/Handlers/`). See the [cookbook]({{< relref "guides/cookbook#react-to-a-domain-event" >}}).

## 3. Infrastructure: the database

**Map the entity** in `Infrastructure/Data/Configurations/ProjectConfiguration.cs` (mirrors `UserConfiguration.cs`):

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.Infrastructure.Data.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder
            .Property(entity => entity.Id)
            .ValueGeneratedOnAdd()
            .HasVogenConversion()
            .IsRequired();

        builder
            .Property(entity => entity.Name)
            .HasVogenConversion()
            .HasMaxLength(ProjectName.MaxLength)
            .IsRequired();

        builder.Property(entity => entity.OwnerId).HasVogenConversion().IsRequired();

        // The list endpoint filters by owner on every call.
        builder.HasIndex(entity => entity.OwnerId);

        builder.Property(entity => entity.CreatedAtUtc).HasDefaultValueSql("now()");
    }
}
```

**Register the Vogen converters** once, centrally, in `Infrastructure/Data/Converters/VogenEfCoreConverters.cs`. `HasVogenConversion()` doesn't compile without them:

```csharp
[EfCoreConverter<UserId>]
[EfCoreConverter<UserName>]
[EfCoreConverter<ProjectId>]
[EfCoreConverter<ProjectName>]
internal sealed partial class VogenEfCoreConverters;
```

**Add the set** to `Infrastructure/Data/ApplicationDatabaseContext.cs`. `ApplyConfigurationsFromAssembly` picks up `ProjectConfiguration` by itself:

```csharp
public DbSet<Project> Projects => Set<Project>();
```

**Create the migration** from `backend/`, then format it:

```bash
dotnet ef migrations add AddProjects \
  --project src/Cartly.Infrastructure \
  --startup-project src/Cartly.Web \
  -o Data/Migrations
dotnet csharpier format .
```

Read the generated `Data/Migrations/*_AddProjects.cs`: a `projects` table with snake_case columns (`owner_id`, `created_at_utc`), the primary key, and the index. It's applied automatically when the app starts in Development. `MigrationDriftTests` fails if you change the model and forget this step.

**The list query service**, `Infrastructure/Data/Queries/ListProjectsQueryService.cs`. Its interface comes in step 4. It reads straight into DTOs, without loading aggregates, and like every list query service it starts from `FromSqlRaw` (mirrors `ListUsersQueryService.cs`):

```csharp
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Projects;
using Cartly.UseCases.Projects.ListProjects;

namespace Cartly.Infrastructure.Data.Queries;

public class ListProjectsQueryService(ApplicationDatabaseContext db) : IListProjectsQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<ProjectDto>> ListAsync(
        UserId ownerId,
        int page,
        int perPage,
        CancellationToken cancellationToken
    )
    {
        var owned = _db
            // EF Core materializes Project from this SQL, so it must return every mapped column
            // (snake_case names). Input is always a {n} placeholder, which EF sends as a parameter.
            .Projects.FromSqlRaw(
                "SELECT id, owner_id, name, created_at_utc FROM projects WHERE owner_id = {0}",
                ownerId.Value
            )
            .AsNoTracking();

        var totalCount = await owned.CountAsync(cancellationToken);
        var items = await owned
            .OrderBy(p => p.Id) // a stable order, so pages don't overlap or skip rows
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(p => new ProjectDto(p.Id, p.Name, p.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)perPage);
        return new PagedResult<ProjectDto>(items, page, perPage, totalCount, totalPages);
    }
}
```

**List query services always use `FromSqlRaw`,** so the SQL that selects and filters is right there in code review. The rules:
- **Select every mapped column** of the entity, by its snake_case name (`owner_id`, not `OwnerId`). EF materializes the entity from this SQL, so a missing column fails at runtime. When you add a property to the entity, add its column here too.
- **Pass input only as `{0}`, `{1}`... placeholders** after the SQL string. EF sends each one as a database parameter. Never concatenate or interpolate a value into the string: `FromSqlRaw($"... = '{owner}'")` is SQL injection.
- **Leave ordering, paging, the projection and the count to LINQ** on top of `FromSqlRaw`. EF wraps the SQL in a subquery and adds `ORDER BY`, `LIMIT`/`OFFSET` and `COUNT` itself, so the total always matches the filter.
- **Keep the `WHERE` in the SQL** for every filter, so the query that runs is the one you read.

**Register it** in `Infrastructure/InfrastructureServiceExtensions.cs`, next to the users one:

```csharp
services
    .AddScoped(typeof(IRepository<>), typeof(EntityFrameworkRepository<>))
    .AddScoped<IListUsersQueryService, ListUsersQueryService>()
    .AddScoped<IListProjectsQueryService, ListProjectsQueryService>();
```

`IRepository<Project>` needs no registration: the open generic covers every aggregate.

## 4. UseCases: commands, queries and handlers

Everything here lives in `backend/src/Cartly.UseCases/Projects/`: one flat verb+noun folder per use case, named after its command or query (`CreateProject/`, `GetProject/`, `ListProjects/`, `RenameProject/`), commands and queries alike. It mirrors `UseCases/Users/`, and the endpoints' folders in Web use the same names.

**Repository or query service?**
- **Changing something** (load it, call a domain method, save it): use `IRepository<T>`, plus a specification for anything beyond lookup by id.
- **Reading a list, a projection or a join**: use a query service that returns DTOs. For lists it reads with `FromSqlRaw` (step 3).
- **Reading one item to authorize and return it**: a repository with an `AsNoTracking` specification is fine, as in `GetProjectHandler` below.

More detail in [When To Abstract]({{< relref "architecture/design-decisions#when-to-abstract" >}}).

**The DTO** that handlers return. Plain data, never the entity:

```csharp
// ProjectDto.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects;

public record ProjectDto(ProjectId Id, ProjectName Name, DateTimeOffset CreatedAtUtc)
{
    public static ProjectDto FromEntity(Project project) =>
        new(project.Id, project.Name, project.CreatedAtUtc);
}
```

### Create: a command

```csharp
// CreateProject/CreateProjectCommand.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.CreateProject;

public record CreateProjectCommand(ProjectName Name) : ICommand<Result<ProjectDto>>;
```

```csharp
// CreateProject/CreateProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Projects.CreateProject;

/// <summary>The caller becomes the project's owner.</summary>
public class CreateProjectHandler(IRepository<Project> repository, ICurrentUser currentUser)
    : ICommandHandler<CreateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(
        CreateProjectCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is not { } owner)
            return Result<ProjectDto>.Unauthorized();

        var project = await repository.AddAsync(
            Project.Create(owner, command.Name),
            cancellationToken
        );

        return ProjectDto.FromEntity(project);
    }
}
```

`AddAsync` saves immediately, in its own transaction, and EF reads back the database-generated `CreatedAtUtc`. A handler that makes several changes which must succeed together needs an explicit transaction ([Transactions And Side Effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}})).

### Get: a query with a resource rule

```csharp
// GetProject/GetProjectQuery.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.GetProject;

public record GetProjectQuery(ProjectId ProjectId) : IQuery<Result<ProjectDto>>;
```

```csharp
// GetProject/GetProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.Core.Aggregates.ProjectAggregate.Specifications;
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Projects.GetProject;

/// <summary>
/// Resource-based authorization: the owner may read their project, and anyone with
/// <see cref="Permission.ProjectsRead"/> may read every project. It needs the loaded
/// project, so it's decided here rather than by an endpoint policy.
/// </summary>
public class GetProjectHandler(IRepository<Project> repository, ICurrentUser currentUser)
    : IQueryHandler<GetProjectQuery, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(
        GetProjectQuery query,
        CancellationToken cancellationToken
    )
    {
        var project = await repository.FirstOrDefaultAsync(
            new ProjectByIdSpecification(query.ProjectId),
            cancellationToken
        );
        if (project is null)
            return Result<ProjectDto>.NotFound();

        if (
            !project.IsOwnedBy(currentUser.Id)
            && !currentUser.HasPermission(Permission.ProjectsRead)
        )
            return Result<ProjectDto>.Forbidden();

        return ProjectDto.FromEntity(project);
    }
}
```

Returning `Forbidden` tells a stranger that the project exists. When that matters, return `NotFound()` for other people's resources instead.

### List: a paged query through a query service

```csharp
// ListProjects/IListProjectsQueryService.cs
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Projects.ListProjects;

/// <summary>
/// Reads a page of projects straight into DTOs, without loading aggregates.
/// Implemented by <c>ListProjectsQueryService</c> (Infrastructure). Used by <see cref="ListProjectsHandler"/>.
/// </summary>
public interface IListProjectsQueryService
{
    Task<PagedResult<ProjectDto>> ListAsync(
        UserId ownerId,
        int page,
        int perPage,
        CancellationToken cancellationToken
    );
}
```

```csharp
// ListProjects/ListProjectsQuery.cs
namespace Cartly.UseCases.Projects.ListProjects;

/// <summary>The caller's own projects, a page at a time.</summary>
public record ListProjectsQuery(int Page = 1, int PerPage = PaginationConstants.DefaultPageSize)
    : IQuery<Result<PagedResult<ProjectDto>>>;
```

```csharp
// ListProjects/ListProjectsHandler.cs
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Projects.ListProjects;

public class ListProjectsHandler(IListProjectsQueryService query, ICurrentUser currentUser)
    : IQueryHandler<ListProjectsQuery, Result<PagedResult<ProjectDto>>>
{
    private readonly IListProjectsQueryService _query = query;

    public async ValueTask<Result<PagedResult<ProjectDto>>> Handle(
        ListProjectsQuery request,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is not { } owner)
            return Result<PagedResult<ProjectDto>>.Unauthorized();

        return await _query.ListAsync(owner, request.Page, request.PerPage, cancellationToken);
    }
}
```

The query-service interface lives in UseCases, not Core, because it returns a use case DTO. Ports to things outside the process live in `Core/Interfaces` (such as `IEmailSender`), or in `UseCases/Interfaces` when they speak in use-case terms (such as `IEmailNotificationService`).

### Rename and Delete: commands that change an aggregate

```csharp
// RenameProject/RenameProjectCommand.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.RenameProject;

public record RenameProjectCommand(ProjectId ProjectId, ProjectName Name)
    : ICommand<Result<ProjectDto>>;
```

```csharp
// RenameProject/RenameProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Projects.RenameProject;

/// <summary>Only the owner may rename a project.</summary>
public class RenameProjectHandler(IRepository<Project> repository, ICurrentUser currentUser)
    : ICommandHandler<RenameProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(
        RenameProjectCommand command,
        CancellationToken cancellationToken
    )
    {
        var project = await repository.GetByIdAsync(command.ProjectId, cancellationToken);
        if (project is null)
            return Result<ProjectDto>.NotFound();

        if (!project.IsOwnedBy(currentUser.Id))
            return Result<ProjectDto>.Forbidden();

        project.Rename(command.Name);
        await repository.UpdateAsync(project, cancellationToken);

        return ProjectDto.FromEntity(project);
    }
}
```

`DeleteProjectCommand(ProjectId ProjectId) : ICommand<Result>` and its handler follow the same shape: load with `GetByIdAsync`, return `NotFound` or `Forbidden`, then `DeleteAsync` and `Result.Success()`.

Handlers never touch HTTP, EF Core or the `DbContext`. They return a `Result` for every expected outcome and throw only for the unexpected.

## 5. A new permission

`projects:read` lets an admin read anyone's project. A permission is granted by a role, so it's added in three places:

1. **`UseCases/Authorization/Permission.cs`**: a new instance of the `Permission` smart enum; `Permission.List` picks it up.
   ```csharp
   /// <summary>Read anyone's project (everyone may read their own).</summary>
   public static readonly Permission ProjectsRead = new(nameof(ProjectsRead), "projects:read");
   ```
2. **`UseCases/Authorization/Role.cs`**: nothing to do for `Admin`, which gets `[.. Permission.List]`. A role that should have only some permissions lists them in its instance. Users get the new permission at their next sign-in or security stamp check, within 30 minutes.
3. **`frontend/src/app/core/enums/permissions.ts`**: `ProjectsRead: 'projects:read'`, so the UI can show or hide things.

## 6. Web: the endpoints

One folder per operation, `backend/src/Cartly.Web/Endpoints/Projects/<Endpoint>/`, in the namespace `Cartly.Web.Endpoints.Projects.<Endpoint>` ([ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}})). The folder holds the endpoint, its own request and validator, and any response or mapper only it uses, one type per file. Never share a request or validator between endpoints. Types several endpoints return, like `ProjectRecord`, stay in `Endpoints/Projects/`. It mirrors `Web/Endpoints/Users/`. Choose routes and methods with [Designing the API]({{< relref "guides/api-design" >}}).

**The response shape**, shared by the endpoints:

```csharp
// ProjectRecord.cs
using Cartly.UseCases.Projects;

namespace Cartly.Web.Endpoints.Projects;

/// <summary>A project as the API returns it: plain values, never the aggregate.</summary>
public record ProjectRecord(int Id, string Name, DateTimeOffset CreatedAtUtc)
{
    public static ProjectRecord FromDto(ProjectDto dto) =>
        new(dto.Id.Value, dto.Name.Value, dto.CreatedAtUtc);
}
```

**A complete endpoint**, in `Projects/CreateProject/`. The request, `CreateProjectRequest.cs`:

```csharp
namespace Cartly.Web.Endpoints.Projects.CreateProject;

public sealed class CreateProjectRequest
{
    public required string Name { get; set; }
}
```

The endpoint, `CreateProjectEndpoint.cs`:

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.UseCases.Projects.CreateProject;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Projects.CreateProject;

public class CreateProjectEndpoint(IMediator mediator)
    : Endpoint<CreateProjectRequest, Results<Created<ProjectRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/projects");

        Summary(s =>
        {
            s.Summary = "Create a project";
            s.Description = "Creates a project owned by the caller.";
            s.ExampleRequest = new CreateProjectRequest { Name = "Website redesign" };
            s.ResponseExamples[201] = new ProjectRecord(
                1,
                "Website redesign",
                DateTimeOffset.UnixEpoch
            );

            s.Responses[201] = "Project created; Location points to it";
            s.Responses[400] = "Invalid request data";
        });

        Tags("Projects");

        Description(builder =>
            builder
                .Accepts<CreateProjectRequest>()
                .Produces<ProjectRecord>(201, "application/json")
                .ProducesProblem(400)
        );
    }

    public override async Task<Results<Created<ProjectRecord>, ProblemHttpResult>> ExecuteAsync(
        CreateProjectRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new CreateProjectCommand(ProjectName.From(request.Name)),
            cancellationToken
        );

        return result.ToCreatedResult(
            project => $"/projects/{project.Id.Value}",
            ProjectRecord.FromDto
        );
    }
}
```

The validator, `CreateProjectValidator.cs`:

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.Web.Endpoints.Projects.CreateProject;

public sealed class CreateProjectValidator : Validator<CreateProjectRequest>
{
    public CreateProjectValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MaximumLength(ProjectName.MaxLength)
            .WithMessage($"Name must not exceed {ProjectName.MaxLength} characters");
    }
}
```

**Each part of the endpoint:**
- **No `Permissions(...)`:** any signed-in user may create. FastEndpoints already rejects anonymous callers. An endpoint for admins only adds `Permissions(Permission.X)`; a public one calls `AllowAnonymous()` and is added to `EndpointAuthorization`.
- **The validator** checks the request's shape, so bad input gets a 400 (FastEndpoints' `ErrorResponse`) with an `errors` object keyed by field name. `ProjectName.From` would throw on the same input, but that would be a 500. Validators turn expected bad input into a proper answer.
- **`ResultExtensions`** is the only place a `Result` becomes HTTP: `ToOkResult` (200), `ToCreatedResult` (201 with `Location`), `ToNoContentResult` (204). `Invalid` becomes 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, and anything else 500, all as problem details ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})).
- **`Summary`, `Tags` and `Description`** feed the OpenAPI document, which in turn generates the frontend's types.
- **`Location`** is the API's path (`/projects/1`). A browser client reaches it as `/api/projects/1`.

**The other endpoints** follow the same shape, each in its own folder with its own request and validator. These are the parts that differ:

```csharp
// GetProject/GetProjectByIdRequest.cs and GetProjectEndpoint.cs: the id comes from the route
public sealed class GetProjectByIdRequest
{
    public int Id { get; set; }
}
// Configure(): Get("/projects/{id}");
// ExecuteAsync():
var result = await mediator.Send(
    new GetProjectQuery(ProjectId.From(request.Id)),
    cancellationToken
);
return result.ToOkResult(ProjectRecord.FromDto);
```

```csharp
// RenameProject/RenameProjectRequest.cs: route value and body together
public sealed class RenameProjectRequest
{
    /// <summary>Bound from the route - FastEndpoints lets route values override the body.</summary>
    public int Id { get; set; }

    public required string Name { get; set; }
}
// Configure(): Put("/projects/{id}");
```

```csharp
// DeleteProject/DeleteProjectEndpoint.cs: no response body
public class DeleteProjectEndpoint(IMediator mediator)
    : Endpoint<DeleteProjectRequest, Results<NoContent, ProblemHttpResult>>
// Configure(): Delete("/projects/{id}");
// ExecuteAsync(): return result.ToNoContentResult();
```

**The list endpoint**, in `Projects/ListProjects/`, binds the paging query parameters and maps a page of DTOs to a page of records. Shown together here, its four types go in four files: `ListProjectsRequest.cs`, `ProjectListResponse.cs`, `ListEndpoint.cs` and `ListProjectsValidator.cs`, all in the namespace `Cartly.Web.Endpoints.Projects.ListProjects`:

```csharp
using Cartly.UseCases.Projects;
using Cartly.UseCases.Projects.ListProjects;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Projects.ListProjects;

public sealed class ListProjectsRequest
{
    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;
}

public record ProjectListResponse : UseCases.PagedResult<ProjectRecord>
{
    public ProjectListResponse(
        IReadOnlyList<ProjectRecord> Items,
        int Page,
        int PerPage,
        int TotalCount,
        int TotalPages
    )
        : base(Items, Page, PerPage, TotalCount, TotalPages) { }

    public static ProjectListResponse FromDto(UseCases.PagedResult<ProjectDto> page) =>
        new(
            page.Items.Select(ProjectRecord.FromDto).ToList(),
            page.Page,
            page.PerPage,
            page.TotalCount,
            page.TotalPages
        );
}

public class ListProjectsEndpoint(IMediator mediator)
    : Endpoint<ListProjectsRequest, Results<Ok<ProjectListResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get("/projects");
        // Summary(...), Tags("Projects"), Description(...) as in CreateProjectEndpoint
    }

    public override async Task<Results<Ok<ProjectListResponse>, ProblemHttpResult>> ExecuteAsync(
        ListProjectsRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ListProjectsQuery(request.Page, request.PerPage),
            cancellationToken
        );

        return result.ToOkResult(ProjectListResponse.FromDto);
    }
}

public sealed class ListProjectsValidator : Validator<ListProjectsRequest>
{
    public ListProjectsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be >= 1");

        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");
    }
}
```

In Web, write `UseCases.PagedResult<T>` in full: `Ardalis.Result` has a `PagedResult<T>` too, and both namespaces are global usings there, so the short name doesn't compile. The users list also adds a `Link` header with first, previous, next and last URLs; copy `AddLinkHeader` from `Web/Endpoints/Users/ListUsers/ListUsersEndpoint.cs` if your clients want it.

## 7. Update the API contract

The frontend's types are generated from the API. After any endpoint, request or response change, run these from the repository root:

```bash
scripts/export-openapi.sh
```

```bash
cd frontend && npm run api:generate
```

`backend/openapi/v1.json` gains the `/projects` paths, and `frontend/src/app/core/types/api-types.ts` gains `ProjectRecord`, `CreateProjectRequest`, `RenameProjectRequest` and `PagedResultOfProjectRecord`. Commit both files. CI fails when either is stale.

## 8. Frontend: the Angular feature

Everything here lives in `frontend/src/app/features/projects/`, laid out like every feature ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}}); `npm run lint` checks it):

```
features/projects/
  projects.routes.ts
  pages/project-list-page/      project-list-page.ts, .html, .spec.ts
  services/projects-service.ts  and its spec
  types/projects-model.ts
```

It mirrors `features/users/`. A collection's page is named `<entity>-list-page` (or the plural, `shopping-lists-page`), and each component has its own folder, as `ng generate component features/projects/pages/project-list-page` creates. Add `components/` when the page grows a part worth extracting (a dialog, a row with its own state), named for the entity and what it does (`project-form-dialog`), and nothing else until a file needs it.

**Types**, `types/projects-model.ts`. Aliases of the generated schemas, so a renamed field fails the build:

```ts
import { ApiSchema } from '../../../core/types/api-schema';

// Shapes returned by the Web API's /projects endpoints, generated from its OpenAPI document.
export type Project = ApiSchema<'ProjectRecord'>;
export type ProjectPage = ApiSchema<'PagedResultOfProjectRecord'>;
export type CreateProjectRequest = ApiSchema<'CreateProjectRequest'>;
export type RenameProjectRequest = ApiSchema<'RenameProjectRequest'>;
```

**HTTP calls**, `services/projects-service.ts`. Components never inject `HttpClient`, and ESLint enforces it:

```ts
import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE } from '../../../core/constants/api-paths';
import {
  CreateProjectRequest,
  Project,
  ProjectPage,
  RenameProjectRequest,
} from '../types/projects-model';

const BASE = `${API_BASE}/projects`;

/** The projects API (reached through the dev server proxy, see API_BASE). */
@Injectable({ providedIn: 'root' })
export class ProjectsService {
  private readonly http = inject(HttpClient);

  list(page: number, perPage: number): Observable<ProjectPage> {
    return this.http.get<ProjectPage>(BASE, { params: { page, per_page: perPage } });
  }

  create(request: CreateProjectRequest): Observable<Project> {
    return this.http.post<Project>(BASE, request);
  }

  rename(id: number, request: RenameProjectRequest): Observable<Project> {
    return this.http.put<Project>(`${BASE}/${id}`, request);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${BASE}/${id}`);
  }
}
```

The browser sends the session cookie for you, and HttpClient adds the antiforgery token to requests other than GET.

**The page**, `pages/project-list-page/project-list-page.ts`. It keeps the page number in the URL (`?page=2`, bound as an input by `withComponentInputBinding`), loads the list with `rxResource`, and creates a project with a Signal Form (ADR 026), which shows the API's field errors under their fields:

```ts
import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  numberAttribute,
  signal,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormField, form, maxLength, required, submit } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../../../../core/types/problem';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import { Project } from '../../types/projects-model';
import { ProjectsService } from '../../services/projects-service';

const PAGE_SIZE = 10;

/** `?page=` as a page number: a positive integer, or 1 when it's missing or anything else. */
function toPage(value: unknown): number {
  const page = numberAttribute(value, 1);
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

/** The signed-in user's own projects: list, create and delete. */
@Component({
  selector: 'app-project-list-page',
  imports: [FormField, FieldErrors, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './project-list-page.html',
})
export class ProjectListPage {
  private readonly projectsService = inject(ProjectsService);

  readonly page = input(1, { transform: toPage });

  /** The current page, loaded again whenever the page changes or `reload()` is called. */
  protected readonly projects = rxResource({
    params: () => ({ page: this.page() }),
    stream: ({ params }) => this.projectsService.list(params.page, PAGE_SIZE),
  });

  protected readonly errorMessage = signal<string | null>(null);

  readonly model = signal({ name: '' });
  readonly form = form(this.model, (path) => {
    required(path.name, { message: 'Give the project a name.' });
    maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
  });

  create(event: Event): Promise<boolean> {
    event.preventDefault();
    // Touches every field and runs only when the form is valid.
    return submit(this.form, async () => {
      this.errorMessage.set(null);
      try {
        await firstValueFrom(this.projectsService.create({ name: this.model().name.trim() }));
        this.projects.reload();
        this.form().reset({ name: '' });
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        // A 400 is problem details with an `errors` object keyed by field name: each message
        // shows under its field until the field changes. Anything else shows the API's own
        // message (its `detail`), or this fallback when there is none.
        const fieldErrors = fieldErrorsFrom(error, { name: this.form.name });
        if (fieldErrors.length === 0) {
          this.errorMessage.set(problemMessage(error, 'Could not create the project. Try again.'));
        }
        return fieldErrors;
      }
    });
  }

  delete(project: Project): void {
    this.errorMessage.set(null);
    this.projectsService.delete(project.id).subscribe({
      next: () => this.projects.reload(),
      error: (error: unknown) =>
        this.errorMessage.set(problemMessage(error, `Could not delete ${project.name}. Try again.`)),
    });
  }
}
```

**The template**, `pages/project-list-page/project-list-page.html`, follows `features/profile/pages/profile-page/profile-page.html`:
- a `<form novalidate (submit)="create($event)">` with a labelled input bound by `[formField]="form.name"`
- `<app-field-errors [field]="form.name" for="name" />` under it, named by the input's `aria-describedby="name-errors"`
- `role="alert"` on the page's own error message
- an `@for` list over `projects.value().items` (inside `@if (projects.hasValue())`) with an `@empty` row, and "Could not load your projects." when `projects.error()` is set
- Previous/Next links (`[routerLink]="[]"` with `[queryParams]="{ page: page() + 1 }"`) and "Page x of y" when there is more than one page, as in `features/users/pages/user-list-page/user-list-page.html`

Use no inline scripts or event-handler attributes: the content security policy blocks them.

**The routes**, in the feature's `projects.routes.ts`:

```ts
import { Routes } from '@angular/router';

/** The signed-in user's projects (under the app layout, at /projects). */
export const PROJECTS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./pages/project-list-page/project-list-page').then((m) => m.ProjectListPage),
  },
];
```

`frontend/src/app/app.routes.ts` loads them among the `children` of the signed-in parent route (the one with `AppLayout`, whose `canActivateChild` is `authGuard`), so every page of the feature gets the top bar and is guarded:

```ts
{
  path: 'projects',
  loadChildren: () =>
    import('./features/projects/projects.routes').then((m) => m.PROJECTS_ROUTES),
},
```

For a page only some users may open, add `canActivate: [permissionGuard(Permission.X)]` to its route, as `users.routes.ts` does. Guards only decide what to show; the API enforces every rule itself.

**A link to it** in the top bar, `shared/components/app-header/app-header.html`, next to Lists: a ghost `hlmBtn` with `routerLink="/projects"` and `routerLinkActive`, like its neighbours.

## 9. Tests

**Unit tests** cover domain rules and handler decisions, without a database. `backend/tests/Cartly.UnitTests/`, mirroring `Core/UserAggregate/` and `UseCases/Users/`, with one class per member, named `<Type><Member>`, and Shouldly assertions:

```csharp
// Core/ProjectAggregate/ProjectIsOwnedBy.cs (excerpt)
[Theory]
[InlineData(1, true)]
[InlineData(2, false)]
[InlineData(null, false)]
public void ComparesTheUserId(int? caller, bool expected)
{
    var project = Project.Create(UserId.From(1), ProjectName.From("Website"));

    project.IsOwnedBy(caller is null ? null : UserId.From(caller.Value)).ShouldBe(expected);
}
```

```csharp
// UseCases/Projects/RenameProjectHandlerHandle.cs (excerpt)
private readonly IRepository<Project> _repository = Substitute.For<IRepository<Project>>();
private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
private readonly Project _project = Project.Create(UserId.From(1), ProjectName.From("Website"));

[Fact]
public async Task ReturnsForbiddenForSomeoneElseAndChangesNothing()
{
    _currentUser.Id.Returns(UserId.From(2));

    var result = await Handle();

    result.Status.ShouldBe(ResultStatus.Forbidden);
    _project.Name.Value.ShouldBe("Website");
    await _repository
        .DidNotReceive()
        .UpdateAsync(Arg.Any<Project>(), Arg.Any<CancellationToken>());
}
```

Cover each `Result` a handler can return: success, `NotFound`, `Forbidden`, and the permission that overrides ownership. In a test namespace such as `Cartly.UnitTests.UseCases.Projects`, add `using Cartly.UseCases.Projects;` rather than writing `UseCases.Projects.ProjectDto`, which resolves against the test namespace.

**Integration tests** (`backend/tests/Cartly.IntegrationTests/Data/`) are only needed for persistence behavior of your own, such as a new unique index or a raw-SQL query service; mirror `EmailUniqueIndex` and `ListUsersQueryServiceList`. `MigrationDrift` already covers the new migration.

**Functional tests** send real HTTP requests through the whole API to a real Postgres, one class per route and verb in a folder per feature, here `backend/tests/Cartly.FunctionalTests/Projects/` (mirrors `User/UserGetById.cs`). `ProjectsPost.cs` and `ProjectGetById.cs`:

```csharp
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ProjectsPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsCreatedWithALocationThatResolves()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.PostAsJsonAsync(
            "/projects",
            new { name = "Website" },
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<ProjectRecord>(
            TestContext.Current.CancellationToken
        );
        var fetched = await session.Client.GetAndDeserializeAsync<ProjectRecord>(
            response.Headers.Location!.ToString()
        );
        fetched.Id.ShouldBe(created!.Id);
    }
}

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ProjectGetById(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsForbiddenForSomeoneElsesProjectWithoutProjectsRead()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var project = await CreateAsync(owner.Client, "Mine");
        var (_, stranger) = await factory.CreateSignedInSessionAsync();

        await stranger.Client.GetAndEnsureForbiddenAsync($"/projects/{project.Id}");
    }

    [Fact]
    public async Task ReturnsSomeoneElsesProjectGivenProjectsRead()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var project = await CreateAsync(owner.Client, "Mine");
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var fetched = await admin.Client.GetAndDeserializeAsync<ProjectRecord>(
            $"/projects/{project.Id}"
        );

        fetched.Name.ShouldBe("Mine");
    }

    private static async Task<ProjectRecord> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/projects", new { name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectRecord>())!;
    }
}
```

**How the functional tests work:**
- `factory.CreateSignedInSessionAsync(role)` saves a user with that role and signs them in through the real `POST /auth/login`. Its `TestSession.Client` sends their session cookie (and the antiforgery token), whose permissions come from the role (`Admin` has every permission, including the new `projects:read`). A fresh user per test keeps tests independent, because they share one database per class.
- `Ardalis.HttpClientTestExtensions` (`GetAndDeserializeAsync`, `GetAndEnsureForbiddenAsync`, ...) asserts status codes in one line; Shouldly asserts the rest.
- Cover, for every endpoint:
  - success, including the `Location` header for a create
  - invalid input (400, with the field in `errors`)
  - no session (401: `factory.CreateClient()` has no token)
  - someone else's resource (403)
  - a missing id (404)
  - for lists: paging, and that callers see only their own rows

**Frontend specs** live next to their files: `services/projects-service.spec.ts` checks URLs, methods and bodies with `HttpTestingController`; `pages/project-list-page/project-list-page.spec.ts` checks the rendered list, the page from the URL (`fixture.componentRef.setInput('page', 2)`), creating a project, and showing a 400's field message. The list loads through `rxResource`, so run `TestBed.tick()` before expecting its request and `await fixture.whenStable()` after flushing it. Mirror `users-service.spec.ts` and `user-list-page.spec.ts`.

Some tests need no changes:
- The **architecture tests** check that the new endpoints live in a feature namespace under `Cartly.Web`, that the handlers live in UseCases, and that the names end in `Command` or `Query`.
- **`EndpointAuthorization`** still passes, because none of the new routes is anonymous.

## 10. Finish

Run the [done-means checklist](https://github.com/andregabrielmelo/cartly/blob/main/AGENTS.md#13-done-means). From `backend/`:

```bash
dotnet csharpier format . && dotnet build Cartly.slnx && dotnet test Cartly.slnx
```

From `frontend/`:

```bash
npm run format && npm run lint && npm run test && npm run build
```

Then run the app (`dotnet run --project src/Cartly.AppHost`), open the `angular` resource from the Aspire dashboard, sign in, and use the new page. Commit as `feat: add projects`, on a `feature/` branch.

## 11. Later: removing the `User` reference

Once your own features exist, most of the `User` slice is no longer needed as an example. Part of it is how people sign in, though:
- **Keep** the `User` aggregate (the profile; the account is Identity's `ApplicationUser`), registration, sign-in and logout (`Web/Endpoints/Authentication/`, `Web/Services/`, `UseCases/Authentication/`, `UseCases/Users/RegisterUser/`, `Infrastructure/Identity/`), and `GET /users/me` (`MeEndpoint`, `GetCurrentUserHandler`): the frontend's `CurrentUserService` uses it for the user's name and permissions.
- **Delete** what's only an example: the update, delete and list endpoints, their use cases and tests, `features/users/`, and the `users:*` permissions you don't need.
- **Keep** `ICurrentUser`, `Permission` and `Role`: they are the authorization mechanism, not the example.
- Moving the profile fields you don't need off `User` (such as the phone number) needs a migration.
