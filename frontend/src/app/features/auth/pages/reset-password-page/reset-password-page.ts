import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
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

type Status = 'idle' | 'done' | 'invalid-link';

/**
 * Opened from the reset email: sets a new password with the link's email and code. Every session
 * of the account ends, so the user signs in again with the new password.
 */
@Component({
  selector: 'app-reset-password-page',
  imports: [FormField, FieldErrors, RouterLink, HlmButton, HlmCardImports, HlmInput, HlmLabel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password-page.html',
})
export class ResetPasswordPage {
  private readonly account = inject(AccountService);

  /** Query parameters of the emailed link. */
  readonly email = input<string>();
  readonly code = input<string>();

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
    const email = this.email();
    const code = this.code();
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
        // A wrong or expired link is about the link, not the new password.
        const { errors } = readProblem(error);
        if ('code' in errors || 'email' in errors) {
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
