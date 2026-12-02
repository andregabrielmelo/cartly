import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { createColumnHelper, injectTable } from '@tanstack/angular-table';
import {
  DataTable,
  type DataTableFeatures,
  dataTableFeatures,
} from '../../components/data-table/data-table';
import { selectColumn } from '../../components/data-table/select-column';

export interface Fruit {
  id: string;
  name: string;
  price: number;
}

const column = createColumnHelper<DataTableFeatures, Fruit>();

/** Twelve fruits: Fruit 1 costs 1, … Fruit 12 costs 12. */
export const fruits: Fruit[] = Array.from({ length: 12 }, (_, index) => ({
  id: `fruit-${index + 1}`,
  name: `Fruit ${index + 1}`,
  price: index + 1,
}));

/** A page with one `app-data-table`, for `data-table.spec.ts`; each input turns a feature on. */
@Component({
  selector: 'app-data-table-host',
  imports: [DataTable],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './data-table-host.html',
})
export class DataTableHost {
  readonly selectable = input(false);
  readonly filterPlaceholder = input<string>();
  readonly columnToggle = input(false);
  readonly paginated = input(false);

  private readonly plainColumns = column.columns([
    column.accessor('name', { header: 'Name', sortFn: 'alphanumeric' }),
    column.accessor('price', { header: 'Price', sortFn: 'basic', enableGlobalFilter: false }),
  ]);
  private readonly selectableColumns = column.columns([
    selectColumn<Fruit>(),
    ...this.plainColumns,
  ]);

  readonly table = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.selectable() ? this.selectableColumns : this.plainColumns,
    data: fruits,
    getRowId: (fruit) => fruit.id,
    globalFilterFn: 'includesString',
  }));
}
