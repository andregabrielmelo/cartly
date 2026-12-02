import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideShoppingCart } from '@ng-icons/lucide';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/** The account pages and the invitation (app.routes.ts): the logo and the theme toggle, then the page, centered. */
@Component({
  selector: 'app-auth-layout',
  imports: [RouterOutlet, RouterLink, NgIcon, ThemeToggle],
  providers: [provideIcons({ lucideShoppingCart })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auth-layout.html',
})
export class AuthLayout {}
