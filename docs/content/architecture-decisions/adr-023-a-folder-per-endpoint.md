---
title: "ADR 023: A folder per endpoint, one type per file"
weight: 230
---

# ADR 023: A folder per endpoint, one type per file

## Status
Accepted. Supersedes in part [ADR 003]({{< relref "architecture-decisions/adr-003-fastendpoints-mediator" >}}): its one-file-per-endpoint layout. The rest of ADR 003 stands.

## Context
Each endpoint's request, validator, response and mapper lived in the endpoint's file. As the shopping lists grew, that meant:
- files with up to nine types (`MemberEndpoints.cs`);
- requests and validators shared between endpoints (`ItemRequest`, `InvitationTokenRequest`);
- base classes that several endpoints inherited (`StatusEndpoint`, `SetItemCheckedEndpoint`).

A change to one endpoint's input could silently change another's, and a type was hard to find from its name.

## Decision
- **Each endpoint has a folder,** `Web/Endpoints/<Feature>/<Endpoint>/`, with the namespace `Cartly.Web.Endpoints.<Feature>.<Endpoint>`. The folder holds the endpoint and its own request, validator and, when it needs them, response and mapper.
- **Avoid more than one type per file;** name the file after its type. A second type is fine only when it can't be used on its own. This is a guideline, so no test enforces it.
- **Each endpoint has its own request and validator,** never shared with another endpoint, and endpoints don't inherit from each other.
- **Types several endpoints return stay at the feature level,** one per file: `ShoppingListRecord`, `ShoppingListItemRecord`, `InvitationRecord`, `UserRecord`. So do shared helpers such as `ShoppingListRules`.

## Consequences
- More, smaller files. A type's file and folder follow from its name.
- Endpoints with the same input still each declare it, which is a little repetition, but each can change on its own.
- OpenAPI operation ids include the namespace, so they changed with the move. Schema names did not, and the Angular app uses only those.

## Update: folders by aggregate (2026-12-05)
The folders now follow the aggregates, the same way in UseCases and Web:
- **A top-level folder per aggregate root** (`Users`, `ShoppingLists`, `Invitations`), or per feature without one (`Authentication`).
- **One flat verb+noun folder per use case inside it,** named after its command or query without the suffix: `ShoppingLists/AddShoppingListItem/` holds `AddShoppingListItemCommand`, and `Web/Endpoints/ShoppingLists/AddShoppingListItem/` holds `AddShoppingListItemEndpoint`. The endpoint class is `<Folder>Endpoint`.
- **No sub-folders for the aggregate's children:** an item or a member is part of the list, so `ShoppingLists/Items/Add` became `ShoppingLists/AddShoppingListItem`, and `Members/Remove` became `RemoveMember`.
- **The same name in both layers** for the same operation. Accepting an invitation creates a membership of the list, so it's `ShoppingLists/AddMember` in both (its command was `AcceptInvitationCommand`); `Invitations` stays its own folder, since `ListInvitation` is its own aggregate.
- **Routes don't change:** folders follow the aggregate, URLs follow the resources.

Request, response, record and DTO type names stayed, so the OpenAPI schema names didn't change; the operation ids did again, with the namespaces.
