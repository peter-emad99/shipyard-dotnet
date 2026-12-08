import type { FieldTree, TreeValidationResult, ValidationError } from '@angular/forms/signals';
import { problemOf } from './api';

/**
 * Turns a 422 ValidationProblem into signal-forms errors on the matching fields (keys are the snake_case
 * property names, which is also how our form models are named). Errors for unknown keys land on the form root.
 * Other failures rethrow so the caller (or a toast) can deal with them.
 */
export function serverErrors<T>(form: FieldTree<T>, error: unknown): TreeValidationResult {
  const problem = problemOf(error);
  if (!problem?.errors) {
    if (problem && (problem.status === 403 || problem.status === 429 || problem.status === 423)) {
      return { kind: 'server', message: problem.detail ?? problem.title ?? 'Request failed.' };
    }
    throw error;
  }

  const errors: ValidationError.WithOptionalFieldTree[] = [];
  const fields = form as unknown as Record<string, FieldTree<unknown> | undefined>;
  for (const [key, messages] of Object.entries(problem.errors)) {
    const fieldTree = fields[key];
    for (const message of messages) {
      errors.push(fieldTree ? { kind: 'server', message, fieldTree } : { kind: 'server', message });
    }
  }
  return errors;
}

/** Messages to show under a field: server and client errors, once the field was touched or submitted. */
export function messagesOf(errors: readonly ValidationError[]): string[] {
  return errors.map((e) => e.message ?? e.kind);
}
