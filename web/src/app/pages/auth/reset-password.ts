import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { form, FormField, required, submit } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSpinner } from '@spartan-ng/helm/spinner';
import { toast } from '@spartan-ng/brain/sonner';
import { Api } from '../../core/api';
import {
  checkResetTokenResource,
  resetPasswordRequest,
} from '../../core/api/generated/@angular/common.gen';
import { serverErrors } from '../../core/forms';
import { Session } from '../../core/session';
import { AppField, AppFormErrors } from '../../shared/field';
import { AuthHeading, linkClass } from './auth-ui';

@Component({
  selector: 'app-reset-password-page',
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
    @if (check.isLoading()) {
      <div class="flex justify-center py-8"><hlm-spinner class="size-5" /></div>
    } @else if (!valid()) {
      <div class="grid gap-5">
        <app-auth-heading title="That reset link has expired">
          Reset links work once and only for a short while. Request a fresh one and use the newest
          email.
        </app-auth-heading>
        <a hlmBtn routerLink="/forgot-password" class="w-full">Send a new link</a>
      </div>
    } @else {
      <div class="grid gap-6">
        <app-auth-heading title="Choose a new password">
          Resetting the password for <span class="font-mono text-foreground">{{ account() }}</span>.
        </app-auth-heading>

        <form class="grid gap-4" (submit)="save($event)" novalidate>
          <app-form-errors [form]="form" />
          <app-field label="New password" for="password" [field]="form.password">
            <input
              hlmInput
              id="password"
              type="password"
              autocomplete="new-password"
              [formField]="form.password"
            />
          </app-field>
          <app-field
            label="Confirm new password"
            for="password_confirmation"
            [field]="form.password_confirmation"
          >
            <input
              hlmInput
              id="password_confirmation"
              type="password"
              autocomplete="new-password"
              [formField]="form.password_confirmation"
            />
          </app-field>
          <app-field [field]="form.email" />
          <button hlmBtn type="submit" class="w-full" [disabled]="form().submitting()">
            @if (form().submitting()) {
              <hlm-spinner class="size-4" />
            }
            Reset password
          </button>
        </form>

        <p class="text-center text-sm text-muted-foreground">
          <a routerLink="/login" [class]="linkClass">Back to log in</a>
        </p>
      </div>
    }
  `,
})
export class ResetPasswordPage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly session = inject(Session);

  /** Route param and ?email= (component input binding). */
  readonly token = input.required<string>();
  readonly email = input<string>('');

  protected readonly linkClass = linkClass;
  protected readonly check = checkResetTokenResource(() => ({
    path: { token: this.token() },
    query: { email: this.email() },
  }));
  protected readonly valid = computed(() => this.check.value()?.valid === true);
  protected readonly account = computed(() => this.check.value()?.email ?? this.email());

  protected readonly model = signal({ password: '', password_confirmation: '', email: '' });
  protected readonly form = form(this.model, (path) => {
    required(path.password, { message: 'The password field is required.' });
  });

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await submit(this.form, async () => {
      try {
        const response = await this.api.send(
          resetPasswordRequest({
            body: {
              token: this.token(),
              email: this.account(),
              password: this.model().password,
              password_confirmation: this.model().password_confirmation,
            },
          }),
        );
        // The API signs you in after a reset (like Laravel's PasswordReset flow).
        await this.session.refresh();
        toast(response.message);
        await this.router.navigateByUrl('/dashboard');
        return undefined;
      } catch (error) {
        return serverErrors(this.form, error);
      }
    });
  }
}
