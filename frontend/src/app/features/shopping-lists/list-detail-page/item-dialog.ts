import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialog, HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import { Observable } from 'rxjs';
import {
  AddItemRequest,
  ShoppingList,
  ShoppingListItem,
  UNITS,
  UpdateItemRequest,
  lineTotalFor,
  newItemId,
  oneUnitLabel,
  unitLabel,
  unitPriceFor,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';
import { describeWriteError } from './list-write-errors';

/**
 * A form field as a number, or null when it's blank. A `type="number"` input gives the form a
 * number (or null) once someone types in it, and a string before that.
 */
function toNumber(value: string | number | null | undefined): number | null {
  if (value === null || value === undefined) {
    return null;
  }
  if (typeof value === 'number') {
    return Number.isNaN(value) ? null : value;
  }
  return value.trim() === '' ? null : Number(value);
}

/**
 * The list page's item dialog, for adding an item with all its fields or editing one. The unit
 * price and the total fill each other in; only the unit price is saved. It saves itself, keeps
 * a refusal in place, and closes once the API has the item: `saved` gives the list it answered
 * with, `failed` asks the page to load the list again.
 */
@Component({
  selector: 'app-item-dialog',
  imports: [
    ReactiveFormsModule,
    HlmButton,
    HlmDialogImports,
    HlmFieldImports,
    HlmInput,
    HlmSelectImports,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './item-dialog.html',
})
export class ItemDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly dialog = viewChild.required(HlmDialog);

  readonly list = input.required<ShoppingList>();
  readonly saved = output<ShoppingList>();
  readonly failed = output<void>();

  protected readonly units = UNITS;
  protected readonly unitText = (name: string) => unitLabel(name);
  protected readonly oneUnitLabel = oneUnitLabel;

  /** The item being edited, or null when adding. */
  protected readonly editing = signal<ShoppingListItem | null>(null);
  protected readonly title = computed(() => (this.editing() === null ? 'Add item' : 'Edit item'));
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  /** A new item's id, made when the dialog opens, so sending it again never adds it twice. */
  private newId = '';

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    note: ['', Validators.maxLength(500)],
    quantity: [''],
    unit: ['Piece'],
    unitPrice: [''],
    total: [''],
  });

  constructor() {
    const { unitPrice, total, quantity } = this.form.controls;
    unitPrice.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.fillTotal());
    quantity.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.fillTotal());
    total.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.fillUnitPrice());
  }

  openToAdd(): void {
    this.editing.set(null);
    this.newId = newItemId();
    this.form.reset(undefined, { emitEvent: false });
    this.open();
  }

  openToEdit(item: ShoppingListItem): void {
    this.editing.set(item);
    this.form.reset(
      {
        name: item.name,
        note: item.note ?? '',
        quantity: item.quantity?.toString() ?? '',
        unit: item.unit ?? 'Piece',
        unitPrice: item.unitPrice?.toString() ?? '',
        total: item.lineTotal?.toString() ?? '',
      },
      { emitEvent: false },
    );
    this.open();
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const item = this.editing();
    const listId = this.list().id;
    if (item === null) {
      const request = this.addRequest();
      this.send(this.service.addItem(listId, request), `Added ${request.name}`);
      return;
    }
    const changes = this.itemChanges(item);
    if (Object.keys(changes).length === 0) {
      this.dialog().close();
      return;
    }
    this.send(this.service.updateItem(listId, item.id, changes), `Saved ${item.name}`);
  }

  private open(): void {
    this.error.set(null);
    this.saving.set(false);
    this.dialog().open();
  }

  private send(request: Observable<ShoppingList>, success: string): void {
    this.saving.set(true);
    this.error.set(null);
    request.subscribe({
      next: (list) => {
        this.saving.set(false);
        this.dialog().close();
        this.saved.emit(list);
        toast.success(success);
      },
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(describeWriteError(error));
        this.failed.emit();
      },
    });
  }

  /** Every field the API takes for a new item; blank ones are left out. */
  private addRequest(): AddItemRequest {
    const form = this.form.getRawValue();
    const quantity = toNumber(form.quantity);
    return {
      itemId: this.newId,
      name: form.name.trim(),
      note: form.note.trim() || null,
      quantity,
      unit: quantity === null ? null : form.unit,
      unitPrice: toNumber(form.unitPrice),
    };
  }

  /** Only the fields that changed, as the API's PATCH expects; emptied ones are cleared. */
  private itemChanges(item: ShoppingListItem): UpdateItemRequest {
    const form = this.form.getRawValue();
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
    const unitPrice = toNumber(form.unitPrice);
    if (unitPrice === null && item.unitPrice != null) {
      request.clearUnitPrice = true;
    } else if (unitPrice !== null && unitPrice !== item.unitPrice) {
      request.unitPrice = unitPrice;
    }
    return request;
  }

  /** A new unit price, or a new quantity: the total follows from the unit price. */
  private fillTotal(): void {
    const { unitPrice, quantity } = this.form.getRawValue();
    const price = toNumber(unitPrice);
    this.form.controls.total.setValue(
      price === null
        ? ''
        : lineTotalFor(price, toNumber(quantity), this.list().currency).toString(),
      { emitEvent: false },
    );
  }

  /** A typed total: the unit price is the total over the quantity. */
  private fillUnitPrice(): void {
    const { total, quantity } = this.form.getRawValue();
    const amount = toNumber(total);
    this.form.controls.unitPrice.setValue(
      amount === null
        ? ''
        : unitPriceFor(amount, toNumber(quantity), this.list().currency).toString(),
      { emitEvent: false },
    );
  }
}
