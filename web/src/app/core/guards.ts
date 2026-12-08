import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Session } from './session';

// These are canActivate guards: they run only after a route has matched. (As canMatch guards on path-less
// groups they ran while the router was still *looking* for /dashboard, and redirecting there looped forever.)

/** Signed-in users only (Laravel: the `auth` middleware). */
export const authGuard: CanActivateFn = (_route, state) => {
  const session = inject(Session);
  if (session.user()) return true;
  return inject(Router).createUrlTree(['/login'], { queryParams: { redirect: state.url } });
};

/** Signed-in users with a verified email (Laravel: `verified`). */
export const verifiedGuard: CanActivateFn = () => {
  const session = inject(Session);
  return session.verified() || inject(Router).createUrlTree(['/verify-email']);
};

/** Administrators only. */
export const adminGuard: CanActivateFn = () => {
  const session = inject(Session);
  return session.isAdmin() || inject(Router).createUrlTree(['/dashboard']);
};

/** Guests only (Laravel: `guest`): signed-in users go to the dashboard. */
export const guestGuard: CanActivateFn = () => {
  const session = inject(Session);
  return !session.user() || inject(Router).createUrlTree(['/dashboard']);
};
