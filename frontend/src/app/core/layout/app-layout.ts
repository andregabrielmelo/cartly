import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AppHeader } from './app-header';

/** Every signed-in page (app.routes.ts): the top bar, then the page. */
@Component({
  selector: 'app-layout',
  imports: [RouterOutlet, AppHeader],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-header />
    <main class="mx-auto w-full max-w-5xl px-4 py-6 sm:px-6">
      <router-outlet />
    </main>
  `,
})
export class AppLayout {}
