import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ResetPasswordPage } from './reset-password-page';
import { AccountService } from '../../services/account-service';

describe('ResetPasswordPage', () => {
  afterEach(() => {
    history.replaceState(null, '', '/');
  });

  function setup(
    resetPassword: ReturnType<typeof vi.fn>,
    fragment = 'email=ada%40example.com&code=abc',
  ) {
    history.replaceState(null, '', `/auth/reset-password#${fragment}`);
    TestBed.configureTestingModule({
      imports: [ResetPasswordPage],
      providers: [provideRouter([]), { provide: AccountService, useValue: { resetPassword } }],
    });
    const fixture = TestBed.createComponent(ResetPasswordPage);
    fixture.detectChanges();
    const page = fixture.componentInstance;
    const text = () => (fixture.nativeElement as HTMLElement).textContent;
    const submit = async (newPassword: string) => {
      page.model.set({ newPassword });
      await page.onSubmit();
      fixture.detectChanges();
    };
    const errors = () =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('#newPassword-errors li')].map(
        (li) => li.textContent.trim(),
      );
    return { submit, text, errors, resetPassword };
  }

  const badRequest = (errors: Record<string, string[]>) =>
    throwError(() => new HttpErrorResponse({ status: 400, error: { errors } }));

  it('sets the new password with the email and code in the link fragment', async () => {
    const { submit, text, resetPassword } = setup(vi.fn().mockReturnValue(of(undefined)));
    expect(window.location.hash).toBe('');

    await submit('a new passphrase');

    expect(resetPassword).toHaveBeenCalledWith('ada@example.com', 'abc', 'a new passphrase');
    expect(text()).toContain("you're signed out everywhere");
  });

  it('offers a new link when the code is wrong or expired', async () => {
    const { submit, text } = setup(
      vi.fn().mockReturnValue(
        throwError(
          () =>
            new HttpErrorResponse({
              status: 400,
              error: {
                detail: 'The link is invalid or has expired. Ask for a new one.',
              },
            }),
        ),
      ),
    );

    await submit('a new passphrase');

    expect(text()).toContain('Send a new link');
  });

  it('keeps the form when the API fails for another reason', async () => {
    const { submit, text } = setup(
      vi
        .fn()
        .mockReturnValue(
          throwError(
            () => new HttpErrorResponse({ status: 500, error: { detail: 'Something broke.' } }),
          ),
        ),
    );

    await submit('a new passphrase');

    expect(text()).toContain('Something broke.');
    expect(text()).not.toContain('Send a new link');
  });

  it("shows every one of the API's password rules under the field", async () => {
    const { submit, errors, text } = setup(
      vi
        .fn()
        .mockReturnValue(badRequest({ newPassword: ['Use a digit.', 'Use an uppercase letter.'] })),
    );

    await submit('a new passphrase');

    expect(errors()).toEqual(['Use a digit.', 'Use an uppercase letter.']);
    expect(text()).not.toContain('could not be changed');
  });

  it('explains a link without a code', async () => {
    const { submit, text, resetPassword } = setup(vi.fn(), 'email=ada%40example.com');

    await submit('a new passphrase');

    expect(resetPassword).not.toHaveBeenCalled();
    expect(text()).toContain('Send a new link');
  });

  it('does not send a short password', async () => {
    const { submit, resetPassword } = setup(vi.fn());

    await submit('short');

    expect(resetPassword).not.toHaveBeenCalled();
  });
});
