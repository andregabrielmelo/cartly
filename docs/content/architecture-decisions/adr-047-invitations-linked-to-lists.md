---
title: "ADR 047: Invitations don't know their list; the list links them"
weight: 470
---

# ADR 047: Invitations don't know their list; the list links them

## Status
Accepted. Decided on 2026-12-16. Amends [ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}}): the `ListInvitation` aggregate is now `Invitation`, without a list, and `ShoppingListInvitation` links the two. ADR 021's rules for tokens, limits, emails and answers stand. Amends [ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}}): the event that emails an invitation no longer names its list. Where older ADRs say `ListInvitation`, `ListInvitationErrors` and `ListInvitationCreatedEvent`, read `Invitation`, `InvitationErrors` and `InvitationCreatedEvent`.

## Context
`ListInvitation` mixed two things. Its token, expiry, uses, invitee and revocation are what any invitation has, and they change together under its own version. Which list it opens is a fact about the list, as who's on it is. The list aggregate held its members but knew nothing of its invitations.

Alternatives considered:
- **Keep `ListInvitation`.** One table and one cascade, but the aggregate is named for, and points at, something its rules never use.
- **Put the whole invitation inside the list.** Each use would go through the list, and a token is looked up without knowing the list.

## Decision
- **`Invitation` is an aggregate of its own** (`Core/Aggregates/InvitationAggregate`, table `invitations`): who made it, the invitee's email, the token's hash, expiry, uses, revocation and version. It never mentions a list.
- **`ShoppingListInvitation` is a child of `ShoppingList`** (`shopping_list_invitations`): the two ids and nothing else, like `ShoppingListMember`. `ShoppingList.AddInvitation` adds one and `HasInvitation` asks. An invitation belongs to one list (a unique index on `invitation_id`).
- **The limit of 20 open invitations is the list's** (`ShoppingList.MaxOpenInvitations`). Whether one is open is the invitation's state, so `CreateInvitationHandler` counts them.
- **Invitations are loaded only where they're needed.** `ShoppingListWithInvitationsSpecification` loads the list with its members and links, without items. `ShoppingListByIdSpecification`, which every item write uses, leaves the links out.
- **The email still follows the save (ADR 046).** `Invitation.Create` raises `InvitationCreatedEvent`, which carries the token but no list. `InvitationCreatedEventHandler` finds the list through its link (`ShoppingListByInvitationIdSpecification`), saved in the same save, so it's there when the event is dispatched.
- **Two use cases save two aggregates at once,** an exception to "a save never changes two aggregates": creating an invitation (it and its link) and accepting one (its use and the new member). Half of either would be wrong, and both are in one database.
- **Deleting a list deletes its invitations in the use case,** after the list, since no cascade reaches them through the link. If the second save fails, what stays behind opens nothing. Deleting a user deletes the invitations they made by cascade (`invited_by`); only a list's owner invites, so that covers their lists' invitations.
- **One migration, not two.** `SplitInvitationsFromLists` renames the table, copies each invitation's list to a link and drops the column. The deployment guide asks for migrations the previous release can run on, and this one isn't: invitations fail in the old release until the migration is reverted, while lists and items work. Keeping the old table name and a nullable column for a release wasn't worth it for that.

## Consequences
- The API doesn't change.
- **Inviting someone changes the list:** its version and `updatedAtUtc`. Two invitations racing for the last place now conflict (409), where both could be saved before. A client holding the list has to load it again before its next `If-Match`, which the list page does. Revoking and using an invitation don't change it, except that accepting adds a member, as before.
- **Rolling back past this release** means reverting the migration first (`dotnet ef database update 20261216002745_ShortenInviteeEmail`); its `Down` keeps the invitations.
- Links to expired and revoked invitations stay, as the invitations themselves do, and are loaded (two ids each) with the list when its invitations are managed.
- Something else that people are invited to can link an `Invitation` in the same way.
