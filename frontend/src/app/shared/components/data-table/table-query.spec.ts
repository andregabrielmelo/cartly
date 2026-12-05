import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import {
  type SortFields,
  fromSortParam,
  injectTableQuery,
  toPage,
  toPageSize,
  toQueryParams,
  toSearch,
  toSortParam,
} from './table-query';

const fields: SortFields = { name: 'name', updatedAtUtc: 'updated' };

describe('table query', () => {
  it('reads the page, size and search from the URL, falling back on anything else', () => {
    expect(toPage('3')).toBe(3);
    expect(toPage('0')).toBe(1);
    expect(toPage('abc')).toBe(1);
    expect(toPage(undefined)).toBe(1);
    expect(toPageSize('20')).toBe(20);
    expect(toPageSize('15')).toBe(10);
    expect(toPageSize(undefined)).toBe(10);
    expect(toSearch('milk')).toBe('milk');
    expect(toSearch(undefined)).toBe('');
  });

  it("maps a table's sorting to the API's sort and back", () => {
    expect(toSortParam([{ id: 'updatedAtUtc', desc: true }], fields)).toBe('-updated');
    expect(toSortParam([{ id: 'name', desc: false }], fields)).toBe('name');
    expect(toSortParam([], fields)).toBeUndefined();
    expect(toSortParam([{ id: 'owner', desc: false }], fields)).toBeUndefined();

    expect(fromSortParam('-updated', fields)).toEqual([{ id: 'updatedAtUtc', desc: true }]);
    expect(fromSortParam('name', fields)).toEqual([{ id: 'name', desc: false }]);
    expect(fromSortParam('price', fields)).toBeNull();
    expect(fromSortParam(undefined, fields)).toBeNull();
  });

  it("writes the API's query parameters, leaving out what isn't set", () => {
    expect(toQueryParams({ page: 2, perPage: 20 })).toEqual({ page: 2, per_page: 20 });
    expect(toQueryParams({ page: 1, perPage: 10, sort: '-updated', q: 'milk' })).toEqual({
      page: 1,
      per_page: 10,
      sort: '-updated',
      q: 'milk',
    });
  });

  describe('injectTableQuery', () => {
    function setup(url: { page?: number; size?: number; sort?: string; q?: string } = {}) {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      const tableQuery = TestBed.runInInjectionContext(() =>
        injectTableQuery(
          {
            page: signal(url.page ?? 1),
            size: signal(url.size ?? 10),
            sort: signal(url.sort),
            q: signal(url.q ?? ''),
          },
          fields,
          [{ id: 'updatedAtUtc', desc: true }],
        ),
      );
      const navigatedTo = () => navigate.mock.lastCall?.[1];
      return { tableQuery, navigatedTo };
    }

    it("asks for the API's defaults when the URL has nothing", () => {
      expect(setup().tableQuery.query()).toEqual({ page: 1, perPage: 10 });
    });

    it("asks for the URL's page, size, sort and trimmed search", () => {
      const { tableQuery } = setup({ page: 2, size: 20, sort: 'name', q: ' milk ' });

      expect(tableQuery.query()).toEqual({ page: 2, perPage: 20, sort: 'name', q: 'milk' });
    });

    it('shows the default sort when the URL has none, or an unknown one', () => {
      const { tableQuery } = setup({ sort: 'price' });

      expect(tableQuery.query().sort).toBeUndefined();
      expect(tableQuery.tableOptions().state.sorting).toEqual([{ id: 'updatedAtUtc', desc: true }]);
    });

    it('sorts from the first page, adding a history entry', () => {
      const { tableQuery, navigatedTo } = setup({ page: 3 });

      tableQuery.tableOptions().onSortingChange([{ id: 'name', desc: true }]);

      expect(navigatedTo()).toMatchObject({
        queryParams: { sort: '-name', page: null },
        queryParamsHandling: 'merge',
        replaceUrl: false,
      });
    });

    it('searches from the first page, replacing the history entry', () => {
      const { tableQuery, navigatedTo } = setup({ page: 3 });

      tableQuery.tableOptions().onGlobalFilterChange(' milk ');

      expect(navigatedTo()).toMatchObject({
        queryParams: { q: 'milk', page: null },
        replaceUrl: true,
      });
    });

    it('pages, and changes the page size from the first page', () => {
      const { tableQuery, navigatedTo } = setup();

      tableQuery.tableOptions().onPaginationChange({ pageIndex: 1, pageSize: 10 });
      expect(navigatedTo()).toMatchObject({ queryParams: { page: 2 }, replaceUrl: false });

      tableQuery.tableOptions().onPaginationChange({ pageIndex: 0, pageSize: 50 });
      expect(navigatedTo()).toMatchObject({
        queryParams: { size: 50, page: null },
        replaceUrl: true,
      });
    });
  });
});
