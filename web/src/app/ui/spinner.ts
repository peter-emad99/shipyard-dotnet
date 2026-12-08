import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLoaderCircle } from '@ng-icons/lucide';

/** Busy indicator. Size it with `class="size-4"`; it inherits the text color. */
@Component({
  selector: 'app-spinner',
  imports: [NgIcon],
  providers: [provideIcons({ lucideLoaderCircle })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'status',
    'aria-label': 'Loading',
    class: 'inline-flex shrink-0 items-center justify-center motion-safe:animate-spin',
  },
  template: `<ng-icon name="lucideLoaderCircle" size="100%" />`,
})
export class AppSpinner {}
