import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AppHeader } from '../app-header/app-header';

/** Every signed-in page (app.routes.ts): the top bar, then the page. */
@Component({
  selector: 'app-layout',
  imports: [RouterOutlet, AppHeader],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app-layout.html',
})
export class AppLayout {}
