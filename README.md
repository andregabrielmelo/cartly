# Cartly

![Backend Build](https://github.com/andregabrielmelo/cartly/actions/workflows/backend-build.yml/badge.svg)
![Frontend Build](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend-build.yml/badge.svg)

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

## Deploying

Aspire publishes the app as container images and a Docker Compose file. The server runs only Docker Compose, and certbot for the certificate (`deploy/certbot/`). The Compose file's one public service is a YARP gateway, declared in the AppHost, which terminates TLS, sets the security headers and routes `/api` and the app. See [Deploying to production](docs/content/guides/deploying.md) and the [gateway page](docs/content/stack/gateway.md).

## Docs

- [Roadmap](docs/content/roadmap.md) and [backlog](docs/content/backlog.md)
- [Guides](docs/content/guides/): how the project fits together, adding a feature step by step, and common tasks
- [Goals & Design Decisions](docs/content/design-decisions.md)
- [Architecture Decisions (ADRs)](docs/content/architecture-decisions/)

## License

[MIT](LICENSE)
