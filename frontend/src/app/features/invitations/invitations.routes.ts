import type { Routes } from '@angular/router';

/**
 * The invitation link's page (under the account layout, at /invite). Not guarded: the page keeps
 * the link's token before sending a signed-out visitor to sign in.
 */
export const INVITATIONS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./pages/invite-page/invite-page').then((m) => m.InvitePage),
  },
];
