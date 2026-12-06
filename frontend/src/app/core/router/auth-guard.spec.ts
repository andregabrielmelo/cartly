import { TestBed } from '@angular/core/testing';
import type { UrlTree } from '@angular/router';
import { provideRouter, Router } from '@angular/router';
import type { Observable } from 'rxjs';
import { firstValueFrom, of } from 'rxjs';
import { authGuard } from './auth-guard';
import { AuthService } from '../services/auth-service';

describe('authGuard', () => {
  // A real router on /users: the guard gets real snapshots and builds a real redirect.
  async function runGuard(signedIn: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'users', children: [] }]),
        { provide: AuthService, useValue: { ensureSession: () => of(signedIn) } },
      ],
    });
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/users');
    const { snapshot } = router.routerState;
    const result = await firstValueFrom(
      TestBed.runInInjectionContext(
        () => authGuard(snapshot.root, snapshot) as Observable<boolean | UrlTree>,
      ),
    );
    return typeof result === 'boolean' ? result : router.serializeUrl(result);
  }

  it('allows navigation when there is a session', async () => {
    expect(await runGuard(true)).toBe(true);
  });

  it('redirects to /auth/login, remembering where to go back, when there is none', async () => {
    expect(await runGuard(false)).toBe('/auth/login?returnUrl=%2Fusers');
  });
});
