import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding, withViewTransitions } from '@angular/router';
import { provideHeyApiClient } from './core/api/generated/client/client.gen';
import { client } from './core/api/generated/client.gen';
import { authErrorsInterceptor, socketIdInterceptor } from './core/interceptors';
import { Session } from './core/session';
import { Theme } from './core/theme';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding(), withViewTransitions()),
    provideHttpClient(
      // The API issues an XSRF-TOKEN cookie; Angular echoes it as X-XSRF-TOKEN on unsafe requests.
      withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
      withInterceptors([socketIdInterceptor, authErrorsInterceptor]),
    ),
    provideHeyApiClient(client),
    // Load the shared session before the first route resolves, so guards know who is signed in.
    provideAppInitializer(async () => {
      inject(Theme);
      await inject(Session)
        .refresh()
        .catch(() => undefined);
    }),
  ],
};
