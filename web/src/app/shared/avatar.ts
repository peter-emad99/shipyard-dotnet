import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export interface AvatarUser {
  name: string;
  avatar_url?: string | null;
}

/** Photo or initials (reference: components/Avatar.tsx). */
@Component({
  selector: 'app-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class:
      'inline-flex shrink-0 items-center justify-center overflow-hidden rounded-full bg-[var(--bg-raised)] text-[11px] font-medium text-[var(--text-secondary)] ring-1 ring-[var(--border-hairline)]',
    '[attr.title]': 'user().name',
  },
  template: `
    @if (user().avatar_url; as src) {
      <img [src]="src" [alt]="user().name" class="size-full object-cover" />
    } @else {
      {{ initials() }}
    }
  `,
})
export class AppAvatar {
  readonly user = input.required<AvatarUser>();
  protected readonly initials = computed(() =>
    this.user()
      .name.split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase())
      .join(''),
  );
}
