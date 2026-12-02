import { DOCUMENT, DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';
import { Theme, isTheme } from '../enums/theme';

/** Where the user's choice is kept on this device; public/theme-init.js reads the same key. */
export const ThemeStorageKey = 'cartly.theme';

/**
 * The app's light or dark theme (ADR 025): the system's (`prefers-color-scheme`), followed as it
 * changes, until the user toggles; from then on their choice, kept in localStorage. It sets the
 * `dark` class on `<html>`, which switches the theme's tokens (styles.css). Nothing else reads
 * the system theme or touches that class; public/theme-init.js applies it before Angular starts.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly media =
    // jsdom (the specs) has no matchMedia, though the DOM types say every window does.
    // eslint-disable-next-line @typescript-eslint/no-unnecessary-condition
    this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)');
  private readonly systemDark = signal(this.media?.matches ?? false);
  private readonly chosen = signal<Theme | null>(this.readChoice());

  readonly theme = computed<Theme>(
    () => this.chosen() ?? (this.systemDark() ? Theme.Dark : Theme.Light),
  );

  constructor() {
    const media = this.media;
    if (media !== undefined) {
      const follow = (event: MediaQueryListEvent) => this.systemDark.set(event.matches);
      media.addEventListener('change', follow);
      inject(DestroyRef).onDestroy(() => media.removeEventListener('change', follow));
    }
    // The `dark` class is the one styles.css switches the tokens with.
    effect(() =>
      this.document.documentElement.classList.toggle('dark', this.theme() === Theme.Dark),
    );
  }

  /** Switches to the other theme and keeps it as the user's choice. */
  toggle(): void {
    const next = this.theme() === Theme.Dark ? Theme.Light : Theme.Dark;
    this.chosen.set(next);
    try {
      this.document.defaultView?.localStorage.setItem(ThemeStorageKey, next);
    } catch {
      // Storage can be blocked (private windows, site settings); the choice then lasts this visit.
    }
  }

  private readChoice(): Theme | null {
    try {
      const stored = this.document.defaultView?.localStorage.getItem(ThemeStorageKey);
      return isTheme(stored) ? stored : null;
    } catch {
      return null;
    }
  }
}
