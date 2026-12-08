import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { HlmToaster } from '@spartan-ng/helm/sonner';
import { Session } from './core/session';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, HlmToaster],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <router-outlet />
    <hlm-toaster [theme]="theme()" position="bottom-right" />
  `,
})
export class App {
  private readonly session = inject(Session);
  protected readonly theme = computed(
    () => (this.session.preferences()?.theme ?? 'system') as 'light' | 'dark' | 'system',
  );
}
