/**
 * Spartan's dialogs, menus and toasts render in the CDK overlay, outside the fixture, so specs
 * find them in `document`, by role and accessible name (ADR 025).
 */

/** The open menu's items, by their text. */
export function menuItemNames(): string[] {
  return [...document.querySelectorAll<HTMLElement>('[role="menuitem"]')].map((item) =>
    (item.textContent ?? '').trim(),
  );
}

/** The open menu's item with this text, if there is one. */
export function menuItem(name: string): HTMLElement | undefined {
  return [...document.querySelectorAll<HTMLElement>('[role="menuitem"]')].find(
    (item) => (item.textContent ?? '').trim() === name,
  );
}
