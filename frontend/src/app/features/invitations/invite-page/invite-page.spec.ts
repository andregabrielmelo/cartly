import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { INVITE_TOKEN_KEY, InvitePage } from './invite-page';
import { AuthService } from '../../../core/auth/auth-service';

describe('InvitePage', () => {
  afterEach(() => {
    sessionStorage.clear();
    history.replaceState(null, '', '/');
  });

  async function setup(signedIn: boolean, hash = '') {
    history.replaceState(null, '', `/invite${hash}`);
    TestBed.configureTestingModule({
      imports: [InvitePage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { ensureSession: () => of(signedIn) } },
      ],
    });
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvitePage);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    const render = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { fixture, httpMock, navigate, render, element: fixture.nativeElement as HTMLElement };
  }

  it('keeps the token out of the address and sends a signed-out visitor to sign in', async () => {
    const { navigate } = await setup(false, '#t=tok_123');

    expect(window.location.hash).toBe('');
    expect(sessionStorage.getItem(INVITE_TOKEN_KEY)).toBe('tok_123');
    expect(navigate).toHaveBeenCalledWith(['/auth/login'], {
      queryParams: { returnUrl: '/invite' },
    });
  });

  it('previews the stored invitation after sign-in, and joins on request', async () => {
    sessionStorage.setItem(INVITE_TOKEN_KEY, 'tok_123');
    const { httpMock, navigate, render, element } = await setup(true);

    const preview = httpMock.expectOne('api/invitations/preview');
    expect(preview.request.body).toEqual({ token: 'tok_123' });
    preview.flush({
      listId: 'list-9',
      listName: 'Party',
      invitedBy: 'Ada Lovelace',
      forEmail: false,
    });
    await render();
    expect(element.textContent).toContain('Party');
    httpMock.verify();

    (
      Array.from(element.querySelectorAll('button')).find((b) =>
        b.textContent?.includes('Join'),
      ) as HTMLButtonElement
    ).click();
    const accept = httpMock.expectOne('api/shopping-lists/list-9/members');
    expect(accept.request.body).toEqual({ invitationToken: 'tok_123' });
    accept.flush({ listId: 'list-9', userId: 2, role: 'Member' });

    expect(navigate).toHaveBeenCalledWith(['/lists', 'list-9']);
    expect(sessionStorage.getItem(INVITE_TOKEN_KEY)).toBeNull();
  });

  it('says an invalid invitation is no longer valid', async () => {
    sessionStorage.setItem(INVITE_TOKEN_KEY, 'tok_old');
    const { httpMock, render, element } = await setup(true);

    httpMock
      .expectOne('api/invitations/preview')
      .flush({ detail: 'x' }, { status: 404, statusText: 'Not Found' });
    await render();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('not valid');
  });

  it('keeps the invitation to try again when joining loses a race', async () => {
    sessionStorage.setItem(INVITE_TOKEN_KEY, 'tok_123');
    const { httpMock, render, element } = await setup(true);
    httpMock.expectOne('api/invitations/preview').flush({
      listId: 'list-9',
      listName: 'Party',
      invitedBy: 'Ada Lovelace',
      forEmail: false,
    });
    await render();

    (
      Array.from(element.querySelectorAll('button')).find((b) =>
        b.textContent?.includes('Join'),
      ) as HTMLButtonElement
    ).click();
    httpMock
      .expectOne('api/shopping-lists/list-9/members')
      .flush({ detail: 'x' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Try again');
    expect(element.textContent).toContain('Party');
    expect(sessionStorage.getItem(INVITE_TOKEN_KEY)).toBe('tok_123');
  });
});
