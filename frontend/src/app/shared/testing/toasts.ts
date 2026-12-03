import { toastState } from '@spartan-ng/brain/sonner';

/** The toasts shown since the last `clearToasts()`, by their title. */
export function toastTitles(): string[] {
  return toastState.toasts().map((toast) => String(toast.title ?? ''));
}

/** Forgets the toasts, between specs (the toast state is global). */
export function clearToasts(): void {
  toastState.reset();
}
