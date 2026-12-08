---
title: "The frontend"
weight: 28
aliases:
  - "/notes/cors-and-proxy/"
---

# The frontend

How to build a screen in the Angular app: the UI kit and theme, a table and a dialog, the conventions every component follows, how the app reaches the API without any per-environment configuration, and how it shows the errors the API returns. The toolchain itself (Angular, Spartan, Tailwind, Vitest, the lint checks) is [The frontend stack]({{< relref "stack/frontend" >}}). For the API's side of the error contract, see [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}).

## UI kit and theme

The UI is built from [Spartan](https://www.spartan.ng) components, vendored into `src/app/shared/ui` (add one with `ng g @spartan-ng/cli:ui <name>` from `frontend/`). Colors come only from the theme's tokens, so every screen works in light and dark, and the app follows the system theme until the user toggles it. [ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}}) records why, and `.github/instructions/frontend.instructions.md` lists the rules: layouts, page headers, dialogs, alert dialogs, toasts, data tables and icons.

### Where things live

The layout follows [Ismaestro/angular-example-app](https://github.com/Ismaestro/angular-example-app) ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}})); the frontend rules have the full tree and where a new file goes.

- `core/`: what the app runs on. `services/` (`AuthService`, `CurrentUserService`, `ThemeService`), `router/` (the guards, `safeReturnUrl`, `takeFragmentParams`), `interceptors/`, `enums/` (`Permission`, `MeasurementUnit`, `Theme`), `constants/` (`API_BASE`, the measurement units' labels and symbols) and `types/` (the generated API types, `ApiSchema<'X'>` and `problem.ts`).
- `shared/components/`: `AppLayout` (the top bar, `AppHeader`, with the sections, the theme toggle and the account menu) for signed-in pages, and `AuthLayout` (the logo, the toggle and a centered page) for the account pages and the invitation; `data-table`, the table every collection uses; `field-errors` and `reveal-toggle` for forms. `app.routes.ts` nests each feature's routes under one of the layouts. `public/theme-init.js` applies the theme before Angular starts.
- `shared/validators/` (`fieldErrorsFrom`), `shared/ui/` (Spartan's Helm components, generated) and `shared/testing/` (spec helpers for the overlay and toasts).
- `features/<feature>/`: its `<feature>.routes.ts`, `pages/`, `components/`, `services/`, `types/` and `testing/`.

### A table

A page defines its columns and its table; `app-data-table` renders it with sortable headers, a search box, a column picker, pagination, and selection when the columns start with `selectColumn()`, and shows its four states: loading, an error, an empty collection and a search with no results. The lists page uses all of them. The API pages, sorts and searches the lists, so the table only shows the URL's state and asks to change it ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})):

```ts
const column = createColumnHelper<DataTableFeatures, ShoppingListSummary>();

const SortFieldsByColumn: SortFields = {
  name: 'name',
  store: 'store',
  updatedAtUtc: 'updated',
};

export class ShoppingListsPage {
  // ?page=2&size=20&sort=-updated&q=milk, bound by withComponentInputBinding
  readonly page = input(1, { transform: toPage });
  readonly size = input(toPageSize(undefined), { transform: toPageSize });
  readonly sort = input<string | undefined>();
  readonly q = input('', { transform: toSearch });

  private readonly tableQuery = injectTableQuery(
    { page: this.page, size: this.size, sort: this.sort, q: this.q },
    SortFieldsByColumn,
    [{ id: 'updatedAtUtc', desc: true }],
  );

  protected readonly lists = rxResource({
    params: () => this.tableQuery.query(),
    stream: ({ params }) => this.service.list(params),
  });

  private readonly columns = column.columns([
    selectColumn<ShoppingListSummary>(),
    column.accessor('name', {
      header: 'Name',
      sortFn: 'text',
      enableHiding: false,
      cell: () => this.nameCell(), // a routerLink to /lists/:id
    }),
    column.accessor('total', {
      header: 'Total',
      enableSorting: false, // lists can be in different currencies
      enableGlobalFilter: false,
      cell: (info) => formatMoney(info.getValue(), info.row.original.currency),
      meta: { align: 'end' },
    }),
    column.display({
      id: 'actions',
      header: () => this.actionsHeader(), // an sr-only "Actions"
      cell: () => this.actionsCell(), // the "…" button: Edit, Share, Delete or Leave
      enableHiding: false,
      enableSorting: false,
    }),
  ]);

  protected readonly table = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.columns,
    data: this.rows(),
    getRowId: (list) => list.id,
    rowCount: this.totalCount(),
    ...this.tableQuery.tableOptions(), // manual sorting, search and paging, from the URL
  }));
}
```

```html
<app-data-table
  label="Shopping lists"
  filterPlaceholder="Search lists…"
  emptyMessage="No lists yet. Create your first list."
  noResultsMessage="No lists match your search."
  columnToggle
  paginated
  [table]="table"
  [loading]="lists.isLoading()"
  [error]="loadError()"
>
  @if (selected().length > 0) {
    <button dataTableToolbar hlmBtn variant="destructive" (click)="confirmBulk()">
      Delete or leave ({{ selected().length }})
    </button>
  }
</app-data-table>
```

The list's name opens it, so the "…" menu holds only the other actions. The selection belongs to the page shown: the page clears it (`resetRowSelection()`) whenever the query changes, and the bulk confirmation says how many lists it deletes or leaves. The users table works the same way, without selection, and keeps a user's name as text, since there's no user page to open. A table over a small collection that's loaded whole leaves out `injectTableQuery`, and sorts, searches (`globalFilterFn: 'includesText'`, ignoring case and accents) and pages in the browser; every row shows when `paginated` is off. A list's items aren't a table at all: they're a checklist of `shopping-list-item-row`s, built for a phone in the store. Keep the columns in a field, not inside `injectTable`'s function, and the data a `computed`, so the table only recomputes when they change.

### A dialog

A create or edit dialog is a component with the form, which saves and closes itself. `shopping-list-form-dialog` does both: the page calls `openToCreate()` from its "New list" button, or `openToEdit(list)` from a row's menu, through `viewChild`. Trimmed to creating:

```html
<hlm-dialog>
  <hlm-dialog-content *hlmDialogPortal>
    <hlm-dialog-header>
      <h2 hlmDialogTitle>New list</h2>
    </hlm-dialog-header>
    <form novalidate (submit)="onSubmit($event)" aria-label="New list">
      @if (error(); as message) {
        <p class="text-destructive text-sm" role="alert">{{ message }}</p>
      }
      <hlm-field>
        <label hlmFieldLabel for="list-name">Name</label>
        <input
          hlmInput
          id="list-name"
          [formField]="form.name"
          aria-describedby="list-name-errors"
        />
        <app-field-errors [field]="form.name" for="list-name" />
      </hlm-field>
      <hlm-dialog-footer>
        <button hlmBtn hlmDialogClose variant="outline" type="button">Cancel</button>
        <button hlmBtn type="submit">Create list</button>
      </hlm-dialog-footer>
    </form>
  </hlm-dialog-content>
</hlm-dialog>
```

On success it closes and calls `toast.success(...)`; on an error it stays open, with the API's field errors under their fields or its own message. The form is a Signal Form:

```ts
protected readonly model = signal({ name: '', store: '', currency: 'BRL' });
protected readonly form = form(this.model, (path) => {
  required(path.name, { message: 'Give the list a name.' });
  maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
});

private readonly dialog = viewChild.required(HlmDialog);

openToCreate(): void {
  this.model.set({ name: '', store: '', currency: 'BRL' });
  this.dialog().open();
}

onSubmit(event: Event): Promise<boolean> {
  event.preventDefault();
  return submit(this.form, async () => {
    try {
      const list = await firstValueFrom(this.service.create(this.model()));
      this.dialog().close();
      toast.success(`Created ${list.name}`);
      return undefined;
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) {
        throw error;
      }
      // A 400's field errors go under their fields, every message of each; anything else is
      // the dialog's own message: the API's, or the fallback written here.
      const fieldErrors = fieldErrorsFrom(error, { name: this.form.name });
      if (fieldErrors.length === 0) {
        this.error.set(problemMessage(error, 'Could not create the list. Try again.'));
      }
      return fieldErrors;
    }
  });
}
```

`submit()` touches every field first, so an empty form shows each field's errors instead of sending anything. `app-field-errors` lists every message a field has (`errors()`), its validators' and the API's, and an API message goes away once the field is edited. A destructive action uses `hlm-alert-dialog` the same way, with `hlmAlertDialogCancel` and a `destructive` `hlmAlertDialogAction`.

## Conventions

The full rules are in `.github/instructions/frontend.instructions.md`; these are the ones that come up most:

- **Stay in the structure:** `core/`, `shared/` and `features/<feature>/` (ADR 027). Hyphenated file names, one concept per file, and a component's `.ts`, `.html` and `.spec.ts` side by side. Features never import each other; `npm run lint` checks it.
- **HTTP lives in feature services.** Each feature has a `<feature>-service.ts` that owns its API calls, and a `<feature>-model.ts` whose types are aliases of the generated ones (`ApiSchema<'UserRecord'>`), never hand-written copies. Components never inject `HttpClient`; ESLint fails the build if they do.
- **`inject()`** in field initializers, not constructor parameters, and **signals** for state: local component state first, a read-only signal from a service when a few components share it. No global store.
- **Forms are Signal Forms** ([ADR 026]({{< relref "architecture-decisions/adr-026-signal-forms" >}})), never reactive forms; see the dialog above.
- **Guards are UX, not security.** `authGuard` and `permissionGuard` decide what to show; the API enforces every permission on its own.
- **Strict typing is on** (`strict` and `strictTemplates`). Don't loosen it per file, and avoid `any`.
- **Accessibility:** semantic elements, a label for every control, keyboard operation, and error text linked to its field. `npm run lint` runs Angular's template accessibility rules; fix what it reports rather than disabling the rule.
- **Specs** run on Vitest, next to the file they test; overlays are found in `document` (`shared/testing`).

## Reaching the API

There is no `environment.ts` and no API URL to configure. The app calls **relative URLs**, built from `API_BASE` (`frontend/src/app/core/constants/api-paths.ts`, which is `'api'`), so every request goes to the origin that served the app:

| Where | Who serves the app | Who forwards `/api` |
|---|---|---|
| Development | `ng serve` (started by the AppHost) | the dev server's proxy, `frontend/proxy.conf.mjs`: strips `/api` and forwards to the API's HTTPS address, which Aspire passes as `services__web__https__0` |
| Production | the `angular` static-site container | the YARP gateway, which strips `/api` the same way and sends `X-Forwarded-Prefix: /api` ([The gateway]({{< relref "stack/gateway" >}}), [Deploying to production]({{< relref "guides/deploying" >}})) |

Both legs are HTTPS in development, with the ASP.NET Core development certificate, and the proxy verifies the API's certificate ([ADR 016]({{< relref "architecture-decisions/adr-016-https-in-development" >}})). The proxy also sends `X-Forwarded-For` (`xfwd`; the API trusts loopback as a proxy in Development, so rate limits see the browser's address) and `X-Forwarded-Prefix: /api`, which the API turns into its `PathBase`, so the API reference links under `/api`, as in production. Running `npm start` without the AppHost targets the API's launch-profile port (`https://localhost:7243`); pass the certificate to serve HTTPS: `npm start -- --ssl --ssl-cert <pem> --ssl-key <key>`.

Keep it that way:

- **Build feature URLs from `API_BASE`** (`` `${API_BASE}/users/${id}` ``), never from an absolute URL. A different API address belongs in the proxy's configuration, not in the app's code or build.
- **One origin is what makes the security work.** The session cookie is `SameSite=Strict` and HttpOnly, and the API has no CORS. The browser sends the cookie only because `/api` shares the app's origin, and the app never sees or stores a credential (nothing in `localStorage`).
- **The antiforgery token is automatic.** At startup and after signing in, `AuthService.fetchAntiforgeryToken()` calls `GET api/auth/antiforgery-token`, which sets the `XSRF-TOKEN` cookie. `withXsrfConfiguration` (in `app.config.ts`) makes `HttpClient` send it as `X-XSRF-TOKEN` on every unsafe request. Use `HttpClient` with relative URLs and you get it for free.
- **Types come from the API's contract.** `npm run api:generate` writes `src/app/core/types/api-types.ts` from `backend/openapi/v1.json`, so requests and responses are typed from what the API actually accepts ([API reference]({{< relref "stack/openapi" >}})).

## What errors look like

Every failure is an `HttpErrorResponse`. Its `status` tells you what happened, and its body (`error.error`) is one of these shapes:

| Status | When | Body |
|---|---|---|
| 400 | Request validation (FastEndpoints), or a use case's `Invalid`, such as a wrong current password (`currentPassword`), a password Identity refuses, or a wrong, expired or mangled emailed code (`code`) | `errors`: camelCase field name to messages, `{ "errors": { "name": ["Name is required"] } }` |
| 400 | A signed-in unsafe request without a valid antiforgery token | Problem details with `title` "Missing or invalid antiforgery token". Shouldn't happen when you use `HttpClient` as above. |
| 401 | Not signed in, the session expired, or wrong credentials at sign-in | Empty, or problem details from the auth endpoints |
| 403 | A missing permission, or a use case's `Forbidden` | Empty, or problem details with a `detail` |
| 404 | The resource doesn't exist | Problem details; `detail` holds the use case's message, if any |
| 409 | A conflict, such as registering an email that already has an account | Problem details with the use case's `detail` |
| 429 | Rate limited | Problem details; the `Retry-After` header says when to retry |
| 500, 503 | Anything unexpected | A generic message; the details are only in the API's logs |

Both 400 shapes carry the same `errors` object, so a form shows field messages the same way whether the endpoint's validator or the use case rejected the input.

## Showing them

The pages follow one pattern. Keep to it in new features:

1. **Show the API's message, with a fallback written in place.** `problemMessage(error, fallback)` (`core/types/problem.ts`) returns the problem's `detail`, or the fallback when the body has none or isn't a problem (a proxy's 502, a network failure):

   ```ts
   error: (error: unknown) =>
     this.error.set(problemMessage(error, 'Could not delete the list. Try again.')),
   ```

   The use cases write their messages for people ("This list doesn't exist or isn't shared with you.", "Wrong email or password. …"), so the page doesn't map statuses to sentences. When a message is missing or unhelpful, fix it in the backend's `Result` error, where every client gets it, not in a `describe…Error` function. `readProblem(error)` gives the whole typed `Problem` (`status`, `title`, `detail`, `errors`) and never throws, for code that needs more than the message.
2. **Let the status decide what to do, never the text:** reload on 409 or 412, offer to resend the confirmation on a 403 at sign-in, treat a 400 on `code` as an expired link.
3. **On 400, show the field messages** under their fields: `fieldErrorsFrom(error, { apiField: form.x })` (`shared/validators/server-errors.ts`) in a `submit()` action, every message of each field. A 400 without a field the form has falls back to the message above.
4. **Never show the raw body or a 500's text.** The API keeps internal details out of responses; the UI shouldn't invent them either.
5. **Leave 401 alone.** `core/interceptors/auth-interceptor.ts` handles it everywhere outside `api/auth/*`: it forgets the user and sends them to `/auth/login?returnUrl=...`. Pages don't need their own 401 handling.
6. **Hide what the user can't do, but still handle 403.** `permissionGuard` and `CurrentUserService.hasPermission` hide pages and actions, but the API always decides, so a 403 can still arrive (for example after a role change, until the session's next security stamp check).

Success bodies are typed by the generated API types at compile time only; nothing checks them at runtime, since the API and the app ship from one contract (`v1.json`, checked for staleness in CI).

Examples to copy: `features/profile/pages/profile-page/profile-page.ts` (field errors on 400, the API's message otherwise), `features/shopping-lists/pages/shopping-list-detail-page/shopping-list-detail-page.ts` (a 409 or 412 reloads the list), `features/auth/pages/reset-password-page/reset-password-page.ts` (a 400 on `code` means an expired link).
