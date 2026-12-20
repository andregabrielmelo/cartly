---
title: "ADR 021: Sharing lists with roles and invitation tokens"
weight: 210
---

# ADR 021: Sharing lists with roles and invitation tokens

## Status
Accepted. Superseded in part by [ADR 037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}): roles are Owner and Member, invitations carry no role, and each use case checks access itself (no `ShoppingListAccess`). Since the code moved on: tokens are made and hashed by `UseCases/Invitations/InvitationTokens`, the invitation email goes through the `IEmailNotificationService` port, and the list's response has `owner` and `members` (names filled in by reads only) instead of `yourRole` and `people`. Routes as in [ADR 022]({{< relref "architecture-decisions/adr-022-pragmatic-resource-oriented-endpoints" >}}). The rules below still hold. Amended by [ADR 047]({{< relref "architecture-decisions/adr-047-invitations-linked-to-lists" >}}): the aggregate is `Invitation`, which doesn't know its list; the list links it through `ShoppingListInvitation`.

**Update (who emails it):** since [ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}}), `ListInvitationCreatedEventHandler` (Core) emails an invitation after the save, and the response no longer says `emailSent`: the owner always gets the link.

**Update (keyed token hashing):** `InvitationTokens` is gone. `CreateInvitationHandler` makes the token itself (32 bytes from `RandomNumberGenerator`, `Base64Url`), and every use case hashes through the `ITokenHasher` port (UseCases), implemented by Infrastructure's `HmacTokenHasher`: HMAC-SHA256 under `TokenHashing:Key`, a secret of at least 32 bytes validated at startup, passed by the AppHost's `token-hashing-key` parameter like the JWT key. The stored hash is still 32 bytes, unique, and looked up by equality.
- **Why keyed:** with plain SHA-256, a copy of the database alone could confirm a token found elsewhere (in a chat or an email) and tell which list it opens. With the key held outside the database, a leak of one isn't enough. No salt or slow hash is needed: the token is 256 random bits, so there's nothing to precompute or guess.
- **Why a port:** the key is configuration that Infrastructure owns, so hashing now sits on a boundary (design decisions, When To Abstract), as ASP.NET Core Identity keeps `IPasswordHasher<TUser>` and its Data Protection token providers behind interfaces. Generating the token stays plain BCL code in the handler, with nothing to swap. Duende IdentityServer puts generation behind `IHandleGenerationService` and hashes with a static `Sha256()`. Cartly doesn't need a chosen token in tests, so it does neither.
- **Lookup:** the invitation is found by an index lookup on the hash, never by comparing secrets in code, so its timing doesn't depend on how much of a guess is right. Every unusable token (unknown, expired, revoked, used up, for another or a deleted list) is still the one 404.
- **Rotating the key** makes every open invitation unusable (it expires within 30 days, and its owner can revoke it to free a place under the limit of 20), and so did shipping this change, since earlier invitations were stored under plain SHA-256. A key generated per run in Development has the same effect on each restart. Keep the key the same on every instance.

## Context
A shopping list is often a household's: one person writes it, another shops. People need to share a list with someone, as an editor (who can change items and complete the trip) or a viewer, without the app ever revealing lists to people who weren't given them. The simple template has no outbox, no auditing and no background jobs, and its accounts are ASP.NET Core Identity's with email confirmation.

## Decision
- **Roles live on the list, not in Identity.** `ShoppingListRole` (Owner, Editor, Viewer) is a SmartEnum (ADR 019). The owner is the list's `OwnerId`; members are `ShoppingListMember` rows inside the `ShoppingList` aggregate (`shopping_list_members`, keyed by list and user, cascading from both), at most 50. No new permissions: access is resource-based, decided in the use cases.
- **One access check, on every request.** `ShoppingListAccess` loads the list and the caller's role and allows an action (`ShoppingListAction`): Read for any member, EditItems for owner and editors, Manage (metadata, lifecycle, sharing) for the owner. Someone without a role gets **404**, so a list's existence is never revealed; a member whose role doesn't allow the action gets **403**. Nothing about membership is cached, so a removed member loses access, history included, on their next request. Items they added or checked stay, and show as a former member's: names come only from current members (`ShoppingListDtoBuilder`).
- **Invitations are their own aggregate**, `ListInvitation` (`list_invitations`, cascading from the list):
  - The token is 32 bytes from `RandomNumberGenerator`, base64url. Only its hash is stored (unique; HMAC-SHA256 since the keyed-hashing update above), so it's shown once, in the create response, and a database leak leaks no working invitation.
  - The link is `/invite#t={token}`: in the fragment, which browsers never send to a server, so it stays out of server and proxy logs and `Referer`. The invite page moves it to `sessionStorage`, takes it out of the address, and sends a signed-out visitor through sign-in and back.
  - An email invitation is single use and only for that address: it's accepted only by a user whose **confirmed** Identity email matches (case-insensitive, `IIdentityService.GetUserAsync`), otherwise 403. A link invitation allows 1–20 uses. Both last 1–30 days (7 by default), and a list has at most 20 open ones.
  - Preview and accept are `POST /invitations/preview|accept { token }`, never a `GET`, so link previews and prefetching can't use one. Every token that can't be used (unknown, expired, revoked, used up, or for a deleted list) gets the same 404, so answers can't be used to probe tokens. Accepting is idempotent: someone already on the list keeps their role and doesn't use the invitation.
  - One save uses the invitation and adds the member. The invitation's `xmin` (as in ADR 020) makes two people racing for its last use conflict; the loser retries, finds it used up, and gets 404.
  - The `invitations` rate limit (20 per minute per user, `RateLimiting:InvitationPermitLimit`) covers create, preview and accept.
- **Email without an outbox.** The create use case saves the invitation, then emails the link through a Core port, `IInvitationEmailSender` (Infrastructure: `InvitationEmailSender`, with `AccountLinks:ClientUrl` and `AccountLinks:InvitePath`). A failed send is logged without the token and returned as `emailSent: false`; the owner still has the link to share another way. The token is never logged.

## Consequences
- Lists the caller can see are the ones they own or are a member of (`GET /lists?ownership=all|mine|shared`); the history tags shared ones with their owner's name.
- Ownership can't be transferred, and the owner can't leave (deleting the list is the way out); both are in the backlog.
- An email invitation whose email failed is still valid until it expires or is revoked.
- Real time (roadmap Phase 3) will push "the list changed" to members; until then a member sees changes on the next load.
