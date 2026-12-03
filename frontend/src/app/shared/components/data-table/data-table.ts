import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowDown,
  lucideArrowUp,
  lucideChevronLeft,
  lucideChevronRight,
  lucideChevronsUpDown,
  lucideSlidersHorizontal,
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
  filterFn_includesString,
  FlexRender,
  globalFilteringFeature,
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

/**
 * The features every table in the app has (ADR 025), after Spartan's data table: sorting, a
 * text filter, column visibility, row selection and pagination over the loaded rows. A table
 * uses what it turns on: sortable columns, a `selectColumn()`, and `app-data-table`'s inputs.
 * Pages build their columns with `createColumnHelper<DataTableFeatures, T>()` and their table
 * with `injectTable(() => ({ features: dataTableFeatures, ... }))`.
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
  filterFns: { includesString: filterFn_includesString },
  columnVisibilityFeature,
  rowSelectionFeature,
  rowPaginationFeature,
  paginatedRowModel: createPaginatedRowModel(),
});

export type DataTableFeatures = typeof dataTableFeatures;

type SortIcon = 'lucideArrowUp' | 'lucideArrowDown' | 'lucideChevronsUpDown';

/** Makes each table's page-size select id unique on the page. */
let nextTableId = 0;

/** The page sizes a paginated table offers. */
export const PageSizes = [10, 20, 50] as const;

/**
 * Renders a TanStack table with Spartan's styles, after Spartan's data table:
 * - a toolbar, with a filter (`filterPlaceholder`), the page's own buttons (elements marked
 *   `dataTableToolbar`) and a column picker (`columnToggle`);
 * - sortable headers (a button, with `aria-sort` on the header cell), a loading row and an
 *   empty row, scrolling sideways on narrow screens;
 * - a footer with the selected rows' count, when the table has a `selectColumn()`, and
 *   pagination (`paginated`). Without it, every row shows.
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
  /** What the empty row says when there are no rows at all. */
  readonly emptyMessage = input('Nothing here yet.');
  /** Shows a filter over every filterable column, with this placeholder ("Filter lists…"). */
  readonly filterPlaceholder = input<string>();
  /** Shows the "Columns" menu, to hide and show the columns that can be hidden. */
  readonly columnToggle = input(false, { transform: booleanAttribute });
  /** Pages the rows, with the page size and Previous/Next in the footer. */
  readonly paginated = input(false, { transform: booleanAttribute });

  protected readonly pageSizes = PageSizes;
  protected readonly pageSizeId = `data-table-page-size-${nextTableId++}`;

  protected readonly filterLabel = computed(() =>
    (this.filterPlaceholder() ?? '').replace(/…$/, '').trim(),
  );
  protected readonly filterValue = computed(() =>
    String(this.table().atoms.globalFilter.get() ?? ''),
  );
  protected readonly pagination = computed(() => this.table().atoms.pagination.get());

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
  protected readonly empty = computed(() =>
    this.filterValue().trim() !== '' && this.table().getPreFilteredRowModel().rows.length > 0
      ? 'No results match the filter.'
      : this.emptyMessage(),
  );

  protected onFilter(event: Event): void {
    this.table().setGlobalFilter((event.target as HTMLInputElement).value);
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
