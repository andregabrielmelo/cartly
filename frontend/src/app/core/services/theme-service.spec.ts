import { TestBed } from '@angular/core/testing';
import { ThemeService, ThemeStorageKey } from './theme-service';
import { Theme } from '../enums/theme';
import type { FakeSystemTheme } from '../../shared/testing/fake-system-theme';
import { fakeSystemTheme } from '../../shared/testing/fake-system-theme';

describe('ThemeService', () => {
  let system: FakeSystemTheme;

  afterEach(() => system.restore());

  function create(): ThemeService {
    const service = TestBed.inject(ThemeService);
    TestBed.tick();
    return service;
  }

  const isDarkOnHtml = () => document.documentElement.classList.contains('dark');

  it('starts from the system theme', () => {
    system = fakeSystemTheme(true);

    const service = create();

    expect(service.theme()).toBe(Theme.Dark);
    expect(isDarkOnHtml()).toBe(true);
  });

  it('follows the system theme while the user has not chosen', () => {
    system = fakeSystemTheme(false);
    const service = create();

    system.setDark(true);
    TestBed.tick();

    expect(service.theme()).toBe(Theme.Dark);
    expect(isDarkOnHtml()).toBe(true);
  });

  it('keeps the toggled theme and stops following the system', () => {
    system = fakeSystemTheme(false);
    const service = create();

    service.toggle();
    system.setDark(false);
    TestBed.tick();

    expect(service.theme()).toBe(Theme.Dark);
    expect(isDarkOnHtml()).toBe(true);
    expect(localStorage.getItem(ThemeStorageKey)).toBe(Theme.Dark);
  });

  it('starts from the stored choice over the system theme', () => {
    system = fakeSystemTheme(true);
    localStorage.setItem(ThemeStorageKey, Theme.Light);

    const service = create();

    expect(service.theme()).toBe(Theme.Light);
    expect(isDarkOnHtml()).toBe(false);
  });

  it('ignores a stored value that is not a theme', () => {
    system = fakeSystemTheme(true);
    localStorage.setItem(ThemeStorageKey, 'sepia');

    expect(create().theme()).toBe(Theme.Dark);
  });
});
