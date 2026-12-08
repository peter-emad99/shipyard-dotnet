import { ChangeDetectionStrategy, Component } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideCircleCheck,
  lucideInfo,
  lucideLoaderCircle,
  lucideOctagonX,
  lucideTriangleAlert,
  lucideX,
} from '@ng-icons/lucide';
import {
  Toast,
  ToastAction,
  ToastClose,
  ToastDescription,
  ToastRegion,
  ToastTitle,
} from '@ui-sdk/angular/toast';

/**
 * The app's one toast region (mounted in App). Anything can raise a toast with ui-sdk's global queue:
 * `import { toast } from '@ui-sdk/angular/toast'` then `toast('Saved')`, `toast.success(…)`, `toast.error(…)`.
 */
@Component({
  selector: 'app-toaster',
  imports: [NgIcon, Toast, ToastAction, ToastClose, ToastDescription, ToastRegion, ToastTitle],
  providers: [
    provideIcons({
      lucideCircleCheck,
      lucideInfo,
      lucideLoaderCircle,
      lucideOctagonX,
      lucideTriangleAlert,
      lucideX,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ol uiToastRegion #region="uiToastRegion" side="bottom" align="end">
      @for (item of region.state().toasts; track item.toast.id) {
        <li [uiToast]="item.toast">
          <span data-show="success"><ng-icon name="lucideCircleCheck" size="16" /></span>
          <span data-show="info"><ng-icon name="lucideInfo" size="16" /></span>
          <span data-show="warning"><ng-icon name="lucideTriangleAlert" size="16" /></span>
          <span data-show="error"><ng-icon name="lucideOctagonX" size="16" /></span>
          <span data-show="loading"><ng-icon name="lucideLoaderCircle" size="16" /></span>
          <div class="grid min-w-0 flex-1 gap-0.5 text-left">
            <div uiToastTitle></div>
            <div uiToastDescription></div>
          </div>
          <!-- Left empty: ui-sdk fills the action's label from the toast data and hides it when there is none. -->
          <!-- eslint-disable-next-line @angular-eslint/template/elements-content -->
          <button uiToastAction></button>
          <button
            uiToastClose
            aria-label="Dismiss"
            class="-mr-1 shrink-0 rounded p-1 text-muted-foreground hover:bg-accent hover:text-foreground"
          >
            <ng-icon name="lucideX" size="14" />
          </button>
        </li>
      }
    </ol>
  `,
})
export class AppToaster {}
