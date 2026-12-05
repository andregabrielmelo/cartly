import type { Routes } from '@angular/router';

/** The signed-in user's profile and password (under the app layout, at /profile). */
export const PROFILE_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./pages/profile-page/profile-page').then((m) => m.ProfilePage),
  },
];
