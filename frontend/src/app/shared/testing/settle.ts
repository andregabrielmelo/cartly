/**
 * Waits for pending promises, such as the rest of a Signal Forms `submit()` action after the
 * request a spec just flushed. Unlike `whenStable()`, it doesn't wait for requests still open.
 */
export function settle(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve));
}
