import { type RowData, createColumnHelper } from '@tanstack/angular-table';
import { type DataTableFeatures } from './data-table';
import { TableHeadSelection } from './table-head-selection/table-head-selection';
import { TableRowSelection } from './table-row-selection/table-row-selection';

/**
 * The checkbox column that lets people select rows: put it first in a table's columns, and
 * `app-data-table` shows how many rows are selected. A table without it has no selection.
 */
export function selectColumn<TData extends RowData>() {
  return createColumnHelper<DataTableFeatures, TData>().display({
    id: 'select',
    header: () => TableHeadSelection,
    cell: () => TableRowSelection,
    enableHiding: false,
    enableSorting: false,
  });
}
