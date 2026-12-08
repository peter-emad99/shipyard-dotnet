import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { Session } from './session';
import { SocketId } from './socket-id';

/**
 * 401 → forget the user and go to /login. 419 (stale XSRF token) → fetch /api/session, which issues a fresh
 * XSRF-TOKEN cookie, then retry once (Laravel: the "page expired" recovery).
 */
export const authErrorsInterceptor: HttpInterceptorFn = (req, next) => {
  const session = inject(Session);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) return throwError(() => error);

      if (error.status === 419 && !req.headers.has('X-Retried')) {
        return from(session.refresh()).pipe(
          switchMap(() => next(req.clone({ setHeaders: { 'X-Retried': '1' } }))),
        );
      }

      if (
        error.status === 401 &&
        !req.url.endsWith('/api/session') &&
        !req.url.endsWith('/api/auth/login')
      ) {
        session.clearUser();
        void router.navigate(['/login'], { queryParams: { redirect: router.url } });
      }

      return throwError(() => error);
    }),
  );
};

/** Lets the API leave the sender out of realtime broadcasts (Laravel Echo's X-Socket-ID). */
export const socketIdInterceptor: HttpInterceptorFn = (req: HttpRequest<unknown>, next) => {
  const id = inject(SocketId).value();
  return next(
    id && req.url.startsWith('/api') ? req.clone({ setHeaders: { 'X-Socket-ID': id } }) : req,
  );
};
