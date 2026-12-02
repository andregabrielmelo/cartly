import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, email, form, maxLength, required, submit } from '@angular/forms/signals';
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
import { problemMessage } from '../../../../core/types/problem';

/** Asks for a password reset link. The answer is the same whether or not the email has an account. */
@Component({
  selector: 'app-forgot-password-page',
  imports: [FormField, FieldErrors, RouterLink, HlmButton, HlmCardImports, HlmInput, HlmLabel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './forgot-password-page.html',
})
export class ForgotPasswordPage {
  private readonly account = inject(AccountService);

  readonly sentTo = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly model = signal({ email: '' });
  readonly form = form(this.model, (path) => {
    required(path.email, { message: 'Enter your email address.' });
    email(path.email, { message: 'Enter a valid email address.' });
    maxLength(path.email, 320, { message: 'Use at most 320 characters.' });
  });

  onSubmit(event?: Event): Promise<boolean> {
    event?.preventDefault();
    return submit(this.form, async () => {
      const email = this.model().email.trim();
      this.errorMessage.set(null);
      try {
        await firstValueFrom(this.account.forgotPassword(email), { defaultValue: undefined });
        this.sentTo.set(email);
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        const fieldErrors = fieldErrorsFrom(error, { email: this.form.email });
        if (fieldErrors.length === 0) {
          this.errorMessage.set(
            problemMessage(error, 'Something went wrong. Please try again later.'),
          );
        }
        return fieldErrors;
      }
    });
  }
}
