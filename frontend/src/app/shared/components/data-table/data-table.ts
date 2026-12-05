import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  booleanAttribute,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowDown,
  lucideArrowUp,
  lucideChevronLeft,
  lucideChevronRight,
  lucideChevronsUpDown,
  lucideSlidersHorizontal,
  lucideX,
} from '@ng-icons/lucide';
import {
  type AngularTable,
  type Column,
  type Header,
  type RowData,
  columnFilteringFeature,
  columnVisibilityFeature,
  createFilteredRowModel,
  createPaginatedRowModel,
  createSortedRowModel,
  FlexRender,
  globalFilteringFeature,
  metaHelper,
  rowPaginationFeature,
  rowSelectionFeature,
  rowSortingFeature,
  sortFn_alphanumeric,
  sortFn_basic,
  sortFn_datetime,
  sortFn_text,
  tableFeatures,
} from '@tanstack/angular-table';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import { HlmTableImports } from '@spartan-ng/helm/table';
import { filterFn_includesText } from './text-filter';

/** What a column's `meta` may say about how `app-data-table` shows it. */
export interface DataTableColumnMeta {
  /** `'end'` right-aligns the header and the cells: numbers, counts and amounts. */
  align?: 'end';
  /**
   * Hides the column on screens narrower than this breakpoint, for columns people can do
   * without (an owner, a count). The identifying column never has it.
   */
  hideBelow?: 'sm' | 'md';
}

/**
 * The features every table in the app has (ADRs 025 and 030), after Spartan's data table:
 * sorting, a text search, column visibility, row selection and pagination. A table uses what it
 * turns on: sortable columns, a `selectColumn()`, and `app-data-table`'s inputs. A table over a
 * collection the API pages sets `manualPagination`, `manualSorting` and `manualFiltering`, and
 * keeps its state in the URL (`injectTableQuery`). Only the sort and filter functions some
 * table uses are registered. Pages build their columns with
 * `createColumnHelper<DataTableFeatures, T>()` and their table with
 * `injectTable(() => ({ features: dataTableFeatures, ... }))`.
 */
export const dataTableFeatures = tableFeatures({
  rowSortingFeature,
  sortedRowModel: createSortedRowModel(),
  sortFns: {
    alphanumeric: sortFn_alphanumeric,
    basic: sortFn_basic,
    datetime: sortFn_datetime,
    text: sortFn_text,
  },
  columnFilteringFeature,
  globalFilteringFeature,
  filteredRowModel: createFilteredRowModel(),
  filterFns: { includesText: filterFn_includesText },
  columnVisibilityFeature,
  rowSelectionFeature,
  rowPaginationFeature,
  paginatedRowModel: createPaginatedRowModel(),
  columnMeta: metaHelper<DataTableColumnMeta>(),
});

export type DataTableFeatures = typeof dataTableFeatures;

type SortIcon = 'lucideArrowUp' | 'lucideArrowDown' | 'lucideChevronsUpDown';

/** Makes each table's page-size select id unique on the page. */
let nextTableId = 0;

/** The page sizes a paginated table offers; the first is the default. */
export const PageSizes = [10, 20, 50] as const;

/** How long a server-side table waits after the last keystroke before it searches. */
export const SearchDelayMs = 300;

/**
 * Renders a TanStack table with Spartan's styles, after Spartan's data table. It knows how to
 * show and operate a table, never what the table holds:
 * - a toolbar, with a search box (`filterPlaceholder`) and its Clear button, the page's own
 *   buttons (elements marked `dataTableToolbar`) and a column picker (`columnToggle`) listing
 *   the columns that can be hidden;
 * - sortable headers (a button, with `aria-sort` on the header cell), and a visually hidden
 *   caption naming the table and its sort;
 * - four distinct states: loading (placeholder rows, `aria-busy`), an `error`, an empty
 *   collection (`emptyMessage`) and a search with no results (`noResultsMessage`);
 * - columns right-aligned (`meta.align`) or hidden on small screens (`meta.hideBelow`), then
 *   scrolling sideways as a last resort;
 * - a footer with the selected rows' count, when the table has a `selectColumn()`, and
 *   pagination (`paginated`). Without it, every row shows.
 *
 * A table with `manualFiltering` (the API searches) gets the search text after a pause
 * (`SearchDelayMs`); one with `manualPagination` counts the selection on the page shown.
 */
@Component({
  selector: 'app-data-table',
  imports: [
    FlexRender,
    NgIcon,
    HlmButton,
    HlmDropdownMenuImports,
    HlmInput,
    HlmSelectImports,
    HlmTableImports,
  ],
  providers: [
    provideIcons({
      lucideArrowDown,
      lucideArrowUp,
      lucideChevronLeft,
      lucideChevronRight,
      lucideChevronsUpDown,
      lucideSlidersHorizontal,
      lucideX,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './data-table.html',
})
export class DataTable<TData extends RowData> {
  readonly table = input.required<AngularTable<DataTableFeatures, TData>>();
  /** The table's accessible name. */
  readonly label = input.required<string>();
  readonly loading = input(false);
  /** Why the rows couldn't be loaded; shown instead of the rows, never as an empty table. */
  readonly error = input<string | null>(null);
  /** What the empty row says when the collection has nothing in it. */
  readonly emptyMessage = input('Nothing here yet.');
  /** What the empty row says when a search finds nothing. */
  readonly noResultsMessage = input('No results match your search.');
  /** Shows a search box over the searchable columns, with this placeholder ("Search lists…"). */
  readonly filterPlaceholder = input<string>();
  /** Shows the "Columns" menu, to hide and show the columns that can be hidden. */
  readonly columnToggle = input(false, { transform: booleanAttribute });
  /** Pages the rows, with the page size and Previous/Next in the footer. */
  readonly paginated = input(false, { transform: booleanAttribute });

  protected readonly pageSizes = PageSizes;
  protected readonly pageSizeId = `data-table-page-size-${nextTableId++}`;
  /** Placeholder rows while loading. */
  protected readonly placeholderRows = [0, 1, 2];

  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.searchTimer);
    });
  }

  protected readonly filterLabel = computed(() =>
    (this.filterPlaceholder() ?? '').replace(/…$/, '').trim(),
  );
  /** The table's search text: what the URL or the table holds. */
  private readonly appliedFilter = computed(() =>
    String(this.table().atoms.globalFilter.get() ?? ''),
  );
  /** The search box's text, ahead of the table's while a server-side search waits. */
  protected readonly filterText = linkedSignal(() => this.appliedFilter());
  protected readonly pagination = computed(() => this.table().atoms.pagination.get());
  /** The API sorts, searches and pages: the rows are one page of the result. */
  private readonly serverSide = computed(() => this.table().options.manualPagination === true);

  /** The rows to show: one page when paginated, or every sorted, filtered row. */
  protected readonly rows = computed(() =>
    this.paginated()
      ? this.table().getRowModel().rows
      : this.table().getPrePaginatedRowModel().rows,
  );
  protected readonly columnCount = computed(() => this.table().getVisibleLeafColumns().length);
  protected readonly hidableColumns = computed(() =>
    this.table()
      .getAllLeafColumns()
      .filter((column) => column.getCanHide()),
  );
  protected readonly selectable = computed(() => this.table().getColumn('select') !== undefined);
  protected readonly selectedCount = computed(() => this.table().getSelectedRowModel().rows.length);
  protected readonly rowCount = computed(() => this.table().getPrePaginatedRowModel().rows.length);
  protected readonly selectionSummary = computed(() =>
    this.serverSide()
      ? `${this.selectedCount()} of ${this.rows().length} row(s) on this page selected`
      : `${this.selectedCount()} of ${this.rowCount()} row(s) selected`,
  );
  /** Whether a search is applied, so an empty table means "no results", not "nothing yet". */
  protected readonly searching = computed(() => this.appliedFilter().trim() !== '');

  /** The caption: the table's name and how it's sorted, for screen readers. */
  protected readonly caption = computed(() => {
    const sort = this.table().atoms.sorting.get().at(0);
    const column = sort === undefined ? undefined : this.table().getColumn(sort.id);
    if (sort === undefined || column === undefined) {
      return this.label();
    }
    const direction = sort.desc ? 'descending' : 'ascending';
    return `${this.label()}, sorted by ${this.columnName(column)}, ${direction}`;
  });

  protected onFilter(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.filterText.set(value);
    clearTimeout(this.searchTimer);
    if (this.table().options.manualFiltering === true) {
      this.searchTimer = setTimeout(() => {
        this.applyFilter(value);
      }, SearchDelayMs);
    } else {
      this.applyFilter(value);
    }
  }

  protected clearFilter(): void {
    clearTimeout(this.searchTimer);
    this.filterText.set('');
    this.applyFilter('');
  }

  private applyFilter(value: string): void {
    this.table().setGlobalFilter(value);
  }

  protected onPageSize(size: number | null | undefined): void {
    if (size !== null && size !== undefined) {
      this.table().setPageSize(size);
    }
  }

  /** A column's name in the "Columns" menu: its header text, else its id. */
  protected columnName(column: Column<DataTableFeatures, TData>): string {
    const header = column.columnDef.header;
    return typeof header === 'string' ? header : column.id;
  }

  /** A column's `meta.align`, as the header and cells' `data-align` (styled by the template). */
  protected align(column: Column<DataTableFeatures, TData>): string | null {
    return column.columnDef.meta?.align ?? null;
  }

  /** A column's `meta.hideBelow`, as the header and cells' `data-hide-below`. */
  protected hideBelow(column: Column<DataTableFeatures, TData>): string | null {
    return column.columnDef.meta?.hideBelow ?? null;
  }

  protected ariaSort(
    header: Header<DataTableFeatures, TData>,
  ): 'ascending' | 'descending' | 'none' | null {
    if (!header.column.getCanSort()) {
      return null;
    }
    const sorted = header.column.getIsSorted();
    return sorted === 'asc' ? 'ascending' : sorted === 'desc' ? 'descending' : 'none';
  }

  protected sortIcon(header: Header<DataTableFeatures, TData>): SortIcon {
    const sorted = header.column.getIsSorted();
    return sorted === 'asc'
      ? 'lucideArrowUp'
      : sorted === 'desc'
        ? 'lucideArrowDown'
        : 'lucideChevronsUpDown';
  }
}
