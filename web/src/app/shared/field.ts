import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { HlmLabel } from '@spartan-ng/helm/label';

/**
 * Label + control + error messages (reference: components/Field.tsx). Server errors show straight away,
 * client-side rule errors once the field has been touched.
 */
@Component({
  selector: 'app-field',
  imports: [HlmLabel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'grid gap-2' },
  template: `
    @if (label()) {
      <label hlmLabel [attr.for]="for()" class="text-sm font-medium">{{ label() }}</label>
    }
    <ng-content />
    @if (hint() && messages().length === 0) {
      <p class="text-xs text-muted-foreground">{{ hint() }}</p>
    }
    @for (message of messages(); track $index) {
      <p class="text-sm text-[var(--status-danger)]" role="alert">{{ message }}</p>
    }
  `,
})
export class AppField {
  readonly label = input<string>();
  readonly for = input<string>();
  readonly hint = input<string>();
  readonly field = input<FieldTree<unknown>>();

  protected readonly messages = computed(() => {
    const tree = this.field();
    if (!tree) return [];
    const state = tree();
    return state
      .errors()
      .filter((e) => e.kind === 'server' || state.touched())
      .map((e) => e.message ?? 'This field is invalid.');
  });
}

/** Errors attached to the form itself (e.g. a 429 or 403 message). */
@Component({
  selector: 'app-form-errors',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (message of messages(); track $index) {
      <p
        class="rounded-[var(--r-control)] border border-[var(--status-danger)]/30 bg-[var(--status-danger)]/10 px-3 py-2 text-sm text-[var(--status-danger)]"
        role="alert"
      >
        {{ message }}
      </p>
    }
  `,
})
export class AppFormErrors {
  readonly form = input.required<FieldTree<unknown>>();
  protected readonly messages = computed(() =>
    this.form()()
      .errors()
      .map((e) => e.message ?? e.kind),
  );
}
