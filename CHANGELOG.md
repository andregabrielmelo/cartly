# Changelog

All notable changes to Cartly are documented here. Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- Emails go through a RabbitMQ queue: requests no longer wait for SMTP, and a failed email is tried again for about half an hour before it's set aside. Messages are encrypted (ADR 049). The Compose file has a new `messaging` service and `.env` a new `MESSAGING_PASSWORD`.
- Azure Container Apps as a second deployment target: `Deployment:Target=azure` publishes the same AppHost to Azure, with a managed Postgres (ADR 050). The Compose deployment is unchanged.
- Shopping lists (roadmap Phase 1), kept simple: lists with an optional store, items with an optional note, quantity and unit, and a price per unit with the line total calculated as on a receipt; checking items as they go in the cart; the list's total and cart total. Budgets, completed trips and their history, archiving, "shop again", currencies, categories and reordering are in the backlog. API under `/shopping-lists`, designed around resources with a few deliberate action routes (ADR 022), one folder per endpoint (ADR 023); pages at `/lists` and `/lists/:id`.
- Optimistic concurrency for lists: the row's `xmin` as a strong ETag, `If-Match` on list changes (412 when stale), retries for item changes, and a lost race answered with 409 by one middleware (ADR 020).
- Domain enums stored by name, SmartEnums for the currency and units, application-made UUIDv7 ids (ADR 019), and an item's quantity and price stored whole as EF Core complex types.
- Sharing (roadmap Phase 2): an owner and members who edit the list together, invitations by email or link (token kept only as a hash, link token in the URL fragment, email ones bound to the confirmed address), preview and accept, revoke, remove members and leave; a share panel and the `/invite` page (ADR 021).
- One email sender with a template per kind of email, links from `WebApp:Url`, and design principles (KISS, YAGNI, DRY, SOLID, CQS) in `AGENTS.md` and `docs/content/architecture/principles.md`.
- Project started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`.

### Changed

- The toaster loads once the browser is idle (`@defer`), which takes the initial bundle from 551 kB to 490 kB, under its 500 kB budget.
- Test projects run one at a time (`--max-parallel-test-modules 1`), so no container starts while the browser test signs in, and `BuildTestFormat.cs` prints each failed test.

[Unreleased]: https://github.com/andregabrielmelo/cartly/commits/main
