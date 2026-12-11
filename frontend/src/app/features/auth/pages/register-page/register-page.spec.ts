import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { RegisterPage } from './register-page';
import { AccountService } from '../../services/account-service';
import { AuthService } from '../../../../core/services/auth-service';

describe('RegisterPage', () => {
  function setup(signedIn = false) {
    const authService = {
      ensureSession: () => of(signedIn),
      register: vi.fn().mockReturnValue(of(undefined)),
    };
    const account = { resendConfirmation: vi.fn().mockReturnValue(of(undefined)) };
    TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: authService },
        { provide: AccountService, useValue: account },
      ],
    });
    const navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RegisterPage);
    fixture.detectChanges();
    const page = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;
    const text = () => element.textContent;
    return { fixture, page, authService, account, navigateByUrl, element, text };
  }

  it('sends an already signed-in user on to /home', () => {
    const { navigateByUrl } = setup(true);

    expect(navigateByUrl).toHaveBeenCalledWith('/home');
  });

  it('requires a name and 8 characters of password', async () => {
    const { page, authService } = setup();
    page.model.set({ name: 'Ada', email: 'ada@example.com', password: 'short' });

    await page.onSubmit();
    expect(authService.register).not.toHaveBeenCalled();

    page.model.update((model) => ({ ...model, password: 'long enough' }));
    await page.onSubmit();
    expect(authService.register).toHaveBeenCalledWith('Ada', 'ada@example.com', 'long enough');
  });

  it('shows every error at once, each under its field', async () => {
    const { fixture, page, element } = setup();
    page.model.set({ name: 'A', email: 'not-an-email', password: 'short' });

    await page.onSubmit();
    fixture.detectChanges();

    const errors = (id: string) =>
      [...element.querySelectorAll(`#${id}-errors li`)].map((li) => li.textContent.trim());
    expect(errors('name')).toEqual(['Use at least 2 characters.']);
    expect(errors('email')).toEqual(['Enter a valid email address.']);
    expect(errors('password')).toEqual(['Use at least 8 characters.']);
  });

  it("shows all of the API's password rules under the password", async () => {
    const { fixture, page, authService, element } = setup();
    authService.register.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              codes: {
                'Account.PasswordRejected': ['Use a digit.', 'Use an uppercase letter.'],
              },
            },
          }),
      ),
    );
    page.model.set({ name: 'Ada', email: 'ada@example.com', password: 'long enough' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(
      [...element.querySelectorAll('#password-errors li')].map((li) => li.textContent.trim()),
    ).toEqual(['Use a digit.', 'Use an uppercase letter.']);
  });

  it('asks the new account to confirm its email instead of signing in', async () => {
    const { fixture, page, account, navigateByUrl, element, text } = setup();
    page.model.set({ name: 'Ada', email: 'ada@example.com', password: 'long enough' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(navigateByUrl).not.toHaveBeenCalled();
    expect(text()).toContain('Check your email');
    expect(text()).toContain('ada@example.com');

    element.querySelector<HTMLButtonElement>('app-resend-confirmation button')!.click();
    fixture.detectChanges();
    expect(account.resendConfirmation).toHaveBeenCalledWith('ada@example.com');
    expect(text()).toContain('Sent. Check your inbox.');
  });

  it('says so when the email already has an account', async () => {
    const { fixture, page, authService, text } = setup();
    authService.register.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { detail: 'An account with this email already exists. Sign in instead.' },
          }),
      ),
    );
    page.model.set({ name: 'Ada', email: 'ada@example.com', password: 'long enough' });

    await page.onSubmit();
    fixture.detectChanges();

    expect(text()).toContain('An account with this email already exists. Sign in instead.');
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
});
