import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form, FormField } from '@angular/forms/signals';
import { Button } from '@ui-sdk/angular/button';
import { Checkbox, type CheckedState } from '@ui-sdk/angular/checkbox';
import { Input } from '@ui-sdk/angular/input';

/**
 * ui-sdk has no Angular forms integration, so the auth pages put `uiInput` next to `[formField]` and drive
 * `uiCheckbox` through `[checked]` / `(checkedChange)`. These checks pin that the two cooperate.
 */
@Component({
  imports: [FormField, Button, Checkbox, Input],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <form (submit)="submitted = submitted + 1; $event.preventDefault()" novalidate>
      <input uiInput id="email" [formField]="form.email" />
      <button
        uiCheckbox
        id="remember"
        aria-label="Remember me"
        [checked]="model().remember"
        (checkedChange)="setRemember($event)"
      ></button>
      <button uiButton type="submit" [disabled]="busy()">Save</button>
    </form>
  `,
})
class Host {
  readonly model = signal({ email: 'a@example.com', remember: false });
  readonly form = form(this.model);
  readonly busy = signal(false);
  submitted = 0;

  setRemember(checked: CheckedState): void {
    this.model.update((m) => ({ ...m, remember: checked === true }));
  }
}

describe('ui-sdk parts with signal forms', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      host: fixture.componentInstance,
      input: el.querySelector<HTMLInputElement>('#email')!,
      checkbox: el.querySelector<HTMLButtonElement>('#remember')!,
      submit: el.querySelector<HTMLButtonElement>('[type=submit]')!,
    };
  }

  it('styles parts through data-slot', async () => {
    const { input, checkbox, submit } = await render();
    expect(input.dataset['slot']).toBe('input');
    expect(checkbox.dataset['slot']).toBe('checkbox');
    expect(submit.dataset['slot']).toBe('button');
  });

  it('keeps the input and the form model in sync both ways', async () => {
    const { fixture, host, input } = await render();
    expect(input.value).toBe('a@example.com');

    input.value = 'b@example.com';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    expect(host.model().email).toBe('b@example.com');

    host.model.update((m) => ({ ...m, email: '' }));
    await fixture.whenStable();
    expect(input.value).toBe('');
  });

  it('toggles the checkbox without submitting the surrounding form', async () => {
    const { fixture, host, checkbox } = await render();
    checkbox.click();
    await fixture.whenStable();

    expect(host.model().remember).toBe(true);
    expect(checkbox.getAttribute('aria-checked')).toBe('true');
    expect(checkbox.hasAttribute('data-checked')).toBe(true);
    expect(host.submitted).toBe(0);
  });

  it('submits through a uiButton and disables it while busy', async () => {
    const { fixture, host, submit } = await render();
    submit.click();
    expect(host.submitted).toBe(1);

    host.busy.set(true);
    await fixture.whenStable();
    expect(submit.disabled).toBe(true);
    expect(submit.hasAttribute('data-disabled')).toBe(true);
  });
});
