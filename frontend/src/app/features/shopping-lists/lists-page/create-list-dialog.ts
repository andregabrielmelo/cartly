import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucidePlus } from '@ng-icons/lucide';
import { toast } from '@spartan-ng/brain/sonner';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDialogImports } from '@spartan-ng/helm/dialog';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import { DEFAULT_CURRENCY, SUPPORTED_CURRENCIES } from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

/**
 * The lists page's "New list" button and its dialog: a name, an optional store and the list's
 * currency (BRL unless changed, fixed once created). It closes and opens the new list once
 * the API has created it; errors stay in the dialog.
 */
@Component({
  selector: 'app-create-list-dialog',
  imports: [
    ReactiveFormsModule,
    NgIcon,
    HlmButton,
    HlmDialogImports,
    HlmFieldImports,
    HlmInput,
    HlmSelectImports,
  ],
  providers: [provideIcons({ lucidePlus })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './create-list-dialog.html',
})
export class CreateListDialog {
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly creating = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    store: ['', Validators.maxLength(100)],
    currency: [DEFAULT_CURRENCY as string, Validators.required],
  });

  /** Starts each opening with an empty form. */
  protected reset(): void {
    this.form.reset();
    this.error.set(null);
  }

  create(close: () => void): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    this.creating.set(true);
    this.error.set(null);
    const request = {
      name: value.name.trim(),
      store: value.store.trim() || null,
      currency: value.currency,
    };
    this.service.create(request).subscribe({
      next: (list) => {
        this.creating.set(false);
        close();
        toast.success(`Created ${list.name}`);
        this.router.navigate(['/lists', list.id]);
      },
      error: (error: HttpErrorResponse) => {
        this.creating.set(false);
        this.error.set(error.status === 400 ? 'Check the name.' : 'Could not create the list.');
      },
    });
  }
}
