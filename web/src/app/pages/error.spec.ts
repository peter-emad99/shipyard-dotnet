import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ErrorPage } from './error';

describe('ErrorPage', () => {
  const render = (status?: string) => {
    TestBed.configureTestingModule({ imports: [ErrorPage], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(ErrorPage);
    if (status !== undefined) fixture.componentRef.setInput('status', status);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  };

  it('shows "Page not found" for unknown routes (no status param)', () => {
    expect(render()).toContain('Page not found');
  });

  it('shows the copy for a given status', () => {
    expect(render('423')).toContain('Project archived');
  });
});
