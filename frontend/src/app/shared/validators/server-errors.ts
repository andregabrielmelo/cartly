import type { ReadonlyFieldTree, ValidationError } from '@angular/forms/signals';
import type { ErrorCode } from '../../core/enums/error-code';
import { readProblem } from '../../core/types/problem';

/**
 * The API's field errors as Signal Forms errors (ADR 026), to return from a `submit()` action so
 * each field shows all of them until its value changes. A 400 carries `errors`, a map from the
 * request's camelCase field names to messages (ADR 009); `fields` names the form's field for each
 * one the form shows. A refusal from the domain or a use case names no field: it carries an error
 * code (`codes`, messages by code), and `codeFields` names the form's field for each code the form
 * shows. Anything else (another status, a field the form doesn't have) gives no
 * errors, and the page says what went wrong itself.
 */
export function fieldErrorsFrom(
  error: unknown,
  fields: Partial<Record<string, ReadonlyFieldTree<unknown>>>,
  codeFields: Partial<Record<ErrorCode, ReadonlyFieldTree<unknown>>> = {},
): ValidationError.WithOptionalFieldTree[] {
  const problem = readProblem(error);
  if (problem.status !== 400) {
    return [];
  }
  const toErrors = (
    messagesByKey: Readonly<Record<string, readonly string[]>>,
    fieldFor: (key: string) => ReadonlyFieldTree<unknown> | undefined,
  ): ValidationError.WithOptionalFieldTree[] =>
    Object.entries(messagesByKey).flatMap(([key, messages]) => {
      const fieldTree = fieldFor(key);
      return fieldTree === undefined
        ? []
        : messages.map((message) => ({ kind: 'server', message, fieldTree }));
    });
  return [
    ...toErrors(problem.errors, (name) => fields[name]),
    ...toErrors(
      problem.codes,
      (code) => (codeFields as Partial<Record<string, ReadonlyFieldTree<unknown>>>)[code],
    ),
  ];
}
