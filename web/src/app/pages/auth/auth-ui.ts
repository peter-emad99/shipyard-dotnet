import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Heading block shared by the auth cards. */
@Component({
  selector: 'app-auth-heading',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'grid gap-1' },
  template: `
    <h1 class="text-xl font-medium tracking-[-0.015em] text-foreground">{{ title() }}</h1>
    <p class="text-sm text-[var(--text-secondary)]"><ng-content /></p>
  `,
})
export class AuthHeading {
  readonly title = input.required<string>();
}

export const linkClass =
  'font-medium text-foreground underline decoration-[var(--border-strong)] underline-offset-4 transition-colors hover:text-[var(--brand)] hover:decoration-[var(--brand)]';
