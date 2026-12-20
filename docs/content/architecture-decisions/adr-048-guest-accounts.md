---
title: "ADR 048: Visitors can try Cartly as a guest"
weight: 480
---

# ADR 048: Visitors can try Cartly as a guest

## Status
Accepted. Decided on 2026-12-20. Amends [ADR 011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}}): there is a third role, `Guest`, and a permission that members have, `invitations:email`. Amends [ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}}): there is a `guests` rate-limit policy.

## Context
Cartly is a portfolio project as well as an app. Until now nobody could see anything without registering and confirming an email, and someone deciding in a minute whether a project is worth a closer look won't do that. Seeing it also means seeing it with data in it: an empty list shows none of the totals, units or sharing.

Letting anyone in with one click raises three questions. What stops someone filling the database? What stops someone using Cartly to send email to addresses they choose? What happens to the data afterwards?

Alternatives considered:
- **One shared demo account** with its password on the sign-in page. Less code, but every visitor sees and edits the same lists. One visitor can delete or rename them for the next, two at once get 409s, and the data needs a reset job anyway. The account would also have to be barred from changing its password and email.
- **Both a shared account and guests.** Two ways in to explain and test, for nothing guests don't already give.
- **A read-only demo** (screenshots, or a list anyone can view). It shows the result but not the app: adding an item and watching the totals change is the point.
- **Hangfire for the cleanup,** as the full template does for its background jobs. It brings a schema, a dashboard, packages and retries for one hourly delete that is harmless to repeat or skip.

## Decision
- **"Try it as a guest" makes a throwaway account per visitor.** `POST /auth/guest` (anonymous, `Web/Endpoints/Guests/Create`) sends `CreateGuestCommand`. Its handler makes two accounts in the new `Guest` role, the visitor ("Guest") and a made-up friend ("Maria Souza"). It saves two sample lists between them (`GuestSampleLists`) and signs the visitor in with the usual cookie (204). It's an `/auth` action route like `login`, because what the client gets is a session, not a resource it addresses again.
- **The sample lists show the features.** "Weekly groceries" is owned by the guest and shared with the friend. It has items in pieces, packs, kilograms, grams and liters, unit prices, notes, an unpriced item, and four items in the cart, some checked "by Maria Souza". "Saturday barbecue" is owned by the friend and shared with the guest. Both are in BRL and built through the aggregate's methods, so they follow its rules.
- **Guest accounts can't be signed into any other way.** `IIdentityService.CreateGuestAsync` gives each account an address at `guest.invalid` (reserved by RFC 2606, so nothing is ever delivered there), marks it confirmed, and gives it no password. The account and its role are saved in one transaction, inside the retrying execution strategy, so no guest exists outside the role that gets it deleted.
- **Guests can't make Cartly send email.** Inviting by email is now a permission, `invitations:email`. `Member` has it, `Admin` has every permission, and `Guest` has none. `CreateInvitationHandler` refuses an email invitation without it with a 403 (`ShoppingListErrors.EmailInviteNotAllowed`); links still work. The share dialog hides the email form when `GET /users/me` lists no such permission. A guest has no password to reset, and their own address goes nowhere. So the only email a guest could cause was an invitation, and they can't send one.
- **Creating guests is limited twice.** The `guests` policy allows 3 per client address per hour (`RateLimiting:GuestPermitLimit` and `GuestWindow`). Partitioning is the same as the other policies, so `X-Forwarded-For` counts only from known proxies. Across all addresses, at most `GuestConstants.MaxAccounts` (1,000) guest accounts may exist. Past that, `GuestErrors.TooManyGuests` is a 503 until the cleanup frees room. Together they bound what a flood of guests can store, and what one cleanup has to delete.
- **Guests are deleted after 24 hours, by the database's cascades.** `DeleteExpiredGuestsJob` (`Infrastructure/Jobs`) is a `BackgroundService` with a `PeriodicTimer` on the app's `TimeProvider`. Every hour it sends `DeleteExpiredGuestsCommand` in a scope of its own. The handler finds the guest profiles created more than `GuestConstants.Lifetime` ago and deletes them. The existing cascades take their accounts, their lists with items, members and invitation links, their places on other lists, and the invitations they made. A failed run is logged and the next one tries again. Two runs racing (two API replicas, say) at worst make one of them fail with a concurrency error, which is logged.
- **The app says so.** `GET /users/me` has `guestExpiresAt`: the profile's creation plus the lifetime for a guest, `null` otherwise. Its cached result changed shape, so its key is now `GetCurrentUserQuery-v3-{id}`. A banner under the top bar shows the time, with "Sign out and create an account". The sign-in page explains what a guest gets next to the button.

## Consequences
- A visitor sees the app with data in it in one click, and nothing they do reaches anyone else. A guest can still invite a registered user by link. That user then loses the list when the guest is deleted, as with any list whose owner deletes their account.
- **Registered members get a permission they didn't have.** Sessions started before the release get it at their next security stamp check (30 minutes), and bearer tokens when they're next issued (15 minutes). Until then, an email invitation from such a session is refused with the guest's message. The migration `AddGuestRole` seeds the role.
- Guests appear in the admin's user list, with their made-up addresses, until they expire.
- The expiry is measured from the profile's `created_at_utc`, which Postgres sets (`now()`), against the app's clock. In production they agree. Tests that move `factory.Time` can't age a guest that way, so `DeleteExpiredGuestsJobRunOnce` moves the row's creation back instead.
- A guest that can't be finished (the second account or the lists fail to save) leaves accounts in the `Guest` role behind. The cleanup deletes them on schedule like any other.
- Cartly now has one background job. Another recurring job should be weighed against the full template's Hangfire setup before copying this one.
