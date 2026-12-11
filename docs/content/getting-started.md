---
title: "Getting Started"
weight: 10
---

# Getting Started

## 1. Clone the repository

```bash
git clone https://github.com/andregabrielmelo/cartly.git
cd cartly
```

## 2. Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download), 11.0.100 or a later 11.0 feature band (`global.json` pins it; every project targets `net11.0`)
- [Node.js](https://nodejs.org/) 24 and npm 11 or later. `frontend/package-lock.json` is npm 12's (the `packageManager` in `package.json`): Node 24's npm 11 reads it, Node 22's npm 10 rejects it. CI and the dev container use Node 24
- [Docker](https://www.docker.com/) or Podman: Aspire runs Postgres, Redis, Redis Insight and Mailpit in containers, and the integration and functional tests start their own
- A trusted ASP.NET Core development certificate: every request is HTTPS, development included ([ADR 016]({{< relref "architecture-decisions/adr-016-https-in-development" >}})). Run once, then restart the browser:

    ```bash
    dotnet dev-certs https --trust
    ```

    - **In WSL,** the command also trusts the certificate in Windows, so Edge and Firefox there accept it.
    - **For `curl` in WSL or Linux,** add `export SSL_CERT_DIR=$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs` to your profile.
    - **`aspire certs trust`** does the same with the Aspire CLI.

- Optionally, the [Aspire CLI](https://aspire.dev/get-started/install-cli/), for `aspire run`. You can also run the AppHost project with `dotnet run` or from your IDE. Without the CLI, the first build of the AppHost fetches the matching one through `dnx` (part of the .NET SDK) for the dashboard and orchestrator it needs. The repository's tool manifest also pins it: `dotnet tool restore`, then `dotnet aspire ...`.

### Or: the dev container

Instead of installing those, open the repository in the dev container (`.devcontainer/`): in VS Code, **Reopen in Container** (Dev Containers extension), or create a GitHub Codespace. It has the .NET 11 SDK, Node 24 (as CI uses), a Docker engine for Aspire's containers and the tests, PowerShell for Playwright, and the C#, CSharpier, Angular, ESLint and Prettier extensions. On creation, `post-create.sh`:

- creates and trusts a development certificate inside the container, and sets `SSL_CERT_DIR` so Node and .NET trust it
- restores the .NET tools and packages, and runs `npm ci`

Then run the AppHost as in step 3; VS Code forwards the dashboard (port 17243) and the app's ports to your machine.

**The browser on your machine** doesn't trust the container's certificate, so it warns on the app's `https://localhost` pages. To trust it, import `.devcontainer/dev-cert.crt` (its public part, exported on creation and ignored by git) into your machine's trusted root certificates once:

- **Windows:** `certutil -user -addstore Root .devcontainer\dev-cert.crt`, then restart the browser.
- **macOS:** `security add-trusted-cert -r trustRoot -k ~/Library/Keychains/login.keychain-db .devcontainer/dev-cert.crt`
- **Linux:** add it to the browser's certificate store (Chromium and Firefox: Settings, Certificates, Authorities, Import).

A new container creates a new certificate, so do this again after rebuilding it. Remove the old one when you do.

The browser tests (`Cartly.AspireTests`) also need Chromium's system libraries: run `pwsh backend/tests/Cartly.AspireTests/bin/Debug/net11.0/playwright.ps1 install --with-deps chromium` once, after the first build.

## 3. Run it

```bash
cd backend
dotnet run --project src/Cartly.AppHost
```

The Aspire dashboard (`https://localhost:17243`) opens and starts, in order:

- **Postgres** and **Redis** in containers with persistent data volumes, and **Redis Insight** to browse the cache;
- **`migrations`** (`Cartly.MigrationService`), which applies the EF Core migrations and exits;
- **Mailpit**, which catches every email the API sends (confirmation and reset links, invitations);
- **`web`**, the API, once the migrations have succeeded;
- **`angular`**, the frontend (`npm ci`, then `npm start`), whose dev server proxies `/api` to the API ([Reaching the API]({{< relref "guides/frontend#reaching-the-api" >}})).

Open the app from the `angular` resource's `https://` URL in the dashboard, then register and open the confirmation link from Mailpit (its web UI is the `mailpit` resource's URL), or sign in as the development admin, `admin@example.com` / `Admin123!`. On the first run in Development the API seeds the database (`Infrastructure/Data/SeedData`): the admin, 25 members, and a few shopping lists each, two of them the admin's and some shared with the admin. Signed in, `/lists` shows your lists; open one to add items and prices, check them off, or share it (the invitation email lands in Mailpit, and its link opens `/invite`).

Before pushing, run what CI runs in one go, from the repository root:

```bash
dotnet scripts/BuildTestFormat.cs
```

It restores, checks formatting, builds, runs every test project, checks that the generated API files are current, and runs the frontend's format check, lint, tests and build, then prints a pass/fail summary. Add `--no-docker` to skip the tests that need Docker, or `--backend`/`--frontend` for one side.

## 4. Adding a feature

The `User` feature (`Core/Aggregates/UserAggregate`, `UseCases/Users`, `Web/Endpoints/Users`) is the reference example - a full vertical slice from domain entity to HTTP endpoint - and the shopping lists (`Core/Aggregates/ShoppingListAggregate`, `UseCases/ShoppingLists`, `Web/Endpoints/ShoppingLists`) follow its shape. Copy it for a new feature.

[Adding a feature, step by step]({{< relref "guides/adding-a-feature" >}}) walks through exactly that, with a complete `Project` example. Start with [How the project fits together]({{< relref "guides/project-map" >}}) for a map of the code.

## 5. Migrations

From the `backend` directory:

```bash
dotnet ef migrations add YourMigrationName \
  --project src/Cartly.Infrastructure \
  --startup-project src/Cartly.Web \
  -o Data/Migrations
```

The AppHost's `migrations` resource (`Cartly.MigrationService`) applies the migrations before the API starts. The API also applies them on startup in Development (`DatabaseConfigurations.StartDatabase`), when it runs without the AppHost, and seeds the development data.

## Further reading

- [Guides]({{< relref "guides" >}}) - how the project fits together, adding a feature, common tasks
- [Goals & Design Decisions]({{< relref "architecture/design-decisions" >}}) - why the stack looks the way it does
- [Architecture Decisions]({{< relref "architecture-decisions" >}}) - specific decisions and their trade-offs
- [Best Practices]({{< relref "architecture/best-practices" >}}) - explicit conventions to follow as the project grows
- [The stack]({{< relref "stack" >}}) - a page per tool, from FastEndpoints to the gateway
