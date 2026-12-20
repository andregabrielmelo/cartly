# Contributing

Cartly manages shopping lists for trips to the supermarket: items with quantities, units and prices, the list's running total, and lists shared with other people and edited together. It runs at [cartly.andremelo.me](https://cartly.andremelo.me); the [README](../README.md) describes it, the [roadmap](../docs/content/product/roadmap.md) says what's built and what's next, and the [backlog](../docs/content/product/backlog.md) holds ideas for later. Bug reports, ideas and pull requests are welcome.

## Reporting a bug or suggesting a feature

Check the roadmap, the backlog and the open issues first: it may already be planned or reported.

A bug report says:

- where it happened: the live site or a local run (and which commit)
- the steps that lead to it, what you expected, and what happened instead
- for something in the app's pages, the browser and device

Never paste passwords, tokens, cookies or the links from Cartly's emails (they carry sign-in and invitation codes).

## Security issues

Report a vulnerability privately, never in a public issue: use **Security → Report a vulnerability** on the repository.

## Setting up

[Getting Started](../docs/content/getting-started.md) lists the prerequisites (.NET 11, Node 24, Docker or Podman, a trusted development certificate) and the dev container that has them all. Then, from `backend/`:

```bash
dotnet run --project src/Cartly.AppHost
```

## Making a change

- Follow [AGENTS.md](../AGENTS.md). It is written for coding agents, but its rules (layer boundaries, endpoint and use case shape, tests, the done-means checklist) apply to every change.
- The [guides](../docs/content/guides/) show how to build things: [how the project fits together](../docs/content/guides/project-map.md), [adding a feature](../docs/content/guides/adding-a-feature.md), [designing the API](../docs/content/guides/api-design.md) and [common tasks](../docs/content/guides/cookbook.md).
- A significant decision (a new library, pattern or structural change) gets an [ADR](../docs/content/architecture-decisions/process.md).
- Update the docs the change affects: `docs/content/`, `AGENTS.md`, `CLAUDE.md`.

Before opening a pull request, run every CI check locally from the repository root:

```bash
dotnet scripts/BuildTestFormat.cs
```

It prints a pass/fail summary; `--no-docker` skips the tests that need Docker, and `--backend` or `--frontend` runs one side. To fix formatting, run `dotnet csharpier format .` in `backend/` and `npm run format` in `frontend/`. After changing an endpoint, request or response, run `scripts/export-openapi.sh` and then `npm run api:generate` in `frontend/`, and commit `backend/openapi/v1.json` and `frontend/src/app/core/types/api-types.ts`; CI fails when either is stale.

## Branching: Gitflow

Cartly follows [Gitflow](https://www.atlassian.com/git/tutorials/comparing-workflows/gitflow-workflow):

| Branch | Branched from | PR into |
|---|---|---|
| `feature/<short-kebab-name>` | `develop` | `develop` |
| `release/<version>` | `develop` | `main` (tagged), then back into `develop` |
| `hotfix/<short-name>` | `main` | `main` (tagged), then back into `develop` |

`main` holds released history only, and `develop` is the integration branch. Never commit to either directly. Dependabot PRs target `develop`.

## Commits: Conventional Commits

Every commit message follows [Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/): `<type>[(scope)][!]: <description>`, for example `feat(frontend): show the cart total` or `fix(auth): handle an expired session`.

- Types: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, `revert`.
- The scope is optional and names the area touched: `backend`, `frontend`, `auth`, `apphost`, `docs`, `ci`, and so on.
- Write the description in the imperative mood, lowercase, with no trailing period. Mark breaking changes with `!` and a `BREAKING CHANGE:` footer.
- Prefer several small commits, each of which builds, over one large one.

The [PR Conventions](workflows/pr-conventions.yml) workflow checks both rules on every PR: the branch name against its target, and every non-merge commit subject. To fix a rejected commit message, reword it with `git rebase -i` and force-push.

## Pull requests

- Keep a PR to one change: a bug fix, a feature, a doc update, a workflow tweak.
- Open feature PRs into `develop`, from a `feature/*` branch.
- Say what changed and why, and which commands you ran with their results.

A PR into `main` can merge once its required checks pass: `Linux CI` (the backend), `Frontend CI` and the PR Conventions checks, `Gitflow branch` and `Conventional Commits`. The build workflows run only when their side changed, so for a PR into `main` that doesn't touch the backend or the frontend, run Backend Build or Frontend Build by hand on its branch (Actions → the workflow → Run workflow). See [Required checks](workflows/README.md#required-checks).
