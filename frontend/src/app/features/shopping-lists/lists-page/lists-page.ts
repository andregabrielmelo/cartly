import {
  ChangeDetectionStrategy,
  Component,
  TemplateRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { createColumnHelper, injectTable, type SortingState } from '@tanstack/angular-table';
import { HlmInput } from '@spartan-ng/helm/input';
import {
  DataTable,
  type DataTableFeatures,
  dataTableFeatures,
} from '../../../shared/data-table/data-table';
import { formatMoney, formatUpdated, type ShoppingListSummary } from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';
import { CreateListDialog } from './create-list-dialog';

/** Lists per page. */
export const PAGE_SIZE = 50;

const column = createColumnHelper<DataTableFeatures, ShoppingListSummary>();

/** The user's lists, theirs and the ones shared with them, most recently changed first. */
@Component({
  selector: 'app-lists-page',
  imports: [RouterLink, HlmInput, DataTable, CreateListDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './lists-page.html',
})
export class ListsPage {
  private readonly service = inject(ShoppingListsService);

  protected readonly lists = rxResource({
    stream: () => this.service.list(1, PAGE_SIZE),
  });
  private readonly rows = computed(() => (this.lists.hasValue() ? this.lists.value().items : []));

  protected readonly filter = signal('');
  private readonly sorting = signal<SortingState>([{ id: 'updatedAtUtc', desc: true }]);

  private readonly nameCell = viewChild.required<TemplateRef<unknown>>('nameCell');
  private readonly updatedCell = viewChild.required<TemplateRef<unknown>>('updatedCell');

  private readonly columns = column.columns([
    column.accessor('name', { header: 'Name', sortFn: 'text', cell: () => this.nameCell() }),
    column.accessor((list) => list.store ?? '', {
      id: 'store',
      header: 'Store',
      enableSorting: false,
    }),
    column.accessor((list) => `${list.checkedItemCount}/${list.itemCount}`, {
      id: 'items',
      header: 'In cart',
      enableSorting: false,
      enableGlobalFilter: false,
    }),
    column.accessor('total', {
      header: 'Total',
      sortFn: 'basic',
      enableGlobalFilter: false,
      cell: (info) => formatMoney(info.getValue(), info.row.original.currency),
    }),
    column.accessor((list) => (list.yourRole === 'Owner' ? 'You' : list.ownerName), {
      id: 'owner',
      header: 'Owner',
      enableSorting: false,
    }),
    column.accessor('updatedAtUtc', {
      header: 'Updated',
      sortFn: 'text',
      enableGlobalFilter: false,
      cell: () => this.updatedCell(),
    }),
  ]);

  protected readonly table = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.columns,
    data: this.rows(),
    getRowId: (list) => list.id,
    globalFilterFn: 'includesString',
    state: { globalFilter: this.filter(), sorting: this.sorting() },
    onGlobalFilterChange: (next) =>
      typeof next === 'function' ? this.filter.update(next) : this.filter.set(next),
    onSortingChange: (next) =>
      typeof next === 'function' ? this.sorting.update(next) : this.sorting.set(next),
  }));

  protected readonly emptyMessage = computed(() =>
    this.filter().trim() !== ''
      ? 'No lists match the filter.'
      : 'No lists yet. Create your first list.',
  );

  protected readonly formatUpdated = formatUpdated;
  protected readonly fullDate = (isoDate: string) => new Date(isoDate).toLocaleString();

  protected onFilter(event: Event): void {
    this.filter.set((event.target as HTMLInputElement).value);
  }
}
