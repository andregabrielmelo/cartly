import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { HlmButton } from '@spartan-ng/helm/button';
import { AuthService } from '../../../core/services/auth-service';
import { CurrentUserService } from '../../../core/services/current-user-service';

/**
 * Tells a guest ("Try it as a guest") that the account is temporary, and when it goes, and
 * offers a real account: signing out, then registering. Shows nothing for a registered user.
 */
@Component({
  selector: 'app-guest-banner',
  imports: [DatePipe, HlmButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './guest-banner.html',
})
export class GuestBanner {
  private readonly authService = inject(AuthService);
  private readonly currentUser = inject(CurrentUserService);

  protected readonly expiresAt = computed(() => this.currentUser.profile()?.guestExpiresAt ?? null);

  protected createAccount(): void {
    this.authService.logout('/auth/register');
  }
}
