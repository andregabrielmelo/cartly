import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { NgTemplateOutlet } from '@angular/common';
import { SharePanel } from '../share-panel/share-panel';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import {
  PRICE_BASES,
  ShoppingList,
  ShoppingListItem,
  UNITS,
  UpdateItemRequest,
  formatMoney,
  newItemId,
  personName,
  splitByChecked,
  unitLabel,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

const CHANGED_MESSAGE = 'The list changed while you were editing. It has been reloaded.';

/** A form field as a number, or null when it's blank. */
function toNumber(value: string): number | null {
  return value.trim() === '' ? null : Number(value);
}

/**
 * One list, for shopping: quick add, the items still to buy with the ones in the cart at the
 * bottom, and the totals. Checking an item shows at once and is rolled back if the server
 * refuses. Every write answers with the whole list, which replaces
 * what's shown. When the list changed elsewhere (409 or 412), it's loaded again.
 */
@Component({
  selector: 'app-list-detail-page',
  imports: [RouterLink, ReactiveFormsModule, NgTemplateOutlet, SharePanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './list-detail-page.html',
})
export class ListDetailPage {
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);

  readonly id = input.required<string>();

  protected readonly units = UNITS;
  protected readonly priceBases = PRICE_BASES;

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
  protected readonly isOwner = computed(() => this.list()?.yourRole === 'Owner');
  protected readonly isShared = computed(() => (this.list()?.people.length ?? 0) > 1);
  protected readonly ownerName = computed(
    () => this.list()?.people.find((person) => person.role === 'Owner')?.name ?? '',
  );
  protected readonly items = computed(() => splitByChecked(this.list()?.items ?? []));

  protected readonly message = signal<string | null>(null);
  protected readonly editingId = signal<string | null>(null);
  protected readonly showSettings = signal(false);
  protected readonly showShare = signal(false);
  protected readonly confirmDelete = signal(false);

  protected readonly addForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
  });

  protected readonly itemForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    note: ['', Validators.maxLength(500)],
    quantity: [''],
    unit: ['Piece'],
    priceAmount: [''],
    priceBasis: ['PerUnit'],
  });

  protected readonly settingsForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    store: ['', Validators.maxLength(100)],
  });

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

  // Items

  addItem(): void {
    const list = this.list();
    if (!list || this.addForm.invalid) {
      this.addForm.markAllAsTouched();
      return;
    }
    const { name } = this.addForm.getRawValue();
    const itemId = newItemId();
    const optimistic: ShoppingListItem = {
      id: itemId,
      name: name.trim(),
      note: null,
      quantity: null,
      unit: null,
      priceAmount: null,
      priceBasis: null,
      lineTotal: null,
      isChecked: false,
      addedBy: list.ownerId,
      addedAtUtc: new Date().toISOString(),
      checkedBy: null,
      checkedAtUtc: null,
    };
    this.list.set({ ...list, items: [...list.items, optimistic] });
    this.addForm.controls.name.reset('');
    this.write(this.service.addItem(list.id, { itemId, name: optimistic.name }), list);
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
    this.write(this.service.removeItem(list.id, item.id), list);
  }

  edit(item: ShoppingListItem): void {
    this.editingId.set(item.id);
    this.itemForm.reset({
      name: item.name,
      note: item.note ?? '',
      quantity: item.quantity?.toString() ?? '',
      unit: item.unit ?? 'Piece',
      priceAmount: item.priceAmount?.toString() ?? '',
      priceBasis: item.priceBasis ?? 'PerUnit',
    });
  }

  saveItem(item: ShoppingListItem): void {
    const list = this.list();
    if (!list || this.itemForm.invalid) {
      this.itemForm.markAllAsTouched();
      return;
    }
    const request = this.itemChanges(item);
    this.editingId.set(null);
    if (Object.keys(request).length > 0) {
      this.write(this.service.updateItem(list.id, item.id, request));
    }
  }

  /** Only the fields that changed, as the API's PATCH expects; emptied ones are cleared. */
  private itemChanges(item: ShoppingListItem): UpdateItemRequest {
    const form = this.itemForm.getRawValue();
    const request: UpdateItemRequest = {};
    if (form.name.trim() !== item.name) {
      request.name = form.name.trim();
    }
    if (form.note.trim() === '' && item.note) {
      request.clearNote = true;
    } else if (form.note.trim() !== '' && form.note.trim() !== item.note) {
      request.note = form.note.trim();
    }
    const quantity = toNumber(form.quantity);
    if (quantity === null && item.quantity != null) {
      request.clearQuantity = true;
    } else if (quantity !== null && (quantity !== item.quantity || form.unit !== item.unit)) {
      request.quantity = quantity;
      request.unit = form.unit;
    }
    const price = toNumber(form.priceAmount);
    if (price === null && item.priceAmount != null) {
      request.clearPrice = true;
    } else if (
      price !== null &&
      (price !== item.priceAmount || form.priceBasis !== item.priceBasis)
    ) {
      request.priceAmount = price;
      request.priceBasis = form.priceBasis;
    }
    return request;
  }

  // The list

  openSettings(): void {
    const list = this.list();
    if (!list) {
      return;
    }
    this.settingsForm.reset({
      name: list.name,
      store: list.store ?? '',
    });
    this.showSettings.set(true);
  }

  saveSettings(): void {
    const list = this.list();
    if (!list || this.settingsForm.invalid) {
      this.settingsForm.markAllAsTouched();
      return;
    }
    const form = this.settingsForm.getRawValue();
    this.showSettings.set(false);
    this.write(
      this.service.update(
        list.id,
        {
          name: form.name.trim() === list.name ? null : form.name.trim(),
          store: form.store.trim() || null,
          clearStore: form.store.trim() === '' && !!list.store,
        },
        list.version,
      ),
    );
  }

  /** Shows a list the share panel got back after a member change. */
  replaceList(list: ShoppingList): void {
    this.list.set(list);
  }

  leave(): void {
    const list = this.list();
    if (!list) {
      return;
    }
    this.service.leave(list.id).subscribe({
      next: () => this.router.navigate(['/lists']),
      error: (error: HttpErrorResponse) => this.failed(error),
    });
  }

  deleteList(): void {
    const list = this.list();
    if (!list) {
      return;
    }
    if (!this.confirmDelete()) {
      this.confirmDelete.set(true);
      return;
    }
    this.service.delete(list.id, list.version).subscribe({
      next: () => this.router.navigate(['/lists']),
      error: (error: HttpErrorResponse) => {
        this.confirmDelete.set(false);
        this.failed(error);
      },
    });
  }

  /**
   * Sends a write; its answer becomes the list. On a refusal, the list goes back to
   * `before` (what was shown before an optimistic change) until it's loaded again.
   */
  private write(request: Observable<ShoppingList>, before?: ShoppingList): void {
    this.message.set(null);
    request.subscribe({
      next: (list) => this.list.set(list),
      error: (error: HttpErrorResponse) => {
        if (before) {
          this.list.set(before);
        }
        this.failed(error);
      },
    });
  }

  private failed(error: HttpErrorResponse): void {
    if (error.status === 409 || error.status === 412) {
      this.message.set(
        error.status === 409 && typeof error.error?.detail === 'string'
          ? `${error.error.detail}`
          : CHANGED_MESSAGE,
      );
    } else if (error.status === 403) {
      this.message.set("Only the list's owner can do that.");
    } else if (error.status === 404) {
      this.message.set('This list or item no longer exists.');
    } else if (error.status === 400) {
      this.message.set('Check the values and try again.');
    } else {
      this.message.set('Something went wrong. Try again.');
    }
    // Show the list as the server has it now, which may have changed elsewhere.
    this.loaded.reload();
  }
}
