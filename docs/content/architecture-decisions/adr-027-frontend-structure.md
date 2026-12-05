---
title: "ADR 027: Frontend structure"
weight: 270
---

# ADR 027: Frontend structure

## Status
Accepted.

## Context

The frontend had grown its own layout, one decision at a time:
- **`core/`** was split by topic (`core/auth`, `core/api`, `core/layout`, `core/theme`), so the layouts, which any page shows, sat next to the session.
- **`shared/`** mixed folders by kind (`shared/ui`, `shared/testing`) with folders by topic (`shared/data-table`, `shared/forms`).
- **Features** put their pages, components, services and models side by side (`features/shopping-lists/lists-page/`, `shopping-lists-service.ts`). `app.routes.ts` listed every page of every feature.
- **The shopping-list feature** had twelve components. Some only wrapped markup and passed events up (`list-totals`, `item-list`), and two pairs did one job (a create dialog and a settings dialog with the same fields; a share dialog around a share panel). Their names (`item-row`, `list-header`) didn't say which feature they belonged to.

Without a standard, each new file needed its own decision, and the answers drifted.

## Decision

Follow the structure of [Ismaestro/angular-example-app](https://github.com/Ismaestro/angular-example-app), a maintained example of a modern standalone Angular app:
- **`core/`** is what the app runs on, by kind: `constants`, `enums`, `interceptors`, `router` (guards and routing helpers), `services` (app-wide singletons), `types` (the generated API types and the problem details reader), and `providers` and `tokens` when there are any.
- **`shared/`** is what any feature can reuse, by kind: `components` (the layouts and header, the data table, the field errors, the reveal toggle), `validators` (`fieldErrorsFrom`), and `directives`, `pipes` and `types` when there are any. Spartan's generated `ui` and the spec helpers in `testing` stay there too.
- **Each feature** has a `{feature}.routes.ts` that `app.routes.ts` loads with `loadChildren`, and `pages`, `components`, `services`, `types`, `testing` and `validators` as it needs them, with a folder per component.
- **A component is named for its feature's entity and what it does** (`shopping-list-item-row`, `shopping-list-form-dialog`); a collection page is plural or `-list-page`, one entity's page `-detail-page`, an action's page the action's name.
- **A component is extracted** for an interaction, its own state, or a substantial part of a screen, never only to wrap markup. The shopping-list feature went from twelve components to eight: the totals and the item lists went back into the detail page, one form dialog creates and edits a list, and the share panel became the share dialog's content.

The rules, with the tree, are in `.github/instructions/frontend.instructions.md` (Project structure).

Where the example app differs, Cartly keeps its own choice:
- **File names without suffixes** (`auth-service.ts`, `user-list-page.ts`), Angular's current style guide, which the project already followed. The example app uses `.component.ts` and `.service.ts`.
- **`shared/ui`** stays where Spartan's CLI generates into (`components.json`, the `@spartan-ng/helm/*` paths), rather than becoming `shared/components/ui`.
- **No empty folders:** a folder of the structure appears with its first file, so the tree shows what exists.

## Alternatives

- **Keep the folders by topic** (`core/auth`, `shared/forms`). Fewer moves, but every new piece needed its own folder decision, and "where is the guard?" depended on knowing the topic someone chose.
- **Flat features,** pages and components side by side. Fine for three files; the shopping-list feature had sixteen entries, and the routed pages were hard to tell from their parts.
- **One component per piece of the screen,** as before. Smaller files, but components that only pass events through add inputs, outputs and specs without adding behavior.

## Consequences

- A new file has one place: what the app runs on, what features share, or its feature, then the folder for its kind.
- `app.routes.ts` holds only the layouts and one `loadChildren` per feature; a feature's pages, guards and parameters live in its routes file.
- Features never import from each other: a piece two features need moves to `shared/` or `core/`, and an API call belongs to the feature that makes it. The profile page's save moved from `UsersService` to the profile feature's `ProfileService`, and the invitation preview and accept from `ShoppingListsService` to the invitations feature's `InvitationsService`.
- `npm run lint` checks the structure (`scripts/check-structure.mjs`, beside the theme token check): the allowed folders, where components go and how they're named, imports between features, and empty folders. A rule the check doesn't cover, such as naming for the entity, is the reviewer's.
- The generated API types moved to `core/types/api-types.ts`, so `npm run api:generate`, the ESLint ignore, the CI staleness check and `scripts/BuildTestFormat.cs` follow the new path.
- Older ADRs and guides that name the earlier paths (`core/auth`, `shared/forms`) describe the code as it was then; the rules file and the frontend guide are current.
