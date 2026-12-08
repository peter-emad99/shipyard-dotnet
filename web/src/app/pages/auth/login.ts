import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { form, FormField, required, submit } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCheckbox } from '@spartan-ng/helm/checkbox';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmLabel } from '@spartan-ng/helm/label';
import { HlmSpinner } from '@spartan-ng/helm/spinner';
import { Api } from '../../core/api';
import { loginRequest } from '../../core/api/generated/@angular/common.gen';
import { serverErrors } from '../../core/forms';
import { Session } from '../../core/session';
import { AppField, AppFormErrors } from '../../shared/field';
import { AuthHeading, linkClass } from './auth-ui';

@Component({
  selector: 'app-login-page',
  imports: [
    FormField,
    RouterLink,
    HlmButton,
    HlmCheckbox,
    HlmInput,
    HlmLabel,
    HlmSpinner,
    AppField,
    AppFormErrors,
    AuthHeading,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="grid gap-6">
      <app-auth-heading title="Welcome back">Log in to your Shipyard workspace</app-auth-heading>

      <form class="grid gap-4" (submit)="save($event)" novalidate>
        <app-form-errors [form]="form" />
        <app-field label="Email" for="email" [field]="form.email">
          <input hlmInput id="email" type="email" autocomplete="email" [formField]="form.email" />
        </app-field>
        <app-field label="Password" for="password" [field]="form.password">
          <input
            hlmInput
            id="password"
            type="password"
            autocomplete="current-password"
            [formField]="form.password"
          />
        </app-field>
        <div class="flex items-center justify-between">
          <div class="flex items-center gap-2">
            <hlm-checkbox
              inputId="remember"
              [checked]="model().remember"
              (checkedChange)="setRemember($event)"
            />
            <label hlmLabel for="remember" class="text-sm font-normal">Remember me</label>
          </div>
          <a
            routerLink="/forgot-password"
            class="text-xs text-muted-foreground transition-colors hover:text-foreground"
          >
            Forgot password?
          </a>
        </div>
        <button hlmBtn type="submit" class="w-full" [disabled]="form().submitting()">
          @if (form().submitting()) {
            <hlm-spinner class="size-4" />
          }
          Log in
        </button>
      </form>

      <p class="text-center text-sm text-muted-foreground">
        New here? <a routerLink="/register" [class]="linkClass">Create an account</a>
      </p>
    </div>
  `,
})
export class LoginPage {
  private readonly api = inject(Api);
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  /** ?redirect= from the auth guard (Laravel: redirect()->intended()). */
  readonly redirect = input<string>();

  protected readonly linkClass = linkClass;
  protected readonly model = signal({
    email: 'test@example.com',
    password: 'password',
    remember: false,
  });
  protected readonly form = form(this.model, (path) => {
    required(path.email, { message: 'The email field is required.' });
    required(path.password, { message: 'The password field is required.' });
  });

  protected setRemember(checked: boolean | 'indeterminate'): void {
    this.model.update((m) => ({ ...m, remember: checked === true }));
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await submit(this.form, async () => {
      try {
        await this.api.send(loginRequest({ body: this.model() }));
      } catch (error) {
        this.model.update((m) => ({ ...m, password: '' }));
        return serverErrors(this.form, error);
      }
      await this.session.refresh();
      const target = this.redirect();
      await this.router.navigateByUrl(target?.startsWith('/') ? target : '/dashboard');
      return undefined;
    });
  }
}
