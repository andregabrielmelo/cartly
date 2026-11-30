import { vi } from 'vitest';

/** A stand-in for `matchMedia('(prefers-color-scheme: dark)')` whose answer a spec can change. */
export interface FakeSystemTheme {
  setDark(dark: boolean): void;
  restore(): void;
}

export function fakeSystemTheme(dark: boolean): FakeSystemTheme {
  const original = window.matchMedia;
  const listeners = new Set<(event: MediaQueryListEvent) => void>();
  const media = {
    matches: dark,
    addEventListener: (_type: string, listener: (event: MediaQueryListEvent) => void) =>
      listeners.add(listener),
    removeEventListener: (_type: string, listener: (event: MediaQueryListEvent) => void) =>
      listeners.delete(listener),
  };
  window.matchMedia = vi.fn().mockReturnValue(media);
  return {
    setDark(value: boolean) {
      media.matches = value;
      listeners.forEach((listener) => listener({ matches: value } as MediaQueryListEvent));
    },
    restore() {
      window.matchMedia = original;
      localStorage.clear();
      document.documentElement.classList.remove('dark');
    },
  };
}
