import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ResetPasswordPage } from './reset-password-page';
import { AccountService } from '../../services/account-service';

describe('ResetPasswordPage', () => {
  function setup(resetPassword: ReturnType<typeof vi.fn>) {
    TestBed.configureTestingModule({
      imports: [ResetPasswordPage],
      providers: [provideRouter([]), { provide: AccountService, useValue: { resetPassword } }],
    });
    const fixture = TestBed.createComponent(ResetPasswordPage);
    fixture.componentRef.setInput('email', 'ada@example.com');
    fixture.componentRef.setInput('code', 'abc');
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

  it('sets the new password with the link email and code', async () => {
    const { submit, text, resetPassword } = setup(vi.fn().mockReturnValue(of(undefined)));

    await submit('a new passphrase');

    expect(resetPassword).toHaveBeenCalledWith('ada@example.com', 'abc', 'a new passphrase');
    expect(text()).toContain("you're signed out everywhere");
  });

  it('offers a new link when the code is wrong or expired', async () => {
    const { submit, text } = setup(
      vi.fn().mockReturnValue(badRequest({ code: ['The link is invalid or has expired.'] })),
    );

    await submit('a new passphrase');

    expect(text()).toContain('Send a new link');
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

  it('does not send a short password', async () => {
    const { submit, resetPassword } = setup(vi.fn());

    await submit('short');

    expect(resetPassword).not.toHaveBeenCalled();
  });
});
