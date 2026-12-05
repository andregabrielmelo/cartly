import type { Routes } from '@angular/router';
import { authGuard } from './core/router/auth-guard';

/**
 * The two layouts and the features under them. Each feature declares its own pages in its
 * `{feature}.routes.ts`.
 */
export const routes: Routes = [
  {
    path: '',
    redirectTo: 'home',
    pathMatch: 'full',
  },
  {
    // The account pages and the invitation: no navigation, nothing guarded.
    path: '',
    loadComponent: () =>
      import('./shared/components/auth-layout/auth-layout').then((m) => m.AuthLayout),
    children: [
      {
        path: 'auth',
        loadChildren: () => import('./features/auth/auth.routes').then((m) => m.AUTH_ROUTES),
      },
      {
        path: 'invite',
        loadChildren: () =>
          import('./features/invitations/invitations.routes').then((m) => m.INVITATIONS_ROUTES),
      },
    ],
  },
  {
    // Every signed-in page, under the top bar; the guard runs on each navigation between them.
    path: '',
    loadComponent: () =>
      import('./shared/components/app-layout/app-layout').then((m) => m.AppLayout),
    canActivateChild: [authGuard],
    children: [
      {
        path: 'home',
        loadChildren: () => import('./features/home/home.routes').then((m) => m.HOME_ROUTES),
      },
      {
        path: 'profile',
        loadChildren: () =>
          import('./features/profile/profile.routes').then((m) => m.PROFILE_ROUTES),
      },
      {
        path: 'lists',
        loadChildren: () =>
          import('./features/shopping-lists/shopping-lists.routes').then(
            (m) => m.SHOPPING_LISTS_ROUTES,
          ),
      },
      {
        path: 'users',
        loadChildren: () => import('./features/users/users.routes').then((m) => m.USERS_ROUTES),
      },
    ],
  },
];
