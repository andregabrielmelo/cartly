---
title: "ADR 021: Sharing lists with roles and invitation tokens"
weight: 210
---

# ADR 021: Sharing lists with roles and invitation tokens

## Status
Accepted.

**Update (no access service):** `ShoppingListAccess` and `ShoppingListAction` are gone. Each use case loads the list with `ShoppingListByIdSpecification` and checks for itself: someone not on the list gets 404 (`RoleOf`), and a member trying an owner-only action gets 403 (`IsOwnedBy`). The rules below still hold. The list's response no longer has `yourRole` or `people`: it has `owner` and `members`, whose users' names come with a read (GET) and are null in a write's response.

**Update (the simple list):** roles are Owner and Member: everyone a list is shared with changes its items, and only the owner manages the list (rename, delete, invite, remove people), so invitations no longer carry a role and the Editor/Viewer split is in the backlog. Making and hashing tokens moved out of the aggregate into `UseCases/Invitations/InvitationTokens`; `ListInvitation` keeps only the hash. The use case asks for the invitation email through the `IEmailNotificationService` port (UseCases), with an `InvitationEmailModel` that carries the token; Infrastructure's `EmailNotificationService` builds the link from `WebApp:Url`, renders the `InvitationEmail` template and sends it through the one `IEmailSender`. `IInvitationEmailSender` and `AccountLinks` are gone. Routes as in ADR 022.

## Context
A shopping list is often a household's: one person writes it, another shops. People need to share a list with someone, as an editor (who can change items and complete the trip) or a viewer, without the app ever revealing lists to people who weren't given them. The simple template has no outbox, no auditing and no background jobs, and its accounts are ASP.NET Core Identity's with email confirmation.

## Decision
- **Roles live on the list, not in Identity.** `ShoppingListRole` (Owner, Editor, Viewer) is a SmartEnum (ADR 019). The owner is the list's `OwnerId`; members are `ShoppingListMember` rows inside the `ShoppingList` aggregate (`shopping_list_members`, keyed by list and user, cascading from both), at most 50. No new permissions: access is resource-based, decided in the use cases.
- **One access check, on every request.** `ShoppingListAccess` loads the list and the caller's role and allows an action (`ShoppingListAction`): Read for any member, EditItems for owner and editors, Manage (metadata, lifecycle, sharing) for the owner. Someone without a role gets **404**, so a list's existence is never revealed; a member whose role doesn't allow the action gets **403**. Nothing about membership is cached, so a removed member loses access, history included, on their next request. Items they added or checked stay, and show as a former member's: names come only from current members (`ShoppingListDtoBuilder`).
- **Invitations are their own aggregate**, `ListInvitation` (`list_invitations`, cascading from the list):
  - The token is 32 bytes from `RandomNumberGenerator`, base64url. Only its SHA-256 hash is stored (unique), so it's shown once, in the create response, and a database leak leaks no working invitation.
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
