# Usage

Quick reference for working on Cartly. For the full picture (architecture, design decisions, ADRs), see the [docs site](https://andregabrielmelo.github.io/cartly/), and [Getting Started](docs/content/getting-started.md) for the prerequisites.

## Running it

```bash
cd backend
dotnet run --project src/Cartly.AppHost
```

Open the `angular` resource's URL from the Aspire dashboard. [backend/README.md](backend/README.md) and [frontend/README.md](frontend/README.md) have each side's day-to-day commands.

## Adding a feature

Follow [Adding a feature, step by step](docs/content/guides/adding-a-feature.md): it builds a complete `Project` feature with the code for every step, from the domain model to the Angular page and the tests. In short, copying the shape of the `User` feature (the shopping lists follow it too):

1. **Core** - add an aggregate under `Aggregates/<YourAggregate>Aggregate/`, plus any value objects and specifications it needs.
2. **UseCases** - add commands/queries and their handlers under `<YourAggregate>s/<UseCase>/`.
3. **Infrastructure** - add an `IEntityTypeConfiguration<T>` under `Data/Configurations/`, a query service if you need read-optimized queries, then generate a migration (see below).
4. **Web** - add one FastEndpoints class per endpoint under `Endpoints/<Feature>/<Endpoint>/`, each with its own request and FluentValidation validator.
5. **Tests** - a unit test class per handler in `Cartly.UnitTests`, and functional tests for the new endpoints in `Cartly.FunctionalTests`.

For smaller tasks (a permission, a public endpoint, sending email, a new setting) see [Common tasks](docs/content/guides/cookbook.md), and for orientation, [How the project fits together](docs/content/guides/project-map.md).

## Common commands

| Task | Command |
|---|---|
| Run everything | `dotnet run --project backend/src/Cartly.AppHost` |
| Every CI check, locally | `dotnet scripts/BuildTestFormat.cs` (from the repository root; `--no-docker`, `--backend`, `--frontend`) |
| Backend tests | `dotnet test backend/Cartly.slnx --max-parallel-test-modules 1` (functional tests need Docker or Podman) |
| Backend format check | `dotnet csharpier check .` (from `backend/`) |
| New migration | see [backend/README.md](backend/README.md) |
| API contract after an endpoint change | `scripts/export-openapi.sh`, then `npm run api:generate` (from `frontend/`) |
| Frontend dev server | `npm start` (from `frontend/`) |
| Frontend tests | `npm run test` (from `frontend/`) |
| Frontend lint | `npm run lint` (from `frontend/`) |

There is no pre-commit hook: run `dotnet csharpier format .` (from `backend/`) and `npm run format` (from `frontend/`) before committing. CI enforces csharpier, prettier and eslint on every push.

## Where things live

- `backend/` - .NET solution (Clean Architecture: Core/UseCases/Infrastructure/Web + tests)
- `frontend/` - Angular app
- `docs/` - Hugo docs site (architecture, ADRs, guides) - deployed to GitHub Pages
- `deploy/` - files for the production host (the deploy script, `server/deploy.sh`) - see [Deploying](docs/content/guides/deploying.md)
- `.github/workflows/` - CI (build/test/lint per stack, PR conventions, secret scan, docs deploy) - see `.github/workflows/README.md`
- `scripts/` - repo tooling: `BuildTestFormat.cs` (every CI check), `export-openapi.sh` (the API contract) and `check-doc-snippets.py` (the docs' code snippets)

## Need something Cartly doesn't have?

Background jobs, a transactional outbox, auditing, output caching, file storage and API versioning are built, tested and documented in the full template Cartly's base comes from, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template). Copy what you need from there, together with its tests and ADR.

## Found a problem?

See [.github/CONTRIBUTING.md](.github/CONTRIBUTING.md) for reporting bugs, suggesting features and opening pull requests.
