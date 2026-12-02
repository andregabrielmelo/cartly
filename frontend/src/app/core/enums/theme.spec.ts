import { Theme, isTheme } from './theme';

describe('isTheme', () => {
  it('accepts the light and dark themes', () => {
    expect(isTheme(Theme.Light)).toBe(true);
    expect(isTheme(Theme.Dark)).toBe(true);
  });

  it('rejects anything else', () => {
    expect(isTheme('sepia')).toBe(false);
    expect(isTheme('Dark')).toBe(false);
    expect(isTheme(null)).toBe(false);
  });
});
