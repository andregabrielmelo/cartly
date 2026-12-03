import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideEllipsis, lucidePencil, lucideTrash2 } from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import type { ShoppingList, ShoppingListItem } from '../../types/shopping-lists-model';
import {
  checkedByText,
  formatMoney,
  quantityText,
  unitPriceText,
} from '../../types/shopping-lists-model';

/**
 * One item on the shopping checklist: a large checkbox that puts it in the cart, its name (which
 * opens it for editing), its note and receipt line ("2.083 kg × R$ 5.99/kg"), who put it in the
 * cart on a shared list, its total, and a menu to edit or remove it. The checkbox stays native,
 * so a click or Space always toggles it.
 */
@Component({
  selector: 'app-shopping-list-item-row',
  imports: [NgIcon, HlmButton, HlmDropdownMenuImports],
  providers: [provideIcons({ lucideEllipsis, lucidePencil, lucideTrash2 })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-item-row.html',
})
export class ShoppingListItemRow {
  readonly item = input.required<ShoppingListItem>();
  /** The item's list, for its currency and the names of the people on it. */
  readonly list = input.required<ShoppingList>();

  readonly toggled = output<ShoppingListItem>();
  readonly edit = output<ShoppingListItem>();
  readonly remove = output<ShoppingListItem>();

  /** The receipt line: "2.083 kg × R$ 5.99/kg", or whichever half the item has. */
  protected readonly detail = computed(() =>
    [quantityText(this.item()), unitPriceText(this.item(), this.list().currency)]
      .filter((part) => part !== '')
      .join(' × '),
  );
  protected readonly total = computed(() =>
    formatMoney(this.item().lineTotal, this.list().currency),
  );
  protected readonly checkedBy = computed(() =>
    this.item().isChecked ? checkedByText(this.list(), this.item()) : '',
  );
}
