---
title: "ADR 023: A folder per endpoint, one type per file"
weight: 230
---

# ADR 023: A folder per endpoint, one type per file

## Status
Accepted. It replaces the "one file per endpoint" layout of ADR 003; the rest of ADR 003 stands.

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
