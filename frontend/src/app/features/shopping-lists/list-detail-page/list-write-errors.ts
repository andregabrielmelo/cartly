import { HttpErrorResponse } from '@angular/common/http';

export const ChangedMessage = 'The list changed while you were editing. It has been reloaded.';

/**
 * What a refused write to a list says: a lost race (409, with the API's reason when it gives
 * one) or a stale version (412) means the list changed elsewhere and is reloaded (ADR 024).
 */
export function describeWriteError(error: HttpErrorResponse): string {
  switch (error.status) {
    case 409:
      return typeof error.error?.detail === 'string' ? error.error.detail : ChangedMessage;
    case 412:
      return ChangedMessage;
    case 403:
      return "Only the list's owner can do that.";
    case 404:
      return 'This list or item no longer exists.';
    case 400:
      return 'Check the values and try again.';
    default:
      return 'Something went wrong. Try again.';
  }
}
