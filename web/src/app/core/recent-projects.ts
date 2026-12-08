import { Injectable, signal } from '@angular/core';

export interface RecentProject {
  slug: string;
  name: string;
  color: string;
}

const KEY = 'shipyard.recent-projects';

/**
 * The last five projects you opened. The reference keeps them in the server session; an API with no
 * server-side session state keeps them in the browser instead (a deliberate difference noted in PARITY.md).
 */
@Injectable({ providedIn: 'root' })
export class RecentProjects {
  readonly items = signal<RecentProject[]>(read());

  remember(project: RecentProject): void {
    this.save([project, ...this.items().filter((p) => p.slug !== project.slug)].slice(0, 5));
  }

  forget(slug: string): void {
    this.save(this.items().filter((p) => p.slug !== slug));
  }

  private save(items: RecentProject[]): void {
    this.items.set(items);
    try {
      localStorage.setItem(KEY, JSON.stringify(items));
    } catch {
      // Storage can be unavailable (private mode); the list just won't persist.
    }
  }
}

function read(): RecentProject[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(KEY) ?? '[]');
    return Array.isArray(parsed) ? (parsed as RecentProject[]) : [];
  } catch {
    return [];
  }
}
