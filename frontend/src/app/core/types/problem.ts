import { HttpErrorResponse } from '@angular/common/http';
import type { ApiSchema } from './api-schema';

/**
 * An API error, read from its body: the API answers every refusal with RFC 9457 problem details
 * (`ProblemDetails`), and request validation with FastEndpoints' `ErrorResponse`; both carry
 * the same `errors` map, field name to messages (ADR 009). A refusal from the domain or a use
 * case also carries `codes`: its messages by error code, for the form to tie to its fields.
 */
export interface Problem {
  /** The HTTP status; 0 when no response arrived (offline, a network error, not an HTTP error). */
  status: number;
  title: string | null;
  /** The message for people, written by the API; null when it sent none. */
  detail: string | null;
  /** The messages by camelCase request field, on a 400. */
  errors: Readonly<Record<string, readonly string[]>>;
  /** The messages by error code, on a 400 whose errors have one. */
  codes: Readonly<Record<string, readonly string[]>>;
}

/** The members of the two error bodies this reads, as the API's contract declares them. */
type ErrorBody = Partial<Pick<ApiSchema<'ProblemDetails'>, 'title' | 'detail'>> &
  Partial<Pick<ApiSchema<'ErrorResponse'>, 'errors'>> & { codes?: unknown };

const textOrNull = (value: unknown): string | null =>
  typeof value === 'string' && value.trim() !== '' ? value : null;

/** A map of message lists, keeping only the entries whose value is a list of strings. */
function messagesOf(value: unknown): Record<string, readonly string[]> {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) {
    return {};
  }
  const errors: Record<string, readonly string[]> = {};
  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      const texts = messages.filter((message): message is string => typeof message === 'string');
      if (texts.length > 0) {
        errors[field] = texts;
      }
    }
  }
  return errors;
}

/**
 * Reads the API's error from anything a request can fail with. It never throws: a member of the
 * wrong type, or missing, is left out (as RFC 9457 asks clients to do), and a body that isn't
 * an error body at all (a proxy's HTML page, an empty body) gives just the status.
 */
export function readProblem(error: unknown): Problem {
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, title: null, detail: null, errors: {}, codes: {} };
  }
  const body: ErrorBody =
    typeof error.error === 'object' && error.error !== null ? (error.error as ErrorBody) : {};
  return {
    status: error.status,
    title: textOrNull(body.title),
    detail: textOrNull(body.detail),
    errors: messagesOf(body.errors),
    codes: messagesOf(body.codes),
  };
}

/**
 * What to tell the person about a failed request: the API's own message, or the fallback written
 * where the request is made, which says what didn't work ("Could not create the list.").
 * Status codes decide what the page does next; the API decides what it says.
 */
export function problemMessage(error: unknown, fallback: string): string {
  return readProblem(error).detail ?? fallback;
}
