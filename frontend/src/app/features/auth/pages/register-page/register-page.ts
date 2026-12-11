import { ErrorCode } from '../../../../core/enums/error-code';
import type { OnInit } from '@angular/core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  FormField,
  email,
  form,
  maxLength,
  minLength,
  required,
  submit,
} from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { problemMessage } from '../../../../core/types/problem';
import { AuthService } from '../../../../core/services/auth-service';
import { safeReturnUrl } from '../../../../core/router/safe-return-url';
import { ResendConfirmation } from '../../components/resend-confirmation/resend-confirmation';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmInputGroupImports } from '@spartan-ng/helm/input-group';
import { RevealToggle } from '../../../../shared/components/reveal-toggle/reveal-toggle';
import { HlmLabel } from '@spartan-ng/helm/label';

/**
 * Registration. It doesn't sign in: the API emails a confirmation link, so the page then asks
 * the user to open it, with a way to have it sent again.
 */
@Component({
  selector: 'app-register-page',
  imports: [
    FormField,
    FieldErrors,
    RouterLink,
    ResendConfirmation,
    HlmButton,
    HlmCardImports,
    HlmInput,
    HlmLabel,
    HlmInputGroupImports,
    RevealToggle,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register-page.html',
})
export class RegisterPage implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  /** Whether the password field shows what was typed. */
  protected readonly showPassword = signal(false);
  readonly errorMessage = signal<string | null>(null);
  /** The address a confirmation link went to, once registered. */
  readonly registeredEmail = signal<string | null>(null);

  readonly model = signal({ name: '', email: '', password: '' });
  readonly form = form(this.model, (path) => {
    required(path.name, { message: 'Enter your name.' });
    minLength(path.name, 2, { message: 'Use at least 2 characters.' });
    maxLength(path.name, 100, { message: 'Use at most 100 characters.' });
    required(path.email, { message: 'Enter your email address.' });
    email(path.email, { message: 'Enter a valid email address.' });
    maxLength(path.email, 320, { message: 'Use at most 320 characters.' });
    required(path.password, { message: 'Choose a password.' });
    minLength(path.password, 8, { message: 'Use at least 8 characters.' });
    maxLength(path.password, 128, { message: 'Use at most 128 characters.' });
  });

  ngOnInit(): void {
    // Already signed in: there's nothing to register.
    this.authService.ensureSession().subscribe((signedIn) => {
      if (signedIn) {
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') ?? undefined;
        this.router.navigateByUrl(safeReturnUrl(returnUrl));
      }
    });
  }

  onSubmit(event?: Event): Promise<boolean> {
    event?.preventDefault();
    return submit(this.form, async () => {
      const { name, email, password } = this.model();
      this.errorMessage.set(null);
      try {
        await firstValueFrom(this.authService.register(name.trim(), email.trim(), password), {
          defaultValue: undefined,
        });
        this.registeredEmail.set(email.trim());
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        const fieldErrors = fieldErrorsFrom(
          error,
          { name: this.form.name, email: this.form.email, password: this.form.password },
          { [ErrorCode.AccountPasswordRejected]: this.form.password },
        );
        if (fieldErrors.length === 0) {
          this.errorMessage.set(problemMessage(error, 'Could not create the account. Try again.'));
        }
        return fieldErrors;
      }
    });
  }
}
