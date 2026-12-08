import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Session } from '../core/session';
import { AppPageHeader } from '../shared/page-header';

@Component({
  selector: 'app-dashboard-page',
  imports: [AppPageHeader],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-header
      title="Dashboard"
      [description]="
        'Welcome back, ' +
        (session.user()?.name ?? '') +
        '. Here is what is happening across your projects.'
      "
    />
  `,
})
export class DashboardPage {
  protected readonly session = inject(Session);
}
