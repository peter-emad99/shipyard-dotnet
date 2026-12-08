import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { email, form, FormField, required, submit } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSpinner } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api';
import { forgotPasswordRequest } from '../../core/api/generated/@angular/common.gen';
import { serverErrors } from '../../core/forms';
import { AppField, AppFormErrors } from '../../shared/field';
import { AuthHeading, linkClass } from './auth-ui';

@Component({
  selector: 'app-forgot-password-page',
  imports: [
    FormField,
    RouterLink,
    HlmButton,
    HlmInput,
    HlmSpinner,
    AppField,
    AppFormErrors,
    AuthHeading,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="grid gap-6">
      <app-auth-heading title="Reset your password">
        Enter your email and we'll send you a link to choose a new password.
      </app-auth-heading>

      @if (status(); as message) {
        <p
          class="rounded-[var(--r-control)] border border-[var(--status-used)]/30 bg-[var(--status-used)]/10 px-4 py-3 text-sm text-[var(--status-used)]"
          role="status"
        >
          {{ message }}
        </p>
      }

      <form class="grid gap-4" (submit)="save($event)" novalidate>
        <app-form-errors [form]="form" />
        <app-field label="Email" for="email" [field]="form.email">
          <input hlmInput id="email" type="email" autocomplete="email" [formField]="form.email" />
        </app-field>
        <button hlmBtn type="submit" class="w-full" [disabled]="form().submitting()">
          @if (form().submitting()) {
            <hlm-spinner class="size-4" />
          }
          Send reset link
        </button>
      </form>

      <p class="text-center text-sm text-muted-foreground">
        Remembered it? <a routerLink="/login" [class]="linkClass">Back to log in</a>
      </p>
    </div>
  `,
})
export class ForgotPasswordPage {
  private readonly api = inject(Api);

  protected readonly linkClass = linkClass;
  protected readonly status = signal<string | null>(null);
  protected readonly model = signal({ email: '' });
  protected readonly form = form(this.model, (path) => {
    required(path.email, { message: 'The email field is required.' });
    email(path.email, { message: 'The email field must be a valid email address.' });
  });

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await submit(this.form, async () => {
      try {
        const response = await this.api.send(forgotPasswordRequest({ body: this.model() }));
        this.status.set(response.message);
        return undefined;
      } catch (error) {
        return serverErrors(this.form, error);
      }
    });
  }
}
