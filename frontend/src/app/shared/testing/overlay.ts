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

/** The open dialog (or alert dialog) whose title is this text, if there is one. */
export function dialog(title: string): HTMLElement | undefined {
  return [...document.querySelectorAll<HTMLElement>('[role="dialog"], [role="alertdialog"]')].find(
    (element) => (element.querySelector('h2')?.textContent ?? '').trim() === title,
  );
}

/** The open select's options, by their text. */
export function option(name: string): HTMLElement | undefined {
  return [...document.querySelectorAll<HTMLElement>('[role="option"]')].find(
    (element) => (element.textContent ?? '').trim() === name,
  );
}

/** A button in `root` whose text (or aria-label) is `name`. */
export function button(root: ParentNode, name: string): HTMLButtonElement | undefined {
  return [...root.querySelectorAll<HTMLButtonElement>('button')].find(
    (element) =>
      (element.getAttribute('aria-label') ?? (element.textContent ?? '').trim()) === name,
  );
}
