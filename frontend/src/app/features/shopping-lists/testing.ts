import { ShoppingList, ShoppingListItem } from './shopping-lists-model';

/** A list as the API returns it, for the specs. */
export function aList(overrides: Partial<ShoppingList> = {}): ShoppingList {
  return {
    id: 'list-1',
    ownerId: 1,
    name: 'Groceries',
    store: 'Market',
    currency: 'BRL',
    budget: null,
    status: 'Active',
    archivedFrom: null,
    createdAtUtc: '2026-11-17T12:00:00Z',
    updatedAtUtc: '2026-11-17T12:00:00Z',
    completedAtUtc: null,
    shoppedOn: null,
    version: 7,
    totals: {
      plannedTotal: 0,
      cartTotal: 0,
      itemCount: 0,
      pricedItemCount: 0,
      budgetStatus: 'NoBudget',
    },
    items: [],
    yourRole: 'Owner',
    people: [{ userId: 1, name: 'Ada Lovelace', role: 'Owner' }],
    ...overrides,
  };
}

export function anItem(overrides: Partial<ShoppingListItem> = {}): ShoppingListItem {
  return {
    id: 'item-1',
    name: 'Milk',
    category: 'Dairy',
    note: null,
    quantity: null,
    unit: null,
    priceAmount: null,
    priceBasis: null,
    lineTotal: null,
    pricePerBaseUnit: null,
    state: 'ToBuy',
    position: 1,
    addedBy: 1,
    addedAtUtc: '2026-11-17T12:00:00Z',
    checkedBy: null,
    checkedAtUtc: null,
    ...overrides,
  };
}
