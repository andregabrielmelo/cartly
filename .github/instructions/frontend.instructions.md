---
applyTo: "frontend/**"
---

# Frontend instructions

These extend [`AGENTS.md`](../../AGENTS.md). The general Angular guidelines are in [`docs/content/best-practices.md`](../../docs/content/best-practices.md#angular). For a complete feature (model, service, page, route and specs), see step 8 of [Adding a feature, step by step](../../docs/content/guides/adding-a-feature.md#8-frontend-the-angular-feature).

## Structure

- `core/`: app-wide singletons. Today this is the session (`core/auth/`): `AuthService`, `CurrentUserService`, `authGuard`, `permissionGuard` and `authInterceptor` (on a 401 while signed in, forgets the user and sends them to sign in).
- `shared/`: what more than one feature genuinely reuses, and nothing else. `shared/ui/` holds Spartan's Helm components, vendored by its CLI (see UI below); `shared/data-table/` the table wrapper the collection pages share; `shared/testing/` helpers that specs share (left out of the app build by `tsconfig.app.json`).
- `features/<feature>/`: everything a feature owns, meaning its pages, its `<feature>-service.ts` (HTTP), its `<feature>-model.ts` (API types) and its routes. Model new features on `features/users/`.
- File names are hyphenated, with one concept per file. A component's `.ts`, `.html`, `.css` and `.spec.ts` sit side by side.

## HTTP and authentication

- Components never inject `HttpClient` (ESLint enforces this outside `*service.ts`). API calls live in the feature's service, which returns `Observable`s and uses relative `api/...` URLs. The dev server proxies them to the API (`proxy.conf.mjs`), so there is no base URL and no CORS.
- API request and response types come from the OpenAPI document. Alias them in the feature's model file (`export type UserRow = ApiSchema<'UserRecord'>`) instead of writing interfaces by hand, and never edit `core/api/api-types.ts`; regenerate it with `npm run api:generate`.
- `AuthService` owns the session, which is an HttpOnly cookie the app can't read: the browser sends it with every same-origin request. Signed in means `CurrentUserService` loaded a profile (`ensureSession()`). Never store a credential (in `localStorage` or anywhere), and never add an `Authorization` header. HttpClient sends the antiforgery token (`XSRF-TOKEN` cookie as `X-XSRF-TOKEN`, `withXsrfConfiguration` in `app.config.ts`); keep it on, and call `fetchAntiforgeryToken()` after anything that changes who is signed in, as `login()` does.
- Account flows that don't change the session (confirm email, resend, forgot and reset password) live in `features/auth/account-service.ts`; their pages read the emailed link's query parameters as component inputs (`withComponentInputBinding`). A 429 means the API's rate limit: tell the user to wait, don't retry.
- `authGuard` and `permissionGuard` only shape the UI. The API enforces every permission itself, so never rely on a guard for security.
- Never put secrets or environment-specific URLs in frontend code.

## Components and state

- Standalone components only. Use `inject()` in field initializers instead of constructor injection.
- Keep state local first, using `signal()`. When a few components share state, a service exposes it read-only through `computed()`. Don't add NgRx or another global store for trivial state.
- Use the native `@if`/`@for` control flow and `[class]`/`[style]` bindings instead of `NgClass`/`NgStyle`.

## UI (ADR 025)

The UI is built from [Spartan](https://www.spartan.ng): its Brain primitives (`@spartan-ng/brain`, accessible behavior) and its Helm components (styled, copied into `src/app/shared/ui` by the CLI and imported as `@spartan-ng/helm/<name>`). The patterns follow GitHub's and shadcn/ui's.

**Components and styling**

- **Build from Helm components** (`hlmBtn`, `hlmInput`, `hlm-field`, `hlm-select`, `hlm-dialog`, `hlm-alert-dialog`, `hlm-dropdown-menu`, `hlmTable`, `hlm-card`, …) before writing markup and classes by hand.
  - Add one with `ng g @spartan-ng/cli:ui <name>` from `frontend/`, never by copying it from the docs.
  - `shared/ui` is vendored: change a Helm component only to change it for the whole app, and say so in the commit.
- **Colors come from the theme's tokens only:** `bg-background`, `text-foreground`, `text-muted-foreground`, `bg-card`, `bg-muted`, `border`, `bg-primary`/`text-primary-foreground`, `text-destructive`, `ring`.
  - Never Tailwind palette colors (`bg-blue-600`, `text-gray-500`) or hex values, and no `dark:` variants: the tokens switch with the `.dark` class on `<html>`, so a screen built from them works in light and dark.
  - `npm run lint` checks this (`scripts/check-tokens.mjs`, outside `shared/ui`).
- **Icons are lucide's, through `@ng-icons`,** provided by the component that uses them (`providers: [provideIcons({ lucidePlus })]`, `<ng-icon name="lucidePlus" />`).
  - An icon next to text is decorative (`aria-hidden="true"`).
  - An icon-only button has an `aria-label` and a tooltip (`hlmTooltip`) with the same text.
  - No other icon sets, no inline SVGs, no emoji as icons.

**Layout and navigation**

- **Signed-in pages are children of `AppLayout`** (`core/layout`: the top bar and `<main>`) under the one guarded parent route in `app.routes.ts`. Account pages and the invitation page use `AuthLayout` (a centered card). A page never renders its own navigation, a "Back to home" link or a sign-out control.
- **The top bar** holds the app's sections (the logo to home, Lists, and Users with `users:read`), the theme toggle and the profile menu. Account actions (edit profile, manage users, sign out) live only in the profile menu.
- **Every page starts with a page header:** an `h1`, an optional one-line description, and its actions on the right.
  - At most one primary button per page, for its main action ("New list", "Add item").
  - Others are `outline` or `ghost`, or go in a "…" menu.
- **A page below a list has a back button** (`lucideArrowLeft` and the parent's name, a `routerLink`), not history-based.

**Actions, dialogs and feedback**

- **Create and edit happen in a dialog,** its own component in the feature folder (`create-list-dialog.ts`, `item-dialog.ts`, `list-settings-dialog.ts`). The dialog has:
  - a title;
  - a reactive form;
  - Cancel (`outline`) and the primary submit button on the right.

  It sends its own request, shows a refusal in place and closes only on success, handing the page the API's answer through an output (`saved`). A dialog with its own trigger holds the button (`hlmDialogTrigger`); one opened from a menu or a row exposes `open…()` methods that the page calls through `viewChild`. Pages hold no inline edit forms.
- **Destructive or irreversible actions are confirmed in an alert dialog** that names the thing ("Delete Groceries?"), with a `destructive` button. No two-click buttons, no `window.confirm`.
- **Success is a toast** (`toast.success` from `@spartan-ng/brain/sonner`, shown by the one `<hlm-toaster>` in `App`).
  - Errors are shown inline (`role="alert"`, in the dialog or at the top of the page), never only as a toast.
  - A toast never carries a secret: an invitation link stays in its dialog.

**Tables**

- **A collection is a data table:** TanStack Table (`@tanstack/angular-table`) rendered by `shared/data-table`.
  - The page defines the columns with `createColumnHelper`.
  - Sortable columns are the ones people scan by (name, total, date).
  - A row's actions are a "…" dropdown in the last column; a single action is a labelled button ("Delete Ada"), and a row whose only action is opening it has no actions column, since its first column links to its page.
  - Every table uses `dataTableFeatures` (sorting and a text filter) from `shared/data-table`. Cells that need markup (links, checkboxes, menus) are `ng-template`s in the page, returned by the column's `cell` (`cell: () => this.nameCell()`, a `viewChild`).
  - Sort only what's loaded: a table the API pages (users) doesn't sort.
- **Every table has an empty state and a loading state,** and scrolls horizontally on small screens rather than squeezing columns.
- **Native inputs stay native where behavior matters:** an item's "in the cart" checkbox is an `<input type="checkbox">` styled with tokens, so a click or Space always toggles it.

**Theme**

- **Only `ThemeService` (`core/theme`) decides the theme.**
  - It follows the system (`prefers-color-scheme`) until the user toggles, then keeps the choice in `localStorage['cartly.theme']` (a per-device convenience, read and written in a try/catch).
  - `public/theme-init.js`, a same-origin script the CSP allows, applies it before Angular starts, so there's no flash.
  - Nothing else reads `prefers-color-scheme` or touches the `dark` class.

**Tests**

- **Specs find elements by role, label and accessible name** (`button[aria-label="Remove Milk"]`, `form[aria-label="New list"]`, label text), never by CSS classes or Spartan's internal markup.
- **Dialogs, menus and toasts render in the CDK overlay,** outside the fixture, so specs look for them in `document`: `shared/testing/overlay.ts` (`dialog(title)`, `menuItem(name)`, `option(name)`, `button(root, name)`) and `shared/testing/toasts.ts` (`toastTitles()`, and `clearToasts()` after each spec, since the toast state is global).
- `src/test-setup.ts` stubs the browser APIs jsdom lacks for Spartan's select, and `vitest-base.config.ts` gives a test 15 seconds, since rendering Spartan's components in jsdom is slow on a busy machine. A spec that waits on a pending request (`whenStable` with a resource loading) flushes it first.
- **The Aspire browser test** (`backend/tests/Cartly.AspireTests/EndToEnd`) checks the journey, not the styling. Keep its labels ("Email", "Password", "Sign in") stable, or update it in the same commit.

## Forms and errors

- Use reactive forms with explicit types. Client-side validation mirrors the API validator's rules for a better UX, but the server is the authority.
- For a 400, `error.error.errors` maps camelCase field names (matching the form control names) to messages, both for request validation and for a use case's `Invalid` result: show each next to its field. Show expected failures (403, 404, 409) as clear messages. Never show raw error bodies.

## Accessibility

- Use semantic HTML, a `<label>` for every input, buttons for actions and links for navigation, and keyboard operation. Associate error messages with their field (`aria-describedby`).
- `npm run lint` enforces Angular's template accessibility rules. Fix violations; don't disable them.

## Checks

From `frontend/`, run `npm run format:check`, `npm run lint` (ESLint and the theme token check), `npm run build` and `npm run test` (Vitest, single run). Keep specs next to the file they test.
