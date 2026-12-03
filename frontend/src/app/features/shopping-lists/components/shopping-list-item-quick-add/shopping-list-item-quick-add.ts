import type { ElementRef } from '@angular/core';
import { ChangeDetectionStrategy, Component, output, signal, viewChild } from '@angular/core';
import { FormField, form, maxLength, submit } from '@angular/forms/signals';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideListPlus, lucidePlus } from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmTooltip } from '@spartan-ng/helm/tooltip';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';

/**
 * The list page's "Add an item" bar, as shopping-list apps have it: type a name and press Enter
 * (or Add) to add it, and the field is ready for the next one. "Add with details" hands the name
 * to the item dialog for a quantity, price or note.
 */
@Component({
  selector: 'app-shopping-list-item-quick-add',
  imports: [FormField, FieldErrors, NgIcon, HlmButton, HlmInput, HlmTooltip],
  providers: [provideIcons({ lucideListPlus, lucidePlus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shopping-list-item-quick-add.html',
})
export class ShoppingListItemQuickAdd {
  private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('nameInput');

  /** A name to add as it is. */
  readonly add = output<string>();
  /** A name (maybe empty) to add with more details, in the item dialog. */
  readonly details = output<string>();

  protected readonly model = signal({ name: '' });
  protected readonly form = form(this.model, (path) => {
    maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
  });

  onSubmit(event?: Event): Promise<boolean> {
    event?.preventDefault();
    const name = this.model().name.trim();
    if (name === '') {
      this.focus();
      return Promise.resolve(false);
    }
    return submit(this.form, () => {
      this.add.emit(name);
      this.form().reset({ name: '' });
      this.focus();
      return Promise.resolve(undefined);
    });
  }

  addWithDetails(): void {
    this.details.emit(this.model().name.trim());
    this.form().reset({ name: '' });
  }

  private focus(): void {
    this.input().nativeElement.focus();
  }
}
