import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { DEFAULT_CURRENCY, formatMoney, SUPPORTED_CURRENCIES } from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

/** Lists per page. */
export const PAGE_SIZE = 50;

/** The user's lists, theirs and the ones shared with them, most recently changed first. */
@Component({
  selector: 'app-lists-page',
  imports: [RouterLink, ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './lists-page.html',
})
export class ListsPage {
  private readonly service = inject(ShoppingListsService);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly formatMoney = formatMoney;
  protected readonly currencies = SUPPORTED_CURRENCIES;

  protected readonly lists = rxResource({
    stream: () => this.service.list(1, PAGE_SIZE),
  });

  protected readonly creating = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly createForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    store: ['', Validators.maxLength(100)],
    currency: [DEFAULT_CURRENCY as string, Validators.required],
  });

  create(): void {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }
    const value = this.createForm.getRawValue();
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
        this.router.navigate(['/lists', list.id]);
      },
      error: (error: HttpErrorResponse) => {
        this.creating.set(false);
        this.error.set(error.status === 400 ? 'Check the name.' : 'Could not create the list.');
      },
    });
  }
}
