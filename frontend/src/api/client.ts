import { apiUrl } from '../config';
import type { ProblemDetails } from './types';

/** Error thrown for any non-2xx response from our API, carrying its ProblemDetails. */
export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails | null;

  constructor(status: number, problem: ProblemDetails | null) {
    const message = problem?.detail || problem?.title || `Request failed with status ${status}`;
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }
}

export function isAbortError(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(apiUrl(path), {
    headers: { Accept: 'application/json' },
    signal,
  });

  if (!response.ok) {
    let problem: ProblemDetails | null = null;
    try {
      problem = (await response.json()) as ProblemDetails;
    } catch {
      // Body was not JSON (e.g. a proxy error page); keep the status only.
    }
    throw new ApiError(response.status, problem);
  }

  const data = (await response.json()) as T;
  return data;
}
