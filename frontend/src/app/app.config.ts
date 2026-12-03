import type { ApplicationConfig } from '@angular/core';
import { inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { provideSpartanHlm } from '@spartan-ng/helm/utils';

import { routes } from './app.routes';
import { authInterceptor } from './core/interceptors/auth-interceptor';
import { AuthService } from './core/services/auth-service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(
      withInterceptors([authInterceptor]),
      // The API's antiforgery cookie and header (AntiforgeryConfigurations): HttpClient sends the
      // token on every same-origin request that isn't GET or HEAD.
      withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
    ),
    // A token for whoever is signed in when the app starts (a session survives a reload).
    provideAppInitializer(() => inject(AuthService).fetchAntiforgeryToken()),
    // Spartan's overlays (dialogs, menus, toasts) stack correctly on Angular 21+.
    provideSpartanHlm(),
  ],
};
