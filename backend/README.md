# Backend

.NET 11 solution following Clean Architecture (`Core` / `UseCases` / `Infrastructure` / `Web`), orchestrated locally via Aspire.

```bash
dotnet run --project src/Cartly.AppHost   # starts Postgres, the API, and the frontend together
dotnet build Cartly.slnx
dotnet test Cartly.slnx --max-parallel-test-modules 1  # every test project, one at a time (Docker for most)
dotnet csharpier check .                       # formatting, enforced in CI
```

New migration:

```bash
dotnet ef migrations add YourMigrationName \
  --project src/Cartly.Infrastructure \
  --startup-project src/Cartly.Web \
  -o Data/Migrations
```

See the [docs site](https://andregabrielmelo.github.io/cartly/) for the architecture, design decisions, and ADRs - start with [Getting Started](https://andregabrielmelo.github.io/cartly/getting-started/).
