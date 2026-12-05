import type { TemplateRef } from '@angular/core';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import type { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideEllipsis,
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
import {
  type SortFields,
  injectTableQuery,
  toPage,
  toPageSize,
  toSearch,
} from '../../../../shared/components/data-table/table-query';
import { ShoppingListShareDialog } from '../../components/shopping-list-share-dialog/shopping-list-share-dialog';
import {
  formatMoney,
  formatUpdated,
  type ShoppingListSummary,
} from '../../types/shopping-lists-model';
import { ShoppingListsService } from '../../services/shopping-lists-service';
import { ShoppingListFormDialog } from '../../components/shopping-list-form-dialog/shopping-list-form-dialog';

/** The sortable columns and the API's `sort` field for each. */
const SortFieldsByColumn: SortFields = {
  name: 'name',
  store: 'store',
  updatedAtUtc: 'updated',
};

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
 * table the API sorts, searches and pages (ADR 030), its state in the URL
 * (`/lists?page=2&size=20&sort=-updated&q=milk`). A list's name opens it; each row's "…" menu
 * edits, shares or deletes it for its owner, or leaves it for a member. The rows selected on
 * the page shown are deleted (owned) or left (shared) together; changing the page, the sort or
 * the search clears the selection.
 */
@Component({
  selector: 'app-shopping-lists-page',
  imports: [
    RouterLink,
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

  readonly page = input(1, { transform: toPage });
  readonly size = input(toPageSize(undefined), { transform: toPageSize });
  readonly sort = input<string | undefined>();
  readonly q = input('', { transform: toSearch });

  private readonly tableQuery = injectTableQuery(
    { page: this.page, size: this.size, sort: this.sort, q: this.q },
    SortFieldsByColumn,
    [{ id: 'updatedAtUtc', desc: true }],
  );

  /** The page of lists the URL asks for, loaded again whenever it changes. */
  protected readonly lists = rxResource({
    params: () => this.tableQuery.query(),
    stream: ({ params }) => this.service.list(params),
  });
  private readonly rows = computed(() => (this.lists.hasValue() ? this.lists.value().items : []));
  /** How many lists match, kept while the next page loads so the pager doesn't jump. */
  private readonly totalCount = linkedSignal<number | undefined, number>({
    source: () => (this.lists.hasValue() ? this.lists.value().totalCount : undefined),
    computation: (total, previous) => total ?? previous?.value ?? 0,
  });
  protected readonly loadError = computed(() => {
    const error = this.lists.error();
    return error === undefined ? null : problemMessage(error, 'Could not load your lists.');
  });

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
    // The name identifies the list and opens it, so it can't be hidden.
    column.accessor('name', {
      header: 'Name',
      sortFn: 'text',
      enableHiding: false,
      cell: () => this.nameCell(),
    }),
    column.accessor((list) => list.store ?? undefined, {
      id: 'store',
      header: 'Store',
      sortFn: 'text',
      sortUndefined: 'last',
      cell: (info) => info.getValue() ?? '',
      meta: { hideBelow: 'sm' },
    }),
    column.accessor((list) => `${list.checkedItemCount}/${list.itemCount}`, {
      id: 'items',
      header: 'In cart',
      enableSorting: false,
      enableGlobalFilter: false,
      meta: { align: 'end', hideBelow: 'md' },
    }),
    column.accessor('total', {
      header: 'Total',
      // Lists can be in different currencies, so totals aren't compared (TODO.md).
      enableSorting: false,
      enableGlobalFilter: false,
      cell: (info) => formatMoney(info.getValue(), info.row.original.currency),
      meta: { align: 'end' },
    }),
    column.accessor((list) => (isOwned(list) ? 'You' : list.ownerName), {
      id: 'owner',
      header: 'Owner',
      enableSorting: false,
      meta: { hideBelow: 'md' },
    }),
    column.accessor((list) => new Date(list.updatedAtUtc), {
      id: 'updatedAtUtc',
      header: 'Updated',
      sortFn: 'datetime',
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
    rowCount: this.totalCount(),
    ...this.tableQuery.tableOptions(),
  }));

  constructor() {
    // The selection is the page's: another page, sort or search starts it again.
    effect(() => {
      this.tableQuery.query();
      untracked(() => {
        this.table.resetRowSelection();
      });
    });
  }

  protected readonly formatUpdated = formatUpdated;
  protected readonly fullDate = (isoDate: string) => new Date(isoDate).toLocaleString();
  protected readonly isOwned = isOwned;

  // One row

  protected readonly pending = signal<PendingAction | null>(null);

  newList(): void {
    this.formDialog().openToCreate();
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
