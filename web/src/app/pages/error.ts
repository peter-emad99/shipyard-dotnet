import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';

const messages: Record<string, { title: string; description: string }> = {
  '403': { title: 'Forbidden', description: "You don't have access to this page." },
  '404': {
    title: 'Page not found',
    description: "The page you're looking for doesn't exist or was moved.",
  },
  '423': {
    title: 'Project archived',
    description: 'This project is archived and read-only. Restore it to make changes.',
  },
  '429': {
    title: 'Too many attempts',
    description: 'Slow down a little and try again in a minute.',
  },
  '500': { title: 'Server error', description: 'Something went wrong on our side.' },
};

/** Shared error screen (reference: pages/Error.tsx, Errors/ProjectArchived, Errors/TooManyAttempts). */
@Component({
  selector: 'app-error-page',
  imports: [RouterLink, HlmButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex min-h-[60vh] flex-col items-center justify-center gap-4 px-4 text-center">
      <p class="font-mono text-sm text-muted-foreground">{{ status() }}</p>
      <h1 class="text-2xl font-medium tracking-[-0.02em]">{{ copy().title }}</h1>
      <p class="max-w-md text-sm text-[var(--text-secondary)]">{{ copy().description }}</p>
      <a hlmBtn variant="outline" routerLink="/dashboard">Back to dashboard</a>
    </div>
  `,
})
export class ErrorPage {
  readonly status = input('404');
  protected readonly copy = computed(() => messages[this.status()] ?? messages['500']);
}
