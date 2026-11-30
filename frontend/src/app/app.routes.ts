import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth-guard';
import { permissionGuard } from './core/auth/permission-guard';
import { Permission } from './core/auth/permissions';

export const routes: Routes = [
  {
    path: '',
    redirectTo: 'home',
    pathMatch: 'full',
  },
  {
    // The account pages and the invitation: no navigation, nothing guarded.
    path: '',
    loadComponent: () => import('./core/layout/auth-layout').then((m) => m.AuthLayout),
    children: [
      {
        path: 'auth',
        loadChildren: () => import('./features/auth/auth.routes').then((m) => m.AUTH_ROUTES),
      },
      {
        // The page keeps the link's token before sending a signed-out visitor to sign in.
        path: 'invite',
        loadComponent: () =>
          import('./features/invitations/invite-page/invite-page').then((m) => m.InvitePage),
      },
    ],
  },
  {
    // Every signed-in page, under the top bar; the guard runs on each navigation between them.
    path: '',
    loadComponent: () => import('./core/layout/app-layout').then((m) => m.AppLayout),
    canActivateChild: [authGuard],
    children: [
      {
        path: 'home',
        loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
      },
      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage),
      },
      {
        path: 'lists',
        loadComponent: () =>
          import('./features/shopping-lists/lists-page/lists-page').then((m) => m.ListsPage),
      },
      {
        path: 'lists/:id',
        loadComponent: () =>
          import('./features/shopping-lists/list-detail-page/list-detail-page').then(
            (m) => m.ListDetailPage,
          ),
      },
      {
        path: 'users',
        canActivate: [permissionGuard(Permission.UsersRead)],
        loadComponent: () => import('./features/users/users-page').then((m) => m.UsersPage),
      },
    ],
  },
];
