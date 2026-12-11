import { ErrorCode } from '../../../../core/enums/error-code';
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
import { FormField, form, maxLength, min, required, submit } from '@angular/forms/signals';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialog, HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import type { Observable } from 'rxjs';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../../../../core/types/problem';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import type {
  AddItemRequest,
  ShoppingList,
  ShoppingListItem,
  UpdateItemRequest,
} from '../../types/shopping-lists-model';
import { lineTotalFor, newItemId, unitPriceFor } from '../../types/shopping-lists-model';
import {
  MEASUREMENT_UNITS,
  unitLabel,
  unitPer,
} from '../../../../core/constants/measurement-units';
import { ShoppingListsService } from '../../services/shopping-lists-service';

interface ItemForm {
  name: string;
  note: string;
  quantity: number | null;
  unit: string;
  unitPrice: number | null;
  total: number | null;
}

const emptyItem: ItemForm = {
  name: '',
  note: '',
  quantity: null,
  unit: 'Piece',
  unitPrice: null,
  total: null,
};

/** What a number input holds right now: null when it's empty or not a number yet. */
function typedNumber(event: Event): number | null {
  const element = event.target as HTMLInputElement;
  return element.value === '' || Number.isNaN(element.valueAsNumber) ? null : element.valueAsNumber;
}

/**
 * The list page's item dialog, for adding an item with all its fields or editing one. The unit
 * price and the total fill each other in; only the unit price is saved. It saves itself, keeps
 * a refusal in place, and closes once the API has the item: `saved` gives the list it answered
 * with, `failed` asks the page to load the list again.
 */
@Component({
  selector: 'app-shopping-list-item-dialog',
  imports: [
    FormField,
    FieldErrors,
    HlmButton,
    HlmDialogImports,
    HlmFieldImports,
    HlmInput,
    HlmSelectImports,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-item-dialog.html',
})
export class ShoppingListItemDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly dialog = viewChild.required(HlmDialog);

  readonly list = input.required<ShoppingList>();
  readonly saved = output<ShoppingList>();
  readonly failed = output();

  protected readonly units = MEASUREMENT_UNITS;
  protected readonly unitLabel = unitLabel;
  /** What the closed Unit select shows: the unit's readable name. */
  protected readonly unitText = (unit: string) => unitLabel(unit);
  protected readonly unitPer = unitPer;

  /** The item being edited, or null when adding. */
  protected readonly editing = signal<ShoppingListItem | null>(null);
  protected readonly title = computed(() => (this.editing() === null ? 'Add item' : 'Edit item'));
  protected readonly error = signal<string | null>(null);
  /** A new item's id, made when the dialog opens, so sending it again never adds it twice. */
  private newId = '';

  protected readonly model = signal<ItemForm>({ ...emptyItem });
  protected readonly form = form(this.model, (path) => {
    required(path.name, { message: 'Give the item a name.' });
    maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
    maxLength(path.note, 500, { message: 'Use at most 500 characters.' });
    min(path.quantity, 0, { message: 'Use zero or more.' });
    min(path.unitPrice, 0, { message: 'Use zero or more.' });
    min(path.total, 0, { message: 'Use zero or more.' });
  });

  /** Opens the dialog for a new item, with the name already typed (by the quick-add bar). */
  openToAdd(name = ''): void {
    this.editing.set(null);
    this.newId = newItemId();
    this.open({ ...emptyItem, name });
  }

  openToEdit(item: ShoppingListItem): void {
    this.editing.set(item);
    this.open({
      name: item.name,
      note: item.note ?? '',
      quantity: item.quantity ?? null,
      unit: item.unit ?? 'Piece',
      unitPrice: item.unitPrice ?? null,
      total: item.lineTotal ?? null,
    });
  }

  protected onSubmit(event: Event): Promise<boolean> {
    event.preventDefault();
    return submit(this.form, async () => {
      const item = this.editing();
      const listId = this.list().id;
      if (item === null) {
        const request = this.addRequest();
        return this.send(this.service.addItem(listId, request), `Added ${request.name}`);
      }
      const changes = this.itemChanges(item);
      if (Object.keys(changes).length === 0) {
        this.dialog().close();
        return undefined;
      }
      return this.send(this.service.updateItem(listId, item.id, changes), `Saved ${item.name}`);
    });
  }

  // The unit price and the total fill each other in as they're typed; only the unit price is
  // saved. Each handler reads the value just typed, so setting the other field never refills.

  /** A new unit price: the total follows from it. */
  protected unitPriceTyped(event: Event): void {
    this.fillTotal(typedNumber(event), this.model().quantity);
  }

  /** A new quantity: the total follows from the unit price. */
  protected quantityTyped(event: Event): void {
    this.fillTotal(this.model().unitPrice, typedNumber(event));
  }

  /** A typed total: the unit price is the total over the quantity. */
  protected totalTyped(event: Event): void {
    const total = typedNumber(event);
    this.form
      .unitPrice()
      .value.set(
        total === null ? null : unitPriceFor(total, this.model().quantity, this.list().currency),
      );
  }

  private fillTotal(unitPrice: number | null, quantity: number | null): void {
    this.form
      .total()
      .value.set(
        unitPrice === null ? null : lineTotalFor(unitPrice, quantity, this.list().currency),
      );
  }

  private open(value: ItemForm): void {
    this.form().reset(value);
    this.error.set(null);
    this.dialog().open();
  }

  private async send(request: Observable<ShoppingList>, success: string) {
    this.error.set(null);
    try {
      const list = await firstValueFrom(request);
      this.dialog().close();
      this.saved.emit(list);
      toast.success(success);
      return undefined;
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) {
        throw error;
      }
      const fieldErrors = fieldErrorsFrom(
        error,
        {
          name: this.form.name,
          note: this.form.note,
          quantity: this.form.quantity,
          unit: this.form.unit,
          unitPrice: this.form.unitPrice,
        },
        {
          [ErrorCode.MoneyNegative]: this.form.unitPrice,
          [ErrorCode.MoneyTooManyDecimals]: this.form.unitPrice,
          [ErrorCode.QuantityNotPositive]: this.form.quantity,
          [ErrorCode.QuantityTooManyDecimals]: this.form.quantity,
          [ErrorCode.QuantityNotWhole]: this.form.quantity,
          [ErrorCode.QuantityUnitNeedsValue]: this.form.quantity,
        },
      );
      if (fieldErrors.length === 0) {
        this.error.set(problemMessage(error, 'Could not save the item. Try again.'));
        this.failed.emit();
      }
      return fieldErrors;
    }
  }

  /** Every field the API takes for a new item; blank ones are left out. */
  private addRequest(): AddItemRequest {
    const value = this.model();
    return {
      itemId: this.newId,
      name: value.name.trim(),
      note: value.note.trim() || null,
      quantity: value.quantity,
      unit: value.quantity === null ? null : value.unit,
      unitPrice: value.unitPrice,
    };
  }

  /** Only the fields that changed, as the API's PATCH expects; emptied ones are cleared. */
  private itemChanges(item: ShoppingListItem): UpdateItemRequest {
    const value = this.model();
    const request: UpdateItemRequest = {};
    if (value.name.trim() !== item.name) {
      request.name = value.name.trim();
    }
    if (value.note.trim() === '' && item.note) {
      request.clearNote = true;
    } else if (value.note.trim() !== '' && value.note.trim() !== item.note) {
      request.note = value.note.trim();
    }
    if (value.quantity === null && item.quantity != null) {
      request.clearQuantity = true;
    } else if (
      value.quantity !== null &&
      (value.quantity !== item.quantity || value.unit !== item.unit)
    ) {
      request.quantity = value.quantity;
      request.unit = value.unit;
    }
    if (value.unitPrice === null && item.unitPrice != null) {
      request.clearUnitPrice = true;
    } else if (value.unitPrice !== null && value.unitPrice !== item.unitPrice) {
      request.unitPrice = value.unitPrice;
    }
    return request;
  }
}
