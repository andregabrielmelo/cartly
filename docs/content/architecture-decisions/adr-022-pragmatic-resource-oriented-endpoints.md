---
title: "ADR 022: Pragmatic resource-oriented endpoints"
weight: 220
---

# ADR 022: Pragmatic resource-oriented endpoints

## Status
Accepted. It replaces the routes in ADRs 020 and 021, which stay as written.

**Update (the simple list):** completing, reopening, archiving, restoring and copying a list are gone with the simple list, so of the routes below only `/shopping-lists`, the item `PATCH { checked }`, the members `POST`, `DELETE …/members/me` and `POST /invitations/preview` remain. The design order still holds for anything that comes back from the backlog.

## Context
The first shopping-list API had an action route for almost every operation that wasn't CRUD:
- `POST /lists/{id}/complete`, `/reopen`, `/archive`, `/restore`, `/duplicate` and `/leave`;
- `POST /lists/{id}/items/{itemId}/check` and `/uncheck`;
- `POST /invitations/preview` and `/accept`.

A client had to learn each verb instead of guessing from resources and HTTP methods. The [Zalando RESTful API guidelines](https://opensource.zalando.com/restful-api-guidelines/) require verb-free URLs [141] and resources instead of actions [138]. Vinay Sahni's [pragmatic guide](https://www.vinaysahni.com/best-practices-for-a-pragmatic-restful-api) agrees, but accepts an action route when nothing maps sensibly. Following every rule mechanically would invent nouns that help no one, and turn non-idempotent operations into PUTs.

## Decision
- **API design follows [Designing the API]({{< relref "../guides/api-design" >}}).** Prefer resources. For an operation that isn't CRUD, try in order:
  1. a field changed with PATCH;
  2. a sub-resource with PUT and DELETE;
  3. a new resource in a related collection;
  4. only then an action route, recorded in the guide's exceptions.
- **The routes:**

  | Was | Now |
  |---|---|
  | `/lists…` | `/shopping-lists…`: a domain name [142] |
  | `POST …/items/{itemId}/check` and `/uncheck` | `PATCH …/items/{itemId} { checked }`: a field. The representation's `state` stays read-only, since the list's status decides between InCart and Purchased |
  | `POST …/archive` and `/restore` | `PUT` and `DELETE …/archival`: a sub-resource, idempotent |
  | `POST …/duplicate` | `POST …/copies`: creates a new list, 201 with its `Location` |
  | `POST …/leave` | `DELETE …/members/me` |
  | `POST /invitations/accept { token }` | `POST /shopping-lists/{id}/members { invitationToken }`: creates the caller's membership, 201 with its `Location`. The preview returns the `listId`; a token for another list is the same 404 as any unusable token |

- **Kept as action routes on purpose:**
  - **`POST …/complete` and `POST …/reopen`.** Completing takes parameters, needs an item in the cart, changes every item's state and may create a carry-over list. It isn't idempotent, so a PUT of a "completion" would misdescribe it.
  - **`POST /invitations/preview`.** The resource would be addressed by its secret token, which never goes in a URL (ADR 021).
- **Adding an item stays `POST …/items`** with a client-made id (ADR 020). A PUT that created or replaced a whole item would wipe another shopper's check and clash with the completed-list rules, and the add is already idempotent.

## Consequences
- Clients use fewer verbs: the same PATCH edits an item and checks it.
- A use case was folded in: checking is `UpdateShoppingListItemCommand.Checked`, so `SetShoppingListItemCheckedCommand` is gone.
- The `/auth/*` endpoints from the template are still action-shaped. Reviewing them is a task in `TODO.md`.
- The guide's exceptions list is the one place that explains each departure. A new action route without an entry there is a review finding.
