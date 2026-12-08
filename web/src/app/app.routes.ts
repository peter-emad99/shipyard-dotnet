import { Routes } from '@angular/router';
import { authGuard, guestGuard, verifiedGuard } from './core/guards';

/**
 * Routes mirror the reference's web routes. Pages are lazy-loaded; guards play the role of Laravel's
 * `auth`, `verified`, `guest` and admin middleware (the API enforces the same rules on every request).
 */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./pages/welcome').then((m) => m.WelcomePage),
    title: 'Shipyard',
  },
  {
    path: '',
    loadComponent: () => import('./layouts/guest-layout').then((m) => m.GuestLayout),
    children: [
      {
        path: '',
        canActivate: [guestGuard],
        children: [
          {
            path: 'login',
            loadComponent: () => import('./pages/auth/login').then((m) => m.LoginPage),
            title: 'Log in',
          },
          {
            path: 'register',
            loadComponent: () => import('./pages/auth/register').then((m) => m.RegisterPage),
            title: 'Register',
          },
          {
            path: 'forgot-password',
            loadComponent: () =>
              import('./pages/auth/forgot-password').then((m) => m.ForgotPasswordPage),
            title: 'Forgot password',
          },
          {
            path: 'reset-password/:token',
            loadComponent: () =>
              import('./pages/auth/reset-password').then((m) => m.ResetPasswordPage),
            title: 'Reset password',
          },
        ],
      },
      {
        path: 'verify-email',
        canActivate: [authGuard],
        children: [
          {
            path: '',
            loadComponent: () => import('./pages/auth/verify-email').then((m) => m.VerifyEmailPage),
            title: 'Verify email',
          },
          {
            path: ':id/:token',
            loadComponent: () => import('./pages/auth/verify-email').then((m) => m.VerifyEmailPage),
            title: 'Verify email',
          },
        ],
      },
    ],
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layouts/app-layout').then((m) => m.AppLayout),
    children: [
      {
        path: '',
        canActivate: [verifiedGuard],
        children: [
          {
            path: 'dashboard',
            loadComponent: () => import('./pages/dashboard').then((m) => m.DashboardPage),
            title: 'Dashboard',
          },
        ],
      },
      {
        path: 'error/:status',
        loadComponent: () => import('./pages/error').then((m) => m.ErrorPage),
        title: 'Error',
      },
      {
        path: '**',
        loadComponent: () => import('./pages/error').then((m) => m.ErrorPage),
        title: 'Not found',
      },
    ],
  },
  { path: '**', redirectTo: 'login' },
];
