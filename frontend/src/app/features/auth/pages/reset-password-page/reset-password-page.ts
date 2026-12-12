import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form, maxLength, minLength, required, submit } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { AccountService } from '../../services/account-service';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmLabel } from '@spartan-ng/helm/label';
import { problemMessage, readProblem } from '../../../../core/types/problem';
import { takeFragmentParams } from '../../../../core/router/fragment-params';

type Status = 'idle' | 'done' | 'invalid-link';

/**
 * Opened from the reset email, `/auth/reset-password#email=…&code=…`: sets a new password with the
 * email and code in the link's fragment, which never reaches a server's logs. They're read once,
 * when the page opens, and taken out of the address. Every session of the account ends, so the
 * user signs in again with the new password.
 */

/** The API's error code for a wrong, expired or malformed reset code (`ErrorCodes`). */
const INVALID_CODE = 'Account.InvalidCode';
@Component({
  selector: 'app-reset-password-page',
  imports: [FormField, FieldErrors, RouterLink, HlmButton, HlmCardImports, HlmInput, HlmLabel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password-page.html',
})
export class ResetPasswordPage {
  private readonly account = inject(AccountService);

  private readonly link = takeFragmentParams();
  private readonly email = this.link.get('email');
  private readonly code = this.link.get('code');

  readonly status = signal<Status>('idle');
  readonly errorMessage = signal<string | null>(null);

  readonly model = signal({ newPassword: '' });
  readonly form = form(this.model, (path) => {
    required(path.newPassword, { message: 'Choose a new password.' });
    minLength(path.newPassword, 8, { message: 'Use at least 8 characters.' });
    maxLength(path.newPassword, 128, { message: 'Use at most 128 characters.' });
  });

  onSubmit(event?: Event): Promise<boolean> {
    event?.preventDefault();
    const { email, code } = this;
    if (!email || !code) {
      this.status.set('invalid-link');
      return Promise.resolve(false);
    }
    return submit(this.form, async () => {
      this.errorMessage.set(null);
      try {
        await firstValueFrom(this.account.resetPassword(email, code, this.model().newPassword), {
          defaultValue: undefined,
        });
        this.status.set('done');
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        // A wrong or expired link is about the link, not the new password: the API's
        // Account.InvalidCode, or a link the request validation refuses.
        const problem = readProblem(error);
        if (
          problem.code === INVALID_CODE ||
          'code' in problem.errors ||
          'email' in problem.errors
        ) {
          this.status.set('invalid-link');
          return undefined;
        }
        const fieldErrors = fieldErrorsFrom(error, { newPassword: this.form.newPassword });
        if (fieldErrors.length === 0) {
          this.errorMessage.set(
            problemMessage(error, 'Your password could not be changed. Please try again later.'),
          );
        }
        return fieldErrors;
      }
    });
  }
}
