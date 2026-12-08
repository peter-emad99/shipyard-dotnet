import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { email, form, FormField, required, submit } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCheck } from '@ng-icons/lucide';
import { Button } from '@ui-sdk/angular/button';
import { Checkbox, CheckboxIndicator, type CheckedState } from '@ui-sdk/angular/checkbox';
import { Input } from '@ui-sdk/angular/input';
import { Label } from '@ui-sdk/angular/label';
import { AppSpinner } from '../../ui/spinner';
import { toast } from '@ui-sdk/angular/toast';
import { Api } from '../../core/api';
import { registerRequest } from '../../core/api/generated/@angular/common.gen';
import { serverErrors } from '../../core/forms';
import { Session } from '../../core/session';
import { AppField, AppFormErrors } from '../../shared/field';
import { AuthHeading, linkClass } from './auth-ui';

@Component({
  selector: 'app-register-page',
  imports: [
    FormField,
    RouterLink,
    Button,
    Checkbox,
    CheckboxIndicator,
    NgIcon,
    Input,
    Label,
    AppSpinner,
    AppField,
    AppFormErrors,
    AuthHeading,
  ],
  providers: [provideIcons({ lucideCheck })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="grid gap-6">
      <app-auth-heading title="Create your account"
        >Start tracking projects with your team</app-auth-heading
      >

      <form class="grid gap-4" (submit)="save($event)" novalidate>
        <app-form-errors [form]="form" />
        <app-field label="Name" for="name" [field]="form.name">
          <input uiInput id="name" autocomplete="name" [formField]="form.name" />
        </app-field>
        <app-field label="Email" for="email" [field]="form.email">
          <input uiInput id="email" type="email" autocomplete="email" [formField]="form.email" />
        </app-field>
        <app-field
          label="Password"
          for="password"
          [field]="form.password"
          hint="At least 8 characters with letters and numbers."
        >
          <input
            uiInput
            id="password"
            type="password"
            autocomplete="new-password"
            [formField]="form.password"
          />
        </app-field>
        <app-field
          label="Confirm password"
          for="password_confirmation"
          [field]="form.password_confirmation"
        >
          <input
            uiInput
            id="password_confirmation"
            type="password"
            autocomplete="new-password"
            [formField]="form.password_confirmation"
          />
        </app-field>
        <div class="grid gap-1">
          <div class="flex items-start gap-2">
            <button
              uiCheckbox
              id="terms"
              class="mt-0.5"
              [checked]="model().terms"
              (checkedChange)="setTerms($event)"
            >
              <ng-icon *uiCheckboxIndicator name="lucideCheck" size="12" strokeWidth="3" />
            </button>
            <label
              uiLabel
              for="terms"
              class="text-xs leading-relaxed font-normal text-muted-foreground"
            >
              I accept the demo terms of service.
            </label>
          </div>
          <app-field [field]="form.terms" />
        </div>
        <button uiButton type="submit" class="w-full" [disabled]="form().submitting()">
          @if (form().submitting()) {
            <app-spinner class="size-4" />
          }
          Create account
        </button>
      </form>

      <p class="text-center text-sm text-muted-foreground">
        Already registered? <a routerLink="/login" [class]="linkClass">Log in</a>
      </p>
    </div>
  `,
})
export class RegisterPage {
  private readonly api = inject(Api);
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  protected readonly linkClass = linkClass;
  protected readonly model = signal({
    name: '',
    email: '',
    password: '',
    password_confirmation: '',
    terms: false,
  });
  protected readonly form = form(this.model, (path) => {
    required(path.name, { message: 'The name field is required.' });
    required(path.email, { message: 'The email field is required.' });
    email(path.email, { message: 'The email field must be a valid email address.' });
    required(path.password, { message: 'The password field is required.' });
  });

  protected setTerms(checked: CheckedState): void {
    this.model.update((m) => ({ ...m, terms: checked === true }));
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await submit(this.form, async () => {
      try {
        await this.api.send(registerRequest({ body: this.model() }));
      } catch (error) {
        return serverErrors(this.form, error);
      }
      await this.session.refresh();
      toast('Welcome aboard! Check your inbox to verify your email.');
      await this.router.navigateByUrl('/dashboard');
      return undefined;
    });
  }
}
