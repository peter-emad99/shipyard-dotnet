import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlSegment, UrlTree } from '@angular/router';
import { adminGuard, authGuard, guestGuard, verifiedGuard } from './guards';
import { Session } from './session';

describe('route guards', () => {
  const user = signal<{ id: number } | null>(null);
  const verified = signal(false);
  const isAdmin = signal(false);

  beforeEach(() => {
    user.set(null);
    verified.set(false);
    isAdmin.set(false);
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: Session, useValue: { user, verified, isAdmin } }],
    });
  });

  const run = (guard: typeof authGuard, path = 'projects/website') =>
    TestBed.runInInjectionContext(() =>
      guard(
        {},
        path.split('/').map((p) => new UrlSegment(p, {})),
        {} as never,
      ),
    ) as boolean | UrlTree;

  const url = (result: boolean | UrlTree) => TestBed.inject(Router).serializeUrl(result as UrlTree);

  it('sends guests to the login page and remembers where they were going', () => {
    expect(url(run(authGuard))).toBe('/login?redirect=%2Fprojects%2Fwebsite');
  });

  it('lets signed-in users through', () => {
    user.set({ id: 1 });
    expect(run(authGuard)).toBe(true);
  });

  it('sends unverified users to the verification notice', () => {
    user.set({ id: 1 });
    expect(url(run(verifiedGuard))).toBe('/verify-email');
    verified.set(true);
    expect(run(verifiedGuard)).toBe(true);
  });

  it('keeps non-admins out of admin pages', () => {
    expect(url(run(adminGuard))).toBe('/dashboard');
    isAdmin.set(true);
    expect(run(adminGuard)).toBe(true);
  });

  it('sends signed-in users away from guest pages', () => {
    expect(run(guestGuard)).toBe(true);
    user.set({ id: 1 });
    expect(url(run(guestGuard))).toBe('/dashboard');
  });
});
