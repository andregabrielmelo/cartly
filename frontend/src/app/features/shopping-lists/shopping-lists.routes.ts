import type { Routes } from '@angular/router';

/** The user's shopping lists and one list (under the app layout, at /lists and /lists/:id). */
export const SHOPPING_LISTS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./pages/shopping-lists-page/shopping-lists-page').then((m) => m.ShoppingListsPage),
  },
  {
    path: ':id',
    loadComponent: () =>
      import('./pages/shopping-list-detail-page/shopping-list-detail-page').then(
        (m) => m.ShoppingListDetailPage,
      ),
  },
];
