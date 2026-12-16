---
title: "ADR 030: Paged collections are sorted and searched by the API"
weight: 300
---

# ADR 030: Paged collections are sorted and searched by the API

## Status
Accepted. It refines the data-table rules of [ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}}).

## Context
Cartly's two data tables each had their own problem:
- **The users table** was paged by the API (`GET /users?page&per_page`), but sorted and filtered only the page shown, and its filter had to say "Filter users on this page…". Sorting a page of ten by name doesn't sort the users.
- **The lists table** loaded at most 100 lists, the API's largest page, and sorted, filtered and paged them in the browser. Anything past the 100th list was silently missing.

A review of the table rules found more to settle:
- **Opening a row:** "View" in the "…" menu was the only way to open a list.
- **Selection:** what the header checkbox selects, and what a bulk action acts on, weren't defined.
- **Sorting:** nulls, tie-breaks and dates weren't defined.
- **Search:** accented names ("Água", "Pão de Açúcar") were found only by typing the accents.
- **States:** a failed load showed the empty message under an error.
- **Small screens:** every column stayed until the table scrolled sideways.

Alternatives considered:
- **Load the whole collection and keep everything in the browser.** It's simple, and it's right for a small, bounded collection, but neither the users nor the lists are bounded.
- **Keep page-local sorting and filtering, and say so.** It's honest, but it doesn't help: the search people want is over everything.
- **A search engine or Postgres full-text search.** That's more than a "contains" over a name and a store needs.
- **Sorting by a property name from the request** (`System.Linq.Dynamic.Core`, as ABP does). It saves a `switch`, but it exposes every entity property unless each is checked, and a rename breaks it only at runtime.
- **Ardalis.Specification for the lists' order.** The query services already hold each list's filter, order and projection together; a specification would split one query over two classes.
- **Keyset pagination.** It's faster deep into a large collection, but it can't jump to a page, which the tables and their URLs do, and the measured queries don't need it.

## Decision
- **A collection the API pages, it also sorts and searches,** before paging:
  - `sort=<field>` or `sort=-<field>`, over one field the endpoint documents. Missing values go last, and every order ends with the id, so pages are stable. An unknown field is a 400 on `sort`.
  - Totals aren't sortable: lists can be in different currencies, and a total leaves unpriced items out. The open question is in `TODO.md`.
  - `q=<text>`, at most 100 characters: case- and accent-insensitive, and literal (`%` and `_` are escaped). The query services filter with `unaccent(column) ILIKE '%' || unaccent({0}) || '%' ESCAPE '\'` inside their `FromSqlRaw`, so the count matches the filter.
  - The use cases get a typed `SortOrder<TField>` over an enum of the sortable fields, and the search text.
  - Each entity has its own `ApplyOrdering(SortOrder<TField>)` extension (`Data/Queries/UserQueryExtensions`, `ShoppingListQueryExtensions`), which the query services chain and other queries can reuse. It maps each field with a `switch` and adds the id once, after it. There's no generic sorting helper: which fields sort, and where missing values go, differs per entity.
  - [API design]({{< relref "guides/api-design#sorting-and-searching-collections" >}}) has the convention.
- **The table shows the URL's state and asks to change it.**
  - Pages keep `page`, `size`, `sort` and `q` in the URL, bound as inputs.
  - `injectTableQuery` (`shared/components/data-table/table-query.ts`) maps the URL to TanStack's state and to the API's query. TanStack runs with `manualPagination`, `manualSorting` and `manualFiltering`, and each change navigates.
  - The search waits 300 ms after the last keystroke.
  - Reloading, going back or sharing a link keeps the table as it was.
- **The browser filters the same way:** a client-side table's search (`includesText`) also ignores case and accents.
- **The identifying value opens the row.** The list's name is a link, and the "…" menu keeps only the secondary actions, with no "View".
- **Selection belongs to the page shown.** The header checkbox selects the page, rows are identified by their id, and any change to the query clears the selection. Bulk confirmations state the count and the effect.
- **`app-data-table` shows four distinct states** (loading, error, empty, no results) and reads two things from a column's `meta`:
  - `align: 'end'` for numbers;
  - `hideBelow: 'sm' | 'md'` for columns people can do without on a phone.

  It still knows nothing about what it shows.

## Consequences
- **Every list and every user is reachable,** sorted and found over the whole collection. The 100-list limit is gone.
- **A migration adds Postgres's `unaccent` extension** (`AddUnaccentExtension`). It's a trusted extension that ships with the official image, so the database owner can create it. A managed Postgres must offer it too.
- **Text sorts by the database's collation:** linguistic in the official image ("Água" sorts with the "A"s). A database created with the C collation would sort by code point instead.
- **`unaccent(column) ILIKE '%…%'` can't use an index.** That's fine at a person's lists or an admin's user list; a large collection would need a `pg_trgm` index on an immutable unaccent wrapper.
- **The lists query was measured** (EF Core 10, Postgres 18; 2,000 lists, 100,000 items, 500 memberships; one user on 1,000 of the lists):
  - **The item counts and sums are five correlated subqueries per list,** each an index scan on `(shopping_list_id, position)`, about 0.013 ms each. A page of 10 takes about 1.6 ms, and a page of 100 (the API's largest) about 8.6 ms. One `LEFT JOIN LATERAL` aggregate would save most of the subqueries' time, but it would move the projection into raw SQL; it's kept as LINQ until a page is actually slow.
  - **Sorting by total was measured, then removed:** about 57 ms for that user, since it sums the items of every list before it can pick a page. Besides the currencies, a stored total on `shopping_lists` would be needed before it comes back.
  - **The rest is cheap:** the count (under 2 ms), the search (a sequential filter, under 2 ms over 1,000 lists) and the owner's name (an inner join on the users' primary key). The membership lookup reads the small members table as a hashed subplan, so a wider `(user_id, shopping_list_id)` index wouldn't help yet.
- **The users query has more cache entries:** its key now includes the sort and the search (`ListUsersQuery-{page}-{perPage}-{sort}-{search}`), and they're all tagged `users:list`, so a write still clears every variant. The lists query isn't cached, so each search reads the database.
- **The pages depend on the router for their state.** Their specs set the inputs and spy on `Router.navigate`, instead of clicking through local state.
- **Selecting across pages isn't supported.** A page that needs it must define what "all" means (the page, or everything matching the search) and say so in its confirmation.
