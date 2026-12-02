import type { Routes } from '@angular/router';
import { Permission } from '../../core/enums/permissions';
import { permissionGuard } from '../../core/router/permission-guard';

/** User administration (under the app layout, at /users), for those with users:read. */
export const USERS_ROUTES: Routes = [
  {
    path: '',
    canActivate: [permissionGuard(Permission.UsersRead)],
    loadComponent: () =>
      import('./pages/user-list-page/user-list-page').then((m) => m.UserListPage),
  },
];
