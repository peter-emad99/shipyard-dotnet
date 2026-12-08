import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideAnchor } from '@ng-icons/lucide';
import { Session } from '../core/session';

@Component({
  selector: 'app-brand',
  imports: [RouterLink, NgIcon],
  providers: [provideIcons({ lucideAnchor })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a [routerLink]="session.user() ? '/dashboard' : '/'" class="flex items-center gap-2.5">
      <span
        class="flex size-7 shrink-0 items-center justify-center rounded-[var(--r-token)] border border-[var(--border-strong)] bg-[var(--bg-raised)] text-[var(--brand)]"
      >
        <ng-icon name="lucideAnchor" size="16" strokeWidth="1.5" />
      </span>
      <span class="min-w-0 flex-1 text-left">
        <span class="block truncate text-[15px] leading-tight font-medium text-foreground">{{
          session.appName()
        }}</span>
        @if (!compact()) {
          <span class="block truncate font-mono text-[11px] leading-tight text-muted-foreground"
            >ASP.NET Core · .NET 10</span
          >
        }
      </span>
    </a>
  `,
})
export class AppBrand {
  protected readonly session = inject(Session);
  readonly compact = input(false);
}
