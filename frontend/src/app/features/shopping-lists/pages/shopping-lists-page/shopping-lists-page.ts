import type { TemplateRef } from '@angular/core';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import type { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideEllipsis,
  lucideEye,
  lucideLogOut,
  lucidePencil,
  lucidePlus,
  lucideShare2,
  lucideTrash2,
} from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import type { HlmAlertDialog } from '@spartan-ng/helm/alert-dialog';
import { HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { createColumnHelper, injectTable } from '@tanstack/angular-table';
import type { Observable } from 'rxjs';
import { catchError, forkJoin, map, of } from 'rxjs';
import {
  DataTable,
  type DataTableFeatures,
  dataTableFeatures,
} from '../../../../shared/components/data-table/data-table';
import { problemMessage } from '../../../../core/types/problem';
import { selectColumn } from '../../../../shared/components/data-table/select-column';
import { ShoppingListShareDialog } from '../../components/shopping-list-share-dialog/shopping-list-share-dialog';
import {
  formatMoney,
  formatUpdated,
  type ShoppingListSummary,
} from '../../types/shopping-lists-model';
import { ShoppingListsService } from '../../services/shopping-lists-service';
import { ShoppingListFormDialog } from '../../components/shopping-list-form-dialog/shopping-list-form-dialog';

/** Lists loaded at once, the API's largest page; the table pages them itself. */
export const LISTS_LOADED = 100;

const column = createColumnHelper<DataTableFeatures, ShoppingListSummary>();

const isOwned = (list: ShoppingListSummary) => list.yourRole === 'Owner';

/** "1 list", "2 lists". */
const lists = (count: number) => `${count} ${count === 1 ? 'list' : 'lists'}`;

/** A single row's destructive action, waiting for its confirmation. */
interface PendingAction {
  kind: 'delete' | 'leave';
  list: ShoppingListSummary;
}

/**
 * The user's lists, theirs and the ones shared with them, most recently changed first: a
 * table with a filter, sortable columns, a column picker and pages. Each row's "…" menu views
 * the list and, for its owner, edits, shares or deletes it; a member can leave it instead.
 * Selected rows are deleted (owned) or left (shared) together.
 */
@Component({
  selector: 'app-shopping-lists-page',
  imports: [
    NgIcon,
    HlmAlertDialogImports,
    HlmButton,
    HlmDropdownMenuImports,
    DataTable,
    ShoppingListFormDialog,
    ShoppingListShareDialog,
  ],
  providers: [
    provideIcons({
      lucideEllipsis,
      lucideEye,
      lucideLogOut,
      lucidePencil,
      lucidePlus,
      lucideShare2,
      lucideTrash2,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-lists-page.html',
})
export class ShoppingListsPage {
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);

  protected readonly lists = rxResource({
    stream: () => this.service.list(1, LISTS_LOADED),
  });
  private readonly rows = computed(() => (this.lists.hasValue() ? this.lists.value().items : []));

  protected readonly message = signal<string | null>(null);

  private readonly nameCell = viewChild.required<TemplateRef<unknown>>('nameCell');
  private readonly updatedCell = viewChild.required<TemplateRef<unknown>>('updatedCell');
  private readonly actionsHeader = viewChild.required<TemplateRef<unknown>>('actionsHeader');
  private readonly actionsCell = viewChild.required<TemplateRef<unknown>>('actionsCell');
  private readonly formDialog = viewChild.required(ShoppingListFormDialog);
  private readonly shareDialog = viewChild.required(ShoppingListShareDialog);
  private readonly confirmDialog = viewChild.required<HlmAlertDialog>('confirmDialog');
  private readonly bulkDialog = viewChild.required<HlmAlertDialog>('bulkDialog');

  private readonly columns = column.columns([
    selectColumn<ShoppingListSummary>(),
    column.accessor('name', { header: 'Name', sortFn: 'text', cell: () => this.nameCell() }),
    column.accessor((list) => list.store ?? undefined, {
      id: 'store',
      header: 'Store',
      sortFn: 'text',
      sortUndefined: 'last',
      cell: (info) => info.getValue() ?? '',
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
    column.accessor((list) => (isOwned(list) ? 'You' : list.ownerName), {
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
    column.display({
      id: 'actions',
      header: () => this.actionsHeader(),
      cell: () => this.actionsCell(),
      enableHiding: false,
      enableSorting: false,
    }),
  ]);

  protected readonly table = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.columns,
    data: this.rows(),
    getRowId: (list) => list.id,
    globalFilterFn: 'includesString',
    initialState: {
      sorting: [{ id: 'updatedAtUtc', desc: true }],
      pagination: { pageIndex: 0, pageSize: 10 },
    },
  }));

  protected readonly formatUpdated = formatUpdated;
  protected readonly fullDate = (isoDate: string) => new Date(isoDate).toLocaleString();
  protected readonly isOwned = isOwned;

  // One row

  protected readonly pending = signal<PendingAction | null>(null);

  newList(): void {
    this.formDialog().openToCreate();
  }

  view(list: ShoppingListSummary): void {
    this.router.navigate(['/lists', list.id]);
  }

  edit(list: ShoppingListSummary): void {
    this.formDialog().openToEdit({ id: list.id, name: list.name, store: list.store ?? null });
  }

  share(list: ShoppingListSummary): void {
    this.message.set(null);
    this.service.get(list.id).subscribe({
      next: (loaded) => this.shareDialog().open(loaded),
      error: (error: unknown) =>
        this.message.set(problemMessage(error, `Could not open ${list.name} to share it.`)),
    });
  }

  confirm(kind: PendingAction['kind'], list: ShoppingListSummary): void {
    this.pending.set({ kind, list });
    this.confirmDialog().open();
  }

  run(close: () => void): void {
    const pending = this.pending();
    if (pending === null) {
      return;
    }
    const { kind, list } = pending;
    const request = kind === 'delete' ? this.service.delete(list.id) : this.service.leave(list.id);
    this.message.set(null);
    request.subscribe({
      next: () => {
        close();
        toast.success(kind === 'delete' ? `Deleted ${list.name}` : `Left ${list.name}`);
        this.reload();
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.message.set(problemMessage(error, `Could not ${kind} ${list.name}. Try again.`));
        this.reload();
      },
    });
  }

  /** A dialog changed a list: show the lists as they are now. */
  reload(): void {
    this.lists.reload();
  }

  // Selected rows

  protected readonly selected = computed(() =>
    this.table.getSelectedRowModel().rows.map((row) => row.original),
  );

  /** What the bulk action does to the selected rows: "Delete 2 lists you own and leave 1 shared with you". */
  protected readonly bulkSummary = computed(() => {
    const owned = this.selected().filter(isOwned).length;
    const shared = this.selected().length - owned;
    const parts = [
      owned > 0 ? `delete ${lists(owned)} you own` : '',
      shared > 0 ? `leave ${lists(shared)} shared with you` : '',
    ].filter(Boolean);
    const sentence = parts.join(' and ');
    return sentence.charAt(0).toUpperCase() + sentence.slice(1);
  });

  confirmBulk(): void {
    this.bulkDialog().open();
  }

  runBulk(close: () => void): void {
    const selected = this.selected();
    if (selected.length === 0) {
      close();
      return;
    }
    const requests: Observable<boolean>[] = selected.map((list) =>
      (isOwned(list) ? this.service.delete(list.id) : this.service.leave(list.id)).pipe(
        map(() => true),
        catchError(() => of(false)),
      ),
    );
    this.message.set(null);
    forkJoin(requests).subscribe((results) => {
      close();
      this.table.resetRowSelection();
      const failed = results.filter((done) => !done).length;
      if (failed > 0) {
        this.message.set(`${lists(failed)} could not be deleted or left. Try again.`);
      } else {
        toast.success(`Done: ${this.describe(selected)}`);
      }
      this.reload();
    });
  }

  private describe(selected: ShoppingListSummary[]): string {
    const owned = selected.filter(isOwned).length;
    const shared = selected.length - owned;
    return [owned > 0 ? `deleted ${lists(owned)}` : '', shared > 0 ? `left ${lists(shared)}` : '']
      .filter(Boolean)
      .join(' and ');
  }
}
