---
title: "The frontend"
weight: 65
---

# The frontend

## Overview
The web app is [Angular](https://angular.dev/) 22 with standalone components and signals, in `frontend/`. Around it:

| Tool | What it does in Cartly |
|---|---|
| [Spartan](https://www.spartan.ng/) | Accessible components (dialogs, menus, tables, toasts) generated into the app's own code, on Angular CDK and Spartan's headless `brain` |
| [Tailwind CSS](https://tailwindcss.com/) 4 | Styling, through the theme's tokens only |
| [ng-icons](https://ng-icons.github.io/ng-icons/) | Icons, from the [lucide](https://lucide.dev/) set |
| Signal Forms (`@angular/forms/signals`) | Every form: a signal model, a schema of validators with their messages |
| [TanStack Table](https://tanstack.com/table/latest/docs/framework/angular/angular-table) | The table behind every collection, wrapped in `data-table` |
| [openapi-typescript](https://openapi-ts.dev/) | The API's types, generated from the committed OpenAPI document ([OpenAPI]({{< relref "stack/openapi" >}})) |
| [Vitest](https://vitest.dev/) with jsdom | The specs, run by Angular's unit-test builder |
| [ESLint](https://eslint.org/) with angular-eslint and typescript-eslint, plus two checks of Cartly's own | Linting: type-aware rules, theme tokens only, the folder structure |
| [Prettier](https://prettier.io/) | Formatting of TypeScript, HTML and CSS |

It runs on Node 24, and the lock file is npm 12's (`packageManager` in `frontend/package.json`).

## Why Cartly uses it
- **Spartan and Tailwind** give accessible components whose code Cartly owns and restyles, and a theme that switches between light and dark by itself, as long as screens use only its tokens ([ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}})).
- **Signal Forms** keep a form's value, validation and errors in signals, with the messages next to the rules, and put a 400's field errors under their fields ([ADR 026]({{< relref "architecture-decisions/adr-026-signal-forms" >}})).
- **TanStack Table** handles sorting, filtering, selection and paging, with the API doing the work for collections it pages ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})).
- **The layout** of `core/`, `shared/` and one folder per feature follows Ismaestro/angular-example-app ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}})).

## Configuration
- **The app:** `frontend/src/app/app.config.ts` (the router with input binding, HttpClient with the interceptor and the antiforgery header, the startup token fetch, Spartan's overlays) and `frontend/src/app/app.routes.ts`.
- **The build:** `frontend/angular.json`. The dev server sends the app's CSP (`serve.options.headers`) so a violation shows up locally, critical CSS inlining is off because its `onload` handler breaks under that CSP, and `test` uses `@angular/build:unit-test` with `frontend/vitest-base.config.ts` (a 15-second timeout) and `frontend/src/test-setup.ts` (what jsdom lacks).
- **The proxy:** `frontend/proxy.conf.mjs` sends `/api` to the API over HTTPS ([The frontend guide]({{< relref "guides/frontend#reaching-the-api" >}})).
- **Spartan:** `frontend/components.json` tells its CLI where generated components go (`src/app/shared/ui`) and their import alias (`@spartan-ng/helm`); `frontend/tsconfig.json` maps each `@spartan-ng/helm/<name>` to its folder.
- **The theme:** `frontend/src/styles.css` defines the tokens for light and `.dark`, and `frontend/public/theme-init.js` applies the saved or system theme before Angular starts.
- **Lint and format:** `frontend/eslint.config.js`, `frontend/scripts/check-tokens.mjs`, `frontend/scripts/check-structure.mjs` and `frontend/.prettierrc`.

`frontend/src/app/app.config.ts`:
```ts
provideRouter(routes, withComponentInputBinding()),
provideHttpClient(
  withInterceptors([authInterceptor]),
  // The API's antiforgery cookie and header (AntiforgeryConfigurations): HttpClient sends the
  // token on every same-origin request that isn't GET or HEAD.
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
),
// A token for whoever is signed in when the app starts (a session survives a reload).
provideAppInitializer(() => inject(AuthService).fetchAntiforgeryToken()),
```

## Usage in Cartly
**Commands,** from `frontend/`:

```bash
npm ci
npm start              # ng serve, proxying /api to the API
npm run test           # Vitest, once
npm run lint           # ESLint, then the token and structure checks
npm run format:check   # Prettier
npm run build
npm run api:generate   # the API types, from backend/openapi/v1.json
```

Run under the AppHost, Aspire runs `npm ci` and `npm start` itself, over HTTPS with the development certificate.

**A Spartan component** is added with its CLI, `ng g @spartan-ng/cli:ui <name>`, which writes it into `src/app/shared/ui/<name>` and adds its path to `tsconfig.json`. Screens import it as `@spartan-ng/helm/<name>`. The generated code is Cartly's to change; the token and structure checks skip it.

**Only services call the API.** ESLint refuses an `HttpClient` import anywhere but a `*-service.ts` file or a spec:

`frontend/eslint.config.js`:
```js
'no-restricted-imports': [
  'error',
  {
    paths: [
      {
        name: '@angular/common/http',
        importNames: ['HttpClient'],
        message:
          'Use HttpClient only in a feature service (*-service.ts) and call that service instead.',
      },
    ],
  },
```

**The theme's tokens** are the only colors: `bg-background`, `text-muted-foreground`, `bg-primary`, `text-destructive`. `check-tokens.mjs` fails on a Tailwind palette color (`bg-blue-500`) or a `dark:` variant, because the tokens already switch with the `.dark` class on `<html>`. `ThemeService` follows `prefers-color-scheme` until the user picks a theme, then keeps it in `localStorage`.

**The structure** is checked by `check-structure.mjs`: `core/`, `shared/` and each feature hold only their allowed kinds of folders, a component's file is named after its folder, no feature imports another, and no folder is empty.

**Tables, dialogs, forms and errors** have worked examples in [The frontend guide]({{< relref "guides/frontend" >}}).

## Project conventions
- **Standalone components with signals,** `ChangeDetectionStrategy.OnPush`, `input()`/`output()`, `inject()`, and the built-in control flow (`@if`, `@for`).
- **Generated components stay in `shared/ui`,** and everything else follows ADR 027's tree: `core/` for what the app runs on, `shared/` for what features reuse, `features/<feature>/` for the rest.
- **Types come from the API,** as `ApiSchema<'Name'>` aliases in the feature's `types/`, never hand-written.
- **Forms are Signal Forms,** never reactive forms; errors show through `<app-field-errors>`, and a 400's field errors through `fieldErrorsFrom`.
- **Other failures show the API's message,** `problemMessage(error, '<fallback>')`; the status decides what a page does, never the text.
- **Specs live next to their files,** and find dialogs and toasts in `document` with the helpers in `shared/testing`.
- **Format before committing:** `npm run format`. CI runs `format:check`, `lint`, `test` and `build`.

The full rules are in `.github/instructions/frontend.instructions.md`, and the summary in [The frontend guide]({{< relref "guides/frontend#conventions" >}}).

## Gotchas and limitations
- **npm 12's lock file.** `package-lock.json` is written by npm 12; an older npm rewrites it. The production image builds on `node:24-slim` for the same reason.
- **Inline scripts are blocked.** The CSP allows scripts only from the app's own origin, so no inline `<script>`, no `onclick=` attributes and no `eval`. A third-party host goes into the matching CSP directive, in `angular.json` and on the gateway ([The gateway]({{< relref "stack/gateway" >}})).
- **jsdom isn't a browser.** `src/test-setup.ts` stubs what Spartan's overlays need and jsdom lacks; a spec that needs layout or real scrolling belongs in a Playwright journey instead.
- **The first spec of a file is slow** while TestBed compiles Spartan's components, which is why the timeout is 15 seconds rather than Vitest's 5.
- **Resources load asynchronously.** A page that loads through `rxResource` needs `TestBed.tick()` before its request can be expected, and `await fixture.whenStable()` after it's flushed.

## Further reading
- [Angular](https://angular.dev/overview), [Signal Forms](https://angular.dev/guide/forms/signals/overview), [unit testing with Vitest](https://angular.dev/guide/testing).
- [Spartan](https://www.spartan.ng/documentation/introduction), [Tailwind CSS](https://tailwindcss.com/docs), [TanStack Table for Angular](https://tanstack.com/table/latest/docs/framework/angular/angular-table).
- [Ismaestro/angular-example-app](https://github.com/Ismaestro/angular-example-app), the layout Cartly follows.
- [The frontend guide]({{< relref "guides/frontend" >}}): reaching the API, tables, dialogs and errors, with examples.
