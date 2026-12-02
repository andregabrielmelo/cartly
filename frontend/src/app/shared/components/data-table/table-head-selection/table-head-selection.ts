import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { type RowData, type Table } from '@tanstack/angular-table';
import { HlmCheckbox } from '@spartan-ng/helm/checkbox';
import { type DataTableFeatures } from '../data-table';

/** The select column's header (`selectColumn()`): selects or clears every row on the page. */
@Component({
  selector: 'app-table-head-selection',
  imports: [HlmCheckbox],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './table-head-selection.html',
})
export class TableHeadSelection {
  /** Set by the table's flex-render context. */
  readonly table = input.required<Table<DataTableFeatures, RowData>>();

  protected readonly allSelected = computed(() => this.table().getIsAllPageRowsSelected());
  protected readonly someSelected = computed(
    () => this.table().getIsSomePageRowsSelected() && !this.allSelected(),
  );
}
