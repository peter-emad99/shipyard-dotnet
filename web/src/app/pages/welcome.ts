import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideAnchor, lucideBookOpen } from '@ng-icons/lucide';
import { Session } from '../core/session';

@Component({
  selector: 'app-welcome-page',
  imports: [RouterLink, NgIcon],
  providers: [provideIcons({ lucideAnchor, lucideBookOpen })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="relative flex min-h-screen flex-col items-center justify-center overflow-hidden bg-white text-[#706f6c]"
    >
      <div
        class="absolute inset-0 bg-cover bg-top bg-no-repeat opacity-25"
        style="background-image: url('/sky.webp')"
      ></div>
      <main class="relative z-10 grid max-w-2xl justify-items-center gap-6 px-6 text-center">
        <span
          class="flex size-12 items-center justify-center rounded-[var(--r-card)] border border-zinc-200/90 bg-white/90 text-[#512bd4] shadow-[0_1px_2px_rgba(0,0,0,0.04)]"
        >
          <ng-icon name="lucideAnchor" size="20" strokeWidth="1.5" />
        </span>
        <h1
          class="text-4xl leading-[1.05] font-medium tracking-[-0.025em] text-zinc-900 sm:text-5xl"
        >
          Shipyard
        </h1>
        <p class="max-w-xl text-base leading-relaxed text-zinc-600 sm:text-lg">
          A real-time team task tracker built with
          <strong class="font-medium text-zinc-900">ASP.NET Core 10</strong>,
          <strong class="font-medium text-zinc-900">EF Core</strong>,
          <strong class="font-medium text-zinc-900">SignalR</strong> and
          <strong class="font-medium text-zinc-900">Angular</strong>: the Laravel app, ported to
          .NET.
        </p>
        <div class="flex flex-wrap items-center justify-center gap-3">
          @if (session.user()) {
            <a routerLink="/dashboard" [class]="primary">Open your dashboard</a>
          } @else {
            <a routerLink="/login" [class]="primary">Log in to the demo</a>
          }
          <a routerLink="/about" [class]="secondary">
            <ng-icon name="lucideBookOpen" size="16" strokeWidth="1.5" class="text-zinc-600" />
            How it's built
          </a>
          @if (!session.user()) {
            <a
              routerLink="/register"
              class="px-2 py-2.5 text-sm font-medium text-zinc-600 underline decoration-zinc-400/50 underline-offset-4 transition-colors duration-[140ms] hover:text-zinc-900"
            >
              Create an account
            </a>
          }
        </div>
        <p class="font-mono text-xs text-zinc-500">
          Demo login: <code class="text-zinc-700">test&#64;example.com</code> /
          <code class="text-zinc-700">password</code>
        </p>
      </main>
      <footer class="absolute inset-x-0 bottom-6 flex items-center justify-center gap-4">
        <a
          href="/scalar"
          class="text-xs font-medium text-zinc-500 underline decoration-zinc-500/30 underline-offset-4 transition-colors hover:text-zinc-800"
        >
          API reference
        </a>
      </footer>
    </div>
  `,
})
export class WelcomePage {
  protected readonly session = inject(Session);
  protected readonly primary =
    'inline-flex h-11 items-center rounded-[var(--r-control)] bg-zinc-900 px-5 text-sm font-medium text-white transition-colors duration-[140ms] hover:bg-zinc-700';
  protected readonly secondary =
    'inline-flex h-11 items-center gap-2 rounded-[var(--r-control)] border border-zinc-300 bg-white/90 px-5 text-sm font-medium text-zinc-900 transition-colors duration-[140ms] hover:border-zinc-400';
}
