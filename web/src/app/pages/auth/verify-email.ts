import { ChangeDetectionStrategy, Component, inject, input, OnInit, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmSpinner } from '@spartan-ng/helm/spinner';
import { toast } from '@spartan-ng/brain/sonner';
import { Api, errorMessage } from '../../core/api';
import {
  confirmEmailRequest,
  logoutRequest,
  resendVerificationEmailRequest,
} from '../../core/api/generated/@angular/common.gen';
import { Session } from '../../core/session';
import { AuthHeading } from './auth-ui';

/**
 * /verify-email shows the notice; /verify-email/:id/:token (the emailed link) confirms right away
 * (Laravel: the verification.notice and verification.verify routes).
 */
@Component({
  selector: 'app-verify-email-page',
  imports: [RouterLink, HlmButton, HlmSpinner, AuthHeading],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="grid gap-5">
      @if (confirming()) {
        <app-auth-heading title="Verifying your email…">Hold on a second.</app-auth-heading>
        <div class="flex justify-center"><hlm-spinner class="size-5" /></div>
      } @else {
        <app-auth-heading title="Verify your email">
          We sent a verification link to
          <span class="font-mono text-foreground">{{ session.user()?.email }}</span>. Open it
          (locally: the Mailpit inbox in the Aspire dashboard) to unlock the workspace.
        </app-auth-heading>

        @if (error(); as message) {
          <p class="text-sm text-[var(--status-danger)]" role="alert">{{ message }}</p>
        }

        <button hlmBtn class="w-full" (click)="resend()" [disabled]="sending()">
          @if (sending()) {
            <hlm-spinner class="size-4" />
          }
          Resend verification email
        </button>

        <div class="flex items-center justify-between text-xs text-muted-foreground">
          <a
            routerLink="/profile"
            class="underline decoration-[var(--border-strong)] underline-offset-4 hover:text-foreground"
          >
            Update email address
          </a>
          <button
            type="button"
            (click)="logout()"
            class="underline decoration-[var(--border-strong)] underline-offset-4 hover:text-foreground"
          >
            Log out
          </button>
        </div>
      }
    </div>
  `,
})
export class VerifyEmailPage implements OnInit {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly session = inject(Session);

  readonly id = input<string>();
  readonly token = input<string>();

  protected readonly confirming = signal(false);
  protected readonly sending = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const id = this.id();
    const token = this.token();
    if (!id || !token) return;

    this.confirming.set(true);
    try {
      const response = await this.api.send(
        confirmEmailRequest({ path: { id: Number(id) }, body: { token } }),
      );
      await this.session.refresh();
      toast(response.message);
      await this.router.navigateByUrl('/dashboard');
    } catch (error) {
      this.error.set(errorMessage(error));
      this.confirming.set(false);
    }
  }

  protected async resend(): Promise<void> {
    this.sending.set(true);
    this.error.set(null);
    try {
      const response = await this.api.send(resendVerificationEmailRequest());
      toast(response.message);
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.sending.set(false);
    }
  }

  protected async logout(): Promise<void> {
    await this.api.send(logoutRequest());
    await this.session.refresh();
    await this.router.navigateByUrl('/');
  }
}
