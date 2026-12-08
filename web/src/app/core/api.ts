import { HttpClient, HttpErrorResponse, HttpRequest, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { filter, firstValueFrom, map } from 'rxjs';

/** RFC 7807 problem details as the API returns them (422 adds `errors`, 403 may add `code`). */
export interface Problem {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
  retry_after?: number;
}

/**
 * Sends a request built by the generated client (`loginRequest({ body })`) through Angular's HttpClient, so every
 * interceptor (XSRF, 401/419 handling, socket id) applies. Resolves with the typed body.
 */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  send<T>(request: HttpRequest<T>): Promise<T> {
    return firstValueFrom(
      this.http.request<T>(request).pipe(
        filter((event): event is HttpResponse<T> => event instanceof HttpResponse),
        map((response) => response.body as T),
      ),
    );
  }
}

export function problemOf(error: unknown): Problem | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    return error.error as Problem;
  }
  return null;
}

/** A human message for any failed request (toasts). */
export function errorMessage(
  error: unknown,
  fallback = 'Something went wrong. Please try again.',
): string {
  const problem = problemOf(error);
  if (problem?.errors) {
    const first = Object.values(problem.errors)[0]?.[0];
    if (first) return first;
  }
  return problem?.detail ?? problem?.title ?? fallback;
}
