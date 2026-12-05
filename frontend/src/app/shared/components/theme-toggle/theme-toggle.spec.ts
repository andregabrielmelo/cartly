import { TestBed } from '@angular/core/testing';
import { Theme } from '../../../core/enums/theme';
import { ThemeStorageKey } from '../../../core/services/theme-service';
import type { FakeSystemTheme } from '../../testing/fake-system-theme';
import { fakeSystemTheme } from '../../testing/fake-system-theme';
import { ThemeToggle } from './theme-toggle';

describe('ThemeToggle', () => {
  let system: FakeSystemTheme;

  afterEach(() => system.restore());

  async function render() {
    const fixture = TestBed.createComponent(ThemeToggle);
    await fixture.whenStable();
    const button = () => (fixture.nativeElement as HTMLElement).querySelector('button')!;
    return { fixture, button };
  }

  it('offers the other theme', async () => {
    system = fakeSystemTheme(false);

    const { button } = await render();

    expect(button().getAttribute('aria-label')).toBe('Switch to dark theme');
  });

  it('switches the theme and remembers it when clicked', async () => {
    system = fakeSystemTheme(false);
    const { fixture, button } = await render();

    button().click();
    await fixture.whenStable();

    expect(document.documentElement.classList.contains('dark')).toBe(true);
    expect(localStorage.getItem(ThemeStorageKey)).toBe(Theme.Dark);
    expect(button().getAttribute('aria-label')).toBe('Switch to light theme');
  });
});
