import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import type { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideChevronDown,
  lucideChevronRight,
  lucideRotateCcw,
  lucideTrash2,
} from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import type { HlmAlertDialog } from '@spartan-ng/helm/alert-dialog';
import { HlmAlertDialogImports } from '@spartan-ng/helm/alert-dialog';
import { HlmButton } from '@spartan-ng/helm/button';
import type { Observable } from 'rxjs';
import { EMPTY, Subject, catchError, concatMap, from, last, tap } from 'rxjs';
import { problemMessage } from '../../../../core/types/problem';
import { CurrentUserService } from '../../../../core/services/current-user-service';
import { ShoppingListItemDialog } from '../../components/shopping-list-item-dialog/shopping-list-item-dialog';
import { ShoppingListItemQuickAdd } from '../../components/shopping-list-item-quick-add/shopping-list-item-quick-add';
import { ShoppingListHeader } from '../../components/shopping-list-header/shopping-list-header';
import { ShoppingListFormDialog } from '../../components/shopping-list-form-dialog/shopping-list-form-dialog';
import { ShoppingListShareDialog } from '../../components/shopping-list-share-dialog/shopping-list-share-dialog';
import type { ShoppingList, ShoppingListItem } from '../../types/shopping-lists-model';
import {
  formatMoney,
  isOwner,
  newItemId,
  splitByChecked,
  withKnownUsers,
} from '../../types/shopping-lists-model';
import { ShoppingListsService } from '../../services/shopping-lists-service';
import { ShoppingListItemRow } from '../../components/shopping-list-item-row/shopping-list-item-row';

/** "1 item", "3 items". */
const items = (count: number) => `${count} ${count === 1 ? 'item' : 'items'}`;

/** A write waiting its turn, with the list as it was shown before its optimistic change. */
interface QueuedWrite {
  readonly request: Observable<ShoppingList>;
  readonly before: ShoppingList;
  readonly success?: string;
}

/**
 * One list, for shopping, as a checklist (after AnyList, Bring! and Google Keep): an "Add an
 * item" bar, the items still to buy, and the ones in the cart below in a section that folds and
 * can be unchecked or cleared at once. Adding, checking and removing show at once and are rolled
 * back if the server refuses; every write answers with the whole list, which replaces what's
 * shown. The page's writes go out one at a time, since two at once would race the list's
 * version (ADR 024). When the list changed elsewhere (409 or 412), it's loaded again. The page
 * holds the data and the writes; its parts (header, quick add, item rows, dialogs) only show and
 * ask.
 */
@Component({
  selector: 'app-shopping-list-detail-page',
  imports: [
    NgIcon,
    HlmAlertDialogImports,
    HlmButton,
    ShoppingListItemDialog,
    ShoppingListItemQuickAdd,
    ShoppingListItemRow,
    ShoppingListHeader,
    ShoppingListFormDialog,
    ShoppingListShareDialog,
  ],
  providers: [
    provideIcons({ lucideChevronDown, lucideChevronRight, lucideRotateCcw, lucideTrash2 }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-detail-page.html',
})
export class ShoppingListDetailPage {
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
  protected readonly items = computed(() => splitByChecked(this.list()?.items ?? []));
  protected readonly toBuyEmpty = computed(() =>
    this.items().inCart.length > 0
      ? 'Everything is in the cart.'
      : 'The list is empty. Add your first item above.',
  );

  protected readonly message = signal<string | null>(null);
  /** Whether the "In the cart" section is open. */
  protected readonly cartOpen = signal(true);
  protected readonly removeCheckedTitle = computed(
    () => `Remove ${items(this.items().inCart.length)} in the cart?`,
  );

  private readonly itemDialog = viewChild(ShoppingListItemDialog);
  private readonly formDialog = viewChild(ShoppingListFormDialog);
  private readonly shareDialog = viewChild(ShoppingListShareDialog);
  private readonly deleteDialog = viewChild<HlmAlertDialog>('deleteDialog');
  private readonly leaveDialog = viewChild<HlmAlertDialog>('leaveDialog');
  private readonly removeCheckedDialog = viewChild<HlmAlertDialog>('removeCheckedDialog');

  /**
   * The item writes, sent one at a time: two writes to one list at once would race its version
   * (ADR 024), and the server refuses the second with a 409. Not tied to the page's lifetime, so
   * a write already made still reaches the server when the user leaves the page.
   */
  private readonly writes = new Subject<QueuedWrite>();
  /** Writes queued or on their way. While any is, the optimistic list stays shown. */
  private pendingWrites = 0;

  constructor() {
    this.writes
      .pipe(
        concatMap((write) =>
          write.request.pipe(
            tap({
              next: (list) => {
                this.written(list, write);
              },
              error: (error: HttpErrorResponse) => {
                this.writeFailed(error, write);
              },
            }),
            catchError(() => EMPTY),
          ),
        ),
      )
      .subscribe();
  }

  money(amount: number | null | undefined): string {
    return formatMoney(amount, this.list()?.currency ?? 'BRL');
  }

  // Items

  /** The quick-add bar's item: shown at once, with an id made here so a retry adds it once. */
  quickAdd(name: string): void {
    const list = this.list();
    if (!list) {
      return;
    }
    const itemId = newItemId();
    const optimistic: ShoppingListItem = {
      id: itemId,
      name,
      note: null,
      quantity: null,
      unit: null,
      unitPrice: null,
      lineTotal: null,
      isChecked: false,
      addedBy: this.currentUser.profile()?.id ?? list.ownerId,
      addedAtUtc: new Date().toISOString(),
      checkedBy: null,
      checkedAtUtc: null,
    };
    this.list.set({ ...list, items: [...list.items, optimistic] });
    this.write(this.service.addItem(list.id, { itemId, name }), list);
  }

  addWithDetails(name: string): void {
    this.itemDialog()?.openToAdd(name);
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

  // The cart

  /** Puts everything in the cart back on the list to buy, as when reusing a list. */
  uncheckAll(): void {
    const list = this.list();
    const checked = this.items().inCart;
    if (!list || checked.length === 0) {
      return;
    }
    this.list.set({
      ...list,
      items: list.items.map((item) => ({ ...item, isChecked: false })),
    });
    this.writeEach(
      checked,
      (item) => this.service.setChecked(list.id, item.id, false),
      list,
      `Unchecked ${items(checked.length)}`,
    );
  }

  confirmRemoveChecked(): void {
    this.removeCheckedDialog()?.open();
  }

  removeChecked(close: () => void): void {
    close();
    const list = this.list();
    const checked = this.items().inCart;
    if (!list || checked.length === 0) {
      return;
    }
    this.list.set({ ...list, items: list.items.filter((item) => !item.isChecked) });
    this.writeEach(
      checked,
      (item) => this.service.removeItem(list.id, item.id),
      list,
      `Removed ${items(checked.length)}`,
    );
  }

  // The list

  openSettings(): void {
    const list = this.list();
    if (list) {
      this.formDialog()?.openToEdit(list);
    }
  }

  share(): void {
    const list = this.list();
    if (list) {
      this.shareDialog()?.open(list);
    }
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
   * Queues a write, sent once the writes before it are answered. Its answer becomes the list
   * when no other write is waiting; until then the optimistic list stays, so a later change
   * doesn't flicker back. On a refusal, the list goes back to `before` (what was shown before
   * its optimistic change), or keeps the later changes still on their way, until it's loaded
   * again.
   */
  private write(request: Observable<ShoppingList>, before: ShoppingList, success?: string): void {
    this.message.set(null);
    this.pendingWrites++;
    this.writes.next({ request, before, success });
  }

  private written(list: ShoppingList, write: QueuedWrite): void {
    this.pendingWrites--;
    if (this.pendingWrites === 0) {
      this.list.set(withKnownUsers(list, this.list()));
    }
    if (write.success) {
      toast.success(write.success);
    }
  }

  private writeFailed(error: HttpErrorResponse, write: QueuedWrite): void {
    this.pendingWrites--;
    if (this.pendingWrites === 0) {
      this.list.set(write.before);
    }
    this.failed(error);
  }

  /** Sends one write per item, one after another, as one queued write. The last answer counts. */
  private writeEach(
    targets: readonly ShoppingListItem[],
    request: (item: ShoppingListItem) => Observable<ShoppingList>,
    before: ShoppingList,
    success: string,
  ): void {
    this.write(from(targets).pipe(concatMap(request), last()), before, success);
  }

  private failed(error: HttpErrorResponse): void {
    this.message.set(problemMessage(error, 'Something went wrong. Try again.'));
    // Show the list as the server has it now, which may have changed elsewhere.
    this.loaded.reload();
  }
}
