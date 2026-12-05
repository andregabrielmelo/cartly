# GitHub Actions Workflows

## `backend-build.yml`

Linux is where Cartly runs, so one job there runs everything, and a second checks only that the backend stays portable. Both run on pushes to `main`/`develop` and on PRs that touch `backend/**`, `scripts/export-openapi.sh`, `global.json` or the workflow itself, and on `workflow_dispatch`. There is no change-detection or gate job: GitHub skips the whole workflow when no path matches (see [Required checks](#required-checks)).

- **`Linux CI`** installs the .NET SDK pinned in `global.json`, restores (`--locked-mode`, against the committed `packages.lock.json` files), format-checks (`dotnet csharpier check`) and builds in Release. It then re-exports the OpenAPI document (`scripts/export-openapi.sh --no-build`) and fails if `backend/openapi/v1.json` is stale; that runs before the tests, so a stale contract fails in seconds. Then it trusts the ASP.NET Core development certificate, sets up Node 22 and installs Chromium for the Aspire tests, and runs the whole suite: unit, architecture, integration and functional tests against a real Postgres and Redis started with [Testcontainers](https://dotnet.testcontainers.org/), and the Aspire smoke and Playwright browser tests. A failed run uploads the Playwright traces (`playwright-traces`).
- **`Cross-platform (windows-latest)` and `(macos-latest)`** restore, format-check, build and run the tests that need no Docker (`--filter "Category!=RequiresDocker"`), since hosted Windows and macOS runners can't run Linux containers. They catch portability problems only: no Node, certificate, browser or OpenAPI check. `fail-fast: false`, so both report.

NuGet packages are cached by `setup-dotnet`, keyed on the lock files' hash.

## `frontend-build.yml`

Installs, regenerates the API types from `backend/openapi/v1.json` and fails if `src/app/core/types/api-types.ts` is stale (so it also runs when only `backend/openapi/` changed), format-checks (`npm run format:check`, prettier), lints (`eslint`, via `@angular-eslint`), tests (`vitest`, via `npm run test`), and builds the Angular app. Triggers on pushes to `main`/`develop` that touch `frontend/**` and on every PR. On a PR, the build only runs if it touches `frontend/**`, but the `Frontend CI` gate check always reports (see [Required checks](#required-checks)).

## `pr-conventions.yml`

Runs on every PR and enforces the [Git workflow rules](../CONTRIBUTING.md#branching-gitflow) in plain shell (no third-party actions):
- **Gitflow branch:** `feature/*` may only target `develop`. Only `release/*` and `hotfix/*` may target `main`.
- **Conventional Commits:** every non-merge commit in the PR must match `<type>[(scope)][!]: <description>`.

## `secret-scan.yml`

Runs [gitleaks](https://github.com/gitleaks/gitleaks) over the **whole git history** on every PR and on pushes to `main`/`develop`, and fails on anything that looks like a credential: cloud keys, private keys, tokens, connection strings with passwords. It scans every commit, not only the PR's, because a secret removed in a later commit is still leaked.
- **CLI, not `gitleaks-action`.** It downloads the gitleaks release archive pinned by version and SHA-256 (`GITLEAKS_VERSION`/`GITLEAKS_SHA256`, from the release's `checksums.txt`). `gitleaks-action` needs a paid license for organization-owned repositories, which a project created from this template may well be. Dependabot can't bump a downloaded binary, so update both values together by hand.
- **Fingerprints only.** `.gitleaksignore` lists the history's false positives by fingerprint (printed in the log): truncated example access tokens that an earlier OpenAPI contract and its generated types contained. Add a fingerprint only for a genuine false positive, with a comment saying what it is. Never exempt whole paths or file types.
- **If it catches a real secret, rotate it first.** Removing it from the branch doesn't un-leak it. Then rewrite the branch's history before it merges.
- Run it locally with `gitleaks git .` ([install](https://github.com/gitleaks/gitleaks#installing)).

The job is named `Secret scan` and has no path filter, so it always reports and is safe to require. It is not yet in the `main`/`develop` ruleset; add it there to block merges on findings.

## `hugo-docs.yml`

Builds the `docs/` Hugo site (using the `hugo-book` theme, fetched fresh each run) and deploys it to GitHub Pages on pushes to `main` that touch `docs/**`. Requires Pages to be enabled for the repo with the source set to "GitHub Actions" (Settings → Pages).

## Conventions shared by every workflow

- **Triggers:** build workflows run on `push` to the two long-lived [gitflow](../CONTRIBUTING.md#branching-gitflow) branches (`main`, `develop`) and on pull requests (the backend's are path-filtered), not on pushes to every branch. That way a `feature/*` branch with an open PR runs once, not twice. Use `workflow_dispatch` (the "Run workflow" button) to build a branch that has no PR yet.
- **Concurrency:** build workflows cancel an in-progress run when a newer commit lands on the same PR. Runs on `main` and `develop` are never cancelled, so their status history stays complete.
- **Least-privilege token:** every workflow declares `permissions:` explicitly. Build workflows only get `contents: read`.
- **Pinned actions:** every `uses:` points at a full commit SHA with the version as a trailing comment (e.g. `actions/checkout@<sha> # v7.0.1`). Tags are mutable and SHAs aren't. Dependabot (`.github/dependabot.yml`, `github-actions` ecosystem, grouped into one PR against `develop`) keeps both the SHA and the comment current, so don't hand-edit one without the other.
- **`persist-credentials: false`** on every checkout, since no workflow pushes back to the repo. Without it, the token stays in `.git/config` for later steps.
- **`timeout-minutes`** on every job, so a hung job doesn't burn the 6-hour default.

## Required checks

The ruleset (Settings → Rules, "PRs & conventional commits") protects `main`, where release and hotfix PRs land. Require **`Linux CI`** for the backend and **`Frontend CI`** for the frontend, and preferably `Gitflow branch`, `Conventional Commits` and `Secret scan`. Two GitHub behaviors decide which names are safe to require:

- **Path filters and required checks don't mix.** A workflow skipped by an `on.pull_request.paths` filter never reports a status, so a required check from it stays at "Expected — Waiting for status to be reported".
- **Skipped matrix jobs report the wrong name.** When a matrix job is skipped by `if:`, GitHub reports it under its unexpanded name (`Build & Test (Node ${{ matrix.node-version }})`), which never matches the required name.

Each build workflow handles them differently:

- **Backend: path filters, no gate.** `Linux CI` reports whenever the backend changed, which nearly every release PR does. When a PR into `main` doesn't touch the backend, run the workflow by hand on its branch (Actions → Backend Build → Run workflow): the check is attached to the commit, so that run satisfies the PR. `Cross-platform` is visible but not required.
- **Frontend: a gate.** `frontend-build.yml` runs on every PR and has three jobs: `changes` (`Detect changes`) lists the PR's files through the API and says whether anything relevant changed; `build` is the matrix build, which runs only when it did; and `gate` (`Frontend CI`) always runs, passing when the build succeeded or was skipped. Require `Frontend CI`, never the matrix name `Build & Test (Node 22.x)`.

Renaming a required job means updating the ruleset too; a name can be picked there only after it has reported once.

## Dependency updates

Dependabot (`.github/dependabot.yml`) opens weekly PRs into `develop` for NuGet (`backend/`), npm (`frontend/`), the GitHub Actions and the .NET SDK pinned in `global.json`. It never proposes a new major SDK: moving to the next .NET also means changing the target framework and packages, so do that deliberately. Packages that are released together are grouped into one PR (Aspire; the .NET platform with EF Core and Npgsql; OpenTelemetry; Serilog; Ardalis; the test packages; and on npm Angular, lint, Tailwind and the test packages). Their commits are `build(deps): ...` / `build(deps-dev): ...`, so the Conventional Commits check passes, and `dependabot/*` branches pass the Gitflow check into `develop`. If a NuGet PR fails the `--locked-mode` restore, check out its branch, run `dotnet restore` in `backend/`, and push the updated lock files.

## NuGet lock files

`backend/Directory.Build.props` turns on `RestorePackagesWithLockFile`, so each project has a committed `packages.lock.json`. After changing a package version in `Directory.Packages.props`, run `dotnet restore` and commit the updated lock files. Otherwise CI's `--locked-mode` restore fails. `Cartly.AppHost` opts out because the Aspire SDK pulls OS-specific packages (`*.linux-x64`, `*.win-x64`, ...), so its lock file would only ever match the OS that generated it.

## Adding a status badge

```markdown
![Backend Build](https://github.com/<owner>/<repo>/actions/workflows/backend-build.yml/badge.svg)
![Frontend Build](https://github.com/<owner>/<repo>/actions/workflows/frontend-build.yml/badge.svg)
```
