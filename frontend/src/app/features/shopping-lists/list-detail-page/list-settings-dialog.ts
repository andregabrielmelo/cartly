import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialog, HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { ShoppingList } from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';
import { describeWriteError } from './list-write-errors';

/**
 * The owner's list settings: its name and store. It saves with the list's version
 * (`If-Match`), keeps a refusal in place, and closes once saved.
 */
@Component({
  selector: 'app-list-settings-dialog',
  imports: [ReactiveFormsModule, HlmButton, HlmDialogImports, HlmFieldImports, HlmInput],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './list-settings-dialog.html',
})
export class ListSettingsDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly dialog = viewChild.required(HlmDialog);

  readonly list = input.required<ShoppingList>();
  readonly saved = output<ShoppingList>();
  readonly failed = output<void>();

  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    store: ['', Validators.maxLength(100)],
  });

  open(): void {
    const list = this.list();
    this.form.reset({ name: list.name, store: list.store ?? '' });
    this.error.set(null);
    this.saving.set(false);
    this.dialog().open();
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const list = this.list();
    const form = this.form.getRawValue();
    this.saving.set(true);
    this.error.set(null);
    this.service
      .update(
        list.id,
        {
          name: form.name.trim() === list.name ? null : form.name.trim(),
          store: form.store.trim() || null,
          clearStore: form.store.trim() === '' && !!list.store,
        },
        list.version,
      )
      .subscribe({
        next: (saved) => {
          this.saving.set(false);
          this.dialog().close();
          this.saved.emit(saved);
          toast.success('Saved the list');
        },
        error: (error: HttpErrorResponse) => {
          this.saving.set(false);
          this.error.set(describeWriteError(error));
          this.failed.emit();
        },
      });
  }
}
