---
title: "Adding a feature, step by step"
weight: 20
---

# Adding a feature, step by step

This guide builds a complete feature, **projects**, through every layer: the domain model, the database, use cases, endpoints, a permission, the Angular page and the tests. Each step names the shopping-list file it mirrors, so you can compare it with working code: the shopping lists are the reference slice, built the way a new aggregate should be. Follow the same steps for your own feature, replacing `Project` with your name.

Read [How the project fits together]({{< relref "guides/project-map" >}}) first if the words *command*, *handler* or *query service* aren't familiar yet. The rules behind each step are in `AGENTS.md` and, for Claude Code, `.claude/rules/` (domain model, persistence, use cases, endpoints, frontend, testing).

## 1. Design the slice

Write down the operations and who may call each before you write code. Choose routes, methods and status codes with [Designing the API]({{< relref "guides/api-design" >}}):

| Operation | Route | Success | Who may call it |
|---|---|---|---|
| Create a project | `POST /projects` | `201` with the project, its `ETag` and a `Location` header | any signed-in user, who becomes the owner |
| List my projects | `GET /projects?page=1&per_page=10&sort=-updated&q=web` | `200` with a page and a `Link` header | any signed-in user; only their own projects |
| Get a project | `GET /projects/{id}` | `200` with its `ETag` | the owner, or anyone with the new `projects:read` permission |
| Rename a project | `PATCH /projects/{id}`, optional `If-Match` | `200` with the new `ETag` | the owner |
| Delete a project | `DELETE /projects/{id}`, optional `If-Match` | `204` | the owner |

The browser calls these as `/api/projects/...`. The Angular dev server's proxy (the gateway in production) strips `/api`; the browser sends the session cookie, and HttpClient the antiforgery token.

Two kinds of authorization show up here, and both are normal:
- **Permissions** decide by *who you are*. Declare them on the endpoint with `Permissions(Permission.X)`, or check them in the handler with `ICurrentUser.HasPermission` when they only widen a resource rule, as `projects:read` does here.
- **Resource rules** decide by *what you're touching*, such as "only the owner". They need the loaded data, so they live in the handler, using `ICurrentUser`. Someone who mustn't know the project exists gets `NotFound`, never `Forbidden`; someone who may see it but not change it gets `Forbidden`.

## 2. Core: the domain model

Everything here lives in `backend/src/Cartly.Core/Aggregates/ProjectAggregate/`. It mirrors `Aggregates/ShoppingListAggregate/`.

**The id.** A [Vogen](https://github.com/SteveDunn/Vogen) value object, so a `ProjectId` can't be mixed up with a `ShoppingListId` or a plain `Guid`. The application makes it, as a UUIDv7: ids can't be guessed or enumerated, a project is complete before it's saved, and a client could make a child's id itself, which makes a retried add harmless ([ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}})):

```csharp
// ProjectId.cs
namespace Cartly.Core.Aggregates.ProjectAggregate;

[ValueObject<Guid>]
public readonly partial struct ProjectId
{
    public static ProjectId New() => From(Guid.CreateVersion7());

    private static Validation Validate(Guid value) =>
        value == Guid.Empty ? Validation.Invalid("A project id can't be empty.") : Validation.Ok;
}
```

Only `UserId` is a database identity, because Identity's account points at it.

**A value object with a rule.** The name can never be empty or too long, wherever it comes from (mirrors `ShoppingListName.cs`):

```csharp
// ProjectName.cs
namespace Cartly.Core.Aggregates.ProjectAggregate;

[ValueObject<string>(conversions: Conversions.SystemTextJson)]
public readonly partial struct ProjectName
{
    public const int MaxLength = 100;

    private static Validation Validate(in string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Validation.Invalid("A project needs a name.");
        }

        return value.Length > MaxLength
            ? Validation.Invalid($"A project's name can't be longer than {MaxLength} characters.")
            : Validation.Ok;
    }

    private static string NormalizeInput(string input) => input?.Trim() ?? string.Empty;
}
```

**The aggregate.** Private setters, a private constructor for EF, a static `Create` that makes the id, and one method per change. Methods return `void`, never `this` (CQS). It opts in to timestamps and to a version for optimistic concurrency, which Infrastructure keeps; the domain never sets either:

```csharp
// Project.cs
using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ProjectAggregate;

/// <summary>A project belongs to the user who created it; only the owner may change it.</summary>
public class Project
    : EntityBase<Project, ProjectId>,
        IHasTimestamps,
        IAggregateRoot,
        IHasOptimisticLock
{
    // For EF Core.
    private Project() { }

    private Project(ProjectId id, UserId ownerId, ProjectName name)
    {
        Id = id;
        OwnerId = ownerId;
        Name = name;
    }

    public UserId OwnerId { get; private set; }

    public ProjectName Name { get; private set; }

    /// <summary>Set by Infrastructure's TimestampInterceptor on every save.</summary>
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>Raised by Infrastructure's OptimisticLockInterceptor on every save that changes it.</summary>
    public int Version { get; private set; } = 1;

    public static Project Create(UserId ownerId, ProjectName name) =>
        new(ProjectId.New(), Guard.Against.Default(ownerId), name);

    public bool IsOwnedBy(UserId? userId) => userId is not null && OwnerId == userId.Value;

    public void Rename(ProjectName name) => Name = name;
}
```

The owner is referenced by its id only, never by a navigation property: each aggregate is loaded and saved on its own. The configuration (step 3) adds the foreign key.

**When a rule can refuse an action** (a project that can have at most 20 tags, say), the method throws a sealed exception from the aggregate's `Exceptions/` folder, deriving from `DomainException`, with its message in a `public const string DefaultMessage`. `DomainExceptionMiddleware` answers it with 409, and handlers don't catch it ([ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}); `ShoppingListAggregate/Exceptions/TooManyItemsException.cs`). Renaming can't be refused, so `Project` has none.

**A specification** for loading one project (mirrors `ShoppingListByIdSpecification`):

```csharp
// Specifications/ProjectByIdSpecification.cs
namespace Cartly.Core.Aggregates.ProjectAggregate.Specifications;

/// <summary>A project, tracked: reads and writes load it the same way.</summary>
public class ProjectByIdSpecification : SingleResultSpecification<Project>
{
    public ProjectByIdSpecification(ProjectId id) => Query.Where(project => project.Id == id);
}
```

A specification that only reads ends with `.AsNoTracking()`; the one a write loads with includes every child the write may change (`.Include(list => list.Items)`).

If something elsewhere should react when a project is created, raise a domain event with `RegisterDomainEvent`, as `ListInvitation.Create` does with `ListInvitationCreatedEvent`, and handle it in Core (`Core/Aggregates/<Aggregate>/Handlers/`). See the [cookbook]({{< relref "guides/cookbook#react-to-a-domain-event" >}}).

## 3. Infrastructure: the database

**Map the entity** in `Infrastructure/Data/Configurations/ProjectConfiguration.cs` (mirrors `ShoppingListConfiguration.cs`):

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cartly.Infrastructure.Data.Configurations;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");

        // The application makes the ids (UUIDv7), so EF must not treat a set id as an existing row.
        builder.Property(project => project.Id).ValueGeneratedNever().HasVogenConversion();

        // Deleting a user deletes the projects they own.
        builder.Property(project => project.OwnerId).HasVogenConversion().IsRequired();
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(project => project.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .Property(project => project.Name)
            .HasVogenConversion()
            .HasMaxLength(ProjectName.MaxLength)
            .IsRequired();

        // EF checks the version in every UPDATE and DELETE of this row (ADR 024).
        builder.Property(project => project.Version).IsConcurrencyToken();

        // The list endpoint filters by owner on every call.
        builder.HasIndex(project => project.OwnerId);
    }
}
```

The timestamps need no configuration: `TimestampInterceptor` sets them on every save of an `IHasTimestamps` entity, and `OptimisticLockInterceptor` raises `Version` on every save that changes the aggregate. Choose what happens on delete for every reference to another aggregate, and say why in a comment: cascade from the owner, as here, or a plain id that may dangle, as `ShoppingListItem.AddedBy` does.

**Register the Vogen converters** once, centrally, in `Infrastructure/Data/Converters/VogenEfCoreConverters.cs`. `HasVogenConversion()` doesn't compile without them:

```csharp
[EfCoreConverter<ProjectId>]
[EfCoreConverter<ProjectName>]
```

**Add the set** to `Infrastructure/Data/ApplicationDatabaseContext.cs`. `ApplyConfigurationsFromAssembly` picks up `ProjectConfiguration` by itself:

```csharp
public DbSet<Project> Projects => Set<Project>();
```

**Create the migration** from `backend/` (after `dotnet tool restore` once, for `dotnet-ef`), then format it:

```bash
dotnet ef migrations add AddProjects \
  --project src/Cartly.Infrastructure \
  --startup-project src/Cartly.Web \
  -o Data/Migrations
dotnet csharpier format .
```

Read the generated `Data/Migrations/*_AddProjects.cs`: a `projects` table with snake_case columns (`owner_id`, `created_at_utc`, `version`), the primary key, the foreign key and the index. The `migrations` worker applies it the next time the AppHost starts. `MigrationDrift` (integration tests) fails if you change the model and forget this step.

**The list query service**, `Infrastructure/Data/Queries/ListProjectsQueryService.cs`. Its interface comes in step 4. It reads straight into DTOs, without loading aggregates, searches in SQL and sorts in LINQ ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}); mirrors `ListShoppingListsQueryService.cs`):

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases;
using Cartly.UseCases.Projects;
using Cartly.UseCases.Projects.ListProjects;
using Cartly.UseCases.Sorting;

namespace Cartly.Infrastructure.Data.Queries;

public class ListProjectsQueryService(ApplicationDatabaseContext db) : IListProjectsQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<ProjectDto>> ListAsync(
        UserId ownerId,
        int page,
        int perPage,
        SortOrder<ProjectSortField> sort,
        string search,
        CancellationToken cancellationToken
    )
    {
        // EF Core materializes Project from this SQL, so it returns every mapped column
        // (snake_case). An empty search matches every project; unaccent and ILIKE ignore
        // accents and case.
        var owned = _db
            .Projects.FromSqlRaw(
                """
                SELECT id, owner_id, name, created_at_utc, updated_at_utc, version
                FROM projects
                WHERE owner_id = {0}
                  AND ({1} = '' OR unaccent(name) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\')
                """,
                ownerId.Value,
                SearchPatterns.Literal(search)
            )
            .AsNoTracking()
            .ApplyOrdering(sort);

        var totalCount = await owned.CountAsync(cancellationToken);
        var items = await owned
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(project => new ProjectDto(
                project.Id,
                project.Name,
                project.CreatedAtUtc,
                project.UpdatedAtUtc,
                project.Version
            ))
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)perPage);
        return new PagedResult<ProjectDto>(items, page, perPage, totalCount, totalPages);
    }
}
```

**The sort order**, `Infrastructure/Data/Queries/ProjectQueryExtensions.cs`: one `ApplyOrdering` per entity, so another query over projects can sort the same way (mirrors `ShoppingListQueryExtensions.cs`):

```csharp
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.UseCases.Projects.ListProjects;
using Cartly.UseCases.Sorting;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>Query steps over projects that any query service can reuse.</summary>
internal static class ProjectQueryExtensions
{
    /// <summary>
    /// The projects in <paramref name="sort"/>'s order, ending with the id so pages neither
    /// repeat nor skip rows.
    /// </summary>
    public static IOrderedQueryable<Project> ApplyOrdering(
        this IQueryable<Project> projects,
        SortOrder<ProjectSortField> sort
    )
    {
        var ordered = sort.Field switch
        {
            ProjectSortField.Name => sort.Descending
                ? projects.OrderByDescending(p => p.Name)
                : projects.OrderBy(p => p.Name),
            ProjectSortField.Updated => sort.Descending
                ? projects.OrderByDescending(p => p.UpdatedAtUtc)
                : projects.OrderBy(p => p.UpdatedAtUtc),
            // Only a bug reaches this: the endpoint accepts only the enum's names.
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort.Field, "Unknown sort field."),
        };
        return ordered.ThenBy(p => p.Id);
    }
}
```

**List query services always use `FromSqlRaw`,** so the SQL that selects and filters is right there in code review. The rules:
- **Select every mapped column** of the entity, by its snake_case name (`owner_id`, not `OwnerId`). EF materializes the entity from this SQL, so a missing column fails at runtime. When you add a property to the entity, add its column here too.
- **Pass input only as `{0}`, `{1}`... placeholders** after the SQL string. EF sends each one as a database parameter. Never concatenate or interpolate a value into the string: `FromSqlRaw($"... = '{owner}'")` is SQL injection. The search text goes through `SearchPatterns.Literal`, which escapes `\`, `%` and `_` so they match themselves.
- **Leave ordering, paging, the projection and the count to LINQ** on top of `FromSqlRaw`. EF wraps the SQL in a subquery and adds `ORDER BY`, `LIMIT`/`OFFSET` and `COUNT` itself, so the total always matches the filter. Never build an `ORDER BY` from a request value.

**Register it** in `Infrastructure/InfrastructureServiceExtensions.cs`, next to the others:

```csharp
.AddScoped<IListShoppingListsQueryService, ListShoppingListsQueryService>()
.AddScoped<IListProjectsQueryService, ListProjectsQueryService>();
```

`IRepository<Project>` needs no registration: the open generic covers every aggregate.

## 4. UseCases: commands, queries and handlers

Everything here lives in `backend/src/Cartly.UseCases/Projects/`: one folder per use case, named after its verb only (`Create/`, `Get/`, `List/`, `Update/`, `Delete/`), commands and queries alike; the types inside keep the full name (`CreateProjectCommand`). It mirrors `UseCases/ShoppingLists/`, and the endpoints' folders in Web use the same names.

**Repository or query service?**
- **Changing something** (load it, call a domain method, save it): use `IRepository<T>` with a specification.
- **Reading a list, a projection or a join**: use a query service that returns DTOs. For lists it reads with `FromSqlRaw` (step 3).
- **Reading one item to authorize and return it**: the repository with the same specification is fine, as in `GetProjectHandler` below.

More detail in [When To Abstract]({{< relref "architecture/design-decisions#when-to-abstract" >}}).

**The DTO** that handlers return. Plain data, never the entity:

```csharp
// ProjectDto.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects;

public record ProjectDto(
    ProjectId Id,
    ProjectName Name,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int Version
)
{
    public static ProjectDto From(Project project) =>
        new(
            project.Id,
            project.Name,
            project.CreatedAtUtc,
            project.UpdatedAtUtc,
            project.Version
        );
}
```

**The errors** the handlers return, written once, with their message for the user (mirrors `ShoppingListErrors.cs`):

```csharp
// ProjectErrors.cs
namespace Cartly.UseCases.Projects;

public static class ProjectErrors
{
    public static readonly Error NotFound = Result.NotFound(
        "This project doesn't exist or isn't yours."
    );
}
```

### Create: a command

```csharp
// Create/CreateProjectCommand.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.CreateProject;

public record CreateProjectCommand(ProjectName Name) : ICommand<Result<ProjectDto>>;
```

```csharp
// Create/CreateProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.UseCases.Authentication;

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
        if (currentUser.Id is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }

        var project = Project.Create(currentUser.Id.Value, command.Name);
        await repository.AddAsync(project, cancellationToken);
        return ProjectDto.From(project);
    }
}
```

`AddAsync` saves immediately, in one transaction, and the interceptors fill in the timestamps. A handler that must save several aggregates together needs an explicit transaction ([Transactions And Side Effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}})).

### Get: a query with a resource rule

```csharp
// Get/GetProjectQuery.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.GetProject;

public record GetProjectQuery(ProjectId Id) : IQuery<Result<ProjectDto>>;
```

```csharp
// Get/GetProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.Core.Aggregates.ProjectAggregate.Specifications;
using Cartly.UseCases.Authorization;

namespace Cartly.UseCases.Projects.GetProject;

/// <summary>
/// The owner may read their project, and anyone with <see cref="Permission.ProjectsRead"/> may
/// read every project. Anyone else gets the same 404 as for a missing one.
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
            new ProjectByIdSpecification(query.Id),
            cancellationToken
        );
        if (
            project is null
            || (
                !project.IsOwnedBy(currentUser.Id)
                && !currentUser.HasPermission(Permission.ProjectsRead)
            )
        )
        {
            return ProjectErrors.NotFound;
        }

        return ProjectDto.From(project);
    }
}
```

Never mark a query like this `ICacheable`: on a cache hit the handler doesn't run, so neither does its authorization ([Cache a read]({{< relref "guides/cookbook#cache-a-read" >}})).

### List: a sorted, searched page through a query service

```csharp
// List/ProjectSortField.cs
namespace Cartly.UseCases.Projects.ListProjects;

/// <summary>What the projects page may be sorted by.</summary>
public enum ProjectSortField
{
    Name,
    Updated,
}
```

```csharp
// List/IListProjectsQueryService.cs
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.Projects.ListProjects;

/// <summary>
/// Reads a page of projects straight into DTOs, without loading aggregates.
/// Implemented by <c>ListProjectsQueryService</c> (Infrastructure).
/// </summary>
public interface IListProjectsQueryService
{
    Task<PagedResult<ProjectDto>> ListAsync(
        UserId ownerId,
        int page,
        int perPage,
        SortOrder<ProjectSortField> sort,
        string search,
        CancellationToken cancellationToken
    );
}
```

```csharp
// List/ListProjectsQuery.cs
using Cartly.UseCases.Constants;
using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.Projects.ListProjects;

/// <summary>The caller's own projects, a page at a time, most recently changed first by default.</summary>
public record ListProjectsQuery(
    int? Page = 1,
    int? PerPage = PaginationConstants.DefaultPageSize,
    SortOrder<ProjectSortField>? Sort = null,
    string? Search = null
) : IQuery<Result<PagedResult<ProjectDto>>>
{
    public int EffectivePage => Page ?? 1;

    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;

    public SortOrder<ProjectSortField> EffectiveSort =>
        Sort ?? new(ProjectSortField.Updated, Descending: true);

    public string EffectiveSearch => Search?.Trim() ?? string.Empty;
}
```

```csharp
// List/ListProjectsHandler.cs
using Cartly.UseCases.Authentication;

namespace Cartly.UseCases.Projects.ListProjects;

public class ListProjectsHandler(IListProjectsQueryService query, ICurrentUser currentUser)
    : IQueryHandler<ListProjectsQuery, Result<PagedResult<ProjectDto>>>
{
    public async ValueTask<Result<PagedResult<ProjectDto>>> Handle(
        ListProjectsQuery request,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }

        return await query.ListAsync(
            currentUser.Id.Value,
            request.EffectivePage,
            request.EffectivePerPage,
            request.EffectiveSort,
            request.EffectiveSearch,
            cancellationToken
        );
    }
}
```

The query-service interface lives in UseCases, not Core, because it returns a use case DTO. Ports to things outside the process live in `Core/Interfaces` (such as `IEmailSender`), or in `UseCases/Interfaces` when they speak in use-case terms (such as `IIdentityService`).

### Update and Delete: commands that change an aggregate

```csharp
// Update/UpdateProjectCommand.cs
using Cartly.Core.Aggregates.ProjectAggregate;

namespace Cartly.UseCases.Projects.UpdateProject;

/// <param name="ExpectedVersion">From <c>If-Match</c>: when sent and stale, nothing changes (412).</param>
/// <param name="Name">The new name, or null to keep it.</param>
public record UpdateProjectCommand(ProjectId Id, int? ExpectedVersion, ProjectName? Name)
    : ICommand<Result<ProjectDto>>;
```

```csharp
// Update/UpdateProjectHandler.cs
using Cartly.Core.Aggregates.ProjectAggregate;
using Cartly.Core.Aggregates.ProjectAggregate.Specifications;
using Cartly.UseCases.Concurrency;

namespace Cartly.UseCases.Projects.UpdateProject;

/// <summary>Only the owner may change a project.</summary>
public class UpdateProjectHandler(IRepository<Project> projects, ICurrentUser currentUser)
    : ICommandHandler<UpdateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(
        UpdateProjectCommand command,
        CancellationToken cancellationToken
    )
    {
        var project = await projects.FirstOrDefaultAsync(
            new ProjectByIdSpecification(command.Id),
            cancellationToken
        );
        // Someone else's project is the same 404 as a missing one.
        if (project is null || !project.IsOwnedBy(currentUser.Id))
        {
            return ProjectErrors.NotFound;
        }
        if (!ConcurrencyErrors.Matches(command.ExpectedVersion, project))
        {
            return ConcurrencyErrors.StaleVersion<ProjectDto>();
        }

        if (command.Name is not null)
        {
            project.Rename(command.Name.Value);
        }

        await projects.SaveChangesAsync(cancellationToken);
        return ProjectDto.From(project);
    }
}
```

- **Save a tracked aggregate with `SaveChangesAsync`,** never `UpdateAsync`, whose `Update()` would mark new children with set ids as existing rows.
- **A write saves once.** If another write changed the project in between, the save throws EF Core's `DbUpdateConcurrencyException`, and `ConcurrencyConflictMiddleware` answers 409. Nothing retries; the client reloads and decides with fresh data ([ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})).
- **`If-Match` is optional:** without it the change applies to whatever is current; with a stale one, nothing changes and the answer is 412.

`DeleteProjectCommand(ProjectId Id, int? ExpectedVersion) : ICommand<Result>` and its handler follow the same shape (mirrors `DeleteShoppingListHandler`): load, `NotFound` for someone else's, `ConcurrencyErrors.StaleVersion` for a stale `If-Match`, then `DeleteAsync` and `Result.Success`.

Handlers never touch HTTP, EF Core or the `DbContext`. They return an `Error` for every failure the caller can cause, and let a `DomainException` from the aggregate or an unexpected exception propagate ([results and exceptions]({{< relref "stack/domain-toolkit" >}})).

## 5. A new permission

`projects:read` lets an admin read anyone's project. A permission is granted by a role, so it's added in three places:

1. **`UseCases/Authorization/Permission.cs`**: a new instance of the `Permission` smart enum; `Permission.List` picks it up.
   ```csharp
   /// <summary>Read anyone's project (everyone may read their own).</summary>
   public static readonly Permission ProjectsRead = new(nameof(ProjectsRead), "projects:read");
   ```
2. **`UseCases/Authorization/Role.cs`**: nothing to do for `Admin`, which gets `[.. Permission.List]`. A role that should have only some permissions lists them in its instance. Signed-in users get the new permission at their session's next security stamp check, within 30 minutes.
3. **`frontend/src/app/core/enums/permissions.ts`**: `ProjectsRead: 'projects:read'`, so the UI can show or hide things.

## 6. Web: the endpoints

One folder per operation, `backend/src/Cartly.Web/Endpoints/Projects/<Endpoint>/`, in the namespace `Cartly.Web.Endpoints.Projects.<Endpoint>` ([ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}})). The folder holds the endpoint, its own request and validator, and any response or mapper only it uses, one type per file. Never share a request or validator between endpoints. Types several endpoints return, like `ProjectRecord`, stay in `Endpoints/Projects/`. It mirrors `Web/Endpoints/ShoppingLists/`.

**The response shape**, shared by the endpoints, with the helper that also writes the `ETag` (mirrors `ShoppingListRecord.cs`):

```csharp
// ProjectRecord.cs
using System.Globalization;
using Cartly.UseCases.Projects;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Projects;

/// <summary>A project as the API returns it: plain values, never the aggregate.</summary>
public record ProjectRecord(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int Version
)
{
    public static ProjectRecord From(ProjectDto dto) =>
        new(dto.Id.Value, dto.Name.Value, dto.CreatedAtUtc, dto.UpdatedAtUtc, dto.Version);

    /// <summary>The use case's project as the response, with its version as the ETag.</summary>
    public static Results<Ok<ProjectRecord>, ProblemHttpResult> ToResponse(
        Result<ProjectDto> result,
        HttpResponse response
    )
    {
        if (result.IsSuccess)
        {
            response.Headers.ETag =
                $"\"{result.GetValue().Version.ToString(CultureInfo.InvariantCulture)}\"";
        }
        return result.ToOkResult(From);
    }
}
```

**A complete endpoint**, in `Projects/Create/`. The request, `CreateProjectRequest.cs`:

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
        if (result.IsSuccess)
        {
            HttpContext.Response.Headers.ETag = $"\"{result.GetValue().Version}\"";
        }
        return result.ToCreatedResult(
            project => $"/projects/{project.Id.Value}",
            ProjectRecord.From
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
            .WithMessage("Give the project a name.")
            .MaximumLength(ProjectName.MaxLength)
            .WithMessage($"Use at most {ProjectName.MaxLength} characters.");
    }
}
```

**Each part of the endpoint:**
- **No `Permissions(...)`:** any signed-in user may create. FastEndpoints already rejects anonymous callers. An endpoint for admins only adds `Permissions(Permission.X)`; a public one calls `AllowAnonymous()`, gets a rate-limit policy, and is added to `EndpointAuthorization`.
- **The validator** checks the request's shape, so bad input gets a 400 (FastEndpoints' `ErrorResponse`) with an `errors` object keyed by field name. `ProjectName.From` would throw on the same input, but that would be a 500. Validators turn expected bad input into a proper answer; the domain still checks its own rules.
- **`ResultExtensions`** is the only place a `Result` becomes HTTP: `ToOkResult` (200), `ToCreatedResult` (201 with `Location`), `ToNoContentResult` (204), `ToAcceptedResult` (202). An error's type decides the status: `Invalid` 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `PreconditionFailed` (a stale version) 412, `Unavailable` 503 and `Unexpected` 500, all as problem details with the description as `detail` and the code as `code`. An endpoint that answers one code its own way switches on the result and ends with `Error error => error.ToProblem()` ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})).
- **`Summary`, `Tags` and `Description`** feed the OpenAPI document, which in turn generates the frontend's types. XML comments on the request's properties become their descriptions.
- **`Location`** is the API's path (`/projects/0190…`). A browser client reaches it as `/api/projects/0190…`.

**The other endpoints** follow the same shape, each in its own folder with its own request and validator. These are the parts that differ:

```csharp
// Get/GetProjectRequest.cs and GetProjectEndpoint.cs: the id comes from the route
public sealed class GetProjectRequest
{
    public Guid Id { get; set; }
}
// Configure(): Get("/projects/{id}");
// ExecuteAsync():
var result = await mediator.Send(new GetProjectQuery(ProjectId.From(request.Id)), cancellationToken);
return ProjectRecord.ToResponse(result, HttpContext.Response);
```

```csharp
// Update/UpdateProjectRequest.cs: the route, an optional header and the body together
public sealed class UpdateProjectRequest
{
    public Guid Id { get; set; }

    /// <summary>The ETag you loaded the project with. When sent and stale, nothing changes (412).</summary>
    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }

    /// <summary>The new name; leave it out to keep the current one.</summary>
    public string? Name { get; set; }
}
// Configure(): Patch("/projects/{id}"); with s.Responses[404], [409] and [412]
// ExecuteAsync():
var result = await mediator.Send(
    new UpdateProjectCommand(
        ProjectId.From(request.Id),
        EntityTags.ExpectedVersion(request.IfMatch),
        request.Name is null ? null : ProjectName.From(request.Name)
    ),
    cancellationToken
);
return ProjectRecord.ToResponse(result, HttpContext.Response);
```

Changing fields is `PATCH`, whose body names only what changes; a field the client may clear takes a `clear…` flag or, inside the use case, an `Optional<T>` (`ShoppingListItemChanges`). Its validator accepts a missing `Name` but not a blank one (`.Must(text => text is null || !string.IsNullOrWhiteSpace(text))`, as `UpdateShoppingListValidator` does).

```csharp
// Delete/DeleteProjectEndpoint.cs: no response body
public class DeleteProjectEndpoint(IMediator mediator)
    : Endpoint<DeleteProjectRequest, Results<NoContent, ProblemHttpResult>>
// Configure(): Delete("/projects/{id}");
// ExecuteAsync(): return result.ToNoContentResult();
```

**The list endpoint**, in `Projects/List/`, binds the paging, sort and search parameters, adds the `Link` header and maps a page of DTOs to a page of records. Its types go in four files, `ListProjectsRequest.cs`, `ProjectListResponse.cs`, `ListProjectsEndpoint.cs` and `ListProjectsValidator.cs`, in the namespace `Cartly.Web.Endpoints.Projects.ListProjects` (mirrors `ListShoppingLists/`):

```csharp
public sealed class ListProjectsRequest
{
    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;

    /// <summary>The order: a field name, or the name with a leading minus for descending.</summary>
    [BindFrom(PaginationConstants.SortParameter)]
    public string? Sort { get; init; }

    /// <summary>Text to search for, ignoring case and accents.</summary>
    [BindFrom(PaginationConstants.SearchParameter)]
    public string? Q { get; init; }
}
```

```csharp
public sealed class ListProjectsValidator : Validator<ListProjectsRequest>
{
    public ListProjectsValidator()
    {
        RuleFor(x => x.Page)
            .InclusiveBetween(1, PaginationConstants.MaxPage)
            .WithMessage($"page must be between 1 and {PaginationConstants.MaxPage}");
        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");
        RuleFor(x => x.Sort)
            .Must(SortParameter.IsValid<ProjectSortField>)
            .WithMessage($"sort must be one of {SortParameter.Describe<ProjectSortField>()}");
        RuleFor(x => x.Q)
            .MaximumLength(PaginationConstants.MaxSearchLength)
            .WithMessage($"q must be at most {PaginationConstants.MaxSearchLength} characters");
    }
}
```

```csharp
public class ListProjectsEndpoint(IMediator mediator)
    : Endpoint<ListProjectsRequest, ProjectListResponse>
{
    public override void Configure()
    {
        Get("/projects");
        // Summary(...) with s.Params for page, per_page, sort and q; Tags("Projects"); Description(...)
    }

    public override async Task HandleAsync(
        ListProjectsRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ListProjectsQuery(request.Page, request.PerPage, Sort(request.Sort), request.Q),
            cancellationToken
        );
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(result.Error.ToProblem());
            return;
        }

        var page = result.GetValue();
        HttpContext.AddPaginationLinks(page.Page, page.PerPage, page.TotalPages);
        await Send.OkAsync(
            new ProjectListResponse(
                [.. page.Items.Select(ProjectRecord.From)],
                page.Page,
                page.PerPage,
                page.TotalCount,
                page.TotalPages
            ),
            cancellationToken
        );
    }

    // The validator has checked the parameter, so it always parses here.
    private static SortOrder<ProjectSortField>? Sort(string? value) =>
        SortParameter.TryParse<ProjectSortField>(value, out var order) ? order : null;
}
```

`ProjectListResponse` derives from `UseCases.PagedResult<ProjectRecord>`, as `ShoppingListListResponse` does.

## 7. Update the API contract

The frontend's types are generated from the API. After any endpoint, request or response change, run these from the repository root:

```bash
scripts/export-openapi.sh
```

```bash
cd frontend && npm run api:generate
```

`backend/openapi/v1.json` gains the `/projects` paths, and `frontend/src/app/core/types/api-types.ts` gains `ProjectRecord`, `CreateProjectRequest`, `UpdateProjectRequest` and `PagedResultOfProjectRecord`. Commit both files. CI fails when either is stale ([OpenAPI]({{< relref "stack/openapi" >}})).

## 8. Frontend: the Angular feature

Everything here lives in `frontend/src/app/features/projects/`, laid out like every feature ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}}); `npm run lint` checks it):

```
features/projects/
  projects.routes.ts
  pages/projects-page/                  projects-page.ts, .html, .spec.ts
  components/project-form-dialog/       project-form-dialog.ts, .html
  services/projects-service.ts          and its spec
  types/projects-model.ts
```

It mirrors `features/shopping-lists/`. Each component has its own folder, named for the entity and what it does, as `ng generate component features/projects/components/project-form-dialog` creates; add `testing/` or more components only when a file needs them. [The frontend]({{< relref "guides/frontend" >}}) has the full table and dialog examples; this step shows what's specific to a new feature.

**Types**, `types/projects-model.ts`. Aliases of the generated schemas, so a renamed field fails the build:

```ts
import type { ApiSchema } from '../../../core/types/api-schema';

// Shapes of the Web API's /projects endpoints, generated from its OpenAPI document.
export type Project = ApiSchema<'ProjectRecord'>;
export type ProjectPage = ApiSchema<'PagedResultOfProjectRecord'>;
export type CreateProjectRequest = ApiSchema<'CreateProjectRequest'>;
// The version goes in the If-Match header, not the body.
export type UpdateProjectRequest = Partial<Omit<ApiSchema<'UpdateProjectRequest'>, 'ifMatch'>>;
```

**HTTP calls**, `services/projects-service.ts`. Components never inject `HttpClient`, and ESLint enforces it. Changes send the version they were made against, so a stale one fails with 412 (mirrors `shopping-lists-service.ts`):

```ts
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import type { Observable } from 'rxjs';
import { API_BASE } from '../../../core/constants/api-paths';
import { type TableQuery, toQueryParams } from '../../../shared/components/data-table/table-query';
import type {
  CreateProjectRequest,
  Project,
  ProjectPage,
  UpdateProjectRequest,
} from '../types/projects-model';

const BASE = `${API_BASE}/projects`;

function ifMatch(version: number | undefined): { headers?: HttpHeaders } {
  return version === undefined ? {} : { headers: new HttpHeaders({ 'If-Match': `"${version}"` }) };
}

/** The projects API. Writes return the project, which callers use as the new state. */
@Injectable({ providedIn: 'root' })
export class ProjectsService {
  private readonly http = inject(HttpClient);

  /** One page, sorted and searched by the API. */
  list(query: TableQuery): Observable<ProjectPage> {
    return this.http.get<ProjectPage>(BASE, { params: toQueryParams(query) });
  }

  create(request: CreateProjectRequest): Observable<Project> {
    return this.http.post<Project>(BASE, request);
  }

  update(id: string, request: UpdateProjectRequest, version?: number): Observable<Project> {
    return this.http.patch<Project>(`${BASE}/${id}`, request, ifMatch(version));
  }

  delete(id: string, version?: number): Observable<void> {
    return this.http.delete<void>(`${BASE}/${id}`, ifMatch(version));
  }
}
```

The browser sends the session cookie for you, and HttpClient adds the antiforgery token to requests other than GET.

**The page**, `pages/projects-page/`, is a table, as every collection is ([A table]({{< relref "guides/frontend#a-table" >}}); mirrors `shopping-lists-page`):
- `page`, `size`, `sort` and `q` inputs, bound from the URL by `withComponentInputBinding`, and `injectTableQuery(...)` with the column-to-sort-field map (`{ name: 'name', updatedAtUtc: 'updated' }`) and the default order;
- an `rxResource` that loads `service.list(tableQuery.query())`, so the table reloads whenever the URL changes;
- the columns: the name as a link (or a button that opens the edit dialog), the updated date, and an `actions` column whose "…" menu has Edit and Delete;
- `<app-data-table>` with a search box (`filterPlaceholder`) and pagination (`paginated`), which also shows the loading, error, empty and no-results states;
- a "New project" button that calls the dialog's `openToCreate()`.

**The dialog**, `components/project-form-dialog/`, creates and edits, and saves itself ([A dialog]({{< relref "guides/frontend#a-dialog" >}}); mirrors `shopping-list-form-dialog`): a Signal Form (ADR 026) with `required` and `maxLength` validators carrying their messages, `<app-field-errors>` under the input, and a `submit(form, action)` whose action returns `fieldErrorsFrom(error, { name: form.name })`, so a 400's field errors land under their field. Any other failure shows `problemMessage(error, 'Could not save the project. Try again.')`. On success it closes, emits the saved project, and the page shows a toast and reloads.

**Delete** asks first in an alert dialog, sends the row's `version`, and on 409 or 412 reloads the page and says the project changed. Use no inline scripts or event-handler attributes: the content security policy blocks them.

**The routes**, in the feature's `projects.routes.ts`:

```ts
import type { Routes } from '@angular/router';

/** The signed-in user's projects (under the app layout, at /projects). */
export const PROJECTS_ROUTES: Routes = [
  {
    path: '',
    title: 'Projects',
    loadComponent: () =>
      import('./pages/projects-page/projects-page').then((m) => m.ProjectsPage),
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

**Unit tests** cover domain rules and handler decisions, without a database: `backend/tests/Cartly.UnitTests/`, one class per member, named `<Type><Member>`, with Shouldly assertions (mirrors `Core/ShoppingListAggregate/` and `UseCases/Users/`):

```csharp
// Core/ProjectAggregate/ProjectIsOwnedBy.cs (excerpt)
private static readonly UserId Owner = UserId.From(1);

[Fact]
public void IsTrueForTheOwnerOnly()
{
    var project = Project.Create(Owner, ProjectName.From("Website"));

    project.IsOwnedBy(Owner).ShouldBeTrue();
    project.IsOwnedBy(UserId.From(2)).ShouldBeFalse();
    project.IsOwnedBy(null).ShouldBeFalse();
}
```

```csharp
// UseCases/Projects/UpdateProjectHandlerHandle.cs (excerpt)
private readonly IRepository<Project> _repository = Substitute.For<IRepository<Project>>();
private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
private readonly Project _project = Project.Create(UserId.From(1), ProjectName.From("Website"));

[Fact]
public async Task ReturnsNotFoundForSomeoneElsesProjectAndChangesNothing()
{
    _currentUser.Id.Returns(UserId.From(2));

    var result = await Handle(new UpdateProjectCommand(_project.Id, null, ProjectName.From("New")));

    result.ShouldFailWith(ProjectErrors.NotFound);
    _project.Name.Value.ShouldBe("Website");
    await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
}
```

Cover each result a handler can return (`ShouldSucceed()` and `ShouldFailWith(...)` come from `backend/tests/Shared/ResultAssertions.cs`): success, `NotFound` (missing and someone else's), a stale version, and the permission that widens reading. In a test namespace such as `Cartly.UnitTests.UseCases.Projects`, add `using Cartly.UseCases.Projects;` rather than writing `UseCases.Projects.ProjectDto`, which resolves against the test namespace.

**Integration tests** (`backend/tests/Cartly.IntegrationTests/Data/`) cover persistence behavior of your own: here the query service's search and each order, against a real Postgres (mirrors `ListShoppingListsQueryServiceList`). `MigrationDrift` already covers the new migration, and `OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken` the new version.

**Functional tests** send real HTTP requests through the whole API to a real Postgres, one class per route and verb in a folder per feature, here `backend/tests/Cartly.FunctionalTests/Projects/` (mirrors `ShoppingLists/`): `ProjectsPost`, `ProjectsGet`, `ProjectGetById`, `ProjectPatch` and `ProjectDelete`. A shared helper, like `ShoppingListApi`, creates a project and sends a request with `If-Match`:

```csharp
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ProjectPatch(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsPreconditionFailedGivenAStaleETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var project = await ProjectApi.CreateAsync(session, "Website");
        await ProjectApi.RenameAsync(session, project.Id, "Website v2");

        var response = await session.Client.SendAsync(
            ProjectApi.WithIfMatch(
                HttpMethod.Patch,
                $"/projects/{project.Id}",
                $"\"{project.Version}\"",
                new { name = "Stale" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesProject()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var project = await ProjectApi.CreateAsync(owner, "Mine");
        var (_, stranger) = await factory.CreateSignedInSessionAsync();

        var response = await stranger.Client.PatchAsJsonAsync(
            $"/projects/{project.Id}",
            new { name = "Theirs" },
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
```

**How the functional tests work:**
- `factory.CreateSignedInSessionAsync(role)` saves a confirmed user with that role and signs them in through the real `POST /auth/login`. Its `TestSession.Client` sends their session cookie and, on unsafe requests, the antiforgery token, as Angular does. Permissions come from the role (`Admin` has every permission, including the new `projects:read`). A fresh user per test keeps tests independent, because they share one database per class.
- `Ardalis.HttpClientTestExtensions` (`GetAndDeserializeAsync`, `GetAndEnsureNotFoundAsync`, ...) asserts status codes in one line; Shouldly asserts the rest.
- Cover, for every endpoint:
  - success, including the `Location` and `ETag` headers for a create
  - invalid input (400, with the field in `errors`)
  - no session (401: `factory.CreateClient()` has no cookie)
  - someone else's project (404), and an admin reading it (200)
  - a stale `If-Match` (412) for the update and the delete
  - for lists: paging, each sort order, the search, and that callers see only their own rows

**Frontend specs** live next to their files: `services/projects-service.spec.ts` checks URLs, methods, bodies and the `If-Match` header with `HttpTestingController`; `pages/projects-page/projects-page.spec.ts` checks the rendered rows, the query from the URL (`fixture.componentRef.setInput('sort', '-updated')`), creating a project through the dialog, and showing a 400's field message. The list loads through `rxResource`, so run `TestBed.tick()` before expecting its request and `await fixture.whenStable()` after flushing it. Dialogs and toasts render in overlays: find them in `document` with the helpers in `shared/testing`. Mirror `shopping-lists-service.spec.ts` and `shopping-lists-page.spec.ts`.

Some tests need no changes:
- The **architecture tests** check that the new endpoints live in a feature namespace under `Cartly.Web`, that the handlers live in UseCases, that the names end in `Command` or `Query`, and that the query service keeps its `DbContext` in a `private readonly` field.
- **`EndpointAuthorization`** still passes, because none of the new routes is anonymous.

## 10. Finish

Run the [done-means checklist](https://github.com/andregabrielmelo/cartly/blob/main/AGENTS.md#13-done-means), or everything CI runs at once from the repository root:

```bash
dotnet scripts/BuildTestFormat.cs
```

Then run the app (`dotnet run --project src/Cartly.AppHost` from `backend/`), open the `angular` resource from the Aspire dashboard, sign in, and use the new page. Commit as `feat: add projects`, in small Conventional Commits, on a `feature/` branch from `develop`.
