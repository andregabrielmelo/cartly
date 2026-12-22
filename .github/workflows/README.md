# GitHub Actions Workflows

| Workflow | Runs on | Job (check name) | What it does |
|---|---|---|---|
| [`backend.yml`](backend.yml) | pushes to `main`/`develop` and PRs into them that touch the backend; manual | `Backend` | Restore, format check, build, OpenAPI check and every test |
| [`frontend.yml`](frontend.yml) | pushes to `main`/`develop` and PRs into them that touch the frontend; manual | `Frontend` | API types check, format check, lint, tests and the production build |
| [`publish.yml`](publish.yml) | pushes to `main` (a merged release or hotfix); manual on `main` | `Publish`, `Deploy` | Pushes the images to ghcr.io, tagged with the commit, and attaches the Compose file; then deploys them to the server over SSH, once `DEPLOY_HOST` is set |
| [`codeql.yml`](codeql.yml) | pushes to `main`/`develop`, PRs into them, weekly | `CodeQL (<language>)` | Security and quality scan of the C#, the TypeScript and the workflows |
| [`docs.yml`](docs.yml) | PRs that touch the docs or the code they quote; pushes to `main` that touch `docs/` | `Docs`, `Deploy to GitHub Pages` | Checks the doc snippets and builds the Hugo site; on `main`, deploys it to Pages |
| [`pr-conventions.yml`](pr-conventions.yml) | every PR | `Gitflow branch`, `Conventional Commits` | Branch name and target, commit messages |
| [`secret-scan.yml`](secret-scan.yml) | every PR, pushes to `main`/`develop` | `Secret scan` | gitleaks over the whole history |

A change goes through them like this. A feature PR into `develop` runs the build workflows for the sides it touches, plus CodeQL, the conventions and the secret scan. A release PR into `main` runs the same checks. Merging it runs `publish.yml`, which leaves the images in the registry and the Compose file in the run, then deploys them to the server ([`deploying.md`](../../docs/content/guides/deploying.md), Automatic deploys).

## `backend.yml`

One Linux job, **`Backend`**, runs everything the backend needs to ship:
- It installs the .NET SDK pinned in `global.json`.
- It restores with `--locked-mode`, against the committed `packages.lock.json` files.
- It checks the formatting with `dotnet csharpier check` and builds in Release.
- It re-exports the OpenAPI document with `scripts/export-openapi.sh --no-build` and fails if `backend/openapi/v1.json` is stale. This runs before the tests, so a stale contract fails in seconds.
- It trusts the ASP.NET Core development certificate, sets up Node 24 and installs Chromium for the Aspire tests.
- It runs the whole suite: unit, architecture, integration and functional tests against a real Postgres and Redis started with [Testcontainers](https://dotnet.testcontainers.org/), and the Aspire smoke and Playwright browser tests.
- A failed run uploads the Playwright traces (`playwright-traces`).

It runs on pushes to `main`/`develop`, on PRs into them that touch `backend/**`, `scripts/export-openapi.sh`, `global.json` or the workflow itself, and on `workflow_dispatch`. `setup-dotnet` caches the NuGet packages, keyed on the lock files' hash.

Only Linux is tested. Cartly ships as Linux containers and is developed in a Linux dev container. `[Trait(TestCategories.Name, TestCategories.RequiresDocker)]` still marks the tests that need containers, so they can be skipped locally with `--filter "Category!=RequiresDocker"` or `dotnet scripts/BuildTestFormat.cs --no-docker`.

## `frontend.yml`

One Linux job, **`Frontend`**, on Node 24. Node 24 is needed because `package-lock.json` is npm 12's (`package.json`'s `packageManager`), and Node 22's npm 10 rejects it. The job:
1. Installs with `npm ci`. The npm cache is keyed on `frontend/package-lock.json`.
2. Regenerates the API types from `backend/openapi/v1.json` and fails if `src/app/core/types/api-types.ts` is stale.
3. Checks the formatting (`npm run format:check`, prettier).
4. Lints (`npm run lint`): eslint via `@angular-eslint`, the theme token check and the structure check.
5. Runs the tests (`npm run test`, Vitest, once).
6. Builds the Angular app for production.

It runs on pushes to `main`/`develop`, on PRs into them that touch `frontend/**`, `backend/openapi/**` (the contract the types come from) or the workflow itself, and on `workflow_dispatch`.

## `publish.yml`

It runs on every push to `main`, which happens when a `release/*` or `hotfix/*` PR merges. It follows [Aspire's app lifecycle](https://aspire.dev/deployment/app-lifecycle/): CI builds and pushes, and the server only pulls and runs. The first job, **`Publish`**:
1. Restores the Aspire CLI from the tool manifest (`backend/.config/dotnet-tools.json`, pinned, kept current by Dependabot), instead of `curl | bash`.
2. Restores the solution (`dotnet restore Cartly.slnx --locked-mode`). The `migrations` image is an EF migration bundle, which `aspire do push` makes by running `dotnet ef` on the API and Infrastructure projects, and that needs their NuGet assets (NETSDK1004 without them).
3. Logs in to `ghcr.io` with the workflow's `GITHUB_TOKEN` (`packages: write`). A package that already exists, such as one first pushed by hand, also has to list this repository with the Write role under its Package settings, Manage Actions access, or the push fails with `permission_denied: write_package`.
4. Runs `aspire do push`. It builds `web`, `migrations` and `angular` and pushes them as `ghcr.io/<owner>/<repo>/<name>:<commit SHA>`. The AppHost reads the tag from `Deployment__ImageTag` and the registry from the `registry-endpoint` and `registry-repository` parameters (`Parameters__registry_endpoint`, `Parameters__registry_repository`, lowercased for GHCR).
5. Runs `aspire publish` and uploads `docker-compose.yaml` with `env.template` as the `deployment-<sha>` artifact, kept 90 days. The template is the `.env` it writes with every variable blank. The step fails rather than upload a `.env` with values in it, since anyone signed in to GitHub can download a public repository's artifacts.
6. Writes the image references and the deploy commands to the run's summary.

Then **`Deploy`**, which skips until the repository variable `DEPLOY_HOST` is set:
1. Downloads the run's `deployment-<sha>` artifact. The job has no token (`permissions: {}`): an artifact of the same run needs none.
2. Connects to `deploy@$DEPLOY_HOST` with the `DEPLOY_SSH_KEY` secret, trusting only the host key in `DEPLOY_KNOWN_HOSTS`, and runs [`deploy/server/deploy.sh`](../../deploy/server/deploy.sh) with the commit's SHA and the Compose file on standard input. The key's line in the server's `authorized_keys` forces that script (`restrict,command=...`), so the key can't open a shell. The script refuses a release whose Compose file differs from the server's, and fails the job.

Both secrets live in the `production` environment, so only `Deploy` can read them, not the `Publish` job, which runs the build's NuGet and npm packages; required reviewers on that environment make each deploy wait for approval. The job-level `if` reads `vars.DEPLOY_HOST`, so it must be a repository variable: environment variables aren't known yet when the `if` is evaluated.

It doesn't run the tests again: a PR merges into `main` only once `Backend` and `Frontend` pass. To deploy or roll back by hand, run `/opt/cartly/deploy.sh <commit SHA>` on the server. Run the workflow again from the Actions tab (Publish → Run workflow, on `main`) if a push failed. If the images' GHCR packages were first pushed by hand, give this repository write access in each package's settings (Manage Actions access), or the push is refused.

## `codeql.yml`

[CodeQL](https://codeql.github.com/) analyzes `csharp`, `javascript-typescript` and `actions` (the workflows themselves) with the `security-and-quality` queries, as ardalis/CleanArchitecture and jasontaylordev/CleanArchitecture do. `build-mode: none` reads the source without building it, so it needs no SDK or Node. It runs on pushes to `main`/`develop`, PRs into them, and weekly, so new queries reach unchanged code. Findings appear in the Security tab (Code scanning) and on the PR.

## `docs.yml`

It runs on PRs that touch `docs/**`, `backend/src/**`, `frontend/src/**` or `scripts/check-doc-snippets.py`, since a snippet goes stale when the code it quotes changes. Its job, **`Docs`**:
- runs `scripts/check-doc-snippets.py`, which checks that the code the `docs/content/stack` pages quote still matches the code;
- builds the Hugo site, with the `hugo-book` theme fetched fresh each run.

On pushes to `main` that touch `docs/**`, it also deploys the site to GitHub Pages (`Deploy to GitHub Pages`). That requires Pages to be enabled for the repo with the source set to "GitHub Actions" (Settings → Pages).

## `pr-conventions.yml`

It runs on every PR and enforces the [Git workflow rules](../CONTRIBUTING.md#branching-gitflow) in plain shell, with no third-party actions:
- **Gitflow branch:** `feature/*` may only target `develop`. Only `release/*` and `hotfix/*` may target `main`.
- **Conventional Commits:** every non-merge commit in the PR must match `<type>[(scope)][!]: <description>`.

## `secret-scan.yml`

Runs [gitleaks](https://github.com/gitleaks/gitleaks) over the **whole git history** on every PR and on pushes to `main`/`develop`, and fails on anything that looks like a credential: cloud keys, private keys, tokens, connection strings with passwords. It scans every commit, not only the PR's, because a secret removed in a later commit is still leaked.
- **CLI, not `gitleaks-action`.** It downloads the gitleaks release archive pinned by version and SHA-256 (`GITLEAKS_VERSION`/`GITLEAKS_SHA256`, from the release's `checksums.txt`). `gitleaks-action` needs a paid license for organization-owned repositories, so the CLI keeps the scan working if the repository moves to one. Dependabot can't bump a downloaded binary, so update both values together by hand.
- **Fingerprints only.** `.gitleaksignore` lists the history's false positives by fingerprint (printed in the log): truncated example access tokens that an earlier OpenAPI contract and its generated types contained. Add a fingerprint only for a genuine false positive, with a comment saying what it is. Never exempt whole paths or file types.
- **If it catches a real secret, rotate it first.** Removing it from the branch doesn't un-leak it. Then rewrite the branch's history before it merges.
- Run it locally with `gitleaks git .` ([install](https://github.com/gitleaks/gitleaks#installing)).

## Conventions shared by every workflow

- **Triggers:** build workflows run on `push` to the two long-lived [Gitflow](../CONTRIBUTING.md#branching-gitflow) branches (`main`, `develop`) and on pull requests into them, not on pushes to every branch. That way a `feature/*` branch with an open PR runs once, not twice. Use `workflow_dispatch` (the "Run workflow" button) to build a branch that has no PR yet.
- **Path filters:** `backend.yml`, `frontend.yml` and `docs.yml` run only when their side changed. See [Required checks](#required-checks) for what that means on PRs into `main`.
- **Concurrency:** a newer commit on the same PR cancels the in-progress run. Runs on `main` and `develop` are never cancelled, so their status history stays complete. `publish.yml` never cancels a run.
- **Least-privilege token:** every workflow declares `permissions:` explicitly, and they default to `contents: read`. A job that needs more asks for it itself: `packages: write` for the publish job (and none at all for its deploy job), `security-events: write` for CodeQL, and `pages: write` for the Pages deploy.
- **Pinned actions:** every `uses:` points at a full commit SHA with the version as a trailing comment (e.g. `actions/checkout@<sha> # v7.0.1`). Tags are mutable and SHAs aren't. Dependabot (`.github/dependabot.yml`, `github-actions` ecosystem, grouped into one PR against `develop`) keeps both the SHA and the comment current, so don't hand-edit one without the other. Tools are pinned too: the Aspire CLI, csharpier and dotnet-ef in the .NET tool manifest, and gitleaks by checksum.
- **`persist-credentials: false`** on every checkout, since no workflow pushes back to the repo. Without it, the token stays in `.git/config` for later steps.
- **`timeout-minutes`** on every job, so a hung job doesn't burn the 6-hour default.

## Required checks

The ruleset (Settings → Rules, "PRs & conventional commits") protects `main`, where release and hotfix PRs land. It requires **`Backend`**, **`Frontend`**, **`Gitflow branch`**, **`Conventional Commits`** and **`Secret scan`**.

- **Path filters and required checks don't mix.** A workflow skipped by an `on.pull_request.paths` filter never reports a status, so a required check from it stays at "Expected — Waiting for status to be reported". Nearly every release PR touches both sides. When a PR into `main` doesn't touch one of them, run that workflow by hand on its branch (Actions → Backend or Frontend → Run workflow): the check is attached to the commit, so that run satisfies the PR.
- **Don't require a matrix job** such as `CodeQL (csharp)`. A skipped one reports under its unexpanded name, which never matches.

Renaming a required job means updating the ruleset too. A name can be picked there only after it has reported once.

## Dependency updates

Dependabot (`.github/dependabot.yml`) opens weekly PRs into `develop` for NuGet (`backend/`, the tool manifest included), npm (`frontend/`), the GitHub Actions and the .NET SDK pinned in `global.json`. It never proposes a new major SDK: moving to the next .NET also means changing the target framework and packages, so do that deliberately. Packages that are released together are grouped into one PR:
- on NuGet: Aspire, the .NET platform with EF Core and Npgsql, OpenTelemetry, Serilog, Ardalis and the test packages;
- on npm: Angular, lint, Tailwind and the test packages.

Their commits are `build(deps): ...` / `build(deps-dev): ...`, so the Conventional Commits check passes, and `dependabot/*` branches pass the Gitflow check into `develop`. If a NuGet PR fails the `--locked-mode` restore, check out its branch, run `dotnet restore` in `backend/`, and push the updated lock files.

## NuGet lock files

`backend/Directory.Build.props` turns on `RestorePackagesWithLockFile`, so each project has a committed `packages.lock.json`. After changing a package version in `Directory.Packages.props`, run `dotnet restore` and commit the updated lock files. Otherwise CI's `--locked-mode` restore fails. That includes `Cartly.AppHost` and `Cartly.AspireTests`. The obsolete Aspire AppHost SDK used to pull OS-specific packages (`*.linux-x64`, `*.win-x64`, ...) into them, but the AppHost now gets the dashboard and DCP from the Aspire CLI bundle instead, so their lock files are the same on every OS.

## Status badges

```markdown
![Backend](https://github.com/<owner>/<repo>/actions/workflows/backend.yml/badge.svg)
![Frontend](https://github.com/<owner>/<repo>/actions/workflows/frontend.yml/badge.svg)
![Publish](https://github.com/<owner>/<repo>/actions/workflows/publish.yml/badge.svg)
![CodeQL](https://github.com/<owner>/<repo>/actions/workflows/codeql.yml/badge.svg)
```
