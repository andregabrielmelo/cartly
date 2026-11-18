# Cartly

![Backend Build](https://github.com/andregabrielmelo/cartly/actions/workflows/backend-build.yml/badge.svg)
![Frontend Build](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend-build.yml/badge.svg)

Cartly manages your shopping list for the supermarket.

- **Lists and items:** quantities and units, prices (per unit or for the whole line), categories, notes, and a drag-to-reorder list where checked items drop to the bottom.
- **Totals and budget:** the planned total, what's already in the cart, and a warning as you get near your budget.
- **Trips and history:** complete a trip on the day you shopped, carry what you didn't find over to a new list, fix prices afterwards from the receipt, and shop a past list again.
- **Sharing:** invite people by email or link, as editors or viewers.

See the [roadmap](docs/content/roadmap.md) for what's built and what's next, and the [backlog](docs/content/backlog.md) for later ideas.

## Stack

Cartly started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`:

- **.NET 10** backend using **Clean Architecture** (Core / UseCases / Infrastructure / Web)
- **FastEndpoints** + **Mediator** for the API (REPR pattern + CQRS)
- **EF Core** + **PostgreSQL** for persistence, with optimistic concurrency on lists (ADR 020)
- **Angular** frontend with Tailwind CSS
- **ASP.NET Core Identity** cookie sign-in, with accounts, roles and permissions
- **.NET Aspire** orchestrating all of the above for local development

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

## Docs

- [Roadmap](docs/content/roadmap.md) and [backlog](docs/content/backlog.md)
- [Guides](docs/content/guides/): how the project fits together, adding a feature step by step, and common tasks
- [Goals & Design Decisions](docs/content/design-decisions.md)
- [Architecture Decisions (ADRs)](docs/content/architecture-decisions/)

## License

[MIT](LICENSE)
