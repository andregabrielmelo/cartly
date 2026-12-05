import type { ShoppingList, ShoppingListItem } from '../types/shopping-lists-model';

/** A list as the API returns it, for the specs. */
export function aList(overrides: Partial<ShoppingList> = {}): ShoppingList {
  return {
    id: 'list-1',
    ownerId: 1,
    name: 'Groceries',
    store: 'Market',
    currency: 'BRL',
    createdAtUtc: '2026-11-17T12:00:00Z',
    updatedAtUtc: '2026-11-17T12:00:00Z',
    version: 7,
    totals: { total: 0, cartTotal: 0, itemCount: 0, pricedItemCount: 0 },
    items: [],
    owner: { id: 1, name: 'Ada Lovelace' },
    members: [],
    ...overrides,
  };
}

export function anItem(overrides: Partial<ShoppingListItem> = {}): ShoppingListItem {
  return {
    id: 'item-1',
    name: 'Milk',
    note: null,
    quantity: null,
    unit: null,
    unitPrice: null,
    lineTotal: null,
    isChecked: false,
    addedBy: 1,
    addedAtUtc: '2026-11-17T12:00:00Z',
    checkedBy: null,
    checkedAtUtc: null,
    ...overrides,
  };
}
