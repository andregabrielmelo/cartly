import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  CURRENCIES,
  LIST_STATUSES,
  ListStatus,
  OWNERSHIPS,
  Ownership,
  ShoppingListSummary,
  formatMoney,
} from '../shopping-lists-model';
import { ShoppingListsService } from '../shopping-lists-service';

/** Lists per page; the history can grow long. */
export const PAGE_SIZE = 50;

const TAB_LABELS: Record<ListStatus, string> = {
  Active: 'Shopping',
  Completed: 'History',
  Archived: 'Archived',
};

/** `?status=` as a list status, or Active when it's missing or anything else. */
function toStatus(value: unknown): ListStatus {
  return LIST_STATUSES.find((status) => status === value) ?? 'Active';
}

/** `?ownership=` as a filter, or all lists when it's missing or anything else. */
function toOwnership(value: unknown): Ownership {
  return OWNERSHIPS.find((ownership) => ownership.value === value)?.value ?? 'all';
}

/**
 * The user's lists, one tab per status: the lists being shopped, the history of completed trips
 * (newest first, with "shop again"), and the archived ones; each filtered to all, the user's own
 * or the ones shared with them. The tab and the filter are in the URL.
 */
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

  readonly status = input('Active' as ListStatus, { transform: toStatus });
  readonly ownership = input('all' as Ownership, { transform: toOwnership });

  protected readonly ownerships = OWNERSHIPS;

  protected readonly tabs = LIST_STATUSES.map((status) => ({ status, label: TAB_LABELS[status] }));
  protected readonly currencies = CURRENCIES;
  protected readonly formatMoney = formatMoney;

  protected readonly lists = rxResource({
    params: () => ({ status: this.status(), ownership: this.ownership() }),
    stream: ({ params }) => this.service.list(params.status, 1, PAGE_SIZE, params.ownership),
  });

  /** The history's totals per currency, never added across currencies. */
  protected readonly spentByCurrency = computed(() => {
    if (this.status() !== 'Completed' || !this.lists.hasValue()) {
      return [];
    }
    const totals = new Map<string, number>();
    for (const list of this.lists.value().items) {
      totals.set(list.currency, (totals.get(list.currency) ?? 0) + list.plannedTotal);
    }
    return [...totals].map(([currency, total]) => ({ currency, total }));
  });

  protected readonly creating = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly createForm = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    store: ['', Validators.maxLength(100)],
    currency: ['BRL'],
    budget: [''],
  });

  create(): void {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }
    const value = this.createForm.getRawValue();
    const budget = value.budget.trim() === '' ? null : Number(value.budget);
    this.creating.set(true);
    this.error.set(null);
    this.service
      .create({
        name: value.name.trim(),
        store: value.store.trim() || null,
        currency: value.currency,
        budget,
      })
      .subscribe({
        next: (list) => {
          this.creating.set(false);
          this.router.navigate(['/lists', list.id]);
        },
        error: (error: HttpErrorResponse) => {
          this.creating.set(false);
          this.error.set(
            error.status === 400 ? 'Check the name and budget.' : 'Could not create the list.',
          );
        },
      });
  }

  shopAgain(list: ShoppingListSummary): void {
    this.error.set(null);
    this.service.duplicate(list.id).subscribe({
      next: (copy) => this.router.navigate(['/lists', copy.id]),
      error: () => this.error.set(`Could not copy ${list.name}.`),
    });
  }

  budgetLabel(list: ShoppingListSummary): string {
    switch (list.budgetStatus) {
      case 'Over':
        return 'Over budget';
      case 'Near':
        return 'Near budget';
      default:
        return '';
    }
  }
}
