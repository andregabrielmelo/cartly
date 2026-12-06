import { TestBed } from '@angular/core/testing';
import type { UrlTree } from '@angular/router';
import { provideRouter, Router } from '@angular/router';
import type { Observable } from 'rxjs';
import { firstValueFrom, of } from 'rxjs';
import { permissionGuard } from './permission-guard';
import { CurrentUserService } from '../services/current-user-service';
import { Permission } from '../enums/permissions';

describe('permissionGuard', () => {
  // A real router: the guard gets real snapshots and builds a real redirect.
  async function run(granted: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: CurrentUserService,
          useValue: { load: () => of(null), hasPermission: () => granted },
        },
      ],
    });
    const router = TestBed.inject(Router);
    const { snapshot } = router.routerState;
    const guard = permissionGuard(Permission.UsersRead);
    const result = await firstValueFrom(
      TestBed.runInInjectionContext(
        () => guard(snapshot.root, snapshot) as Observable<boolean | UrlTree>,
      ),
    );
    return typeof result === 'boolean' ? result : router.serializeUrl(result);
  }

  it('allows users holding the permission', async () => {
    expect(await run(true)).toBe(true);
  });

  it('sends everyone else to /home', async () => {
    expect(await run(false)).toBe('/home');
  });
});
