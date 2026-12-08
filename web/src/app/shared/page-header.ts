import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Page title row with optional description and actions (reference: components/PageHeader.tsx). */
@Component({
  selector: 'app-page-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-wrap items-end justify-between gap-4' },
  template: `
    <div class="grid min-w-0 gap-1">
      @if (eyebrow()) {
        <p class="font-mono text-xs text-muted-foreground">{{ eyebrow() }}</p>
      }
      <h1 class="text-2xl font-medium tracking-[-0.02em] text-foreground">{{ title() }}</h1>
      @if (description()) {
        <p class="max-w-2xl text-sm text-[var(--text-secondary)]">{{ description() }}</p>
      }
    </div>
    <div class="flex flex-wrap items-center gap-2">
      <ng-content />
    </div>
  `,
})
export class AppPageHeader {
  readonly title = input.required<string>();
  readonly description = input<string>();
  readonly eyebrow = input<string>();
}
