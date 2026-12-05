import { inject } from '@angular/core';
import type { CanActivateFn } from '@angular/router';
import { Router } from '@angular/router';
import { map } from 'rxjs';
import { CurrentUserService } from '../services/current-user-service';
import type { Permission } from '../enums/permissions';

/** Allows the route only for users holding `permission`; others are sent to /home. */
export function permissionGuard(permission: Permission): CanActivateFn {
  return () => {
    const currentUser = inject(CurrentUserService);
    const router = inject(Router);

    return currentUser
      .load()
      .pipe(
        map(() => (currentUser.hasPermission(permission) ? true : router.createUrlTree(['/home']))),
      );
  };
}
