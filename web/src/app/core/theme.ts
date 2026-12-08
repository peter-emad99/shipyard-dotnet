import { DOCUMENT } from '@angular/common';
import { effect, inject, Injectable, signal } from '@angular/core';
import { Session } from './session';

const STORAGE_KEY = 'shipyard.theme';

/** Applies the light/dark/system preference to <html> and follows the OS setting for "system". */
@Injectable({ providedIn: 'root' })
export class Theme {
  private readonly document = inject(DOCUMENT);
  private readonly session = inject(Session);
  private readonly media = this.document.defaultView?.matchMedia('(prefers-color-scheme: dark)');
  private readonly systemDark = signal(this.media?.matches ?? false);

  constructor() {
    this.media?.addEventListener('change', (e) => this.systemDark.set(e.matches));
    effect(() => {
      const theme = this.session.preferences()?.theme ?? readStored() ?? 'system';
      const dark = theme === 'dark' || (theme === 'system' && this.systemDark());
      this.document.documentElement.classList.toggle('dark', dark);
      try {
        localStorage.setItem(STORAGE_KEY, theme);
      } catch {
        // Private browsing can block storage; the theme still applies.
      }
    });
  }
}

function readStored(): string | null {
  try {
    return localStorage.getItem(STORAGE_KEY);
  } catch {
    return null;
  }
}
