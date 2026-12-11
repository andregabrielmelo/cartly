---
title: "ADR 025: Spartan UI, a light and dark theme, and the frontend's UI patterns"
weight: 250
---

# ADR 025: Spartan UI, a light and dark theme, and the frontend's UI patterns

## Status
Accepted. Amended by [ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}): collections the API pages are sorted and searched by the API.

## Context

The Angular app had no UI library.
- **Every page set its own Tailwind palette classes** (`bg-blue-600`, `border-gray-300`), so the pages drifted apart and dark mode would have meant a `dark:` variant on every element.
- **There was no layout or top navigation:** "Edit profile", "Manage users" and "Log out" were buttons on the home page.
- **Collections were plain lists**, and creating, editing, sharing and confirming a delete were inline forms and toggles.
- **The add-item box only took a name.**

## Decision

- **Spartan** ([spartan.ng](https://www.spartan.ng)) provides the components.
  - **Brain** (`@spartan-ng/brain`, from npm) gives accessible behavior: focus, keyboard and ARIA, on Angular CDK.
  - **Helm** components (shadcn/ui-style Tailwind classes) are copied into `src/app/shared/ui` by its CLI (`ng g @spartan-ng/cli:ui <name>`, `components.json`), and imported as `@spartan-ng/helm/<name>` through `tsconfig.json` paths.
  - They're vendored: ESLint keeps their `hlm`/`brn` selectors through an override for that folder, and the accessibility rules still apply.

  Spartan supports the two latest Angular majors and needs Tailwind v4, which the app already uses.
- **Theme tokens, not colors.**
  - The theme is Spartan's neutral palette as CSS variables in `styles.css`, under `:root` and `:root.dark`.
  - Components use only token utilities (`bg-background`, `text-muted-foreground`, `bg-primary`, `text-destructive`). `npm run lint` fails on a palette class or a `dark:` variant outside `shared/ui` (`scripts/check-tokens.mjs`).
- **Light and dark, following the system:**
  - `ThemeService` follows `prefers-color-scheme` until the user toggles, then keeps the choice in `localStorage`.
  - `public/theme-init.js`, a same-origin script the CSP already allows, sets the class before Angular starts, so there's no flash.
  - A single toggle in the top bar, chosen over a System/Light/Dark menu for simplicity.
- **One layout** for signed-in pages, after GitHub's: a top bar with the logo (home), the app's sections, the theme toggle and a profile menu (edit profile, manage users, sign out). Account pages and the invitation page get a centered card.
- **Patterns:**
  - a page header with one primary action;
  - dialogs for create and edit;
  - alert dialogs for destructive actions;
  - toasts for success, with errors inline;
  - data tables (TanStack Table v9) for collections, with sorting, an empty state and row actions in a "…" menu;
  - lucide icons with labels.

  The rules are in `.github/instructions/frontend.instructions.md`.

## Alternatives considered

- **Angular Material:** complete, but its look and theming are Material's, harder to bend to a GitHub-like interface, and heavier than a few vendored components.
- **Hand-written Tailwind components:** no new dependency, but behavior such as focus trapping, menus and keyboard handling would have to be built and tested by us. Spartan's Brain already does it.
- **A plain `<table>` without TanStack:** simpler, but every page would sort and filter by hand. TanStack keeps that in one place (`shared/data-table`).

## Consequences

- **New dependencies:** `@spartan-ng/brain`, `@angular/cdk`, `@ng-icons/*`, `@tanstack/angular-table`, `tw-animate-css`, `cn` and `class-variance-authority`, plus the dev-only CLI. Updating Helm components is a re-generate, reviewed like any change.
- **Overlays render outside a component's host,** so specs look for dialogs, menus and toasts in `document`.
- **A screen that follows the rules works in both themes** with no extra code. One that uses palette colors fails the lint.
