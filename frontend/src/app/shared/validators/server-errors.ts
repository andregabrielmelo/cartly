import type { ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import { readProblem } from '../../core/types/problem';

/**
 * The API's field errors as Signal Forms errors (ADR 026), to return from a `submit()` action so
 * each field shows all of them until its value changes. A 400 carries `errors`, a map from the
 * request's camelCase field names to messages (ADR 009); `fields` names the form's field for each
 * one the form shows. Anything else (another status, a field the form doesn't have) gives no
 * errors, and the page says what went wrong itself.
 */
export function fieldErrorsFrom(
  error: unknown,
  fields: Partial<Record<string, ReadonlyFieldTree<unknown>>>,
): ValidationError.WithOptionalFieldTree[] {
  const problem = readProblem(error);
  if (problem.status !== 400) {
    return [];
  }
  return Object.entries(problem.errors).flatMap(([name, messages]) => {
    const fieldTree = fields[name];
    return fieldTree === undefined
      ? []
      : messages.map((message) => ({ kind: 'server', message, fieldTree }));
  });
}
