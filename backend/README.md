# Backend

.NET 10 solution following Clean Architecture (`Core` / `UseCases` / `Infrastructure` / `Web`), orchestrated locally via Aspire.

```bash
dotnet run --project src/Cartly.AppHost   # starts Postgres, the API, and the frontend together
dotnet build Cartly.slnx
dotnet test Cartly.slnx                   # xUnit: Cartly.UnitTests + Cartly.FunctionalTests
dotnet csharpier check .                       # formatting, enforced in CI
```

New migration:

```bash
dotnet ef migrations add YourMigrationName \
  --project src/Cartly.Infrastructure \
  --startup-project src/Cartly.Web \
  -o Data/Migrations
```

See the [docs site](https://andregabrielmelo.github.io/dotnet-angular-aspire-template-simple/) for the architecture, design decisions, and ADRs - start with [Getting Started](https://andregabrielmelo.github.io/dotnet-angular-aspire-template-simple/getting-started/).
