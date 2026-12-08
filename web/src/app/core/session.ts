import { computed, inject, Injectable, signal } from '@angular/core';
import { Api } from './api';
import { getSessionRequest } from './api/generated/@angular/common.gen';
import type { GetSessionResult, UserPreferences } from './api/generated';

/**
 * The shared page data every screen needs: who is signed in, feature flags, unread count
 * (Laravel/Inertia: HandleInertiaRequests::share). Loaded once at startup and refreshed after login/logout.
 */
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly api = inject(Api);
  private readonly state = signal<GetSessionResult | null>(null);

  readonly loaded = computed(() => this.state() !== null);
  readonly appName = computed(() => this.state()?.name ?? 'Shipyard');
  readonly user = computed(() => this.state()?.auth.user ?? null);
  readonly isAdmin = computed(() => this.state()?.auth.is_admin ?? false);
  readonly verified = computed(() => this.state()?.auth.verified ?? false);
  readonly preferences = computed<UserPreferences | null>(
    () => this.state()?.auth.preferences ?? null,
  );
  readonly features = computed<Record<string, boolean>>(() => this.state()?.features ?? {});
  readonly unread = computed(() => this.state()?.unread ?? 0);
  readonly projectColors = computed(() => this.state()?.project_colors ?? []);

  async refresh(): Promise<void> {
    this.state.set(await this.api.send(getSessionRequest()));
  }

  feature(name: string): boolean {
    return this.features()[name] === true;
  }

  setUnread(count: number): void {
    this.state.update((s) => (s ? { ...s, unread: count } : s));
  }

  setPreferences(preferences: UserPreferences): void {
    this.state.update((s) => (s ? { ...s, auth: { ...s.auth, preferences } } : s));
  }

  /** Forget the user locally (after a 401 or logout) without another round trip. */
  clearUser(): void {
    this.state.update((s) =>
      s
        ? {
            ...s,
            unread: 0,
            auth: { user: null, is_admin: false, verified: false, preferences: null },
          }
        : s,
    );
  }
}
