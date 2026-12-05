import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowLeft,
  lucideEllipsis,
  lucideLogOut,
  lucideSettings,
  lucideShare2,
  lucideTrash2,
} from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { HlmTooltip } from '@spartan-ng/helm/tooltip';
import type { ShoppingList } from '../../types/shopping-lists-model';

/**
 * The list page's header: back to the lists, the list's name, who shared it and the store, and
 * what the user may do with the list: the owner shares it, edits its settings or deletes it; a
 * member leaves it. The page does each (it owns the dialogs and the writes).
 */
@Component({
  selector: 'app-shopping-list-header',
  imports: [RouterLink, NgIcon, HlmButton, HlmDropdownMenuImports, HlmTooltip],
  providers: [
    provideIcons({
      lucideArrowLeft,
      lucideEllipsis,
      lucideLogOut,
      lucideSettings,
      lucideShare2,
      lucideTrash2,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-header.html',
})
export class ShoppingListHeader {
  readonly list = input.required<ShoppingList>();
  /** Whether the signed-in user owns the list. */
  readonly isOwner = input.required<boolean>();

  readonly share = output();
  readonly settings = output();
  readonly delete = output();
  readonly leave = output();
}
