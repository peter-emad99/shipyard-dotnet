import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form } from '@angular/forms/signals';
import { serverErrors } from './forms';

function problem(status: number, body: object): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: body });
}

describe('serverErrors', () => {
  const makeForm = () =>
    TestBed.runInInjectionContext(() => form(signal({ email: '', password: '' })));

  it('maps 422 field errors onto the matching snake_case fields', () => {
    const f = makeForm();
    const result = serverErrors(
      f,
      problem(422, { errors: { email: ['The email has already been taken.'] } }),
    );

    expect(Array.isArray(result)).toBe(true);
    const [error] = result as unknown as { message: string; fieldTree: unknown }[];
    expect(error.message).toBe('The email has already been taken.');
    expect(error.fieldTree).toBe(f.email);
  });

  it('puts errors for unknown keys on the form itself', () => {
    const f = makeForm();
    const result = serverErrors(
      f,
      problem(422, { errors: { terms: ['The terms field must be accepted.'] } }),
    );
    const [error] = result as unknown as { fieldTree?: unknown }[];
    expect(error.fieldTree).toBeUndefined();
  });

  it('turns a 429 into a form-level message', () => {
    const result = serverErrors(
      makeForm(),
      problem(429, { title: 'Too many requests.', status: 429 }),
    );
    expect(result).toEqual({ kind: 'server', message: 'Too many requests.' });
  });

  it('rethrows anything that is not a validation problem', () => {
    const error = problem(500, { title: 'Server Error', status: 500 });
    expect(() => serverErrors(makeForm(), error)).toThrow();
  });
});
