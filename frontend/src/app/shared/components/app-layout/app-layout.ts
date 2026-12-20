import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AppHeader } from '../app-header/app-header';
import { GuestBanner } from '../guest-banner/guest-banner';

/** Every signed-in page (app.routes.ts): the top bar, a guest's notice, then the page. */
@Component({
  selector: 'app-layout',
  imports: [RouterOutlet, AppHeader, GuestBanner],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app-layout.html',
})
export class AppLayout {}
