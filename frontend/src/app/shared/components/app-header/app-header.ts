import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLogOut, lucideShoppingCart, lucideUser, lucideUsers } from '@ng-icons/lucide';
import { HlmAvatarImports } from '@spartan-ng/helm/avatar';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { HlmTooltip } from '@spartan-ng/helm/tooltip';
import { AuthService } from '../../../core/services/auth-service';
import { CurrentUserService } from '../../../core/services/current-user-service';
import { Permission } from '../../../core/enums/permissions';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/** Up to two initials for the avatar: the first and last word of the name, else the email's first letter. */
export function initialsOf(
  name: string | null | undefined,
  email: string | null | undefined,
): string {
  const words = (name ?? '').trim().split(/\s+/).filter(Boolean);
  if (words.length > 0) {
    const first = words[0].charAt(0);
    const last = words.length > 1 ? words[words.length - 1].charAt(0) : '';
    return (first + last).toUpperCase();
  }
  const letter = (email ?? '').trim().charAt(0);
  return letter === '' ? '?' : letter.toUpperCase();
}

/**
 * The signed-in pages' top bar (ADR 025): the logo to home and the app's sections on the left;
 * the theme toggle and the account menu (who is signed in, edit profile, manage users, sign out)
 * on the right. Pages never repeat these.
 */
@Component({
  selector: 'app-header',
  imports: [
    RouterLink,
    RouterLinkActive,
    NgIcon,
    HlmButton,
    HlmAvatarImports,
    HlmDropdownMenuImports,
    HlmTooltip,
    ThemeToggle,
  ],
  providers: [provideIcons({ lucideLogOut, lucideShoppingCart, lucideUser, lucideUsers })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app-header.html',
})
export class AppHeader {
  private readonly authService = inject(AuthService);
  private readonly currentUser = inject(CurrentUserService);

  protected readonly profile = this.currentUser.profile;
  protected readonly initials = computed(() =>
    initialsOf(this.profile()?.name, this.profile()?.email),
  );
  protected readonly canManageUsers = computed(
    () => this.profile() !== null && this.currentUser.hasPermission(Permission.UsersRead),
  );

  signOut(): void {
    this.authService.logout();
  }
}
