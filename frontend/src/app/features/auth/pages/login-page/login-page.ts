import type { OnInit } from '@angular/core';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormField, email, form, maxLength, required, submit } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmInputGroupImports } from '@spartan-ng/helm/input-group';
import { HlmLabel } from '@spartan-ng/helm/label';
import { HlmSeparator } from '@spartan-ng/helm/separator';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../../../../core/types/problem';
import { AuthService } from '../../../../core/services/auth-service';
import { FieldErrors } from '../../../../shared/components/field-errors/field-errors';
import { fieldErrorsFrom } from '../../../../shared/validators/server-errors';
import { safeReturnUrl } from '../../../../core/router/safe-return-url';
import { RevealToggle } from '../../../../shared/components/reveal-toggle/reveal-toggle';
import { ResendConfirmation } from '../../components/resend-confirmation/resend-confirmation';

/**
 * Sign-in. Goes on to `returnUrl` (set by authGuard), or /home. Signing in with an unconfirmed
 * email offers to send the confirmation link again. "Try it as a guest", above the form so a
 * first-time visitor sees it first, signs in a throwaway account with sample lists instead, and
 * opens them (or `returnUrl`).
 */
@Component({
  selector: 'app-login-page',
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
    HlmSeparator,
    RevealToggle,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-page.html',
})
export class LoginPage implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  /** Where to go once signed in (a query parameter set by authGuard). */
  readonly returnUrl = input<string>();

  /** Whether the password field shows what was typed. */
  protected readonly showPassword = signal(false);
  readonly errorMessage = signal<string | null>(null);
  /** Signing in was refused until the email is confirmed. */
  readonly needsConfirmation = signal(false);
  /** A guest account is being made. */
  protected readonly startingGuest = signal(false);

  readonly model = signal({ email: '', password: '' });
  readonly form = form(this.model, (path) => {
    required(path.email, { message: 'Enter your email address.' });
    email(path.email, { message: 'Enter a valid email address.' });
    maxLength(path.email, 320, { message: 'Use at most 320 characters.' });
    required(path.password, { message: 'Enter your password.' });
    maxLength(path.password, 128, { message: 'Use at most 128 characters.' });
  });

  ngOnInit(): void {
    // Signed in in another tab, or before a reload: no need to sign in again.
    this.authService.ensureSession().subscribe((signedIn) => {
      if (signedIn) {
        this.goOn();
      }
    });
  }

  onSubmit(event?: Event): Promise<boolean> {
    event?.preventDefault();
    return submit(this.form, async () => {
      const { email, password } = this.model();
      this.errorMessage.set(null);
      this.needsConfirmation.set(false);
      try {
        await firstValueFrom(this.authService.login(email.trim(), password), {
          defaultValue: undefined,
        });
        this.goOn();
        return undefined;
      } catch (error) {
        if (!(error instanceof HttpErrorResponse)) {
          throw error;
        }
        const fieldErrors = fieldErrorsFrom(error, {
          email: this.form.email,
          password: this.form.password,
        });
        if (fieldErrors.length === 0) {
          this.needsConfirmation.set(error.status === 403);
          this.errorMessage.set(problemMessage(error, 'Could not sign in. Try again.'));
        }
        return fieldErrors;
      }
    });
  }

  async tryAsGuest(): Promise<void> {
    this.errorMessage.set(null);
    this.needsConfirmation.set(false);
    this.startingGuest.set(true);
    try {
      await firstValueFrom(this.authService.signInAsGuest(), { defaultValue: undefined });
      const returnUrl = this.returnUrl();
      await this.router.navigateByUrl(returnUrl ? safeReturnUrl(returnUrl) : '/lists');
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) {
        throw error;
      }
      this.errorMessage.set(problemMessage(error, 'Could not start a guest session. Try again.'));
    } finally {
      this.startingGuest.set(false);
    }
  }

  private goOn(): void {
    this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
  }
}
