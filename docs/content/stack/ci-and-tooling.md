---
title: "CI and tooling"
weight: 80
---

# CI and tooling

## Overview
What builds, formats, checks and ships Cartly, on a developer's machine and on GitHub Actions:

| Tool | What it does |
|---|---|
| The .NET SDK, pinned in `global.json` | Builds every project, and runs the tests on Microsoft.Testing.Platform |
| Local .NET tools (`backend/.config/dotnet-tools.json`) | [CSharpier](https://csharpier.com/) formats C#, `dotnet-ef` makes migrations, the Aspire CLI publishes |
| .NET analyzers | Fail the build on code-quality and style findings |
| Locked restore | `packages.lock.json` per project, so a build uses exactly the packages that were reviewed |
| `scripts/BuildTestFormat.cs` | Runs every CI check locally, with a pass/fail summary |
| `scripts/export-openapi.sh` | Writes the committed OpenAPI document ([OpenAPI]({{< relref "stack/openapi" >}})) |
| `scripts/check-doc-snippets.py` | Checks that the docs' snippets, paths and links still match the code |
| GitHub Actions (`.github/workflows/`) | One workflow per concern, each action pinned to a commit |
| Dependabot (`.github/dependabot.yml`) | Weekly, grouped dependency updates into `develop` |
| [gitleaks](https://github.com/gitleaks/gitleaks), [CodeQL](https://codeql.github.com/) | Secret scanning over the whole history; static analysis of C#, TypeScript and the workflows |
| The dev container (`.devcontainer/`) | A ready environment: the SDK, Node 24, Docker-in-Docker, PowerShell |

The frontend's own tools (ESLint, Prettier, Vitest) are on [The frontend]({{< relref "stack/frontend" >}}).

## Why Cartly uses it
- **The same checks everywhere.** `BuildTestFormat.cs` runs what CI runs, so a pull request rarely fails for a reason that a local run didn't show.
- **Reproducible builds.** The SDK, the tools and every package are pinned, and the restore refuses anything that isn't in the lock files.
- **The build is the linter.** Analyzer warnings are errors, so code style and quality are enforced by the compiler, not by review.
- **A small supply chain.** Actions are pinned to a commit, gitleaks is a checksum-verified release, and updates arrive as reviewable pull requests.
- **Gitflow and Conventional Commits** are checked on every pull request, so history stays readable and releases stay clean.

## Configuration
- **The SDK and the test runner:** `global.json`, at the repository root: SDK 11.0.100 (rolling forward to the latest feature band) and `"test": { "runner": "Microsoft.Testing.Platform" }` ([ADR 035]({{< relref "architecture-decisions/adr-035-microsoft-testing-platform" >}})).
- **Build settings for every project:** `backend/Directory.Build.props` (locked restore, `AnalysisLevel` `latest-recommended`, warnings as errors, code style in the build, XML documentation, Linux only) and `backend/Directory.Packages.props` (central package versions, with transitive pinning).
- **Rules:** `backend/.editorconfig`, which makes a few rules errors (CA2200, IDE0005, CA1707, IDE1006), turns down the ones that fight the project's conventions, each with a comment, and leaves `Migrations/` unanalyzed.
- **Local tools:** `backend/.config/dotnet-tools.json`. Run `dotnet tool restore` once in `backend/`.
- **Workflows:** `.github/workflows/`, documented in `.github/workflows/README.md`.
- **Dependabot:** `.github/dependabot.yml`: NuGet (the tool manifest too), npm, the actions and the .NET SDK, weekly, grouped, into `develop`.

`global.json`:
```json
"sdk": {
    "version": "11.0.101",
    "rollForward": "latestFeature"
},
```

## Usage in Cartly
**Before pushing,** from the repository root:

```bash
dotnet scripts/BuildTestFormat.cs
```

It's a .NET 10+ file-based app. It restores, checks formatting, builds, runs each test project, checks that `v1.json` and `api-types.ts` are current (regenerating them if not, for you to review and commit), and runs Prettier, ESLint, Vitest and the Angular build. `--backend` or `--frontend` runs one side, and `--no-docker` skips the tests that need containers.

**Formatting C#:** `dotnet csharpier format .` in `backend/`, also after generating code such as a migration. There's no pre-commit hook; CI runs `dotnet csharpier check .`.

**After changing a package version,** run `dotnet restore` and commit the regenerated `packages.lock.json` files, or CI's locked restore fails. The AppHost and the Aspire tests have no lock file, since the Aspire SDK pulls OS-specific packages.

**After changing code a docs page quotes,** run `python3 scripts/check-doc-snippets.py` (it checks `docs/content/stack` and `.claude/rules` by default, or the paths you pass). A snippet is checked when the line before its fence names the file in backticks, followed by a colon; every quoted line must still be in that file.

**The workflows:**

| Workflow | Runs on | What it does |
|---|---|---|
| `backend.yml` (job `Backend`) | pushes to `main`/`develop`, pull requests into them that touch the backend | Locked restore, CSharpier, Release build, the OpenAPI staleness check, then every test, Testcontainers, Aspire and Playwright included |
| `frontend.yml` (job `Frontend`) | the same, for the frontend and the OpenAPI document | The API types staleness check, Prettier, ESLint and the structure checks, Vitest, the production build |
| `docs.yml` | pull requests that touch the docs or the code they quote; pushes to `main` | The snippet check and a Hugo build; on `main`, deploys the site to GitHub Pages |
| `codeql.yml` | pushes, pull requests, weekly | CodeQL over C#, TypeScript and the workflows (`build-mode: none`) |
| `secret-scan.yml` | pushes to `main`/`develop`, every pull request | gitleaks over the full history |
| `pr-conventions.yml` | every pull request | The branch name and target follow Gitflow, and every commit message is a Conventional Commit |
| `publish.yml` | pushes to `main` | `aspire do push` (images tagged with the commit, to GitHub's registry), then `aspire publish`, uploading the Compose file as an artifact; then, once `DEPLOY_HOST` is set, deploys it over SSH ([Deploying]({{< relref "guides/deploying#automatic-deploys" >}})) |

The `main` ruleset requires `Backend`, `Frontend`, `Gitflow branch`, `Conventional Commits` and `Secret scan`. A pull request into `main` that changes only one side gets the other check from a manual `workflow_dispatch` run on its branch.

## Project conventions
- **Pin every action to a commit SHA,** with a `# vX.Y.Z` comment, and keep that form when adding a `uses:` line; Dependabot updates both.
- **Never require a matrix job's name** in the ruleset (`.github/workflows/README.md`, Required checks).
- **Fix analyzer findings;** suppress one only in `.editorconfig` with a reason, or with a justified `[SuppressMessage]`, never a bare `#pragma`.
- **Never commit a credential.** If gitleaks flags one, rotate it first, then clean up.
- **Commit the generated files** that CI checks: `packages.lock.json`, `backend/openapi/v1.json`, `frontend/src/app/core/types/api-types.ts`.
- **Branches and commits:** `feature/…` from `develop`, `release/…` and `hotfix/…` per Gitflow; Conventional Commits with an imperative, lowercase description.

## Gotchas and limitations
- **CI runs on Linux only.** Cartly ships as Linux containers, so there are no Windows or macOS jobs, and `RuntimeIdentifiers` is `linux-x64`.
- **Line endings are LF everywhere** (`backend/.gitattributes`, `.editorconfig`). An editor that writes CRLF breaks CSharpier's check.
- **Exit code 8.** Microsoft.Testing.Platform fails a test project that runs no tests, so a filter that empties one (`--filter "Category!=RequiresDocker"` leaves the Aspire tests none) needs `--ignore-exit-code 8`.
- **The Backend job is slow,** mostly the Aspire tests (about a minute and a half) and the Playwright browser install. It trusts a development certificate and sets up Node 24 first, because the AppHost runs `npm ci` and `ng serve`.
- **Path filters skip jobs.** A pull request that touches only docs runs neither `Backend` nor `Frontend`; when a required check is missing, run its workflow by hand.

## Further reading
- `.github/workflows/README.md`: each workflow in detail, and the required checks.
- [Code analysis in .NET](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview), [CSharpier](https://csharpier.com/docs/About), [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management), [local tools](https://learn.microsoft.com/dotnet/core/tools/local-tools-how-to-use).
- [Gitflow](https://www.atlassian.com/git/tutorials/comparing-workflows/gitflow-workflow) and [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/).
- [Testing]({{< relref "stack/testing" >}}): the test projects CI runs.
