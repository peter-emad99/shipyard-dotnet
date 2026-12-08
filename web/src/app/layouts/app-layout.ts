import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideBarChart3,
  lucideBell,
  lucideFolderKanban,
  lucideLayoutDashboard,
  lucideListTodo,
  lucideLogOut,
  lucideMegaphone,
  lucideMenu,
  lucidePanelLeft,
  lucideSearch,
  lucideSettings,
  lucideShield,
  lucideToggleRight,
  lucideX,
} from '@ng-icons/lucide';
import { Button } from '@ui-sdk/angular/button';
import {
  Drawer,
  DrawerBackdrop,
  DrawerClose,
  DrawerContent,
  DrawerDescription,
  DrawerTitle,
  DrawerTrigger,
} from '@ui-sdk/angular/drawer';
import { Api } from '../core/api';
import { logoutRequest } from '../core/api/generated/@angular/common.gen';
import { RecentProjects } from '../core/recent-projects';
import { Session } from '../core/session';
import { AppAvatar } from '../shared/avatar';
import { AppBrand } from '../shared/brand';
import { colorDot } from '../shared/format';

const SIDEBAR_KEY = 'shipyard.sidebar';

interface NavItem {
  href: string;
  label: string;
  icon: string;
  badge?: boolean;
}

/**
 * The signed-in shell (reference: layouts/AppLayout.tsx): an inset sidebar that collapses with ⌘B,
 * a ui-sdk drawer on mobile, workspace + admin navigation, recent projects and the user card.
 */
@Component({
  selector: 'app-layout',
  imports: [
    NgTemplateOutlet,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    NgIcon,
    Button,
    Drawer,
    DrawerBackdrop,
    DrawerClose,
    DrawerContent,
    DrawerDescription,
    DrawerTitle,
    DrawerTrigger,
    AppAvatar,
    AppBrand,
  ],
  providers: [
    provideIcons({
      lucideBarChart3,
      lucideBell,
      lucideFolderKanban,
      lucideLayoutDashboard,
      lucideListTodo,
      lucideLogOut,
      lucideMegaphone,
      lucideMenu,
      lucidePanelLeft,
      lucideSearch,
      lucideSettings,
      lucideShield,
      lucideToggleRight,
      lucideX,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:keydown)': 'onKeydown($event)' },
  template: `
    <div class="flex min-h-screen bg-sidebar text-foreground">
      <aside
        class="sticky top-0 hidden h-screen shrink-0 flex-col gap-5 overflow-y-auto px-3 py-4 transition-[width,padding,opacity] duration-200 ease-[var(--ease-out)] lg:flex"
        [class]="sidebarOpen() ? 'w-[248px] opacity-100' : 'w-0 overflow-hidden px-0 opacity-0'"
      >
        <app-brand class="px-2" />
        <ng-container *ngTemplateOutlet="sidebarBody" />
      </aside>

      <div class="flex min-w-0 flex-1 flex-col lg:p-2 lg:pl-0">
        <div
          class="flex min-h-screen flex-1 flex-col bg-background lg:min-h-0 lg:rounded-[var(--r-card)] lg:border lg:border-[var(--border-hairline)]"
        >
          @if (session.feature('maintenance_banner')) {
            <div
              class="flex items-center justify-center gap-2 bg-amber-400 px-4 py-2 text-xs font-medium text-amber-950 lg:rounded-t-xl"
              role="status"
            >
              <ng-icon name="lucideMegaphone" size="14" /> Scheduled maintenance tonight at 22:00
              UTC. Expect a few minutes of downtime.
            </div>
          }

          <header
            class="flex h-14 shrink-0 items-center justify-between gap-2 border-b border-[var(--border-hairline)] px-4 lg:px-6"
          >
            <div class="flex min-w-0 items-center gap-2">
              <ng-container uiDrawer side="left" [(open)]="navOpen">
                <button
                  uiDrawerTrigger
                  uiButton
                  data-variant="ghost"
                  data-size="icon-sm"
                  class="-ml-1 lg:hidden"
                  aria-label="Open navigation"
                >
                  <ng-icon name="lucideMenu" size="16" />
                </button>
                <div *uiDrawerBackdrop></div>
                <div *uiDrawerContent class="w-72 max-w-[85vw] bg-sidebar">
                  <div class="flex items-center justify-between gap-2 border-b px-4 py-3">
                    <h2 uiDrawerTitle><app-brand /></h2>
                    <p uiDrawerDescription class="sr-only">Main navigation</p>
                    <button
                      uiDrawerClose
                      uiButton
                      data-variant="ghost"
                      data-size="icon-sm"
                      aria-label="Close navigation"
                    >
                      <ng-icon name="lucideX" size="16" />
                    </button>
                  </div>
                  <div class="flex min-h-0 flex-1 flex-col gap-5 overflow-y-auto p-3">
                    <ng-container *ngTemplateOutlet="sidebarBody" />
                  </div>
                </div>
              </ng-container>

              <button
                uiButton
                data-variant="ghost"
                data-size="icon-sm"
                class="-ml-1 hidden lg:inline-flex"
                (click)="toggleSidebar()"
                [attr.aria-label]="sidebarOpen() ? 'Collapse sidebar' : 'Expand sidebar'"
                title="Toggle sidebar (⌘B)"
              >
                <ng-icon name="lucidePanelLeft" size="16" />
              </button>
              <div class="lg:hidden"><app-brand [compact]="true" /></div>
              @if (!sidebarOpen()) {
                <span
                  class="hidden items-center gap-2 font-mono text-xs text-muted-foreground lg:inline-flex"
                >
                  <span class="size-1.5 rounded-full bg-[var(--brand)]"></span>
                  Shipyard for .NET
                </span>
              }
            </div>
            <a
              routerLink="/notifications"
              [attr.aria-label]="
                session.unread() ? 'Inbox (' + session.unread() + ' unread)' : 'Inbox'
              "
              class="inline-flex shrink-0 items-center gap-1.5 rounded-md px-2 py-1.5 text-sm text-muted-foreground hover:bg-accent hover:text-foreground lg:hidden"
            >
              <ng-icon name="lucideBell" size="16" />
              @if (session.unread()) {
                <span [class]="badgeClass">{{ session.unread() }}</span>
              }
            </a>
          </header>

          <main
            data-page-content
            tabindex="-1"
            class="mx-auto grid w-full max-w-[1360px] grid-cols-1 gap-6 px-4 py-5 pb-16 outline-none lg:px-8 lg:py-6"
          >
            <router-outlet />
          </main>
        </div>
      </div>
    </div>

    <ng-template #sidebarBody>
      <nav class="grid gap-0.5" aria-label="Workspace">
        <p class="px-2 pb-1 text-xs font-medium text-muted-foreground">Workspace</p>
        @for (item of workspace; track item.href) {
          <ng-container *ngTemplateOutlet="navLink; context: { $implicit: item }" />
        }
        @if (session.isAdmin()) {
          <p class="mt-5 px-2 pb-1 text-xs font-medium text-muted-foreground">Admin</p>
          @for (item of admin; track item.href) {
            <ng-container *ngTemplateOutlet="navLink; context: { $implicit: item }" />
          }
        }
      </nav>

      @if (recent.items().length > 0) {
        <div class="grid gap-1">
          <p class="px-2 text-xs font-medium text-muted-foreground">Recent</p>
          @for (project of recent.items(); track project.slug) {
            <a
              [routerLink]="['/projects', project.slug]"
              routerLinkActive="bg-sidebar-accent font-medium text-sidebar-accent-foreground"
              class="flex items-center gap-2 truncate rounded-md px-2 py-1.5 text-sm hover:bg-sidebar-accent"
            >
              <span class="size-2 shrink-0 rounded-full" [class]="dot(project.color)"></span>
              <span class="truncate">{{ project.name }}</span>
            </a>
          }
        </div>
      }

      <div class="mt-auto grid gap-2 pt-2">
        @if (session.user(); as user) {
          <div class="flex items-center gap-2 rounded-lg border bg-card p-2">
            <app-avatar [user]="user" class="size-8" />
            <div class="min-w-0 flex-1">
              <p class="truncate text-sm font-medium">{{ user.name }}</p>
              <p class="truncate text-xs text-muted-foreground">{{ user.email }}</p>
            </div>
            <a
              routerLink="/profile"
              class="rounded p-1 hover:bg-accent"
              title="Profile"
              aria-label="Profile"
            >
              <ng-icon name="lucideSettings" size="16" />
            </a>
            <button
              type="button"
              class="rounded p-1 hover:bg-accent"
              title="Log out"
              aria-label="Log out"
              (click)="logout()"
            >
              <ng-icon name="lucideLogOut" size="16" />
            </button>
          </div>
        }
      </div>
    </ng-template>

    <ng-template #navLink let-item>
      <a
        [routerLink]="item.href"
        routerLinkActive="shipyard-active-rail bg-[var(--bg-raised)] font-medium !text-foreground shadow-[var(--highlight-top)]"
        #active="routerLinkActive"
        class="flex h-9 items-center gap-2.5 rounded-[var(--r-control)] px-2.5 text-sm text-[var(--text-secondary)] transition-[background-color,color] duration-[140ms] hover:bg-[var(--bg-card)] hover:text-foreground"
      >
        <ng-icon
          [name]="item.icon"
          size="16"
          strokeWidth="1.5"
          class="shrink-0"
          [class]="active.isActive ? 'text-foreground' : 'text-muted-foreground'"
        />
        <span class="flex-1 truncate">{{ item.label }}</span>
        @if (item.badge && session.unread()) {
          <span [class]="badgeClass">{{ session.unread() }}</span>
        }
      </a>
    </ng-template>
  `,
})
export class AppLayout {
  protected readonly session = inject(Session);
  protected readonly recent = inject(RecentProjects);
  private readonly api = inject(Api);
  private readonly router = inject(Router);

  /** Mobile navigation drawer; closed on every navigation. */
  protected readonly navOpen = signal(false);
  protected readonly sidebarOpen = signal(readSidebar());
  protected readonly badgeClass =
    'rounded-[var(--r-token)] bg-[var(--brand-tint)] px-1.5 py-0.5 font-mono text-[11px] leading-none text-[var(--brand)] tabular-nums';

  protected readonly workspace: NavItem[] = [
    { href: '/dashboard', label: 'Dashboard', icon: 'lucideLayoutDashboard' },
    { href: '/projects', label: 'Projects', icon: 'lucideFolderKanban' },
    { href: '/tasks', label: 'My tasks', icon: 'lucideListTodo' },
    { href: '/notifications', label: 'Inbox', icon: 'lucideBell', badge: true },
    { href: '/reports', label: 'Reports', icon: 'lucideBarChart3' },
    { href: '/search', label: 'Search', icon: 'lucideSearch' },
  ];
  protected readonly admin: NavItem[] = [
    { href: '/admin/features', label: 'Feature flags', icon: 'lucideToggleRight' },
    { href: '/admin/users', label: 'Users', icon: 'lucideShield' },
  ];

  protected readonly dot = (color: string) => colorDot[color] ?? 'bg-muted-foreground';
  protected readonly hasUser = computed(() => this.session.user() !== null);

  constructor() {
    // Each navigation refreshes the shared data (flags, unread), like an Inertia visit re-sharing props.
    this.router.events
      .pipe(
        filter((e) => e instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        this.navOpen.set(false);
        void this.session.refresh().catch(() => undefined);
      });
  }

  protected toggleSidebar(): void {
    const next = !this.sidebarOpen();
    this.sidebarOpen.set(next);
    try {
      localStorage.setItem(SIDEBAR_KEY, next ? 'open' : 'closed');
    } catch {
      // Ignore storage errors.
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'b') {
      event.preventDefault();
      this.toggleSidebar();
    }
  }

  protected async logout(): Promise<void> {
    await this.api.send(logoutRequest());
    await this.session.refresh();
    await this.router.navigateByUrl('/');
  }
}

function readSidebar(): boolean {
  try {
    return localStorage.getItem(SIDEBAR_KEY) !== 'closed';
  } catch {
    return true;
  }
}
