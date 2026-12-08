import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { Session } from './session';

/** Signed-in users only (Laravel: the `auth` middleware). */
export const authGuard: CanMatchFn = (_route, segments) => {
  const session = inject(Session);
  if (session.user()) return true;
  const redirect = '/' + segments.map((s) => s.path).join('/');
  return inject(Router).createUrlTree(['/login'], { queryParams: { redirect } });
};

/** Signed-in users with a verified email (Laravel: `verified`). */
export const verifiedGuard: CanMatchFn = () => {
  const session = inject(Session);
  return session.verified() || inject(Router).createUrlTree(['/verify-email']);
};

/** Administrators only. */
export const adminGuard: CanMatchFn = () => {
  const session = inject(Session);
  return session.isAdmin() || inject(Router).createUrlTree(['/dashboard']);
};

/** Guests only (Laravel: `guest`): signed-in users go to the dashboard. */
export const guestGuard: CanMatchFn = () => {
  const session = inject(Session);
  return !session.user() || inject(Router).createUrlTree(['/dashboard']);
};
