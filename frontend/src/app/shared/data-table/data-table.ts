import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowDown, lucideArrowUp, lucideChevronsUpDown } from '@ng-icons/lucide';
import {
  type AngularTable,
  type Header,
  type RowData,
  columnFilteringFeature,
  createFilteredRowModel,
  createSortedRowModel,
  filterFn_includesString,
  FlexRender,
  globalFilteringFeature,
  rowSortingFeature,
  sortFn_basic,
  sortFn_datetime,
  sortFn_text,
  tableFeatures,
} from '@tanstack/angular-table';
import { HlmTableImports } from '@spartan-ng/helm/table';

/**
 * The features every table in the app has (ADR 025): client-side sorting and a text filter
 * over the loaded rows. Pages build their columns with `createColumnHelper<DataTableFeatures, T>()`
 * and their table with `injectTable(() => ({ features: dataTableFeatures, ... }))`.
 */
export const dataTableFeatures = tableFeatures({
  rowSortingFeature,
  sortedRowModel: createSortedRowModel(),
  sortFns: { basic: sortFn_basic, datetime: sortFn_datetime, text: sortFn_text },
  columnFilteringFeature,
  globalFilteringFeature,
  filteredRowModel: createFilteredRowModel(),
  filterFns: { includesString: filterFn_includesString },
});

export type DataTableFeatures = typeof dataTableFeatures;

type SortIcon = 'lucideArrowUp' | 'lucideArrowDown' | 'lucideChevronsUpDown';

/**
 * Renders a TanStack table with Spartan's table styles: sortable headers (a button, with
 * `aria-sort` on the header cell), a loading row, an empty row, and horizontal scrolling on
 * narrow screens. Cells render what their column defines (text, or a template for links and
 * menus).
 */
@Component({
  selector: 'app-data-table',
  imports: [FlexRender, NgIcon, HlmTableImports],
  providers: [provideIcons({ lucideArrowDown, lucideArrowUp, lucideChevronsUpDown })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './data-table.html',
})
export class DataTable<TData extends RowData> {
  readonly table = input.required<AngularTable<DataTableFeatures, TData>>();
  /** The table's accessible name. */
  readonly label = input.required<string>();
  readonly loading = input(false);
  /** What the empty row says when there are no rows to show. */
  readonly emptyMessage = input('Nothing here yet.');

  protected readonly columnCount = computed(() => this.table().getAllLeafColumns().length);

  protected ariaSort(
    header: Header<DataTableFeatures, TData, unknown>,
  ): 'ascending' | 'descending' | 'none' | null {
    if (!header.column.getCanSort()) {
      return null;
    }
    const sorted = header.column.getIsSorted();
    return sorted === 'asc' ? 'ascending' : sorted === 'desc' ? 'descending' : 'none';
  }

  protected sortIcon(header: Header<DataTableFeatures, TData, unknown>): SortIcon {
    const sorted = header.column.getIsSorted();
    return sorted === 'asc'
      ? 'lucideArrowUp'
      : sorted === 'desc'
        ? 'lucideArrowDown'
        : 'lucideChevronsUpDown';
  }
}
