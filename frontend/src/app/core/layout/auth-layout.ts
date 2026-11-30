import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideShoppingCart } from '@ng-icons/lucide';
import { ThemeToggle } from '../theme/theme-toggle';

/** The account pages and the invitation (app.routes.ts): the logo and the theme toggle, then the page, centered. */
@Component({
  selector: 'app-auth-layout',
  imports: [RouterOutlet, RouterLink, NgIcon, ThemeToggle],
  providers: [provideIcons({ lucideShoppingCart })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="bg-muted/40 flex min-h-svh flex-col">
      <header class="flex h-14 items-center justify-between px-4 sm:px-6">
        <a routerLink="/" class="flex items-center gap-2 font-semibold">
          <ng-icon name="lucideShoppingCart" aria-hidden="true" />
          Cartly
        </a>
        <app-theme-toggle />
      </header>
      <main class="flex flex-1 justify-center px-4 pt-6 pb-12 sm:pt-12">
        <div class="w-full max-w-sm">
          <router-outlet />
        </div>
      </main>
    </div>
  `,
})
export class AuthLayout {}
