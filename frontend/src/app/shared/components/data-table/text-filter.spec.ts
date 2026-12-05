import { searchText } from './text-filter';

describe('searchText', () => {
  it('lowercases and drops diacritics', () => {
    expect(searchText('Água Tônica')).toBe('agua tonica');
    expect(searchText('Pão de Açúcar')).toBe('pao de acucar');
  });

  it('turns any value into text', () => {
    expect(searchText(42)).toBe('42');
  });
});
