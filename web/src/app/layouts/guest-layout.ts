import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AppBrand } from '../shared/brand';

/** Centered card for the auth screens (reference: layouts/GuestLayout.tsx). */
@Component({
  selector: 'app-guest-layout',
  imports: [RouterOutlet, AppBrand],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="relative flex min-h-screen flex-col items-center justify-center overflow-hidden bg-background px-4 py-12"
    >
      <div class="mb-8"><app-brand [compact]="true" /></div>

      <div class="w-full max-w-md">
        <div
          class="rounded-[var(--r-panel)] border border-[var(--border-hairline)] bg-[var(--bg-card)] p-8"
        >
          <router-outlet />
        </div>
      </div>

      <p class="mt-8 text-center text-xs text-muted-foreground">
        Demo logins: <code class="shipyard-inline-code">test&#64;example.com</code> (admin),
        <code class="shipyard-inline-code">abigail&#64;example.com</code>,
        <code class="shipyard-inline-code">james&#64;example.com</code>, password
        <code class="shipyard-inline-code">password</code>
      </p>
    </div>
  `,
})
export class GuestLayout {}
