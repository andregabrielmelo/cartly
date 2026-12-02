import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideArrowRight } from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCardImports } from '@spartan-ng/helm/card';
import { CurrentUserService } from '../../../../core/services/current-user-service';

@Component({
  selector: 'app-home-page',
  imports: [RouterLink, NgIcon, HlmButton, HlmCardImports],
  providers: [provideIcons({ lucideArrowRight })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './home-page.html',
})
export class HomePage {
  // From GET /api/users/me, which the route's guard has already loaded.
  protected readonly profile = inject(CurrentUserService).profile;
}
