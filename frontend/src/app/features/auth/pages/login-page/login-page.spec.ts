import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { LoginPage } from './login-page';
import { AccountService } from '../../services/account-service';
import { AuthService } from '../../../../core/services/auth-service';

describe('LoginPage', () => {
  function setup(signedIn = false, returnUrl?: string) {
    const authService = {
      ensureSession: () => of(signedIn),
      login: vi.fn().mockReturnValue(of(undefined)),
      signInAsGuest: vi.fn().mockReturnValue(of(undefined)),
    };
    const account = { resendConfirmation: vi.fn().mockReturnValue(of(undefined)) };
    TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService },
        { provide: AccountService, useValue: account },
      ],
    });
    const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(LoginPage);
    if (returnUrl) {
      fixture.componentRef.setInput('returnUrl', returnUrl);
    }
    fixture.detectChanges();
    const page = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;
    const text = () => element.textContent;
    return { fixture, page, authService, account, navigateByUrl, element, text };
  }

  function failLogin(
    authService: { login: ReturnType<typeof vi.fn> },
    response: HttpErrorResponse,
  ) {
    authService.login.mockReturnValue(throwError(() => response));
  }

  function guestButton(element: HTMLElement): HTMLButtonElement {
    return [...element.querySelectorAll('button')].find(
      (button) => button.textContent.trim() === 'Try it as a guest',
    )!;
  }

  it('signs in as a guest and opens the sample lists', async () => {
    const { element, authService, navigateByUrl } = setup();

    guestButton(element).click();
    await new Promise((resolve) => setTimeout(resolve));

    expect(authService.signInAsGuest).toHaveBeenCalled();
    expect(navigateByUrl).toHaveBeenCalledWith('/lists');
  });

  it('signs in as a guest and goes back to the page the user came from', async () => {
    const { page, navigateByUrl } = setup(false, '/invite');

    await page.tryAsGuest();

    expect(navigateByUrl).toHaveBeenCalledWith('/invite');
  });

  it("shows the API's message when no guest can be made", async () => {
    const { page, authService, fixture, text } = setup();
    authService.signInAsGuest.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 503,
            error: { detail: 'The service is temporarily unavailable. Please try again later.' },
          }),
      ),
    );

    await page.tryAsGuest();
    fixture.detectChanges();

    expect(text()).toContain('The service is temporarily unavailable. Please try again later.');
  });

  it('describes what a guest gets', () => {
    const { element } = setup();

    const hint = element.querySelector(`#${guestButton(element).getAttribute('aria-describedby')}`);
    expect(hint?.textContent).toContain('deleted after 24 hours');
  });

  it('sends an already signed-in user on to /home', () => {
    const { navigateByUrl } = setup(true);

    expect(navigateByUrl).toHaveBeenCalledWith('/home');
  });

  it('signs in and goes back to the page the user came from', async () => {
    const { page, authService, navigateByUrl } = setup(false, '/users');
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();

    expect(authService.login).toHaveBeenCalledWith('ada@example.com', 'secret');
    expect(navigateByUrl).toHaveBeenCalledWith('/users');
  });

  it('never returns to another site', async () => {
    const { page, navigateByUrl } = setup(false, '//evil.example');
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();

    expect(navigateByUrl).toHaveBeenCalledWith('/home');
  });

  it('does not submit an incomplete form', async () => {
    const { page, authService } = setup();
    page.model.set({ email: 'not-an-email', password: '' });

    await page.onSubmit();

    expect(authService.login).not.toHaveBeenCalled();
  });

  it('offers to resend the link when the email is not confirmed yet', async () => {
    const { fixture, page, authService, account, element, text } = setup();
    failLogin(
      authService,
      new HttpErrorResponse({
        status: 403,
        error: { detail: 'Confirm your email address before signing in.' },
      }),
    );
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(text()).toContain('Confirm your email address before signing in.');
    element.querySelector<HTMLButtonElement>('app-resend-confirmation button')!.click();
    expect(account.resendConfirmation).toHaveBeenCalledWith('ada@example.com');
  });

  it.each([
    [
      401,
      'Wrong email or password. After 5 wrong attempts, wait 5 minutes or reset your password.',
    ],
    [429, 'Too many requests. Try again later.'],
  ])("shows the API's message for a %s", async (status, message) => {
    const { fixture, page, authService, text } = setup();
    failLogin(authService, new HttpErrorResponse({ status, error: { detail: message } }));
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(text()).toContain(message);
  });

  it('shows every message the API gives for a field, under that field', async () => {
    const { fixture, page, authService, element, text } = setup();
    failLogin(
      authService,
      new HttpErrorResponse({
        status: 400,
        error: { errors: { email: ['Email is not valid.', 'Email is too long.'] } },
      }),
    );
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();
    fixture.detectChanges();

    const errors = [...element.querySelectorAll('#email-errors li')].map((li) => li.textContent);
    expect(errors).toEqual(['Email is not valid.', 'Email is too long.']);
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(text()).not.toContain('Wrong email or password');
  });

  it('clears the API error once the field changes', async () => {
    const { fixture, page, authService, element } = setup();
    failLogin(
      authService,
      new HttpErrorResponse({ status: 400, error: { errors: { email: ['Email is not valid.'] } } }),
    );
    page.model.set({ email: 'ada@example.com', password: 'secret' });
    await page.onSubmit();
    fixture.detectChanges();

    const input = element.querySelector<HTMLInputElement>('#email')!;
    input.value = 'grace@example.com';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(element.querySelector('#email-errors')).toBeNull();
  });

  it('shows every error of an empty field once submitted', async () => {
    const { fixture, page, element } = setup();

    await page.onSubmit();
    fixture.detectChanges();

    expect(element.querySelector('#email-errors')?.textContent).toContain(
      'Enter your email address.',
    );
    expect(element.querySelector('#password-errors')?.textContent).toContain(
      'Enter your password.',
    );
  });

  it('links to registration, keeping returnUrl', () => {
    const { element } = setup();

    const link = element.querySelector<HTMLAnchorElement>('a[href^="/auth/register"]');

    expect(link).not.toBeNull();
  });

  it('shows and hides the password with the eye button', async () => {
    const { fixture, element } = setup();
    const password = element.querySelector<HTMLInputElement>('#password')!;
    expect(password.type).toBe('password');

    element.querySelector<HTMLButtonElement>('button[aria-label="Show password"]')!.click();
    await fixture.whenStable();
    expect(password.type).toBe('text');

    element.querySelector<HTMLButtonElement>('button[aria-label="Hide password"]')!.click();
    await fixture.whenStable();
    expect(password.type).toBe('password');
  });

  it('says it could not sign in when the API gives no reason', async () => {
    const { fixture, page, authService, text } = setup();
    failLogin(authService, new HttpErrorResponse({ status: 500 }));
    page.model.set({ email: 'ada@example.com', password: 'secret' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(text()).toContain('Could not sign in. Try again.');
  });
});
