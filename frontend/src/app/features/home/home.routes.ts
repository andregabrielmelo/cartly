import type { Routes } from '@angular/router';

/** The signed-in home page (under the app layout, at /home). */
export const HOME_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./pages/home-page/home-page').then((m) => m.HomePage),
  },
];
