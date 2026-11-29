# Changelog

All notable changes to Cartly are documented here. Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- Shopping lists (roadmap Phase 1): lists with items, categories, quantities and units, prices per unit or per line, totals and a budget; completing a trip on the day shopped, with the items not bought carried to a new list; corrections to prices after a trip; reopen, archive, restore, delete and "shop again"; the history of completed trips. API under `/lists`, pages at `/lists` and `/lists/:id`.
- Optimistic concurrency for lists: the row's `xmin` as a strong ETag, `If-Match` on list changes (412 when stale), and retries for item changes (ADR 020).
- Domain enums stored by name, SmartEnums for the currency and units, and application-made UUIDv7 ids (ADR 019).
- Sharing (roadmap Phase 2): members as editors or viewers, invitations by email or link (token kept only as a hash, link token in the URL fragment, email ones bound to the confirmed address), preview and accept, revoke, change roles, remove members and leave; a share panel, the `/invite` page and a mine/shared filter on the lists page (ADR 021).
- Project started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`.

[Unreleased]: https://github.com/andregabrielmelo/cartly/commits/main
