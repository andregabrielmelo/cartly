import {
  ChangeDetectionStrategy,
  Component,
  TemplateRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowLeft,
  lucideEllipsis,
  lucideLogOut,
  lucidePencil,
  lucidePlus,
  lucideSettings,
  lucideShare2,
  lucideTrash2,
} from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmAlertDialog, HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { HlmTooltip } from '@spartan-ng/helm/tooltip';
import { createColumnHelper, injectTable } from '@tanstack/angular-table';
import { Observable } from 'rxjs';
import { CurrentUserService } from '../../../core/auth/current-user-service';
import {
  DataTable,
  type DataTableFeatures,
  dataTableFeatures,
} from '../../../shared/data-table/data-table';
import { SharePanel } from '../share-panel/share-panel';
import {
  ShoppingList,
  ShoppingListItem,
  formatMoney,
  isOwner,
  personName,
  splitByChecked,
  unitLabel,
  withKnownUsers,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';
import { ItemDialog } from './item-dialog';
import { ListSettingsDialog } from './list-settings-dialog';
import { describeWriteError } from './list-write-errors';

const column = createColumnHelper<DataTableFeatures, ShoppingListItem>();

/**
 * One list, for shopping: the items still to buy, the ones in the cart below, and the totals.
 * Items are added and edited in a dialog; checking and removing one shows at once and is rolled
 * back if the server refuses. Every write answers with the whole list, which replaces what's
 * shown. When the list changed elsewhere (409 or 412), it's loaded again.
 */
@Component({
  selector: 'app-list-detail-page',
  imports: [
    RouterLink,
    NgIcon,
    HlmAlertDialogImports,
    HlmButton,
    HlmDialogImports,
    HlmDropdownMenuImports,
    HlmTooltip,
    DataTable,
    ItemDialog,
    ListSettingsDialog,
    SharePanel,
  ],
  providers: [
    provideIcons({
      lucideArrowLeft,
      lucideEllipsis,
      lucideLogOut,
      lucidePencil,
      lucidePlus,
      lucideSettings,
      lucideShare2,
      lucideTrash2,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './list-detail-page.html',
})
export class ListDetailPage {
  private readonly service = inject(ShoppingListsService);
  private readonly currentUser = inject(CurrentUserService);
  private readonly router = inject(Router);

  readonly id = input.required<string>();

  private readonly loaded = rxResource({
    params: () => ({ id: this.id() }),
    stream: ({ params }) => this.service.get(params.id),
  });

  /** What's shown: the loaded list, then each write's answer, or an optimistic change. */
  protected readonly list = linkedSignal<ShoppingList | undefined>(() =>
    this.loaded.hasValue() ? this.loaded.value() : undefined,
  );
  protected readonly loadError = computed(() => this.loaded.error() !== undefined);

  /** Everyone on a list changes its items; only the owner manages the list itself. */
  protected readonly isOwner = computed(() => {
    const list = this.list();
    return list !== undefined && isOwner(list, this.currentUser.profile()?.id);
  });
  protected readonly isShared = computed(() => (this.list()?.members.length ?? 0) > 0);
  protected readonly ownerName = computed(() => this.list()?.owner?.name ?? '');
  protected readonly items = computed(() => splitByChecked(this.list()?.items ?? []));

  protected readonly message = signal<string | null>(null);

  private readonly itemDialog = viewChild(ItemDialog);
  private readonly settingsDialog = viewChild(ListSettingsDialog);
  private readonly deleteDialog = viewChild<HlmAlertDialog>('deleteDialog');
  private readonly leaveDialog = viewChild<HlmAlertDialog>('leaveDialog');

  // The tables' columns; who checked an item is shown only on a shared list.

  private readonly checkCell = viewChild.required<TemplateRef<unknown>>('checkCell');
  private readonly checkHeader = viewChild.required<TemplateRef<unknown>>('checkHeader');
  private readonly itemCell = viewChild.required<TemplateRef<unknown>>('itemCell');
  private readonly actionsCell = viewChild.required<TemplateRef<unknown>>('actionsCell');
  private readonly actionsHeader = viewChild.required<TemplateRef<unknown>>('actionsHeader');

  private readonly baseColumns = [
    column.display({
      id: 'check',
      header: () => this.checkHeader(),
      cell: () => this.checkCell(),
    }),
    column.accessor('name', { header: 'Item', sortFn: 'text', cell: () => this.itemCell() }),
    column.accessor((item) => this.quantityText(item), {
      id: 'quantity',
      header: 'Quantity',
      enableSorting: false,
    }),
    column.accessor((item) => this.unitPriceText(item), {
      id: 'unitPrice',
      header: 'Unit price',
      enableSorting: false,
    }),
    column.accessor((item) => item.lineTotal ?? undefined, {
      id: 'lineTotal',
      header: 'Total',
      sortFn: 'basic',
      sortUndefined: 'last',
      cell: (info) => this.money(info.getValue()),
    }),
  ];
  private readonly whoColumn = column.accessor((item) => this.checkedByText(item), {
    id: 'checkedBy',
    header: 'Checked by',
    enableSorting: false,
  });
  private readonly actionsColumn = column.display({
    id: 'actions',
    header: () => this.actionsHeader(),
    cell: () => this.actionsCell(),
  });
  private readonly ownColumns = column.columns([...this.baseColumns, this.actionsColumn]);
  private readonly sharedColumns = column.columns([
    ...this.baseColumns,
    this.whoColumn,
    this.actionsColumn,
  ]);
  private readonly columns = computed(() =>
    this.isShared() ? this.sharedColumns : this.ownColumns,
  );

  protected readonly toBuyTable = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.columns(),
    data: this.items().toBuy,
    getRowId: (item) => item.id,
  }));
  protected readonly inCartTable = injectTable(() => ({
    features: dataTableFeatures,
    columns: this.columns(),
    data: this.items().inCart,
    getRowId: (item) => item.id,
  }));

  protected readonly toBuyEmpty = computed(() =>
    this.items().inCart.length > 0
      ? 'Everything is in the cart.'
      : 'The list is empty. Add your first item.',
  );

  money(amount: number | null | undefined): string {
    return formatMoney(amount, this.list()?.currency ?? 'BRL');
  }

  /** Who put a checked item in the cart, on a shared list. */
  checkedByText(item: ShoppingListItem): string {
    const list = this.list();
    return list && this.isShared() && item.checkedBy != null
      ? personName(list, item.checkedBy)
      : '';
  }

  quantityText(item: ShoppingListItem): string {
    return item.quantity === null || item.quantity === undefined
      ? ''
      : `${item.quantity} ${unitLabel(item.unit)}`;
  }

  /** The price of one unit, as a receipt shows it: "R$ 5.99/kg". */
  unitPriceText(item: ShoppingListItem): string {
    if (item.unitPrice === null || item.unitPrice === undefined) {
      return '';
    }
    const per = item.unit && item.unit !== 'Piece' ? `/${unitLabel(item.unit)}` : '';
    return `${this.money(item.unitPrice)}${per}`;
  }

  // Items

  addItem(): void {
    this.itemDialog()?.openToAdd();
  }

  editItem(item: ShoppingListItem): void {
    this.itemDialog()?.openToEdit(item);
  }

  toggle(item: ShoppingListItem): void {
    const list = this.list();
    if (!list) {
      return;
    }
    const checked = !item.isChecked;
    this.list.set({
      ...list,
      items: list.items.map((other) =>
        other.id === item.id ? { ...other, isChecked: checked } : other,
      ),
    });
    this.write(this.service.setChecked(list.id, item.id, checked), list);
  }

  remove(item: ShoppingListItem): void {
    const list = this.list();
    if (!list) {
      return;
    }
    this.list.set({ ...list, items: list.items.filter((other) => other.id !== item.id) });
    this.write(this.service.removeItem(list.id, item.id), list, `Removed ${item.name}`);
  }

  // The list

  openSettings(): void {
    this.settingsDialog()?.open();
  }

  confirmDelete(): void {
    this.deleteDialog()?.open();
  }

  confirmLeave(): void {
    this.leaveDialog()?.open();
  }

  /** Shows a list a dialog or the share panel got back from a write. */
  replaceList(list: ShoppingList): void {
    this.message.set(null);
    this.list.set(withKnownUsers(list, this.list()));
  }

  /** A dialog's write was refused: load the list as the server has it now. */
  reload(): void {
    this.loaded.reload();
  }

  leave(close: () => void): void {
    const list = this.list();
    if (!list) {
      return;
    }
    this.service.leave(list.id).subscribe({
      next: () => {
        close();
        toast.success(`Left ${list.name}`);
        this.router.navigate(['/lists']);
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.failed(error);
      },
    });
  }

  deleteList(close: () => void): void {
    const list = this.list();
    if (!list) {
      return;
    }
    this.service.delete(list.id, list.version).subscribe({
      next: () => {
        close();
        toast.success(`Deleted ${list.name}`);
        this.router.navigate(['/lists']);
      },
      error: (error: HttpErrorResponse) => {
        close();
        this.failed(error);
      },
    });
  }

  /**
   * Sends a write; its answer becomes the list. On a refusal, the list goes back to
   * `before` (what was shown before an optimistic change) until it's loaded again.
   */
  private write(request: Observable<ShoppingList>, before?: ShoppingList, success?: string): void {
    this.message.set(null);
    request.subscribe({
      next: (list) => {
        this.list.set(withKnownUsers(list, this.list()));
        if (success) {
          toast.success(success);
        }
      },
      error: (error: HttpErrorResponse) => {
        if (before) {
          this.list.set(before);
        }
        this.failed(error);
      },
    });
  }

  private failed(error: HttpErrorResponse): void {
    this.message.set(describeWriteError(error));
    // Show the list as the server has it now, which may have changed elsewhere.
    this.loaded.reload();
  }
}
