import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { type Row, type RowData } from '@tanstack/angular-table';
import { HlmCheckbox } from '@spartan-ng/helm/checkbox';
import { type DataTableFeatures } from '../data-table';

/** A row's checkbox in the select column (`selectColumn()`). */
@Component({
  selector: 'app-table-row-selection',
  imports: [HlmCheckbox],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './table-row-selection.html',
})
export class TableRowSelection {
  /** Set by the table's flex-render context. */
  readonly row = input.required<Row<DataTableFeatures, RowData>>();
}
