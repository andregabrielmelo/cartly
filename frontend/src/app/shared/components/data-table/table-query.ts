import { type Signal, computed, inject, numberAttribute } from '@angular/core';
import { ActivatedRoute, type Params, Router } from '@angular/router';
import {
  type OnChangeFn,
  type PaginationState,
  type SortingState,
  functionalUpdate,
} from '@tanstack/angular-table';
import { PageSizes } from './data-table';

/** A table's sortable columns: each column id and the API's `sort` field for it. */
export type SortFields = Readonly<Record<string, string>>;

/** What a server-driven table asks the API for: `?page&per_page&sort&q`. */
export interface TableQuery {
  page: number;
  perPage: number;
  /** `name` or `-name`; absent for the API's default order. */
  sort?: string;
  /** The search text; absent when nothing is searched. */
  q?: string;
}

/** A table query as the API's query parameters (`page`, `per_page`, `sort`, `q`). */
export function toQueryParams(query: TableQuery): Record<string, string | number> {
  return {
    page: query.page,
    per_page: query.perPage,
    ...(query.sort === undefined ? {} : { sort: query.sort }),
    ...(query.q === undefined ? {} : { q: query.q }),
  };
}

/** `?page=` as a page number: a positive integer, or 1 when it's missing or anything else. */
export function toPage(value: unknown): number {
  const page = numberAttribute(value, 1);
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

/** `?size=` as one of the page sizes a table offers, or the first. */
export function toPageSize(value: unknown): number {
  const size = numberAttribute(value, PageSizes[0]);
  return PageSizes.find((allowed) => allowed === size) ?? PageSizes[0];
}

/** `?q=` as search text: a string, or empty. */
export function toSearch(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

/** A table's sorting as the API's `sort` (`-updated`), or undefined when it isn't sorted. */
export function toSortParam(sorting: SortingState, fields: SortFields): string | undefined {
  const sort = sorting.at(0);
  const field = sort === undefined ? undefined : fields[sort.id];
  if (sort === undefined || field === undefined) {
    return undefined;
  }
  return sort.desc ? `-${field}` : field;
}

/** The API's `sort` as a table's sorting, or null when it's missing or names no sortable column. */
export function fromSortParam(value: unknown, fields: SortFields): SortingState | null {
  if (typeof value !== 'string' || value === '') {
    return null;
  }
  const desc = value.startsWith('-');
  const field = desc ? value.slice(1) : value;
  const id = Object.keys(fields).find((column) => fields[column] === field);
  return id === undefined ? null : [{ id, desc }];
}

/** The URL's query parameters a server-driven table reads, as the page's inputs bind them. */
export interface TableQueryInputs {
  page: Signal<number>;
  size: Signal<number>;
  sort: Signal<string | undefined>;
  q: Signal<string>;
}

/**
 * A server-driven table's state, kept in the URL (`?page=2&size=20&sort=-updated&q=milk`) so
 * reloading, going back or sharing the link keeps it (ADR 030). The page binds the four query
 * parameters as inputs (`withComponentInputBinding`), loads `query()` from the API, and spreads
 * `tableOptions()` into `injectTable`: TanStack shows the URL's state and asks to change it,
 * and each change navigates. Sorting or searching goes back to the first page; searching and
 * the page size replace the history entry, while paging and sorting add one. Call it in an
 * injection context.
 */
export function injectTableQuery(
  inputs: TableQueryInputs,
  sortFields: SortFields,
  defaultSort: SortingState,
) {
  const router = inject(Router);
  const route = inject(ActivatedRoute);

  const urlSorting = computed(() => fromSortParam(inputs.sort(), sortFields));
  const sorting = computed(() => urlSorting() ?? defaultSort);
  const pagination = computed<PaginationState>(() => ({
    pageIndex: inputs.page() - 1,
    pageSize: inputs.size(),
  }));

  function navigate(queryParams: Params, replaceUrl: boolean): void {
    router.navigate([], {
      relativeTo: route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }

  const onSortingChange: OnChangeFn<SortingState> = (updater) => {
    const next = functionalUpdate(updater, sorting());
    navigate({ sort: toSortParam(next, sortFields) ?? null, page: null }, false);
  };

  const onPaginationChange: OnChangeFn<PaginationState> = (updater) => {
    const next = functionalUpdate(updater, pagination());
    if (next.pageSize !== pagination().pageSize) {
      const size = next.pageSize === PageSizes[0] ? null : next.pageSize;
      navigate({ size, page: null }, true);
    } else {
      navigate({ page: next.pageIndex > 0 ? next.pageIndex + 1 : null }, false);
    }
  };

  const onGlobalFilterChange: OnChangeFn<unknown> = (updater) => {
    const value = functionalUpdate(updater, inputs.q());
    const next = typeof value === 'string' ? value.trim() : '';
    navigate({ q: next === '' ? null : next, page: null }, true);
  };

  /** What to ask the API for. */
  const query = computed<TableQuery>(() => {
    const sort = urlSorting();
    const q = inputs.q().trim();
    return {
      page: inputs.page(),
      perPage: inputs.size(),
      ...(sort === null ? {} : { sort: toSortParam(sort, sortFields) }),
      ...(q === '' ? {} : { q }),
    };
  });

  /** The options that make TanStack show, and change, the URL's state. */
  const tableOptions = () => ({
    manualPagination: true,
    manualSorting: true,
    manualFiltering: true,
    state: { sorting: sorting(), pagination: pagination(), globalFilter: inputs.q() },
    onSortingChange,
    onPaginationChange,
    onGlobalFilterChange,
  });

  return { query, tableOptions };
}
