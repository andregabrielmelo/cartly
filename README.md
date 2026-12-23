<div align="center">

<img src="frontend/public/favicon.svg" alt="" width="72" height="72">

# Cartly

**Shared shopping lists for the supermarket.**
Add what you need, see what it'll cost, check it off as it goes in the cart, and shop together.

[**Open the app**](https://cartly.andremelo.me) ·
[API reference](https://cartly.andremelo.me/api/scalar/v1) ·
[Docs](https://andregabrielmelo.github.io/cartly/) ·
[Roadmap](docs/content/product/roadmap.md)

[![Backend](https://github.com/andregabrielmelo/cartly/actions/workflows/backend.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/backend.yml)
[![Frontend](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/frontend.yml)
[![Publish](https://github.com/andregabrielmelo/cartly/actions/workflows/publish.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/publish.yml)
[![CodeQL](https://github.com/andregabrielmelo/cartly/actions/workflows/codeql.yml/badge.svg)](https://github.com/andregabrielmelo/cartly/actions/workflows/codeql.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

</div>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/static/screenshots/list-dark.png">
  <img src="docs/static/screenshots/list-light.png" alt="A shopping list in Cartly: the list's total and what's in the cart at the top, items to buy with their quantity, unit price and line total, and the items already in the cart below">
</picture>

## What you can do

- **Make a list for each trip**, with the store you're going to and the currency you pay in.
- **Add items as you think of them.** A name is enough; add a quantity in pieces, packs, kilograms, grams, liters or milliliters, the price per unit and a note when you know them. Cartly works out each line's total as a receipt would (`0.8 kg × R$8.49/kg = R$6.79`).
- **Know what you'll spend.** The list shows its total, how many items are priced, and how much is already in the cart.
- **Check items off as they go in the cart.** They move to an _In the cart_ section, so what's left to find stays on top.
- **Shop together.** Invite people by email, or make a link a few people can use for a few days. Everyone on the list adds, changes and checks items; only the owner renames or deletes it and manages who's on it. Two people editing at once never silently overwrite each other.
- **On your phone or your laptop,** in a light or dark theme.

## Screenshots

<p align="center">
  <img src="docs/static/hero/cartly-flow.gif" alt="Trying Cartly as a guest: adding half a kilogram of strawberries at R$19.90/kg, which raises the list's total; checking off the eggs, which raises the cart total; and creating an invite link in the share dialog" width="800">
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/static/screenshots/lists.png" alt="The lists page: a table of your lists and the ones shared with you, with their store, items in the cart, total, owner and when they changed"></td>
    <td width="50%"><img src="docs/static/screenshots/share.png" alt="The share dialog: invite by email, the people with access and their role, and a link that a chosen number of people can use until it expires"></td>
  </tr>
  <tr>
    <td align="center">Your lists, and the ones shared with you</td>
    <td align="center">Sharing a list by email or by link</td>
  </tr>
</table>

<p align="center">
  <img src="docs/static/screenshots/phone-light.png" alt="A shopping list on a phone, light theme" width="260">
  &nbsp;&nbsp;
  <img src="docs/static/screenshots/phone-dark.png" alt="A shopping list on a phone, dark theme" width="260">
</p>

## Try it

Open **[cartly.andremelo.me](https://cartly.andremelo.me)** and choose **Try it as a guest**: no sign-up, and you start with two sample lists, one of yours shared with a friend and one they share with you. The guest account and its lists are deleted after 24 hours, and guests invite people by link only. To keep your lists, create an account and confirm your email. To run your own copy, see [Running it locally](#running-it-locally).

## How it's built

Cartly started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`.

|                          |                                                                                                                                                                                                                                                                                                                                 |
| ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Backend**              | .NET 11 and ASP.NET Core in **Clean Architecture** layers (Core, UseCases, Infrastructure, Web), checked by architecture tests; **FastEndpoints** (one class per endpoint, REPR) and source-generated **Mediator** (CQRS); a domain model with value objects (`Money`, `Quantity`) and strongly-typed ids (Vogen) |
| **Data**                 | **EF Core** on **PostgreSQL**, with optimistic concurrency (ETags and `If-Match`); **HybridCache** with **Redis**; emails queued in **RabbitMQ**, with retries                                                                                                                                                                                                               |
| **Accounts**             | **ASP.NET Core Identity**: cookie sessions with antiforgery tokens, email confirmation and password reset, roles and permissions, short-lived bearer tokens for non-browser clients, rate limiting                                                                                                                              |
| **Frontend**             | **Angular** 22 with signals and Signal Forms, **Tailwind CSS** 4 and **Spartan** UI components, TypeScript types generated from the API's OpenAPI document                                                                                                                                                                      |
| **Running and shipping** | **.NET Aspire** runs everything locally and publishes container images and a **Docker Compose** file; a **YARP** gateway routes and sets the security headers in production, behind a shared nginx that terminates TLS                                                                                                          |
| **Quality**              | xUnit unit, integration and functional tests against real Postgres and Redis (Testcontainers), Aspire and Playwright end-to-end tests, Vitest; analyzer warnings as errors, CSharpier, ESLint and Prettier, all on CI                                                                                                           |

```mermaid
flowchart LR
  browser([Browser]) -->|HTTPS| gateway[YARP gateway]
  gateway -->|/api| api[ASP.NET Core API]
  gateway -->|everything else| app[Angular app]
  api --> postgres[(PostgreSQL)]
  api --> redis[(Redis)]
  api --> rabbitmq[(RabbitMQ)]
  api --> smtp[SMTP]
```

Why it's built this way is written down: [Goals & Design Decisions](docs/content/architecture/design-decisions.md) and the [Architecture Decisions (ADRs)](docs/content/architecture-decisions/).

## Running it locally

You need the .NET SDK [`global.json`](global.json) pins, Node.js 24 and Docker (or Podman). [Getting Started](docs/content/getting-started.md) has the details.

1. Trust the ASP.NET Core development certificate once (every request is HTTPS, development included):
    ```bash
    dotnet dev-certs https --trust
    ```
2. Run everything with Aspire:
    ```bash
    cd backend
    dotnet run --project src/Cartly.AppHost
    ```
3. Open the `angular` resource's URL from the Aspire dashboard and sign in as `admin@example.com` / `Admin123!`, a development account with a few lists already made. Emails (confirmation, password reset, invitations) land in Mailpit, also linked from the dashboard.

`dotnet scripts/BuildTestFormat.cs` runs every CI check locally. [`CLAUDE.md`](CLAUDE.md) and [`AGENTS.md`](AGENTS.md) have the commands and conventions.

## CI/CD (GitHub Actions)

Every PR into `develop` or `main` is checked by these workflows in [`.github/workflows/`](.github/workflows/):

| Workflow                                               | When                                                             | What                                                                                                                                                                                                                                                     |
| ------------------------------------------------------ | ---------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Backend](.github/workflows/backend.yml)               | pushes and PRs that touch the backend                            | Restore against the lock files, csharpier, Release build, the OpenAPI contract check, and every test: unit, architecture, integration and functional against real Postgres and Redis (Testcontainers), and the Aspire smoke and Playwright browser tests |
| [Frontend](.github/workflows/frontend.yml)             | pushes and PRs that touch the frontend                           | The generated API types check, prettier, eslint, Vitest and the production build                                                                                                                                                                         |
| [Publish](.github/workflows/publish.yml)               | merges into `main`                                               | `aspire do push`: the `web`, `migrations` and `angular` images to `ghcr.io`, tagged with the commit; `aspire publish`: the Compose file, attached to the run                                                                                             |
| [CodeQL](.github/workflows/codeql.yml)                 | pushes, PRs and weekly                                           | Security and quality scan of the C#, TypeScript and workflows                                                                                                                                                                                            |
| [Docs](.github/workflows/docs.yml)                     | PRs that touch the docs or the code they quote; pushes to `main` | Checks the docs' code snippets, builds the Hugo site and deploys it to GitHub Pages                                                                                                                                                                      |
| [PR Conventions](.github/workflows/pr-conventions.yml) | every PR                                                         | Gitflow branch names and targets, Conventional Commits                                                                                                                                                                                                   |
| [Secret Scan](.github/workflows/secret-scan.yml)       | every PR and push to `main`/`develop`                            | gitleaks over the whole history                                                                                                                                                                                                                          |

To release, merge a `release/*` branch into `main`. Publish then pushes the images, and you deploy that tag on the server. See [the workflows' README](.github/workflows/README.md) for the details and the required checks.

## Deploying

Aspire publishes the app as container images and a Docker Compose file. The server runs Docker Compose behind an nginx it shares with other sites, which terminates TLS. The Compose file's one published service is a YARP gateway, declared in the AppHost and published on the server's loopback only, which sets the security headers and routes `/api` and the app. The same AppHost can also publish to Azure Container Apps (`Deployment:Target=azure`). See [Deploying to production](docs/content/guides/deploying.md) and the [gateway page](docs/content/stack/gateway.md).

## Docs

The [docs site](https://andregabrielmelo.github.io/cartly/) is built from [`docs/content`](docs/content/):

- [Roadmap](docs/content/product/roadmap.md) and [backlog](docs/content/product/backlog.md): what's built, what's next, and ideas for later
- [Guides](docs/content/guides/): how the project fits together, designing the API, adding a feature step by step, common tasks, the frontend, and deploying
- [The stack](docs/content/stack/): a page per major tool (FastEndpoints, Mediator, EF Core and Postgres, Aspire, the gateway, Identity, HybridCache and Redis, the tests) and how Cartly uses it
- [Goals & Design Decisions](docs/content/architecture/design-decisions.md) and the [Architecture Decisions (ADRs)](docs/content/architecture-decisions/)

## License

[MIT](LICENSE)
