# Cartly

[![Backend](https://github.com/andregabrielmelo/cartly/actions/workflows/backend.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/backend.yml)
[![Frontend](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend.yml)
[![Publish](https://github.com/andregabrielmelo/cartly/actions/workflows/publish.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/publish.yml)
[![CodeQL](https://github.com/andregabrielmelo/cartly/actions/workflows/codeql.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/codeql.yml)

Cartly manages your shopping list for the supermarket.

- **Lists and items:** add items as you think of them, with an optional quantity and unit (pieces, kg, liters…), price per unit and note, and the line total worked out as on a receipt; check them off as they go in the cart, and they drop to the bottom.
- **Totals:** the list's total and what's already in the cart.
- **Sharing:** invite people by email or link, and edit the same list together while you shop.

**Live at [cartly.andremelo.me](https://cartly.andremelo.me)**, with its API reference at [`/api/scalar/v1`](https://cartly.andremelo.me/api/scalar/v1).

See the [roadmap](docs/content/roadmap.md) for what's built and what's next, and the [backlog](docs/content/backlog.md) for later ideas.

## Stack

Cartly started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`:

- **.NET 10** backend using **Clean Architecture** (Core / UseCases / Infrastructure / Web)
- **FastEndpoints** + **Mediator** for the API (REPR pattern + CQRS)
- **EF Core** + **PostgreSQL** for persistence, with optimistic concurrency on lists (ADR 020)
- **Angular** frontend with Tailwind CSS
- **ASP.NET Core Identity** cookie sign-in, with accounts, roles and permissions
- **.NET Aspire** orchestrating all of the above for local development, and publishing it as a Docker Compose file
- A **YARP gateway** in front in production: TLS, `/api` to the API, everything else to the app

## Running it

1. Trust the ASP.NET Core development certificate once (every request is HTTPS, development included):
   ```bash
   dotnet dev-certs https --trust
   ```
2. Run everything via Aspire (needs Docker or Podman):
   ```bash
   cd backend
   dotnet run --project src/Cartly.AppHost
   ```
3. Open the `angular` resource's URL from the Aspire dashboard. Account emails (confirmation, password reset, list invitations) land in Mailpit.

See [Getting Started](docs/content/getting-started.md) for prerequisites and details, and [`CLAUDE.md`](CLAUDE.md) and [`AGENTS.md`](AGENTS.md) for the commands and conventions.

## CI/CD (GitHub Actions)

Every PR into `develop` or `main` is checked by these workflows in [`.github/workflows/`](.github/workflows/):

| Workflow | When | What |
|---|---|---|
| [Backend](.github/workflows/backend.yml) | pushes and PRs that touch the backend | Restore against the lock files, csharpier, Release build, the OpenAPI contract check, and every test: unit, architecture, integration and functional against real Postgres and Redis (Testcontainers), and the Aspire smoke and Playwright browser tests |
| [Frontend](.github/workflows/frontend.yml) | pushes and PRs that touch the frontend | The generated API types check, prettier, eslint, Vitest and the production build |
| [Publish](.github/workflows/publish.yml) | merges into `main` | `aspire do push`: the `web`, `migrations` and `angular` images to `ghcr.io`, tagged with the commit; `aspire publish`: the Compose file, attached to the run |
| [CodeQL](.github/workflows/codeql.yml) | pushes, PRs and weekly | Security and quality scan of the C#, TypeScript and workflows |
| [Docs](.github/workflows/docs.yml) | PRs that touch the docs or the code they quote; pushes to `main` | Checks the docs' code snippets, builds the Hugo site and deploys it to GitHub Pages |
| [PR Conventions](.github/workflows/pr-conventions.yml) | every PR | Gitflow branch names and targets, Conventional Commits |
| [Secret Scan](.github/workflows/secret-scan.yml) | every PR and push to `main`/`develop` | gitleaks over the whole history |

`dotnet scripts/BuildTestFormat.cs` runs the Backend and Frontend checks locally. To release, merge a `release/*` branch into `main`. Publish then pushes the images, and you deploy that tag on the server. See [the workflows' README](.github/workflows/README.md) for the details and the required checks.

## Deploying

Aspire publishes the app as container images and a Docker Compose file. The server runs only Docker Compose, and certbot for the certificate (`deploy/certbot/`). The Compose file's one public service is a YARP gateway, declared in the AppHost, which terminates TLS, sets the security headers and routes `/api` and the app. See [Deploying to production](docs/content/guides/deploying.md) and the [gateway page](docs/content/stack/gateway.md).

## Docs

- [Roadmap](docs/content/roadmap.md) and [backlog](docs/content/backlog.md)
- [Guides](docs/content/guides/): how the project fits together, adding a feature step by step, and common tasks
- [Goals & Design Decisions](docs/content/design-decisions.md)
- [Architecture Decisions (ADRs)](docs/content/architecture-decisions/)

## License

[MIT](LICENSE)
