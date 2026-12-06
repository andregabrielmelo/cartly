import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ConfirmEmailPage } from './confirm-email-page';
import { AccountService } from '../../services/account-service';

describe('ConfirmEmailPage', () => {
  afterEach(() => {
    history.replaceState(null, '', '/');
  });

  function setup(fragment: string, confirmEmail = vi.fn()) {
    history.replaceState(null, '', `/auth/confirm-email#${fragment}`);
    TestBed.configureTestingModule({
      imports: [ConfirmEmailPage],
      providers: [provideRouter([]), { provide: AccountService, useValue: { confirmEmail } }],
    });
    const fixture = TestBed.createComponent(ConfirmEmailPage);
    fixture.detectChanges();
    const text = () => (fixture.nativeElement as HTMLElement).textContent;
    return { text, confirmEmail };
  }

  it('confirms with the userId and code in the link fragment, then clears it', () => {
    const { text, confirmEmail } = setup(
      'userId=7&code=abc',
      vi.fn().mockReturnValue(of(undefined)),
    );

    expect(confirmEmail).toHaveBeenCalledWith(7, 'abc');
    expect(text()).toContain('Your email is confirmed.');
    expect(window.location.hash).toBe('');
  });

  it('explains an invalid or expired link', () => {
    const { text } = setup(
      'userId=7&code=abc',
      vi.fn().mockReturnValue(throwError(() => new Error('400'))),
    );

    expect(text()).toContain('This link is invalid or has expired.');
  });

  it('does not call the API for an incomplete link', () => {
    const { text, confirmEmail } = setup('userId=x');

    expect(confirmEmail).not.toHaveBeenCalled();
    expect(text()).toContain('This link is invalid or has expired.');
  });
});
