import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormField, form, maxLength, required, submit } from '@angular/forms/signals';
import { Router } from '@angular/router';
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
import { ShoppingListsService } from '../../services/shopping-lists-service';
import type { ShoppingList } from '../../types/shopping-lists-model';
import { DEFAULT_CURRENCY, SUPPORTED_CURRENCIES } from '../../types/shopping-lists-model';

/** The list being edited: its version, when known, guards the save (`If-Match`). */
export type ShoppingListFormTarget = Pick<ShoppingList, 'id' | 'name' | 'store'> & {
  version?: number;
};

interface ShoppingListForm {
  name: string;
  store: string;
  currency: string;
}

/**
 * A shopping list's form, in a dialog: creating one (its name, an optional store and its
 * currency, BRL unless changed and fixed once created), or changing an owner's list (its name and
 * store). It saves itself and keeps a refusal in place. A new list opens once created; a changed
 * one is handed back through `saved`, and `failed` asks the page to load it again.
 */
@Component({
  selector: 'app-shopping-list-form-dialog',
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
  templateUrl: './shopping-list-form-dialog.html',
})
export class ShoppingListFormDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);
  private readonly dialog = viewChild.required(HlmDialog);

  /** A list the dialog changed. */
  readonly saved = output<ShoppingList>();
  /** A change was refused; the list may have changed elsewhere. */
  readonly failed = output();

  protected readonly currencies = SUPPORTED_CURRENCIES;
  /** The list being edited, or null when creating one. */
  protected readonly editing = signal<ShoppingListFormTarget | null>(null);
  protected readonly title = computed(() =>
    this.editing() === null ? 'New list' : 'List settings',
  );
  protected readonly error = signal<string | null>(null);

  protected readonly model = signal<ShoppingListForm>({
    name: '',
    store: '',
    currency: DEFAULT_CURRENCY,
  });
  protected readonly form = form(this.model, (path) => {
    required(path.name, { message: 'Give the list a name.' });
    maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
    maxLength(path.store, 100, { message: 'Use at most 100 characters.' });
    required(path.currency, { message: 'Choose a currency.' });
  });

  openToCreate(): void {
    this.editing.set(null);
    this.open({ name: '', store: '', currency: DEFAULT_CURRENCY });
  }

  openToEdit(list: ShoppingListFormTarget): void {
    this.editing.set(list);
    this.open({ name: list.name, store: list.store ?? '', currency: DEFAULT_CURRENCY });
  }

  protected onSubmit(event: Event): Promise<boolean> {
    event.preventDefault();
    return submit(this.form, async () => {
      const list = this.editing();
      return list === null ? this.create() : this.update(list);
    });
  }

  private open(value: ShoppingListForm): void {
    this.form().reset(value);
    this.error.set(null);
    this.dialog().open();
  }

  private async create() {
    const value = this.model();
    const request = {
      name: value.name.trim(),
      store: value.store.trim() || null,
      currency: value.currency,
    };
    return this.send(this.service.create(request), 'Could not create the list.', (list) => {
      toast.success(`Created ${list.name}`);
      this.router.navigate(['/lists', list.id]);
    });
  }

  private async update(list: ShoppingListFormTarget) {
    const value = this.model();
    const request = {
      name: value.name.trim() === list.name ? null : value.name.trim(),
      store: value.store.trim() || null,
      clearStore: value.store.trim() === '' && !!list.store,
    };
    return this.send(
      this.service.update(list.id, request, list.version),
      'Could not save the list. Try again.',
      (saved) => {
        this.saved.emit(saved);
        toast.success('Saved the list');
      },
    );
  }

  /** Sends the save; on success closes and hands over the list, else keeps the reason in place. */
  private async send(
    request: Observable<ShoppingList>,
    fallback: string,
    done: (list: ShoppingList) => void,
  ) {
    this.error.set(null);
    try {
      const list = await firstValueFrom(request);
      this.dialog().close();
      done(list);
      return undefined;
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) {
        throw error;
      }
      const fieldErrors = fieldErrorsFrom(error, {
        name: this.form.name,
        store: this.form.store,
        currency: this.form.currency,
      });
      if (fieldErrors.length === 0) {
        this.error.set(problemMessage(error, fallback));
        if (this.editing() !== null) {
          this.failed.emit();
        }
      }
      return fieldErrors;
    }
  }
}
